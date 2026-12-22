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

    /// <summary>Leaves out products that are unpublished or marked as deleted.</summary>
    public bool OnlyVisible { get; init; }
}

/// <summary>
/// Finds products in the database. Separate from the repository because it only reads, for lists and search.
/// </summary>
public interface IProductSearch
{
    Task<(List<Product> Items, int TotalCount)> SearchAsync(
        ProductFilter filter, int page, int pageSize, CancellationToken ct = default);
}
