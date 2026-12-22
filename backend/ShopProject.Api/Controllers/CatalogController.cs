using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Abstractions;
using ShopProject.Application.Catalog;
using ShopProject.Application.Common;
using ShopProject.Application.Models;

namespace ShopProject.Api.Controllers;

/// <param name="OfferPrice">What it costs with the offers that everyone gets. Null if that is the normal price.</param>
/// <param name="Picture">Address of the picture, relative to the site.</param>
public sealed record ProductSummary(int Id, string Title, string Brand, decimal Price, decimal? OfferPrice, string Picture)
{
    public static ProductSummary From(ProductModel p) =>
        new(p.Id, p.Title, p.BrandTitle ?? "", p.Price, p.OfferPrice, Address(p.Hero));

    /// <summary>Same rule as Url.Picture in the MVC shop, which serves the files.</summary>
    internal static string Address(string? path) => path switch
    {
        null or "" => "/images/placeholder.svg",
        ['/', ..] => path,
        _ => "/uploaded_files/" + path
    };
}

public sealed record ProductFeature(string Name, string Value);

public sealed record ProductPage(
    int Id, string Title, string Brand, string? Description, decimal Price, decimal? OfferPrice, IReadOnlyList<string> Pictures,
    IReadOnlyList<ProductFeature> Features, IReadOnlyList<ProductSummary> Related);

public sealed record ProductFilterOption(string Title, IReadOnlyList<string> Values);

/// <summary>What visitors can browse. Unpublished and deleted products are left out.</summary>
[ApiController, Route("api")]
public class CatalogController(
    IProductCatalog catalog,
    ICategoryMenuService menu,
    ICrudService<ShopCategoryModel> categories,
    ICrudService<FeatureModel> features) : ControllerBase
{
    private const int MaxPageSize = 48;

    /// <param name="q">Searches title, description, brand and category.</param>
    /// <param name="attribute">Feature values such as "Red"; a product needs at least one of them.</param>
    [HttpGet("products")]
    public async Task<PagedResult<ProductSummary>> Search(
        string? q, [FromQuery] string[] attribute, int? categoryId, int page = 1, int pageSize = 12)
    {
        var filter = new ProductFilter
        {
            Text = q, AttributeTitles = attribute, CategoryId = categoryId, OnlyVisible = true
        };
        var found = await catalog.SearchAsync(filter, page, Math.Clamp(pageSize, 1, MaxPageSize));
        return new([.. found.Items.Select(ProductSummary.From)], found.TotalCount, found.Page, found.PageSize);
    }

    [HttpGet("products/{id:int}")]
    public async Task<ActionResult<ProductPage>> Get(int id)
    {
        if (await catalog.FindVisibleAsync(id) is not { } p) return NotFound();

        return new ProductPage(
            p.Id, p.Title, p.BrandTitle ?? "", p.Description, p.Price, p.OfferPrice,
            [ProductSummary.Address(p.Hero), .. p.Media.Select(m => ProductSummary.Address(m.MediaPath))],
            [.. p.Attributes.Select(a => new ProductFeature(a.FeatureTitle ?? "", a.Title ?? ""))],
            [.. p.Children.Select(ProductSummary.From)]);
    }

    [HttpGet("categories")]
    public Task<IReadOnlyList<CategoryMenuItem>> Categories() => menu.GetAsync();

    /// <summary>The feature values to filter by: those of one category, or all that are used by a category.</summary>
    [HttpGet("filters")]
    public async Task<ActionResult<List<ProductFilterOption>>> Filters(int? categoryId)
    {
        IEnumerable<FeatureModel> found;
        if (categoryId is { } id)
        {
            if (await categories.GetAsync(id) is not { } category) return NotFound();
            found = category.Features;
        }
        else
        {
            found = (await features.GetAllAsync()).Where(f => f.SelectedCategories.Count > 0);
        }

        return found.Where(f => f.Attributes.Count > 0)
            .Select(f => new ProductFilterOption(f.Title, [.. f.Attributes.Select(a => a.Title)])).ToList();
    }
}
