using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Catalog;
using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Customers;
using ShopProject.Domain.Common;
using ShopProject.Infrastructure;
using ShopProject.Infrastructure.Email;
using ShopProject.Infrastructure.Sessions;

namespace ShopProject.Api.Controllers;

/// <param name="TwoFactorRequired">Whether the account can do less without two-step sign-in, see <see cref="OwnersOnlyAttribute"/>.</param>
public sealed record SecurityModel(bool TwoFactor, int RecoveryCodesLeft, bool EmailConfirmed, bool TwoFactorRequired);

public sealed record AuthenticatorModel(string SharedKey, string Uri);

public sealed record RecoveryCodesModel(IReadOnlyList<string> RecoveryCodes);

/// <summary>The recovery codes together with what signing in answers.</summary>
public sealed record TwoFactorOnModel(
    IReadOnlyList<string> RecoveryCodes, string TokenType, string AccessToken, long ExpiresIn, string RefreshToken);

public sealed record PasswordRequest([Required] string Password);

public sealed record NewPasswordRequest(
    [Required] string CurrentPassword,
    [Required, StringLength(100, MinimumLength = IdentityRules.PasswordLength)] string NewPassword);

public sealed record NewEmailRequest([Required, EmailAddress, StringLength(256)] string NewEmail, [Required] string Password);

public sealed record ConfirmEmailRequest([Required] string UserId, [Required] string Email, [Required] string Code);

public sealed record TwoFactorRequest([Required] string Code, [Required] string Password);

/// <summary>
/// The way into the account: password, email address and two-step sign-in, and what is kept about it. Whatever could take
/// the account away from its owner needs the password, so that a stolen token is not enough. Where other sign-ins end, the
/// answer holds new tokens for this one.
/// </summary>
[ApiController, Route("api/account/security"), Authorize]
public class AccountSecurityController(
    ShopUserManager userManager, ApiSignInManager signInManager, IEmailOutbox outbox, IUnitOfWork unitOfWork,
    EmailSettings email, RequestLimits limits) : ControllerBase
{
    /// <summary>How authenticator apps list the account.</summary>
    private const string ShopName = "Asp Core E-shop";
    private const int RecoveryCodes = 10;

    [HttpGet]
    public async Task<SecurityModel> Get([FromServices] ShopSettings settings)
    {
        var user = await UserAsync();
        return new SecurityModel(user.TwoFactorEnabled, await userManager.CountRecoveryCodesAsync(user), user.EmailConfirmed,
            settings.OwnersNeedTwoStep && User.IsInRole(Roles.Owner));
    }

    /// <summary>Ends all other sign-ins.</summary>
    [HttpPut("password")]
    public async Task<AccessTokenResponse> ChangePassword(NewPasswordRequest request)
    {
        var user = await UserAsync();
        await CheckPasswordAsync(user, request.CurrentPassword);
        Check(await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword));
        return await RenewAsync(user);
    }

    /// <summary>Emails a link to the new address. The old one counts until somebody opens it.</summary>
    [HttpPost("email")]
    public async Task<IActionResult> ChangeEmail(NewEmailRequest request)
    {
        var user = await UserAsync();
        await CheckPasswordAsync(user, request.Password);
        if (request.NewEmail == user.Email) throw new DomainException("This is already your email address.");
        if (!limits.AllowAccountEmail(request.NewEmail, HttpContext.Connection.RemoteIpAddress))
            throw new TooManyRequestsException("Too many emails were sent to this address. Try again in an hour.");

        // After the #, so that the code does not end up in the logs of a web server.
        var code = await userManager.GenerateChangeEmailTokenAsync(user, request.NewEmail);
        var link = email.Link($"/confirm-email#userId={Uri.EscapeDataString(user.Id)}" +
                              $"&email={Uri.EscapeDataString(request.NewEmail)}&code={Uri.EscapeDataString(code)}");
        outbox.Add(AccountEmails.Confirm(request.NewEmail, link));
        await unitOfWork.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Emails the link for the present address again. Without a password, as nothing changes.</summary>
    [HttpPost("email/confirmation")]
    public async Task<IActionResult> SendConfirmation()
    {
        var user = await UserAsync();
        if (user.EmailConfirmed) throw new DomainException("Your email address is already confirmed.");
        if (!limits.AllowAccountEmail(user.Email!, HttpContext.Connection.RemoteIpAddress))
            throw new TooManyRequestsException("Too many emails were sent to this address. Try again in an hour.");
        outbox.Add(AccountEmails.Welcome(user.Email!, await userManager.WelcomeLinkAsync(user, email)));
        await unitOfWork.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>With the values of the link. Without a sign-in, as the link may be opened on another device. A new address ends all sign-ins.</summary>
    [HttpPost("email/confirm"), AllowAnonymous]
    public async Task<IActionResult> ConfirmEmail(ConfirmEmailRequest request, [FromServices] IAccountService accounts)
    {
        var user = await userManager.FindByIdAsync(request.UserId)
                   ?? throw new DomainException(userManager.ErrorDescriber.InvalidToken().Description);
        if (string.Equals(request.Email, user.Email, StringComparison.OrdinalIgnoreCase))
        {
            Check(await userManager.ConfirmEmailAsync(user, request.Code));
            return NoContent();
        }

        // Customers sign in with the user name, so both change or none.
        await unitOfWork.InTransactionAsync(async () =>
        {
            Check(await userManager.ChangeEmailAsync(user, request.Email, request.Code));
            Check(await userManager.SetUserNameAsync(user, request.Email));
            await accounts.ChangeEmailAsync(user.Id, request.Email);
        });
        return NoContent();
    }

    /// <summary>The key for the authenticator app, as text and as the address in a QR code. The same until it is in use.</summary>
    [HttpPost("authenticator")]
    public async Task<AuthenticatorModel> SetUpAuthenticator(PasswordRequest request)
    {
        var user = await UserAsync();
        if (user.TwoFactorEnabled) throw AlreadyOn();
        await CheckPasswordAsync(user, request.Password);
        var key = await userManager.PrepareAuthenticatorKeyAsync(user);
        var shop = UrlEncoder.Default.Encode(ShopName);
        return new AuthenticatorModel(
            string.Join(' ', key.Chunk(4).Select(part => new string(part))).ToLowerInvariant(),
            $"otpauth://totp/{shop}:{UrlEncoder.Default.Encode(user.Email!)}?secret={key}&issuer={shop}&digits=6");
    }

    /// <summary>The code proves that the app has the key. Ends all other sign-ins.</summary>
    [HttpPost("two-factor")]
    public async Task<TwoFactorOnModel> TurnOnTwoFactor(TwoFactorRequest request)
    {
        var user = await UserAsync();
        if (user.TwoFactorEnabled) throw AlreadyOn();
        // Before the password, because the right one forgets earlier failures, and codes could be guessed without end.
        await CheckCodeAsync(user, request.Code);
        await CheckPasswordAsync(user, request.Password);

        IReadOnlyList<string> codes = [];
        await unitOfWork.InTransactionAsync(async () =>
        {
            codes = await ReplaceRecoveryCodesAsync(user);
            Check(await userManager.SetTwoFactorEnabledAsync(user, true));
        });
        var tokens = await RenewAsync(user);
        return new TwoFactorOnModel(codes, tokens.TokenType, tokens.AccessToken, tokens.ExpiresIn, tokens.RefreshToken);
    }

    /// <summary>Ends all other sign-ins. Turning it on again starts with a new key: the phone with the old one may be lost.</summary>
    [HttpDelete("two-factor")]
    public async Task<AccessTokenResponse> TurnOffTwoFactor(PasswordRequest request)
    {
        var user = await UserAsync();
        if (!user.TwoFactorEnabled) throw NotOn();
        await CheckPasswordAsync(user, request.Password);
        await unitOfWork.InTransactionAsync(async () =>
        {
            Check(await userManager.SetTwoFactorEnabledAsync(user, false));
            Check(await userManager.ResetAuthenticatorKeyAsync(user));
        });
        return await RenewAsync(user);
    }

    /// <summary>The earlier ones no longer work.</summary>
    [HttpPost("recovery-codes")]
    public async Task<RecoveryCodesModel> NewRecoveryCodes(PasswordRequest request)
    {
        var user = await UserAsync();
        if (!user.TwoFactorEnabled) throw NotOn();
        await CheckPasswordAsync(user, request.Password);
        return new RecoveryCodesModel(await ReplaceRecoveryCodesAsync(user));
    }

    /// <summary>What the account holds about its owner, for downloading. Without keys, which a stolen token could then read.</summary>
    [HttpGet("personal-data")]
    public async Task<Dictionary<string, string>> PersonalData(
        [FromServices] IAccountService accounts, [FromServices] IProductReviews reviews, [FromServices] IWishList wishes)
    {
        var user = await UserAsync();
        var data = typeof(IdentityUser).GetProperties()
            .Where(p => Attribute.IsDefined(p, typeof(PersonalDataAttribute)))
            .ToDictionary(p => p.Name, p => p.GetValue(user)?.ToString() ?? "null");
        foreach (var login in await userManager.GetLoginsAsync(user))
            data.Add($"{login.LoginProvider} external login provider key", login.ProviderKey);
        data.Add("Wants emails about offers", (await accounts.GetAsync(user.Id, user.Email!)).WantsNews ? "yes" : "no");
        foreach (var (address, i) in (await accounts.ListAddressesAsync(user.Id)).Select((a, i) => (a.Details, i + 1)))
        {
            data.Add($"Saved address {i}", string.Join(", ", new[]
            {
                $"{address.FirstName} {address.LastName}", address.AddressLine1, address.AddressLine2, address.ZipCode, address.City,
                address.State, address.Country, address.Email, address.PhoneNumber
            }.Where(part => !string.IsNullOrWhiteSpace(part))));
        }
        foreach (var review in await reviews.ListMineAsync(user.Id))
            data.Add($"Review of {review.Product!.Title} ({review.ProductId})", $"{review.Stars} stars, {review.Name}: {review.Text}");
        if (await wishes.ListAsync(user.Id) is { Count: > 0 } wished) data.Add("Wish list", string.Join(", ", wished.Select(p => p.Title)));
        return data;
    }

    /// <summary>Deletes the account with its benefits and saved cart. Orders stay.</summary>
    [HttpDelete]
    public async Task<IActionResult> DeleteAccount(PasswordRequest request)
    {
        var user = await UserAsync();
        await CheckPasswordAsync(user, request.Password);
        Check(await userManager.DeleteAsync(user));
        return NoContent();
    }

    private async Task<IdentityUser> UserAsync() => await userManager.GetUserAsync(User) ?? throw new AccountGoneException();

    private async Task<IReadOnlyList<string>> ReplaceRecoveryCodesAsync(IdentityUser user) =>
        [.. await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, RecoveryCodes) ?? throw ChangedMeanwhile()];

    private Task<AccessTokenResponse> RenewAsync(IdentityUser user) =>
        signInManager.CreateTokensAsync(user, User.FindFirstValue(EndedSessions.Claim));

    /// <summary>Wrong ones count towards the lockout, as when signing in.</summary>
    private async Task CheckPasswordAsync(IdentityUser user, string password)
    {
        if (!await userManager.HasPasswordAsync(user))
            throw new DomainException("Your account has no password yet. Set one with \"Forgot your password?\" where you sign in.");
        var result = await signInManager.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (result.IsLockedOut) throw Locked();
        if (!result.Succeeded) throw new DomainException("Incorrect password.");
    }

    private async Task CheckCodeAsync(IdentityUser user, string code)
    {
        if (await userManager.VerifyTwoFactorTokenAsync(
                user, userManager.Options.Tokens.AuthenticatorTokenProvider, ApiSignInManager.PlainCode(code))) return;
        throw await userManager.IsLockedOutAsync(user) ? Locked() : new DomainException("This code is not right.");
    }

    private static DomainException Locked() => new("Too many wrong attempts. Try again in five minutes.");
    private static DomainException ChangedMeanwhile() => new("Your account was changed at the same moment. Try again.");
    private static DomainException AlreadyOn() => new("Two-step sign-in is already on.");
    private static DomainException NotOn() => new("Two-step sign-in is not on.");

    private static void Check(IdentityResult result)
    {
        if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure))) throw ChangedMeanwhile();
        if (!result.Succeeded) throw new DomainException(string.Join(' ', result.DistinctErrors().Select(e => e.Description)));
    }
}
