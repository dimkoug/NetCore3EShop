using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Customers;
using ShopProject.Infrastructure;
using ShopProject.Infrastructure.Email;

namespace ShopProject.Api.Controllers;

public sealed record LoginRequest([Required] string Email, [Required] string Password);

public sealed record RegisterRequest(
    [Required, EmailAddress, StringLength(256)] string Email, [Required, StringLength(100)] string Password,
    DateOnly? Birthday = null, string? ReferralCode = null);

public sealed record RefreshRequest([Required] string RefreshToken);

public sealed record ForgotPasswordRequest([Required, EmailAddress] string Email);

public sealed record ResetPasswordRequest(
    [Required] string Email, [Required] string Code, [Required, StringLength(100)] string Password);

[ApiController, Route("api/auth")]
public class AuthController(
    SignInManager<IdentityUser> signInManager, UserManager<IdentityUser> userManager, IAccountService accounts,
    IEmailOutbox outbox, IUnitOfWork unitOfWork, EmailSettings email, IOptionsMonitor<BearerTokenOptions> tokens, TimeProvider clock,
    RequestLimits limits)
    : ControllerBase
{
    /// <summary>Creates a customer account. Owner accounts are only created by the migrator.</summary>
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        limits.CheckRegistration(HttpContext.Connection.RemoteIpAddress);
        await accounts.ValidateAsync(request.Birthday, request.ReferralCode);
        var user = new IdentityUser { UserName = request.Email, Email = request.Email };
        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded) return Refused(result);

        await userManager.AddToRoleAsync(user, Roles.Client);
        await accounts.RegisterAsync(user.Id, request.Email, request.Birthday, request.ReferralCode);
        return NoContent();
    }

    /// <summary>Exchanges credentials for a bearer token. Repeated failures lock the account for a while.</summary>
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var visitor = HttpContext.Connection.RemoteIpAddress;
        limits.CheckSignIn(visitor);
        signInManager.AuthenticationScheme = IdentityConstants.BearerScheme;
        var result = await signInManager.PasswordSignInAsync(
            request.Email, request.Password, isPersistent: false, lockoutOnFailure: true);

        if (!result.Succeeded) return Unauthorized();
        limits.SignedIn(visitor);
        return new EmptyResult(); // the bearer handler has already written the token to the response
    }

    /// <summary>Exchanges the refresh token of a sign-in for new tokens, unless the password has changed since.</summary>
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(RefreshRequest request)
    {
        var ticket = tokens.Get(IdentityConstants.BearerScheme).RefreshTokenProtector.Unprotect(request.RefreshToken);
        if (ticket?.Properties.ExpiresUtc is not { } expires || clock.GetUtcNow() >= expires
            || await signInManager.ValidateSecurityStampAsync(ticket.Principal) is not { } user)
            return Unauthorized();
        return SignIn(await signInManager.CreateUserPrincipalAsync(user), IdentityConstants.BearerScheme);
    }

    /// <summary>Emails a link for a new password. The answer never tells whether the account exists.</summary>
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request)
    {
        if (await userManager.FindByEmailAsync(request.Email) is { } user
            && limits.AllowAccountEmail(request.Email, HttpContext.Connection.RemoteIpAddress))
        {
            // After the #, so that the code does not end up in the logs of a web server.
            var code = await userManager.GeneratePasswordResetTokenAsync(user);
            var link = email.Link($"/reset-password#email={Uri.EscapeDataString(user.Email!)}&code={Uri.EscapeDataString(code)}");
            outbox.Add(AccountEmails.ResetPassword(user.Email!, link));
            await unitOfWork.SaveChangesAsync();
        }
        return NoContent();
    }

    /// <summary>Sets a new password with the code from the email.</summary>
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
    {
        var result = await userManager.FindByEmailAsync(request.Email) is { } user
            ? await userManager.ResetPasswordAsync(user, request.Code, request.Password)
            : IdentityResult.Failed(userManager.ErrorDescriber.InvalidToken());
        return result.Succeeded ? NoContent() : Refused(result);
    }

    private ActionResult Refused(IdentityResult result)
    {
        foreach (var error in result.DistinctErrors()) ModelState.AddModelError("", error.Description);
        return ValidationProblem(ModelState);
    }
}
