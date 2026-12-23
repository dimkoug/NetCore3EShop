using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Application.Promotions;
using ShopProject.Domain.Catalog;

namespace ShopProject.Application.Catalog;

/// <summary>What the front page shows of the catalogue.</summary>
public interface IHomePageService
{
    Task<HomePageModel> GetAsync(CancellationToken ct = default);
}

public sealed class HomePageService(
    IHomePageProducts products, ICategoryTree categories, IEntityMapper<Product, ProductModel> mapper, CartPricing pricing)
    : IHomePageService
{
    private const int RowLength = 12;
    private const int CategoriesPerDepartment = 4;

    /// <summary>
    /// More than fit in the row, because a product that an offer names is not always cheaper. Not all of them: an offer can
    /// cover the whole shop. Every way of naming products has this many of its own, and all of them get their prices, because
    /// only the prices tell which offers are the best.
    /// </summary>
    private const int OfferCandidates = 48;

    public async Task<HomePageModel> GetAsync(CancellationToken ct = default)
    {
        var active = await pricing.ListOffersForEveryoneAsync(ct);
        List<ProductModel> candidates = [.. (await products.ListCoveredAsync(active, OfferCandidates, ct)).Select(mapper.ToModel)];
        List<ProductModel> featured = [.. (await products.ListFeaturedAsync(RowLength, ct)).Select(mapper.ToModel)];
        await pricing.AddOfferPricesAsync([.. candidates, .. featured], active, ct);

        // The candidates are in the order of the shop, which decides between equal savings.
        var offers = candidates.Where(p => p.OfferPrice is not null).OrderBy(p => p.OfferPrice / p.Price).Take(RowLength);
        return new HomePageModel(await DepartmentsAsync(ct), [.. offers], featured);
    }

    private async Task<List<DepartmentModel>> DepartmentsAsync(CancellationToken ct)
    {
        var children = (await categories.ListPlacesAsync(ct)).Where(c => c.Visible).ToLookup(c => c.ParentId);
        var filled = await products.ListFilledCategoriesAsync(ct);
        var departments = children[null]
            .Select(top => (Top: top, Lowest: Lowest(top).Where(c => filled.Contains(c.Id)).Take(CategoriesPerDepartment).ToList()))
            .Where(d => d.Lowest.Count > 0).ToList();

        var pictures = await products.ListFirstPicturesAsync(
            [.. departments.SelectMany(d => d.Lowest).Where(c => c.Picture is null).Select(c => c.Id)], ct);
        return [.. departments.Select(d => new DepartmentModel(d.Top.Id, d.Top.Title,
            [.. d.Lowest.Select(c => new DepartmentCategoryModel(c.Id, c.Title, c.Picture ?? pictures.GetValueOrDefault(c.Id)))]))];

        IEnumerable<CategoryPlace> Lowest(CategoryPlace category) =>
            children[category.Id].Any() ? children[category.Id].SelectMany(Lowest) : [category];
    }
}
