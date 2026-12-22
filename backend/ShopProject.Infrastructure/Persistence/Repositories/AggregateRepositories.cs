using Microsoft.EntityFrameworkCore;
using ShopProject.Application.Abstractions;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Content;
using ShopProject.Domain.Ordering;

namespace ShopProject.Infrastructure.Persistence.Repositories;

/// <summary>
/// Split queries load each collection separately; in one query the rows would multiply with every collection.
/// </summary>
internal sealed class ProductRepository(ApplicationDbContext context) : Repository<Product>(context), IProductSearch
{
    protected override IQueryable<Product> Aggregate => Context.Products
        .Include(p => p.Brand)
        .Include(p => p.Parent)
        .Include(p => p.Categories)
        .Include(p => p.Tags)
        .Include(p => p.Media)
        .Include(p => p.Attributes).ThenInclude(a => a.Feature)
        .Include(p => p.Children).ThenInclude(c => c.Brand)
        .AsSplitQuery();

    public async Task<(List<Product> Items, int TotalCount)> SearchAsync(
        ProductFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        var query = Context.Products.AsNoTracking().Where(p => p.Published && !p.Deleted);

        if (!string.IsNullOrWhiteSpace(filter.Text))
        {
            var pattern = $"%{EscapeLike(filter.Text.Trim())}%";
            query = query.Where(p =>
                EF.Functions.ILike(p.Title, pattern, "\\") ||
                (p.Description != null && EF.Functions.ILike(p.Description, pattern, "\\")) ||
                EF.Functions.ILike(p.Brand!.Title, pattern, "\\") ||
                p.Categories.Any(c => EF.Functions.ILike(c.Title, pattern, "\\")));
        }

        if (filter.AttributeTitles.Count > 0)
            query = query.Where(p => p.Attributes.Any(a => filter.AttributeTitles.Contains(a.Title)));
        if (filter.CategoryId is { } categoryId)
            query = query.Where(p => p.Categories.Any(c => c.Id == categoryId));
        if (filter.BrandId is { } brandId)
            query = query.Where(p => p.BrandId == brandId);

        return await PageAsync(query, query.Include(p => p.Brand).OrderBy(p => p.Order).ThenBy(p => p.Id), page, pageSize, ct);
    }

    public Task<(List<Product> Items, int TotalCount)> ListAllAsync(
        string? title, int page, int pageSize, CancellationToken ct = default)
    {
        var query = Context.Products.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(title))
        {
            var pattern = $"%{EscapeLike(title.Trim())}%";
            query = query.Where(p => EF.Functions.ILike(p.Title, pattern, "\\"));
        }

        return PageAsync(query, query.Include(p => p.Parent).OrderBy(p => p.Id), page, pageSize, ct);
    }

    private static async Task<(List<Product> Items, int TotalCount)> PageAsync(
        IQueryable<Product> matches, IQueryable<Product> sorted, int page, int pageSize, CancellationToken ct)
    {
        var total = await matches.CountAsync(ct);
        // long arithmetic: a far-out page number must give an empty page, not overflow
        var skip = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
        return (await sorted.Skip(skip).Take(pageSize).ToListAsync(ct), total);
    }

    public Task<List<ProductScope>> ListScopesAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default) =>
        ids.Count == 0
            ? Task.FromResult(new List<ProductScope>())
            : Context.Products.Where(p => ids.Contains(p.Id)).OrderBy(p => p.Id)
                .Select(p => new ProductScope(p.Id, p.Title, p.Price, p.BrandId,
                    p.Categories.Select(c => c.Id).ToList(), p.Tags.Select(t => t.Id).ToList()))
                .AsSingleQuery().ToListAsync(ct);

    /// <summary>Makes % and _ in a search text match themselves instead of acting as wildcards.</summary>
    private static string EscapeLike(string text) =>
        text.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
}

internal sealed class ShopCategoryRepository(ApplicationDbContext context) : Repository<ShopCategory>(context)
{
    protected override IQueryable<ShopCategory> Aggregate => Context.ShopCategories
        .Include(c => c.Parent)
        .Include(c => c.Features).ThenInclude(f => f.Attributes)
        .AsSplitQuery();
}

internal sealed class FeatureRepository(ApplicationDbContext context) : Repository<Feature>(context)
{
    protected override IQueryable<Feature> Aggregate => Context.Features
        .Include(f => f.Categories)
        .Include(f => f.Attributes)
        .AsSplitQuery();
}

internal sealed class FeatureAttributeRepository(ApplicationDbContext context) : Repository<FeatureAttribute>(context)
{
    protected override IQueryable<FeatureAttribute> Aggregate => Context.FeatureAttributes.Include(a => a.Feature);
}

internal sealed class ShoppingCartRepository(ApplicationDbContext context)
    : Repository<ShoppingCart>(context), IShoppingCartRepository
{
    protected override IQueryable<ShoppingCart> Aggregate =>
        Context.ShoppingCarts.Include(c => c.Items.OrderBy(i => i.Id));

    public Task<ShoppingCart?> FindBySessionAsync(string sessionId, CancellationToken ct = default) =>
        Aggregate.FirstOrDefaultAsync(c => c.SessionId == sessionId, ct);
}

internal sealed class OrderRepository(ApplicationDbContext context) : Repository<Order>(context)
{
    protected override IQueryable<Order> Aggregate => Context.Orders.Include(o => o.Lines).Include(o => o.Offers).AsSplitQuery();
}

internal sealed class BlogCategoryRepository(ApplicationDbContext context) : Repository<BlogCategory>(context)
{
    protected override IQueryable<BlogCategory> Aggregate => Context.BlogCategories.Include(c => c.Parent);
}

internal sealed class BlogPostRepository(ApplicationDbContext context) : Repository<BlogPost>(context)
{
    protected override IQueryable<BlogPost> Aggregate => Context.BlogPosts
        .Include(p => p.Categories)
        .Include(p => p.Tags)
        .Include(p => p.Media)
        .AsSplitQuery();
}

internal sealed class EventRepository(ApplicationDbContext context) : Repository<Event>(context)
{
    protected override IQueryable<Event> Aggregate => Context.Events
        .Include(e => e.EventLocation)
        .Include(e => e.Tags)
        .Include(e => e.Media)
        .AsSplitQuery();
}
