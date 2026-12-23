using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ShopProject.Application.Abstractions;
using ShopProject.Application.Customers;
using ShopProject.Domain.Common;
using ShopProject.Infrastructure.Email;
using ShopProject.Infrastructure.Persistence;

namespace ShopProject.Infrastructure;

/// <summary>
/// Tells customers by email when the way into their account has changed, whichever page or app changed it, so that they
/// notice if it was not them. Counts wrong passwords and codes so that simultaneous guesses are no way around the lockout.
/// </summary>
public sealed class ShopUserManager(
    IUserStore<IdentityUser> store, IOptions<IdentityOptions> options, IPasswordHasher<IdentityUser> hasher,
    IEnumerable<IUserValidator<IdentityUser>> userValidators, IEnumerable<IPasswordValidator<IdentityUser>> passwordValidators,
    ILookupNormalizer normalizer, IdentityErrorDescriber errors, IServiceProvider services, ILogger<ShopUserManager> logger,
    IEmailOutbox outbox, IUnitOfWork unitOfWork, ApplicationDbContext context, TimeProvider clock)
    : UserManager<IdentityUser>(store, options, hasher, userValidators, passwordValidators, normalizer, errors, services, logger)
{
    public override async Task<IdentityResult> ChangePasswordAsync(IdentityUser user, string currentPassword, string newPassword) =>
        await PasswordChangedAsync(await base.ChangePasswordAsync(user, currentPassword, newPassword), user);

    public override async Task<IdentityResult> ResetPasswordAsync(IdentityUser user, string token, string newPassword) =>
        await PasswordChangedAsync(await base.ResetPasswordAsync(user, token, newPassword), user);

    /// <summary>For an account that so far only had a sign-in through another site.</summary>
    public override async Task<IdentityResult> AddPasswordAsync(IdentityUser user, string password) =>
        await PasswordChangedAsync(await base.AddPasswordAsync(user, password), user);

    /// <summary>Leads to the page that confirms the address of a new account.</summary>
    public async Task<string> WelcomeLinkAsync(IdentityUser user, EmailSettings email) =>
        // After the #, so that the code does not end up in the logs of a web server.
        email.Link($"/confirm-email#userId={Uri.EscapeDataString(user.Id)}&email={Uri.EscapeDataString(user.Email!)}" +
                   $"&code={Uri.EscapeDataString(await GenerateEmailConfirmationTokenAsync(user))}&welcome=1");

    public override async Task<IdentityResult> ChangeEmailAsync(IdentityUser user, string newEmail, string token)
    {
        var old = user.Email;
        return await NotifyAsync(await base.ChangeEmailAsync(user, newEmail, token), old, AccountEmails.EmailChanged);
    }

    /// <summary>
    /// The key for an authenticator app, a new one if there is none. Unlike <c>ResetAuthenticatorKeyAsync</c> this ends no
    /// sign-in: until two-step sign-in is on, the key changes nothing about the way in.
    /// </summary>
    public async Task<string> PrepareAuthenticatorKeyAsync(IdentityUser user)
    {
        if (await GetAuthenticatorKeyAsync(user) is { Length: > 0 } known) return known;
        try
        {
            return await StoreNewKeyAsync(user);
        }
        catch (DbUpdateException)
        {
            // Another request was first. Without clearing, the key that was not saved would be found again.
            context.ChangeTracker.Clear();
            return await GetAuthenticatorKeyAsync(user)
                   ?? throw new DomainException("Your account was changed at the same moment. Try again.");
        }
    }

    // Every guess takes one of the allowed attempts before it is looked at, and gives it back if it was right. Counting
    // only afterwards, as Identity does, lets any number of simultaneous guesses through. Each step is one statement of its
    // own, so that no lock is held while a password is hashed.

    public override async Task<bool> CheckPasswordAsync(IdentityUser user, string password)
    {
        if (!await TakeAttemptAsync(user) || !await base.CheckPasswordAsync(user, password)) return false;
        await GiveBackAttemptAsync(user);
        return true;
    }

    public override async Task<bool> VerifyTwoFactorTokenAsync(IdentityUser user, string tokenProvider, string token)
    {
        if (!await TakeAttemptAsync(user) || !await base.VerifyTwoFactorTokenAsync(user, tokenProvider, token)) return false;
        await GiveBackAttemptAsync(user);
        return true;
    }

    public override async Task<IdentityResult> RedeemTwoFactorRecoveryCodeAsync(IdentityUser user, string code)
    {
        if (!await TakeAttemptAsync(user)) return IdentityResult.Failed(ErrorDescriber.RecoveryCodeRedemptionFailed());
        var result = await base.RedeemTwoFactorRecoveryCodeAsync(user, code);
        if (result.Succeeded) await GiveBackAttemptAsync(user);
        return result;
    }

    /// <summary>Does nothing: the failure was counted before the password or code was looked at.</summary>
    public override Task<IdentityResult> AccessFailedAsync(IdentityUser user) => Task.FromResult(IdentityResult.Success);

    /// <summary>After a complete sign-in. A lockout stays until its end: its guesses were made.</summary>
    public override async Task<IdentityResult> ResetAccessFailedCountAsync(IdentityUser user)
    {
        await NotLocked(user).Where(u => u.AccessFailedCount != 0).ExecuteUpdateAsync(set => set
            .SetProperty(u => u.AccessFailedCount, 0).SetProperty(u => u.LockoutEnd, (DateTimeOffset?)null));
        return IdentityResult.Success;
    }

    /// <summary>Asks the database, as other requests may have used up the attempts since the account was read.</summary>
    public override async Task<bool> IsLockedOutAsync(IdentityUser user) => !await NotLocked(user).AnyAsync();

    /// <summary>Written directly, because saving an account leaves the lockout out.</summary>
    public override async Task<IdentityResult> SetLockoutEndDateAsync(IdentityUser user, DateTimeOffset? lockoutEnd)
    {
        await context.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(set => set.SetProperty(u => u.LockoutEnd, lockoutEnd));
        return IdentityResult.Success;
    }

    /// <returns>False if the account is locked. The password or code must then not be looked at.</returns>
    private async Task<bool> TakeAttemptAsync(IdentityUser user)
    {
        var limit = Options.Lockout.MaxFailedAccessAttempts;
        DateTimeOffset? end = clock.GetUtcNow() + Options.Lockout.DefaultLockoutTimeSpan;
        // An end that has passed belongs to an earlier lockout, after which counting starts again.
        return await NotLocked(user).ExecuteUpdateAsync(set => set
            .SetProperty(u => u.AccessFailedCount, u => u.LockoutEnd != null ? 1 : u.AccessFailedCount + 1)
            .SetProperty(u => u.LockoutEnd, u => (u.LockoutEnd != null ? 1 : u.AccessFailedCount + 1) >= limit ? end : null)) > 0;
    }

    /// <summary>Also ends the lockout if it was this attempt that reached the limit.</summary>
    private Task GiveBackAttemptAsync(IdentityUser user)
    {
        var limit = Options.Lockout.MaxFailedAccessAttempts;
        return context.Users.Where(u => u.Id == user.Id && u.AccessFailedCount > 0).ExecuteUpdateAsync(set => set
            .SetProperty(u => u.AccessFailedCount, u => u.AccessFailedCount - 1)
            .SetProperty(u => u.LockoutEnd, u => u.AccessFailedCount >= limit ? null : u.LockoutEnd));
    }

    private IQueryable<IdentityUser> NotLocked(IdentityUser user)
    {
        var now = clock.GetUtcNow();
        return context.Users.Where(u => u.Id == user.Id && (!u.LockoutEnabled || u.LockoutEnd == null || u.LockoutEnd <= now));
    }

    private async Task<string> StoreNewKeyAsync(IdentityUser user)
    {
        var key = GenerateNewAuthenticatorKey();
        await ((IUserAuthenticatorKeyStore<IdentityUser>)Store).SetAuthenticatorKeyAsync(user, key, CancellationToken);
        await context.SaveChangesAsync(CancellationToken);
        return key;
    }

    private async Task<IdentityResult> PasswordChangedAsync(IdentityResult result, IdentityUser user)
    {
        // Whoever knew the old password may have seen a key that waits for being used.
        if (result.Succeeded && !user.TwoFactorEnabled && await GetAuthenticatorKeyAsync(user) is not null)
            await StoreNewKeyAsync(user);
        return await NotifyAsync(result, user.Email, AccountEmails.PasswordChanged);
    }

    private async Task<IdentityResult> NotifyAsync(IdentityResult result, string? to, Func<string, EmailMessage> message)
    {
        if (!result.Succeeded || string.IsNullOrEmpty(to)) return result;
        outbox.Add(message(to));
        await unitOfWork.SaveChangesAsync();
        return result;
    }
}
