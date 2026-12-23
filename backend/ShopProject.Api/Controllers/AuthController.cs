using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Customers;
using ShopProject.Infrastructure;
using ShopProject.Infrastructure.Email;
using ShopProject.Infrastructure.Sessions;

namespace ShopProject.Api.Controllers;

/// <param name="Code">From the authenticator app, if two-step sign-in is on.</param>
/// <param name="RecoveryCode">Instead of <paramref name="Code"/>, for example after losing the phone. Works once.</param>
public sealed record LoginRequest(
    [Required] string Email, [Required] string Password, string? Code = null, string? RecoveryCode = null);

public sealed record RegisterRequest(
    [Required, EmailAddress, StringLength(256)] string Email, [Required, StringLength(100)] string Password,
    DateOnly? Birthday = null, string? ReferralCode = null, bool WantsNews = false);

public sealed record RefreshRequest([Required] string RefreshToken);

public sealed record ForgotPasswordRequest([Required, EmailAddress] string Email);

public sealed record ResetPasswordRequest(
    [Required] string Email, [Required] string Code, [Required, StringLength(100)] string Password);

[ApiController, Route("api/auth")]
public class AuthController(
    ApiSignInManager signInManager, ShopUserManager userManager, IAccountService accounts,
    IEmailOutbox outbox, IUnitOfWork unitOfWork, EmailSettings email, IOptionsMonitor<BearerTokenOptions> tokens, TimeProvider clock,
    RequestLimits limits, EndedSessions endedSessions)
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
        await accounts.RegisterAsync(user.Id, request.Email, request.Birthday, request.ReferralCode, request.WantsNews);
        outbox.Add(AccountEmails.Welcome(request.Email, await userManager.WelcomeLinkAsync(user, email)));
        await unitOfWork.SaveChangesAsync();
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

        if (result.RequiresTwoFactor)
        {
            if (!string.IsNullOrWhiteSpace(request.Code))
                result = await signInManager.TwoFactorAuthenticatorSignInAsync(
                    ApiSignInManager.PlainCode(request.Code), isPersistent: false, rememberClient: false);
            else if (!string.IsNullOrWhiteSpace(request.RecoveryCode))
                result = await signInManager.TwoFactorRecoveryCodeSignInAsync(request.RecoveryCode.Replace(" ", ""));
            else
            {
                // No failure, but not a sign-in either: earlier wrong codes still count towards the lockout.
                limits.SignedIn(visitor);
                return CodeProblem("code-required", "Enter the code from your authenticator app.");
            }
            if (!result.Succeeded) return CodeProblem("code-wrong", "This code is not right.");
        }

        if (!result.Succeeded) return Unauthorized();
        limits.SignedIn(visitor);
        return new EmptyResult(); // the bearer handler has already written the token to the response
    }

    /// <summary>Exchanges the refresh token for new tokens, unless the customer signed out or the password has changed.</summary>
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(RefreshRequest request)
    {
        var ticket = tokens.Get(IdentityConstants.BearerScheme).RefreshTokenProtector.Unprotect(request.RefreshToken);
        if (ticket?.Properties.ExpiresUtc is not { } expires || clock.GetUtcNow() >= expires
            || await signInManager.ValidateSecurityStampAsync(ticket.Principal) is not { } user)
            return Unauthorized();

        var session = ticket.Principal.FindFirstValue(EndedSessions.Claim);
        if (session is not null && await endedSessions.ContainsAsync(session)) return Unauthorized();
        return Ok(await signInManager.CreateTokensAsync(user, session));
    }

    /// <summary>Ends this sign-in: none of its tokens work any more. Other devices stay signed in.</summary>
    [HttpPost("logout"), Authorize]
    public async Task<IActionResult> Logout()
    {
        if (User.FindFirstValue(EndedSessions.Claim) is { } session)
            await endedSessions.AddAsync(session, tokens.Get(IdentityConstants.BearerScheme).RefreshTokenExpiration);
        return NoContent();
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

    /// <summary>Only for those who know the password. The reason tells the shop what to ask for.</summary>
    private ObjectResult CodeProblem(string reason, string text) => Problem(
        text, statusCode: StatusCodes.Status401Unauthorized, extensions: new Dictionary<string, object?> { ["reason"] = reason });

    private ActionResult Refused(IdentityResult result)
    {
        foreach (var error in result.DistinctErrors()) ModelState.AddModelError("", error.Description);
        return ValidationProblem(ModelState);
    }
}
