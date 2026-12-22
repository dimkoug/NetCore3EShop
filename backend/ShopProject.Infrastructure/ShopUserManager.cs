using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ShopProject.Application.Abstractions;
using ShopProject.Application.Customers;

namespace ShopProject.Infrastructure;

/// <summary>
/// Tells customers by email when the way into their account has changed, whichever page or app changed it, so that they
/// notice if it was not them.
/// </summary>
public sealed class ShopUserManager(
    IUserStore<IdentityUser> store, IOptions<IdentityOptions> options, IPasswordHasher<IdentityUser> hasher,
    IEnumerable<IUserValidator<IdentityUser>> userValidators, IEnumerable<IPasswordValidator<IdentityUser>> passwordValidators,
    ILookupNormalizer normalizer, IdentityErrorDescriber errors, IServiceProvider services, ILogger<ShopUserManager> logger,
    IEmailOutbox outbox, IUnitOfWork unitOfWork)
    : UserManager<IdentityUser>(store, options, hasher, userValidators, passwordValidators, normalizer, errors, services, logger)
{
    public override async Task<IdentityResult> ChangePasswordAsync(IdentityUser user, string currentPassword, string newPassword) =>
        await NotifyAsync(await base.ChangePasswordAsync(user, currentPassword, newPassword), user.Email, AccountEmails.PasswordChanged);

    public override async Task<IdentityResult> ResetPasswordAsync(IdentityUser user, string token, string newPassword) =>
        await NotifyAsync(await base.ResetPasswordAsync(user, token, newPassword), user.Email, AccountEmails.PasswordChanged);

    /// <summary>For an account that so far only had a sign-in through another site.</summary>
    public override async Task<IdentityResult> AddPasswordAsync(IdentityUser user, string password) =>
        await NotifyAsync(await base.AddPasswordAsync(user, password), user.Email, AccountEmails.PasswordChanged);

    public override async Task<IdentityResult> ChangeEmailAsync(IdentityUser user, string newEmail, string token)
    {
        var old = user.Email;
        return await NotifyAsync(await base.ChangeEmailAsync(user, newEmail, token), old, AccountEmails.EmailChanged);
    }

    private async Task<IdentityResult> NotifyAsync(IdentityResult result, string? to, Func<string, EmailMessage> message)
    {
        if (!result.Succeeded || string.IsNullOrEmpty(to)) return result;
        outbox.Add(message(to));
        await unitOfWork.SaveChangesAsync();
        return result;
    }
}
