using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using ShopProject.Application.Abstractions;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Content;
using ShopProject.Domain.Ordering;
using static ShopProject.Infrastructure.Persistence.Repositories.ListQueries;

namespace ShopProject.Infrastructure.Persistence.Repositories;

/// <summary>
/// Split queries load each collection separately; in one query the rows would multiply with every collection.
/// </summary>
internal sealed class ProductRepository(ApplicationDbContext context) : Repository<Product>(context), IProductSearch
{
    /// <summary>Up to this many matches, sorting them is quicker than walking through the sorted list to find them.</summary>
    private const int FewMatches = 1000;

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
        if (filter.AttributeTitles.Count > 0)
            query = query.Where(p => p.Attributes.Any(a => filter.AttributeTitles.Contains(a.Title)));
        if (filter.CategoryId is { } categoryId)
            query = query.Where(p => p.Categories.Any(c => c.Id == categoryId));
        if (filter.BrandId is { } brandId)
            query = query.Where(p => p.BrandId == brandId);

        if (string.IsNullOrWhiteSpace(filter.Text)) return await PageWithTotalAsync(query, Sorted(query), page, pageSize, ct);

        // Brands and categories are few. Looking them up first leaves conditions that the indexes can answer; one query
        // for everything would read all products.
        var pattern = Containing(filter.Text);
        var brands = await Context.Brands.Where(b => EF.Functions.ILike(b.Title, pattern, "\\")).Select(b => b.Id).ToListAsync(ct);
        var categories = await Context.ShopCategories.Where(c => EF.Functions.ILike(c.Title, pattern, "\\")).Select(c => c.Id).ToListAsync(ct);

        Expression<Func<Product, bool>> byText = p =>
            EF.Functions.ILike(p.Title, pattern, "\\") || EF.Functions.ILike(p.Description!, pattern, "\\") || brands.Contains(p.BrandId);
        if (categories.Count == 0) return await PageWithTotalAsync(query.Where(byText), Sorted(query.Where(byText)), page, pageSize, ct);

        var ids = Context.Products.Where(byText).Select(p => p.Id)
            .Union(Context.Products.Where(p => p.Categories.Any(c => categories.Contains(c.Id))).Select(p => p.Id));
        var found = query.Where(p => ids.Contains(p.Id));
        var total = await found.CountAsync(ct);
        var sorted = Sorted(total <= FewMatches ? found : query.Where(p =>
            EF.Functions.ILike(p.Title, pattern, "\\") || EF.Functions.ILike(p.Description!, pattern, "\\") || brands.Contains(p.BrandId)
            || p.Categories.Any(c => categories.Contains(c.Id))));
        return (await TakePageAsync(sorted, page, pageSize, ct), total);
    }

    private static IQueryable<Product> Sorted(IQueryable<Product> query) =>
        query.Include(p => p.Brand).OrderBy(p => p.Order).ThenBy(p => p.Id);

    public Task<(List<Product> Items, int TotalCount)> ListAllAsync(
        string? title, int page, int pageSize, CancellationToken ct = default)
    {
        var query = Context.Products.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(title))
        {
            var pattern = Containing(title);
            query = query.Where(p => EF.Functions.ILike(p.Title, pattern, "\\"));
        }

        return PageWithTotalAsync(query, query.Include(p => p.Parent).OrderBy(p => p.Id), page, pageSize, ct);
    }

    public Task<List<ProductScope>> ListScopesAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default) =>
        ids.Count == 0
            ? Task.FromResult(new List<ProductScope>())
            : Context.Products.Where(p => ids.Contains(p.Id)).OrderBy(p => p.Id)
                .Select(p => new ProductScope(p.Id, p.Title, p.Price, p.BrandId,
                    p.Categories.Select(c => c.Id).ToList(), p.Tags.Select(t => t.Id).ToList()))
                .AsSingleQuery().ToListAsync(ct);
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

    public Task<ShoppingCart?> FindByUserAsync(string userId, CancellationToken ct = default) =>
        Aggregate.FirstOrDefaultAsync(c => c.UserId == userId, ct);
}

internal sealed class OrderRepository(ApplicationDbContext context) : Repository<Order>(context), ITextSearch<Order>
{
    protected override IQueryable<Order> Aggregate => Context.Orders.Include(o => o.Lines).Include(o => o.Offers).AsSplitQuery();

    /// <summary>By name, email or order number. The indexes of the migration OwnerLists cover exactly these expressions.</summary>
    public Task<(List<Order> Items, int TotalCount)> SearchAsync(string? text, int page, int pageSize, CancellationToken ct = default)
    {
        var query = Context.Orders.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(text))
        {
            var pattern = Containing(text);
            var number = int.TryParse(text, out var parsed) ? parsed : 0;
            query = query.Where(o => o.Id == number
                || EF.Functions.ILike(o.Customer.Email, pattern, "\\")
                || EF.Functions.ILike(o.Customer.FirstName + " " + o.Customer.LastName, pattern, "\\"));
        }

        return PageWithTotalAsync(query, query.OrderByDescending(o => o.Id), page, pageSize, ct);
    }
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
