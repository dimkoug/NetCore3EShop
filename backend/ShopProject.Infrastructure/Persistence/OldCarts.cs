using Microsoft.EntityFrameworkCore;

namespace ShopProject.Infrastructure.Persistence;

/// <summary>Carts of visitors who never came back. A saved cart stays as long as its account.</summary>
public sealed class OldCarts(ApplicationDbContext context, TimeProvider clock)
{
    /// <summary>Longer than anyone thinks about a purchase, and than offers for abandoned carts wait.</summary>
    private static readonly TimeSpan Kept = TimeSpan.FromDays(90);

    /// <returns>How many were deleted.</returns>
    public Task<int> DeleteAsync(CancellationToken ct = default)
    {
        var before = clock.GetUtcNow().UtcDateTime - Kept;
        return context.ShoppingCarts.Where(c => c.UserId == null && c.UpdatedAt < before).ExecuteDeleteAsync(ct);
    }
}
