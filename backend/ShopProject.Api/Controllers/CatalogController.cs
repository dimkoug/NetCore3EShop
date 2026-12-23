using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using ShopProject.Application.Abstractions;
using ShopProject.Application.Catalog;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Domain.Ordering;

namespace ShopProject.Api.Controllers;

/// <param name="OfferPrice">What it costs with the offers that everyone gets. Null if that is the normal price.</param>
/// <param name="Picture">Address of the picture, relative to the site.</param>
/// <param name="HasVariants">Its page has a choice, for example of sizes.</param>
public sealed record ProductSummary(int Id, string Title, string Brand, decimal Price, decimal? OfferPrice, string Picture, bool SoldOut, bool HasVariants)
{
    public static ProductSummary From(ProductModel p) =>
        new(p.Id, p.Title, p.BrandTitle ?? "", p.Price, p.OfferPrice, Address(p.Hero), p.Stock == 0, p.HasVariants);

    /// <summary>Uploads are stored by name, the pictures of the demo shop by address.</summary>
    internal static string Address(string? path) => path switch
    {
        null or "" => "/images/placeholder.svg",
        ['/', ..] => path,
        _ => "/uploaded_files/" + path
    };
}

public sealed record ProductFeature(string Name, string Value);

public sealed record ProductVariant(int Id, string Title, bool SoldOut, IReadOnlyList<ProductFeature> Values);

/// <param name="CategoryId">One of its categories, for the path to it.</param>
/// <param name="DeliveryOptions">What delivery costs without offers.</param>
/// <param name="Rating">Null while there are no reviews.</param>
/// <param name="Left">How many there are, if they are few. Otherwise null: competitors need not know.</param>
public sealed record ProductPage(
    int Id, string Title, string Brand, string? Description, decimal Price, decimal? OfferPrice, IReadOnlyList<string> Pictures,
    IReadOnlyList<ProductFeature> Features, IReadOnlyList<ProductSummary> Related, int? CategoryId,
    IReadOnlyList<DeliveryOptionModel> DeliveryOptions, bool SoldOut, int? Left, Rating? Rating,
    IReadOnlyList<ProductSummary> BoughtTogether, IReadOnlyList<ProductVariant> Variants);

public sealed record HomePage(
    IReadOnlyList<Department> Departments, IReadOnlyList<ProductSummary> Offers, IReadOnlyList<ProductSummary> Featured);

public sealed record Department(int Id, string Title, IReadOnlyList<DepartmentCategory> Categories);

public sealed record DepartmentCategory(int Id, string Title, string Picture);

public sealed record BrandOption(int Id, string Title);

public sealed record ProductFilterOption(string Title, IReadOnlyList<string> Values);

/// <summary>What visitors can browse. Unpublished and deleted products are left out.</summary>
[ApiController, Route("api")]
public class CatalogController(
    IProductCatalog catalog,
    IHomePageService home,
    ICategoryMenuService menu,
    ICrudService<FeatureModel> features,
    ShopSettings settings) : ControllerBase
{
    private const int MaxPageSize = 48;
    private const int Few = 5;
    private const int Together = 6;

    /// <summary>Departments with something to sell, products on offer and featured products.</summary>
    [HttpGet("home")]
    public async Task<HomePage> Home()
    {
        var page = await home.GetAsync();
        return new HomePage(
            [.. page.Departments.Select(d => new Department(d.Id, d.Title,
                [.. d.Categories.Select(c => new DepartmentCategory(c.Id, c.Title, ProductSummary.Address(c.Picture)))]))],
            [.. page.Offers.Select(ProductSummary.From)], [.. page.Featured.Select(ProductSummary.From)]);
    }

    /// <param name="q">Searches title, description, brand and category.</param>
    /// <param name="attribute">Feature values such as "Red"; a product needs at least one of them.</param>
    /// <param name="brand">Ids of brands; a product needs to be of one of them.</param>
    /// <param name="minPrice">The price without offers, as for <paramref name="maxPrice"/> and <paramref name="sort"/>.</param>
    [HttpGet("products")]
    public async Task<PagedResult<ProductSummary>> Search(
        string? q, [FromQuery] string[] attribute, [FromQuery] int[] brand, int? categoryId, decimal? minPrice, decimal? maxPrice,
        ProductSort sort = ProductSort.Recommended, int page = 1, int pageSize = 20)
    {
        var filter = new ProductFilter
        {
            Text = q, AttributeTitles = attribute, CategoryId = categoryId, BrandIds = brand, MinPrice = minPrice, MaxPrice = maxPrice, Sort = sort
        };
        var found = await catalog.SearchAsync(filter, page, Math.Clamp(pageSize, 1, MaxPageSize));
        return new([.. found.Items.Select(ProductSummary.From)], found.TotalCount, found.Page, found.PageSize);
    }

    /// <summary>These products, in this order. For what a browser remembers; those that are gone are left out.</summary>
    [HttpGet("products/by-id")]
    public async Task<IEnumerable<ProductSummary>> ById([FromQuery, MaxLength(24)] int[] ids) =>
        (await catalog.ListVisibleAsync(ids)).Select(ProductSummary.From);

    [HttpGet("products/{id:int}")]
    public async Task<ActionResult<ProductPage>> Get(int id, [FromServices] IProductReviews reviews)
    {
        if (await catalog.FindVisibleAsync(id) is not { } p) return NotFound();

        return new ProductPage(
            p.Id, p.Title, p.BrandTitle ?? "", p.Description, p.Price, p.OfferPrice,
            [ProductSummary.Address(p.Hero), .. p.Media.Select(m => ProductSummary.Address(m.MediaPath))],
            Features(p),
            [.. p.Children.Select(ProductSummary.From)],
            p.SelectedCategories.Count > 0 ? p.SelectedCategories.Min() : null,
            [.. Enum.GetValues<DeliveryMethod>().Select(m => new DeliveryOptionModel(m, settings.DeliveryCost(m)))],
            p.Stock == 0, p.Stock is > 0 and <= Few ? p.Stock : null, await reviews.RateAsync(id),
            [.. (await catalog.ListBoughtTogetherAsync(id, Together, [.. p.Children.Select(c => c.Id)])).Select(ProductSummary.From)],
            [.. (await catalog.ListVariantsAsync(p)).Select(v => new ProductVariant(v.Id, v.Title, v.Stock == 0, Features(v)))]);
    }

    private static List<ProductFeature> Features(ProductModel p) =>
        [.. p.Attributes.Select(a => new ProductFeature(a.FeatureTitle ?? "", a.Title ?? ""))];

    [HttpGet("categories")]
    public Task<IReadOnlyList<CategoryMenuItem>> Categories() => menu.GetAsync();

    /// <summary>The brands to filter by: those with something to sell in a category and all below it, or in the whole shop.</summary>
    [HttpGet("brands")]
    public async Task<IEnumerable<BrandOption>> Brands(int? categoryId) =>
        (await catalog.GetBrandsAsync(categoryId)).Select(b => new BrandOption(b.Id, b.Title));

    /// <summary>The feature values to filter by: those of one category and all below it, or all that are used by a category.</summary>
    [HttpGet("filters")]
    public async Task<ActionResult<List<ProductFilterOption>>> Filters(int? categoryId)
    {
        IEnumerable<FeatureModel> found;
        if (categoryId is { } id)
        {
            if (await catalog.GetFiltersAsync(id) is not { } filters) return NotFound();
            found = filters;
        }
        else
        {
            found = (await features.GetAllAsync()).Where(f => f.SelectedCategories.Count > 0);
        }

        return found.Where(f => f.Attributes.Count > 0)
            .Select(f => new ProductFilterOption(f.Title, [.. f.Attributes.Select(a => a.Title)])).ToList();
    }
}
