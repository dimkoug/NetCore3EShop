using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ShopProject.Api.Controllers;

public sealed record LoginRequest([Required] string Email, [Required] string Password);

[ApiController, Route("api/auth")]
public class AuthController(SignInManager<IdentityUser> signInManager) : ControllerBase
{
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
