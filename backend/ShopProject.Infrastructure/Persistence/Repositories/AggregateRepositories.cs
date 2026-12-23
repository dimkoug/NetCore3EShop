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

    /// <summary>How many orders are looked at to find what is bought together.</summary>
    private const int LastOrders = 1000;

    protected override IQueryable<Product> Aggregate => Context.Products
        .Include(p => p.Brand)
        .Include(p => p.Parent)
        .Include(p => p.Categories)
        .Include(p => p.Tags)
        .Include(p => p.Media)
        .Include(p => p.Attributes).ThenInclude(a => a.Feature)
        .Include(p => p.Children).ThenInclude(c => c.Brand)
        .Include(p => p.Children).ThenInclude(c => c.Variants)
        .Include(p => p.VariantOf)
        .Include(p => p.Variants)
        .AsSplitQuery();

    public async Task<(List<Product> Items, int TotalCount)> SearchAsync(
        ProductFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        var visible = Context.Products.AsNoTracking().Where(p => p.Published && !p.Deleted);
        var query = visible.Where(p => p.VariantOfId == null);
        if (filter.AttributeTitles.Count > 0)
        {
            var matching = visible.Where(p => p.Attributes.Any(a => filter.AttributeTitles.Contains(a.Title))).Select(p => p.VariantOfId ?? p.Id);
            query = query.Where(p => matching.Contains(p.Id));
        }
        if (filter.CategoryId is { } categoryId)
        {
            // The category and all below it. Looked up first, for the same reason as below.
            var within = await Context.ShopCategoryClosure.Where(c => c.AncestorId == categoryId).Select(c => c.DescendantId).ToListAsync(ct);
            query = query.Where(p => p.Categories.Any(c => within.Contains(c.Id)));
        }
        if (filter.BrandIds.Count > 0)
            query = query.Where(p => filter.BrandIds.Contains(p.BrandId));
        if (filter.MinPrice is { } least) query = query.Where(p => p.Price >= least);
        if (filter.MaxPrice is { } most) query = query.Where(p => p.Price <= most);

        if (string.IsNullOrWhiteSpace(filter.Text)) return await PageWithTotalAsync(query, Sorted(query, filter.Sort), page, pageSize, ct);

        // Brands and categories are few. Looking them up first leaves conditions that the indexes can answer; one query
        // for everything would read all products.
        var pattern = Containing(filter.Text);
        var brands = await Context.Brands.Where(b => EF.Functions.ILike(b.Title, pattern, "\\")).Select(b => b.Id).ToListAsync(ct);
        var categories = await Context.ShopCategories.Where(c => EF.Functions.ILike(c.Title, pattern, "\\")).Select(c => c.Id).ToListAsync(ct);

        Expression<Func<Product, bool>> byText = p =>
            EF.Functions.ILike(p.Title, pattern, "\\") || EF.Functions.ILike(p.Description!, pattern, "\\") || brands.Contains(p.BrandId);
        if (categories.Count == 0) return await PageWithTotalAsync(query.Where(byText), Sorted(query.Where(byText), filter.Sort), page, pageSize, ct);

        var ids = Context.Products.Where(byText).Select(p => p.Id)
            .Union(Context.Products.Where(p => p.Categories.Any(c => categories.Contains(c.Id))).Select(p => p.Id));
        var found = query.Where(p => ids.Contains(p.Id));
        var total = await found.CountAsync(ct);
        var sorted = Sorted(total <= FewMatches ? found : query.Where(p =>
            EF.Functions.ILike(p.Title, pattern, "\\") || EF.Functions.ILike(p.Description!, pattern, "\\") || brands.Contains(p.BrandId)
            || p.Categories.Any(c => categories.Contains(c.Id))), filter.Sort);
        return (await TakePageAsync(sorted, page, pageSize, ct), total);
    }

    /// <summary>Always ends with the id, or products could change places between two pages.</summary>
    private static IQueryable<Product> Sorted(IQueryable<Product> query, ProductSort sort)
    {
        var withBrand = query.Include(p => p.Brand).Include(p => p.Variants);
        return sort switch
        {
            ProductSort.PriceUp => withBrand.OrderBy(p => p.Price).ThenBy(p => p.Id),
            ProductSort.PriceDown => withBrand.OrderByDescending(p => p.Price).ThenByDescending(p => p.Id),
            ProductSort.Newest => withBrand.OrderByDescending(p => p.Id),
            _ => withBrand.OrderBy(p => p.Order).ThenBy(p => p.Id)
        };
    }

    public Task<(List<Product> Items, int TotalCount)> ListAllAsync(
        string? title, int page, int pageSize, CancellationToken ct = default)
    {
        var query = Context.Products.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(title))
        {
            var pattern = Containing(title);
            query = query.Where(p => EF.Functions.ILike(p.Title, pattern, "\\"));
        }

        return PageWithTotalAsync(query, query.Include(p => p.Brand).Include(p => p.Parent).OrderBy(p => p.Id), page, pageSize, ct);
    }

    public Task<List<ProductScope>> ListScopesAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default) =>
        ids.Count == 0
            ? Task.FromResult(new List<ProductScope>())
            : Context.Products.Where(p => ids.Contains(p.Id)).OrderBy(p => p.Id)
                .Select(p => new ProductScope(p.Id, p.Title, p.Price, p.BrandId,
                    p.Categories.Select(c => c.Id).ToList(), p.Tags.Select(t => t.Id).ToList(), p.Stock))
                .AsSingleQuery().ToListAsync(ct);

    public Task<List<Product>> ListVisibleAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default) =>
        ids.Count == 0
            ? Task.FromResult(new List<Product>())
            : Context.Products.AsNoTracking().Include(p => p.Brand).Include(p => p.Variants).Where(p => ids.Contains(p.Id) && p.Published && !p.Deleted).ToListAsync(ct);

    public Task<List<Product>> ListFamilyAsync(int mainId, CancellationToken ct = default) =>
        Context.Products.AsNoTracking().Include(p => p.Attributes).ThenInclude(a => a.Feature).AsSplitQuery()
            .Where(p => (p.Id == mainId || p.VariantOfId == mainId) && p.Published && !p.Deleted)
            .OrderBy(p => p.VariantOfId != null).ThenBy(p => p.Order).ThenBy(p => p.Id).ToListAsync(ct);

    public Task<List<int>> ListBoughtTogetherAsync(int productId, int count, CancellationToken ct = default)
    {
        // Only the last orders, or the page of a best seller would read all of them. Gifts were not chosen, so they do not count.
        var orders = Context.Set<OrderLine>().Where(l => l.ProductId == productId && l.Price > 0)
            .OrderByDescending(l => l.Id).Take(LastOrders).Select(l => EF.Property<int>(l, "OrderId"));
        return Context.Orders.Where(o => orders.Contains(o.Id) && o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Returned)
            .SelectMany(o => o.Lines.Where(l => l.ProductId != productId && l.Price > 0).Select(l => new { l.ProductId, OrderId = o.Id })).Distinct()
            .GroupBy(l => l.ProductId).Where(same => same.Count() >= 2)
            .OrderByDescending(same => same.Count()).ThenBy(same => same.Key).Select(same => same.Key).Take(count).ToListAsync(ct);
    }

    public async Task<List<Brand>> ListBrandsAsync(int? categoryId, CancellationToken ct = default)
    {
        var products = Context.Products.Where(p => p.Published && !p.Deleted);
        if (categoryId is { } id)
        {
            var within = await Context.ShopCategoryClosure.Where(c => c.AncestorId == id).Select(c => c.DescendantId).ToListAsync(ct);
            products = products.Where(p => p.Categories.Any(c => within.Contains(c.Id)));
        }

        return await Context.Brands.AsNoTracking().Where(b => products.Any(p => p.BrandId == b.Id))
            .OrderBy(b => b.Title).ThenBy(b => b.Id).ToListAsync(ct);
    }

    public async Task<List<Feature>?> ListFeaturesAsync(int categoryId, CancellationToken ct = default)
    {
        // Every category is also in the table as below itself.
        var within = await Context.ShopCategoryClosure.Where(c => c.AncestorId == categoryId).Select(c => c.DescendantId).ToListAsync(ct);
        return within.Count == 0
            ? null
            : await Context.Features.AsNoTracking().Where(f => f.Categories.Any(c => within.Contains(c.Id)))
                .Include(f => f.Attributes.OrderBy(a => a.Id)).OrderBy(f => f.Id).ToListAsync(ct);
    }
}

internal sealed class ShopCategoryRepository(ApplicationDbContext context) : Repository<ShopCategory>(context), ICategoryTree
{
    public async Task<ILookup<int, int>> ListAncestorsAsync(IReadOnlyCollection<int> categoryIds, CancellationToken ct = default) =>
        (await Context.ShopCategoryClosure.AsNoTracking().Where(c => categoryIds.Contains(c.DescendantId)).ToListAsync(ct))
            .ToLookup(c => c.DescendantId, c => c.AncestorId);

    public Task<List<CategoryPlace>> ListPlacesAsync(CancellationToken ct = default) =>
        (from self in Context.ShopCategoryClosure
         where self.Depth == 0
         join category in Context.ShopCategories on self.DescendantId equals category.Id
         join link in Context.ShopCategoryClosure.Where(l => l.Depth == 1) on category.Id equals link.DescendantId into links
         from parent in links.DefaultIfEmpty()
         orderby self.Order, category.Title, category.Id
         select new CategoryPlace(category.Id, category.Title, parent == null ? null : parent.AncestorId)
         {
             Visible = category.Published && !category.Deleted, Picture = category.Hero
         }).ToListAsync(ct);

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

internal sealed class OrderRepository(ApplicationDbContext context) : Repository<Order>(context), ITextSearch<Order>, IOrderHistory
{
    protected override IQueryable<Order> Aggregate => Context.Orders.Include(o => o.Lines).Include(o => o.Offers).AsSplitQuery();

    public Task<(List<Order> Items, int TotalCount)> ListAsync(string userId, int page, int pageSize, CancellationToken ct = default)
    {
        var mine = Mine(Context.Orders.AsNoTracking(), userId);
        return PageWithTotalAsync(mine, mine.Include(o => o.Lines).AsSplitQuery().OrderByDescending(o => o.Id), page, pageSize, ct);
    }

    public Task<Order?> FindAsync(string userId, int id, CancellationToken ct = default) =>
        Mine(Aggregate, userId).FirstOrDefaultAsync(o => o.Id == id, ct);

    private IQueryable<Order> Mine(IQueryable<Order> orders, string userId) =>
        orders.Where(o => Context.Customers.Any(c => c.Id == o.CustomerId && c.UserId == userId));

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
