using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Common;
using ShopProject.Application.Customers;

namespace ShopProject.Api.Controllers;

public sealed record LoginRequest([Required] string Email, [Required] string Password);

public sealed record RegisterRequest(
    [Required, EmailAddress, StringLength(256)] string Email, [Required, StringLength(100)] string Password,
    DateOnly? Birthday = null, string? ReferralCode = null);

[ApiController, Route("api/auth")]
public class AuthController(SignInManager<IdentityUser> signInManager, UserManager<IdentityUser> userManager, IAccountService accounts)
    : ControllerBase
{
    /// <summary>Creates a customer account. Owner accounts are only created by the migrator.</summary>
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        await accounts.ValidateAsync(request.Birthday, request.ReferralCode);
        var user = new IdentityUser { UserName = request.Email, Email = request.Email };
        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
            return ValidationProblem(ModelState);
        }

        await userManager.AddToRoleAsync(user, Roles.Client);
        await accounts.RegisterAsync(user.Id, request.Email, request.Birthday, request.ReferralCode);
        return NoContent();
    }

    /// <summary>Exchanges credentials for a bearer token. Repeated failures lock the account for a while.</summary>
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        signInManager.AuthenticationScheme = IdentityConstants.BearerScheme;
        var result = await signInManager.PasswordSignInAsync(
            request.Email, request.Password, isPersistent: false, lockoutOnFailure: true);

        // On success the bearer handler has already written the token to the response.
        return result.Succeeded ? new EmptyResult() : Unauthorized();
    }
}
