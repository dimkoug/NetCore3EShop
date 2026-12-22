using ShopProject.Domain.Catalog;

namespace ShopProject.Application.Abstractions;

/// <summary>What a visitor is looking for. Conditions that are set must all hold; empty ones are ignored.</summary>
public sealed record ProductFilter
{
    /// <summary>Matches title, description, brand or category.</summary>
    public string? Text { get; init; }

    /// <summary>Keeps products that have at least one of these attribute values.</summary>
    public IReadOnlyCollection<string> AttributeTitles { get; init; } = [];
    public int? CategoryId { get; init; }
    public int? BrandId { get; init; }
}

/// <summary>A product with what offers can be limited to.</summary>
public sealed record ProductScope(
    int Id, string Title, decimal Price, int BrandId, IReadOnlyList<int> CategoryIds, IReadOnlyList<int> TagIds);

/// <summary>
/// Finds products in the database. Separate from the repository because it only reads, for lists and search.
/// </summary>
public interface IProductSearch
{
    /// <summary>Only products that the public may see: published and not marked as deleted.</summary>
    Task<(List<Product> Items, int TotalCount)> SearchAsync(
        ProductFilter filter, int page, int pageSize, CancellationToken ct = default);

    /// <summary>All products for the owner, hidden ones too, with their parent.</summary>
    /// <param name="title">A part of the title, or null for every product.</param>
    Task<(List<Product> Items, int TotalCount)> ListAllAsync(
        string? title, int page, int pageSize, CancellationToken ct = default);

    /// <summary>The products with these ids. Unknown ids are left out.</summary>
    Task<List<ProductScope>> ListScopesAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);
}
