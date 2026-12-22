using Microsoft.AspNetCore.Identity;

namespace ShopProject.Infrastructure;

/// <summary>What both apps demand of accounts.</summary>
public static class IdentityRules
{
    /// <summary>For new passwords. Shorter ones from before keep working.</summary>
    public const int PasswordLength = 10;

    public static void Apply(IdentityOptions options)
    {
        // With two accounts for one address, its owner could no longer reset the password.
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = PasswordLength;
    }

    /// <summary>The user name is the email address, so one that is taken would be reported twice.</summary>
    public static IEnumerable<IdentityError> DistinctErrors(this IdentityResult result) =>
        result.Errors.DistinctBy(e => e.Code.StartsWith("Duplicate", StringComparison.Ordinal) ? "Duplicate" : e.Code);
}
