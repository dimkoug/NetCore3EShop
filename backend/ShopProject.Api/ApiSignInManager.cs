using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using ShopProject.Infrastructure.Sessions;

namespace ShopProject.Api;

/// <summary>Gives every sign-in an id of its own, by which it can be ended, and finds out whether it was.</summary>
public sealed class ApiSignInManager(
    UserManager<IdentityUser> users, IHttpContextAccessor context, IUserClaimsPrincipalFactory<IdentityUser> principals,
    IOptions<IdentityOptions> options, ILogger<ApiSignInManager> logger, IAuthenticationSchemeProvider schemes,
    IUserConfirmation<IdentityUser> confirmation, IOptionsMonitor<BearerTokenOptions> bearer, TimeProvider clock,
    EndedSessions endedSessions)
    : SignInManager<IdentityUser>(users, context, principals, options, logger, schemes, confirmation)
{
    public override Task SignInWithClaimsAsync(
        IdentityUser user, AuthenticationProperties? authenticationProperties, IEnumerable<Claim> additionalClaims) =>
        base.SignInWithClaimsAsync(user, authenticationProperties,
            [.. additionalClaims, new Claim(EndedSessions.Claim, Guid.NewGuid().ToString())]);

    /// <summary>
    /// Whether a token still counts: not after signing out, a change to the way into the account, or its end.
    /// </summary>
    public Task<bool> IsCurrentAsync(ClaimsPrincipal principal) => endedSessions.IsCurrentAsync(
        UserManager.GetUserId(principal), principal.FindFirstValue(Options.ClaimsIdentity.SecurityStampClaimType),
        principal.FindFirstValue(EndedSessions.Claim));

    /// <summary>Counts wrong codes, which the base class does only for those of the authenticator app.</summary>
    public override async Task<SignInResult> TwoFactorRecoveryCodeSignInAsync(string recoveryCode)
    {
        var result = await base.TwoFactorRecoveryCodeSignInAsync(recoveryCode);
        if (!result.Succeeded && await GetTwoFactorAuthenticationUserAsync() is { } user) await UserManager.AccessFailedAsync(user);
        return result;
    }

    /// <summary>Apps show a code in groups, and people type it that way.</summary>
    public static string PlainCode(string code) => code.Replace(" ", "").Replace("-", "");

    /// <summary>
    /// The same tokens as after signing in, for answers that also hold something else: the bearer handler always writes the
    /// whole answer.
    /// </summary>
    /// <param name="session">The id of the sign-in that goes on. Tokens from before sign-ins had one get one now.</param>
    public async Task<AccessTokenResponse> CreateTokensAsync(IdentityUser user, string? session)
    {
        var principal = await CreateUserPrincipalAsync(user);
        principal.Identities.First().AddClaim(new Claim(EndedSessions.Claim, session ?? Guid.NewGuid().ToString()));
        var settings = bearer.Get(IdentityConstants.BearerScheme);
        return new AccessTokenResponse
        {
            AccessToken = settings.BearerTokenProtector.Protect(Ticket("AccessToken", settings.BearerTokenExpiration)),
            ExpiresIn = (long)settings.BearerTokenExpiration.TotalSeconds,
            RefreshToken = settings.RefreshTokenProtector.Protect(Ticket("RefreshToken", settings.RefreshTokenExpiration))
        };

        AuthenticationTicket Ticket(string kind, TimeSpan lifetime) => new(
            principal, new AuthenticationProperties { ExpiresUtc = clock.GetUtcNow() + lifetime }, $"{IdentityConstants.BearerScheme}:{kind}");
    }
}
