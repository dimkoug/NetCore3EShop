using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ShopProject.Application.Common;
using ShopProject.Domain.Customers;
using ShopProject.Infrastructure.Persistence;

namespace ShopProject.Infrastructure.Seeding;

public sealed class SeedOptions
{
    /// <summary>The first shop owner. Nobody can register as one, so without it the CMS has no users.</summary>
    public string? OwnerEmail { get; set; }
    public string? OwnerPassword { get; set; }

    public bool DemoData { get; set; }

    /// <summary>A regular customer account, created together with the demo data.</summary>
    public string? ClientEmail { get; set; }
    public string? ClientPassword { get; set; }
}

/// <summary>Brings a database up to date. Safe to run on every deployment.</summary>
public sealed class DatabaseInitializer(
    ApplicationDbContext context,
    RoleManager<IdentityRole> roles,
    UserManager<IdentityUser> users,
    TimeProvider clock,
    ILogger<DatabaseInitializer> logger)
{
    public async Task RunAsync(SeedOptions options, CancellationToken ct = default)
    {
        await context.Database.MigrateAsync(ct);

        foreach (var role in new[] { Roles.Owner, Roles.Client })
            if (!await roles.RoleExistsAsync(role))
                Check(await roles.CreateAsync(new IdentityRole(role)));

        await EnsureUserAsync(options.OwnerEmail, options.OwnerPassword, Roles.Owner);
        if (options.DemoData) await EnsureUserAsync(options.ClientEmail, options.ClientPassword, Roles.Client);
        await AddMissingCustomersAsync(ct);

        if (!options.DemoData) return;

        if (await context.Products.AnyAsync(ct) || await context.Brands.AnyAsync(ct))
        {
            logger.LogInformation("The catalogue is not empty, demo data skipped");
            return;
        }

        // All or nothing, so that an interrupted run is simply repeated next time.
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        await new DemoData(context, clock.GetUtcNow().UtcDateTime).AddAsync(ct);
        await transaction.CommitAsync(ct);
        logger.LogInformation("Demo data added");
    }

    /// <summary>For accounts from before the shop had customers. Their earlier orders are recognised by email address.</summary>
    private async Task AddMissingCustomersAsync(CancellationToken ct)
    {
        var missing = await context.Users.Where(u => u.Email != null && !context.Customers.Any(c => c.UserId == u.Id)).ToListAsync(ct);
        if (missing.Count == 0) return;

        var orders = await context.Orders.Where(o => o.CustomerId == null).GroupBy(o => o.Customer.Email.ToLower())
            .Select(g => new { Email = g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Email, g => g.Count, ct);
        foreach (var user in missing)
        {
            var customer = new Customer(user.Id, user.Email!);
            customer.AddEarlierOrders(orders.GetValueOrDefault(user.Email!.ToLowerInvariant()));
            context.Add(customer);
        }

        await context.SaveChangesAsync(ct);
    }

    private async Task EnsureUserAsync(string? email, string? password, string role)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;
        if (await users.FindByEmailAsync(email) is not null) return;

        var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
        Check(await users.CreateAsync(user, password));
        Check(await users.AddToRoleAsync(user, role));
        logger.LogInformation("Created the {Role} account", role);
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }
}
