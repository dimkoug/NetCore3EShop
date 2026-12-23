using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ShopProject.Application.Common;
using ShopProject.Infrastructure.Persistence;

namespace ShopProject.Api;

/// <summary>For owners, and by default only for those who have two-step sign-in on.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class OwnersOnlyAttribute : AuthorizeAttribute
{
    public OwnersOnlyAttribute() => (Roles, Policy) = (ShopProject.Application.Common.Roles.Owner, TwoStepRequirement.Policy);
}

public sealed class TwoStepRequirement : IAuthorizationRequirement
{
    public const string Policy = "TwoStep";
}

/// <remarks>
/// Asks the database and not the token. That is enough: turning two-step sign-in on or off ends every sign-in from before, and
/// while it is on nobody gets a token without a code.
/// </remarks>
public sealed class TwoStepHandler(ShopSettings settings, ApplicationDbContext context) : AuthorizationHandler<TwoStepRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext authorization, TwoStepRequirement requirement)
    {
        if (!settings.OwnersNeedTwoStep) authorization.Succeed(requirement);
        else if (authorization.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } id
                 && await context.Users.AnyAsync(u => u.Id == id && u.TwoFactorEnabled)) authorization.Succeed(requirement);
    }
}
