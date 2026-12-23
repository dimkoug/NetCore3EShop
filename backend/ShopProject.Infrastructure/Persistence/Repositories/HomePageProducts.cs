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

    /// <summary>The same for all categories of an offer together, however many are below the one that it names.</summary>
    private const int LookedThroughInAll = 5000;

    /// <summary>How many products each brand, tag or category gets at least: one row of the page.</summary>
    private const int Row = 12;

    private IQueryable<Product> Visible => context.Products.AsNoTracking().Where(p => p.Published && !p.Deleted && p.VariantOfId == null);

    /// <summary>The rows that put products in categories or give them tags.</summary>
    private IQueryable<ProductLink> Links(string table, string column) => context.Set<Dictionary<string, object>>(table)
        .Select(link => new ProductLink { ProductId = (int)link["ProductId"], To = (int)link[column] });

    private IQueryable<ProductLink> InCategories => Links("ProductShopCategories", "CategoriesId");

    public async Task<List<Product>> ListCoveredAsync(IReadOnlyCollection<Offer> offers, int count, CancellationToken ct = default)
    {
        // Each part has limits of its own: a small discount on many products must not push out a large one on a few others, and
        // PostgreSQL can choose an index for each.
        List<IQueryable<int>> covered = [];
        var scopes = offers.Where(o => o.Rule.Type != OfferType.SpecialPrices).Select(o => o.Rule.Rewarded).ToList();
        if (scopes.Exists(s => s.IsEmpty())) covered.Add(Visible.OrderBy(p => p.Order).ThenBy(p => p.Id).Take(count).Select(p => p.Id));

        int[] special = [.. offers.Where(o => o.Rule.Type == OfferType.SpecialPrices).Select(o => o.Id)];
        // The largest savings first, because the prices are known here.
        if (special.Length > 0)
            covered.Add(context.Set<OfferLine>().Where(l => special.Contains(EF.Property<int>(l, "OfferId")))
                .Join(Visible, l => l.ProductId, p => p.Id, (l, p) => new { p.Id, p.Order, p.Price, Special = l.Price })
                .Where(p => p.Special < p.Price).OrderBy(p => p.Special / p.Price).ThenBy(p => p.Order).ThenBy(p => p.Id)
                .Take(count).Select(p => p.Id));

        // Somebody chose each of these by hand, so there are few.
        int[] named = [.. scopes.SelectMany(s => s.Products.Take(LookedThrough)).Distinct()];
        if (named.Length > 0) covered.Add(Visible.Where(p => named.Contains(p.Id)).Select(p => p.Id));

        int[] brands = [.. scopes.SelectMany(s => s.Brands).Distinct()];
        if (brands.Length > 0)
        {
            var each = Share(count, brands.Length);
            // In SQL for the same reason as LinkedTo.
            covered.Add(context.Database.SqlQuery<int>($"""
                SELECT p."Id" AS "Value" FROM unnest({brands}) AS named(id) CROSS JOIN LATERAL (
                    SELECT "Id" FROM "Products" WHERE "BrandId" = named.id AND "Published" AND NOT "Deleted" AND "VariantOfId" IS NULL
                    ORDER BY "Order", "Id" LIMIT {each}) p
                """));
        }

        int[] tags = [.. scopes.SelectMany(s => s.Tags).Distinct()];
        if (tags.Length > 0)
            covered.Add(LinkedTo(tags, "SELECT named.id", "ProductTags", "TagsId", Share(count, tags.Length), tags.Length));

        int[] categories = [.. scopes.SelectMany(s => s.Categories).Distinct()];
        if (categories.Length > 0)
        {
            var below = await context.ShopCategoryClosure.CountAsync(c => categories.Contains(c.AncestorId), ct);
            covered.Add(LinkedTo(categories, """SELECT "DescendantId" FROM "ShopCategoryClosure" WHERE "AncestorId" = named.id""",
                "ProductShopCategories", "CategoriesId", Share(count, categories.Length), below));
        }

        if (covered.Count == 0) return [];
        var ids = covered.Aggregate((a, b) => a.Union(b));
        return await InOrder(context.Products.AsNoTracking().Where(p => ids.Contains(p.Id))).ToListAsync(ct);
    }

    /// <summary>What each of several gets of a limit for all of them.</summary>
    private static int Share(int all, int parts) => Math.Max(all / Math.Max(parts, 1), Row);

    /// <summary>
    /// The first <paramref name="each"/> products of every tag or category in <paramref name="named"/>. In SQL, because EF would
    /// number all products of all of them to limit each.
    /// </summary>
    /// <param name="within">SQL for where the products of one are: for a category also in all below it.</param>
    /// <param name="places">How many these are for all together.</param>
    private IQueryable<int> LinkedTo(int[] named, string within, string table, string column, int each, int places) =>
        context.Database.SqlQueryRaw<int>($$"""
            SELECT p."Id" AS "Value" FROM unnest({0}) AS named(id) CROSS JOIN LATERAL (
                SELECT DISTINCT visible."Order", visible."Id" FROM ({{within}}) AS place(id)
                CROSS JOIN LATERAL (SELECT "ProductId" FROM "{{table}}" WHERE "{{column}}" = place.id ORDER BY "ProductId" LIMIT {1}) link
                JOIN "Products" visible ON visible."Id" = link."ProductId" AND visible."Published" AND NOT visible."Deleted" AND visible."VariantOfId" IS NULL
                ORDER BY visible."Order", visible."Id" LIMIT {2}) p
            """, named, Math.Min(Share(LookedThroughInAll, places), LookedThrough), each);

    public async Task<List<Product>> ListFeaturedAsync(int count, CancellationToken ct = default)
    {
        var featured = await InOrder(Visible.Where(p => p.Featured)).Take(count).ToListAsync(ct);
        if (featured.Count < count) featured.AddRange(await InOrder(Visible.Where(p => !p.Featured)).Take(count - featured.Count).ToListAsync(ct));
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

    private static IQueryable<Product> InOrder(IQueryable<Product> products) =>
        products.Include(p => p.Brand).Include(p => p.Variants).OrderBy(p => p.Order).ThenBy(p => p.Id);



    private sealed class ProductLink
    {
        public int ProductId { get; init; }
        public int To { get; init; }
    }
}
