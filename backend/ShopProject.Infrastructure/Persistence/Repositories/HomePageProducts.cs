using Microsoft.EntityFrameworkCore;
using ShopProject.Application.Abstractions;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Promotions;

namespace ShopProject.Infrastructure.Persistence.Repositories;

/// <summary>Every query stops after a few rows of an index, because this page is opened most and the shop can be large.</summary>
internal sealed class HomePageProducts(ApplicationDbContext context) : IHomePageProducts
{
    /// <summary>
    /// In a category or tag with more products than this, only so many are looked at to find the first ones. Sorting them all,
    /// or looking for them in the sorted list of all products, would take a second in a large shop.
    /// </summary>
    private const int LookedThrough = 500;

    private IQueryable<Product> Visible => context.Products.AsNoTracking().Where(p => p.Published && !p.Deleted);

    /// <summary>The rows that put products in categories or give them tags.</summary>
    private IQueryable<ProductLink> Links(string table, string column) => context.Set<Dictionary<string, object>>(table)
        .Select(link => new ProductLink { ProductId = (int)link["ProductId"], To = (int)link[column] });

    private IQueryable<ProductLink> InCategories => Links("ProductShopCategories", "CategoriesId");

    public async Task<List<Product>> ListCoveredAsync(IReadOnlyCollection<Offer> offers, int count, CancellationToken ct = default)
    {
        List<IQueryable<Product>> covered = [];
        var scopes = offers.Where(o => o.Rule.Type != OfferType.SpecialPrices).Select(o => o.Rule.Rewarded).ToList();
        if (scopes.Exists(s => s.IsEmpty())) covered.Add(Visible);

        int[] products = [.. offers.Where(o => o.Rule.Type == OfferType.SpecialPrices).SelectMany(o => o.Lines).Select(l => l.ProductId)
            .Concat(scopes.SelectMany(s => s.Products)).Distinct()];
        if (products.Length > 0) covered.Add(Visible.Where(p => products.Contains(p.Id)));

        int[] brands = [.. scopes.SelectMany(s => s.Brands).Distinct()];
        if (brands.Length > 0) covered.Add(Visible.Where(p => brands.Contains(p.BrandId)));

        int[] tags = [.. scopes.SelectMany(s => s.Tags).Distinct()];
        if (tags.Length > 0) covered.Add(LinkedTo(Links("ProductTags", "TagsId"), tags));

        int[] categories = [.. scopes.SelectMany(s => s.Categories).Distinct()];
        if (categories.Length > 0)
        {
            var within = await context.ShopCategoryClosure.Where(c => categories.Contains(c.AncestorId))
                .Select(c => c.DescendantId).Distinct().ToArrayAsync(ct);
            covered.Add(LinkedTo(InCategories, within));
        }

        if (covered.Count == 0) return [];
        // Each with a limit of its own, so that PostgreSQL can choose an index for each.
        var ids = covered.Select(c => c.OrderBy(p => p.Order).ThenBy(p => p.Id).Take(count).Select(p => p.Id)).Aggregate((a, b) => a.Union(b));
        return await InOrder(context.Products.AsNoTracking().Where(p => ids.Contains(p.Id)), count).ToListAsync(ct);
    }

    private IQueryable<Product> LinkedTo(IQueryable<ProductLink> links, int[] ids)
    {
        var some = links.Where(l => ids.Contains(l.To)).OrderBy(l => l.To).Take(LookedThrough).Select(l => l.ProductId);
        return Visible.Where(p => some.Contains(p.Id));
    }

    public async Task<List<Product>> ListFeaturedAsync(int count, CancellationToken ct = default)
    {
        var featured = await InOrder(Visible.Where(p => p.Featured), count).ToListAsync(ct);
        if (featured.Count < count) featured.AddRange(await InOrder(Visible.Where(p => !p.Featured), count - featured.Count).ToListAsync(ct));
        return featured;
    }

    public async Task<HashSet<int>> ListFilledCategoriesAsync(CancellationToken ct = default) =>
        // One product each instead of "Any", for which PostgreSQL would read the categories of all products.
        [.. (await context.ShopCategories.Select(c => new
            {
                c.Id,
                Product = InCategories.Where(l => l.To == c.Id)
                    .Join(Visible, l => l.ProductId, p => p.Id, (_, p) => (int?)p.Id).OrderBy(id => id).FirstOrDefault()
            }).ToListAsync(ct)).Where(c => c.Product is not null).Select(c => c.Id)];

    public Task<Dictionary<int, string?>> ListFirstPicturesAsync(IReadOnlyCollection<int> categoryIds, CancellationToken ct = default) =>
        context.ShopCategories.Where(c => categoryIds.Contains(c.Id)).Select(c => new
        {
            c.Id,
            Picture = InCategories.Where(l => l.To == c.Id)
                .Join(Visible, l => l.ProductId, p => p.Id, (_, p) => new { p.Id, p.Order, p.Hero })
                .OrderBy(p => p.Id).Take(LookedThrough).OrderBy(p => p.Order).ThenBy(p => p.Id).Select(p => p.Hero).FirstOrDefault()
        }).ToDictionaryAsync(c => c.Id, c => c.Picture, ct);

    private static IQueryable<Product> InOrder(IQueryable<Product> products, int count) =>
        products.Include(p => p.Brand).OrderBy(p => p.Order).ThenBy(p => p.Id).Take(count);

    private sealed class ProductLink
    {
        public int ProductId { get; init; }
        public int To { get; init; }
    }
}
