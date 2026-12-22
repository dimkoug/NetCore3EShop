using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using ShopProject.Infrastructure.Sessions;

namespace ShopProject.Api;

/// <summary>Gives every sign-in an id of its own, by which it can be ended.</summary>
public sealed class ApiSignInManager(
    UserManager<IdentityUser> users, IHttpContextAccessor context, IUserClaimsPrincipalFactory<IdentityUser> principals,
    IOptions<IdentityOptions> options, ILogger<ApiSignInManager> logger, IAuthenticationSchemeProvider schemes,
    IUserConfirmation<IdentityUser> confirmation)
    : SignInManager<IdentityUser>(users, context, principals, options, logger, schemes, confirmation)
{
    public override Task SignInWithClaimsAsync(
        IdentityUser user, AuthenticationProperties? authenticationProperties, IEnumerable<Claim> additionalClaims) =>
        base.SignInWithClaimsAsync(user, authenticationProperties,
            [.. additionalClaims, new Claim(EndedSessions.Claim, Guid.NewGuid().ToString())]);
}
