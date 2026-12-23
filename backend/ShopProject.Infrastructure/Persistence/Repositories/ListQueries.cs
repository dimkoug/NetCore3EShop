using Microsoft.EntityFrameworkCore;

namespace ShopProject.Infrastructure.Persistence.Repositories;

/// <summary>What every list with pages and a search needs.</summary>
internal static class ListQueries
{
    public static async Task<(List<T> Items, int TotalCount)> PageWithTotalAsync<TMatch, T>(
        IQueryable<TMatch> matches, IQueryable<T> sorted, int page, int pageSize, CancellationToken ct)
    {
        var total = await matches.CountAsync(ct);
        return (await TakePageAsync(sorted, page, pageSize, ct), total);
    }

    public static Task<List<T>> TakePageAsync<T>(IQueryable<T> sorted, int page, int pageSize, CancellationToken ct)
    {
        // long arithmetic: a far-out page number must give an empty page, not overflow
        var skip = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
        return sorted.Skip(skip).Take(pageSize).ToListAsync(ct);
    }

    /// <summary>For ILIKE: the text anywhere. Its % and _ match themselves instead of acting as wildcards.</summary>
    public static string Containing(string text) =>
        $"%{text.Trim().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_")}%";
}
