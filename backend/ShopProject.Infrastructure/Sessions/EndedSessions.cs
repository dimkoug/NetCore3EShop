using Microsoft.EntityFrameworkCore;
using ShopProject.Infrastructure.Persistence;

namespace ShopProject.Infrastructure.Sessions;

/// <summary>
/// Remembers which sign-ins to the API were ended. Their tokens are valid by themselves until they expire, so without this
/// a copy of them would keep working.
/// </summary>
public sealed class EndedSessions(ApplicationDbContext context, TimeProvider clock)
{
    /// <summary>The claim with the id of the sign-in. Renewed tokens keep it.</summary>
    public const string Claim = "session";

    public Task<bool> ContainsAsync(string id) => context.EndedSessions.AnyAsync(s => s.Id == id);

    /// <summary>
    /// Whether the account exists, its security stamp is still that of the token, and the sign-in was not ended. One query,
    /// because every request with a token asks.
    /// </summary>
    public Task<bool> IsCurrentAsync(string? userId, string? stamp, string? session) => context.Users.AnyAsync(u =>
        u.Id == userId && u.SecurityStamp == stamp && !context.EndedSessions.Any(s => s.Id == session));

    /// <param name="lifetime">How long tokens of this sign-in can still be valid.</param>
    public async Task AddAsync(string id, TimeSpan lifetime)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await context.EndedSessions.Where(s => s.Until < now).ExecuteDeleteAsync();
        // Signing out twice at the same moment is no error.
        await context.Database.ExecuteSqlAsync(
            $"""INSERT INTO "EndedSessions" ("Id", "Until") VALUES ({id}, {now + lifetime}) ON CONFLICT DO NOTHING""");
    }
}
