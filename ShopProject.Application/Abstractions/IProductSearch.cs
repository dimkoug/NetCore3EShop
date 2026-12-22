using ShopProject.Domain.Catalog;

namespace ShopProject.Application.Abstractions;

public sealed record ProductFilter
{
    /// <summary>Matches title, description, brand or category.</summary>
    public string? Text { get; init; }

    /// <summary>Keeps products that have at least one of these attribute values.</summary>
    public IReadOnlyCollection<string> AttributeTitles { get; init; } = [];
    public int? CategoryId { get; init; }
    public int? BrandId { get; init; }
}

public interface IProductSearch
{
    Task<(List<Product> Items, int TotalCount)> SearchAsync(
        ProductFilter filter, int page, int pageSize, CancellationToken ct = default);
}
