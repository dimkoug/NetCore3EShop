using Microsoft.EntityFrameworkCore;
using ShopProject.Application.Abstractions;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Ordering;

namespace ShopProject.Infrastructure.Persistence.Repositories;

internal sealed class ReviewRepository(ApplicationDbContext context) : Repository<Review>(context), IReviewRepository, ITextSearch<Review>
{
    protected override IQueryable<Review> Aggregate => Context.Reviews.Include(r => r.Product);

    public async Task<(double Average, int Count)> RateAsync(int productId, CancellationToken ct = default)
    {
        var found = await Approved(productId).GroupBy(_ => 1)
            .Select(all => new { Average = all.Average(r => r.Stars), Count = all.Count() }).FirstOrDefaultAsync(ct);
        return found is null ? default : (found.Average, found.Count);
    }

    public Task<(List<Review> Items, int TotalCount)> ListApprovedAsync(int productId, int page, int pageSize, CancellationToken ct = default) =>
        ListQueries.PageWithTotalAsync(Approved(productId), Approved(productId).OrderByDescending(r => r.Id), page, pageSize, ct);

    public Task<List<Review>> ListByAsync(string userId, CancellationToken ct = default) =>
        By(userId).Include(r => r.Product).AsNoTracking().OrderBy(r => r.Id).ToListAsync(ct);

    public Task<Review?> FindByAsync(string userId, int productId, CancellationToken ct = default) =>
        By(userId).FirstOrDefaultAsync(r => r.ProductId == productId, ct);

    public Task<bool> HasReceivedAsync(string userId, int productId, CancellationToken ct = default) =>
        Context.Orders.AnyAsync(o => (o.Status == OrderStatus.Delivered || o.Status == OrderStatus.ReturnRequested)
            && Context.Customers.Any(c => c.Id == o.CustomerId && c.UserId == userId) && o.Lines.Any(l => l.ProductId == productId), ct);

    /// <summary>By product. What waits for a decision comes first.</summary>
    public Task<(List<Review> Items, int TotalCount)> SearchAsync(string? text, int page, int pageSize, CancellationToken ct = default)
    {
        var query = Aggregate.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(text))
        {
            var pattern = ListQueries.Containing(text);
            query = query.Where(r => EF.Functions.ILike(r.Product!.Title, pattern, "\\"));
        }
        return ListQueries.PageWithTotalAsync(query, query.OrderBy(r => r.Status).ThenByDescending(r => r.Id), page, pageSize, ct);
    }

    private IQueryable<Review> Approved(int productId) =>
        Context.Reviews.AsNoTracking().Where(r => r.ProductId == productId && r.Status == ReviewStatus.Approved);

    private IQueryable<Review> By(string userId) =>
        Context.Reviews.Where(r => Context.Customers.Any(c => c.Id == r.CustomerId && c.UserId == userId));
}
