using ShopProject.Domain.Catalog;
using ShopProject.Domain.Promotions;

namespace ShopProject.Application.Abstractions;

/// <summary>The order of a list. Prices are those without offers, because only the database can sort a long list.</summary>
public enum ProductSort { Recommended, PriceUp, PriceDown, Newest }

/// <summary>What a visitor is looking for. Conditions that are set must all hold; empty ones are ignored.</summary>
public sealed record ProductFilter
{
    /// <summary>Matches title, description, brand or category.</summary>
    public string? Text { get; init; }

    /// <summary>Keeps products that have at least one of these attribute values.</summary>
    public IReadOnlyCollection<string> AttributeTitles { get; init; } = [];
    public int? CategoryId { get; init; }

    /// <summary>Keeps products of any of these brands.</summary>
    public IReadOnlyCollection<int> BrandIds { get; init; } = [];

    /// <summary>Without offers, like <see cref="ProductSort"/>. Both ends are included.</summary>
    public decimal? MinPrice { get; init; }
    public decimal? MaxPrice { get; init; }
    public ProductSort Sort { get; init; }
}

/// <summary>A product with what offers can be limited to.</summary>
public sealed record ProductScope(
    int Id, string Title, decimal Price, int BrandId, IReadOnlyList<int> CategoryIds, IReadOnlyList<int> TagIds, int? Stock = null);

/// <summary>
/// Finds products in the database. Separate from the repository because it only reads, for lists and search.
/// </summary>
public interface IProductSearch
{
    /// <summary>Only products that the public may see: published and not marked as deleted. Variants are found as their main product.</summary>
    Task<(List<Product> Items, int TotalCount)> SearchAsync(
        ProductFilter filter, int page, int pageSize, CancellationToken ct = default);

    /// <summary>All products for the owner, hidden ones too, with their parent.</summary>
    /// <param name="title">A part of the title, or null for every product.</param>
    Task<(List<Product> Items, int TotalCount)> ListAllAsync(
        string? title, int page, int pageSize, CancellationToken ct = default);

    /// <summary>The products with these ids. Unknown ids are left out.</summary>
    Task<List<ProductScope>> ListScopesAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);

    /// <summary>Those of these products that the public may see, in any order.</summary>
    Task<List<Product>> ListVisibleAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);

    /// <summary>A main product and its variants, as far as the public may see them, with their feature values. The main one first.</summary>
    Task<List<Product>> ListFamilyAsync(int mainId, CancellationToken ct = default);

    /// <summary>
    /// What is most often in the same orders as this product, hidden products included. At least two orders, because one would
    /// tell everybody what somebody bought.
    /// </summary>
    Task<List<int>> ListBoughtTogetherAsync(int productId, int count, CancellationToken ct = default);

    /// <summary>What products can be filtered by in a category and all below it, with the values. Null if there is no such category.</summary>
    Task<List<Feature>?> ListFeaturesAsync(int categoryId, CancellationToken ct = default);

    /// <summary>The brands of the products that the public may see, in a category and all below it or in the whole shop.</summary>
    Task<List<Brand>> ListBrandsAsync(int? categoryId, CancellationToken ct = default);
}

/// <summary>The products of the front page. Only those that the public may see, each question in a fixed number of queries.</summary>
public interface IHomePageProducts
{
    /// <summary>
    /// The first products of everything that these offers name, in the order of the shop, and the largest savings among the
    /// special prices. More than fit on the page: which of them save most is only known with their prices.
    /// </summary>
    /// <param name="count">How many of the whole shop, of the special prices, and of all brands, tags or categories together.</param>
    Task<List<Product>> ListCoveredAsync(IReadOnlyCollection<Offer> offers, int count, CancellationToken ct = default);

    /// <summary>The first products marked as featured, followed by the first others if there are fewer.</summary>
    Task<List<Product>> ListFeaturedAsync(int count, CancellationToken ct = default);

    /// <summary>The categories that have products.</summary>
    Task<HashSet<int>> ListFilledCategoriesAsync(CancellationToken ct = default);

    /// <summary>The picture of the first product of each of these categories.</summary>
    Task<Dictionary<int, string?>> ListFirstPicturesAsync(IReadOnlyCollection<int> categoryIds, CancellationToken ct = default);
}
