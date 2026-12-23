using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Application.Promotions;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;

namespace ShopProject.Application.Catalog;

/// <summary>
/// The products that visitors see: home page, search, category, brand and product pages. Unpublished and deleted
/// products are left out.
/// </summary>
public interface IProductCatalog
{
    Task<PagedResult<ProductModel>> SearchAsync(
        ProductFilter filter, int page, int pageSize, CancellationToken ct = default);

    /// <summary>For the owner: hidden products too, without offer prices.</summary>
    /// <param name="title">A part of the title, or null for every product.</param>
    Task<PagedResult<ProductModel>> ListAllAsync(string? title, int page, int pageSize, CancellationToken ct = default);

    /// <summary>The titles of these products, hidden ones too. Unknown ids are left out.</summary>
    Task<IReadOnlyDictionary<int, string>> GetTitlesAsync(IEnumerable<int> ids, CancellationToken ct = default);

    /// <summary>The main pictures of these products, hidden ones too. Unknown ids are left out.</summary>
    Task<IReadOnlyDictionary<int, string?>> GetPicturesAsync(IEnumerable<int> ids, CancellationToken ct = default);

    /// <summary>What products can be filtered by in a category and all below it. Null if there is no such category.</summary>
    Task<IReadOnlyList<FeatureModel>?> GetFiltersAsync(int categoryId, CancellationToken ct = default);

    /// <summary>The brands to choose from in a category and all below it, or in the whole shop.</summary>
    Task<IReadOnlyList<Brand>> GetBrandsAsync(int? categoryId, CancellationToken ct = default);

    /// <summary>Those of these products that the public may see, in the order of the ids.</summary>
    Task<IReadOnlyList<ProductModel>> ListVisibleAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);

    /// <summary>What the public can choose from on the page of this product, itself included. Empty if there is no choice.</summary>
    Task<IReadOnlyList<ProductModel>> ListVariantsAsync(ProductModel product, CancellationToken ct = default);

    /// <summary>What others often ordered with this product.</summary>
    /// <param name="without">Not these, because the page shows them already.</param>
    Task<IReadOnlyList<ProductModel>> ListBoughtTogetherAsync(
        int productId, int count, IReadOnlyCollection<int> without, CancellationToken ct = default);

    /// <returns>The product with its related products, or null if the public may not see it.</returns>
    Task<ProductModel?> FindVisibleAsync(int id, CancellationToken ct = default);
}

public sealed class ProductCatalog(
    IProductSearch search, IRepository<Product> products, IEntityMapper<Product, ProductModel> mapper,
    IEntityMapper<Feature, FeatureModel> features, CartPricing pricing) : IProductCatalog
{
    public async Task<PagedResult<ProductModel>> ListAllAsync(
        string? title, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        var (items, total) = await search.ListAllAsync(title, page, pageSize, ct);
        return new PagedResult<ProductModel>([.. items.Select(mapper.ToModel)], total, page, pageSize);
    }

    public async Task<PagedResult<ProductModel>> SearchAsync(
        ProductFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        var (items, total) = await search.SearchAsync(filter, page, pageSize, ct);
        List<ProductModel> models = [.. items.Select(mapper.ToModel)];
        await pricing.AddOfferPricesAsync(models, ct);
        return new PagedResult<ProductModel>(models, total, page, pageSize);
    }

    public async Task<IReadOnlyDictionary<int, string>> GetTitlesAsync(IEnumerable<int> ids, CancellationToken ct = default) =>
        (await search.ListScopesAsync([.. ids.Distinct()], ct)).ToDictionary(p => p.Id, p => p.Title);

    public async Task<IReadOnlyDictionary<int, string?>> GetPicturesAsync(IEnumerable<int> ids, CancellationToken ct = default) =>
        (await products.FindManyAsync([.. ids.Distinct()], ct)).ToDictionary(p => p.Id, p => p.Hero);

    public async Task<IReadOnlyList<FeatureModel>?> GetFiltersAsync(int categoryId, CancellationToken ct = default) =>
        (await search.ListFeaturesAsync(categoryId, ct))?.ConvertAll(features.ToModel);

    public async Task<IReadOnlyList<Brand>> GetBrandsAsync(int? categoryId, CancellationToken ct = default) =>
        await search.ListBrandsAsync(categoryId, ct);

    public async Task<IReadOnlyList<ProductModel>> ListVisibleAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default)
    {
        var found = (await search.ListVisibleAsync(ids, ct)).ToDictionary(p => p.Id);
        List<ProductModel> models = [.. ids.Distinct().Where(found.ContainsKey).Select(id => mapper.ToModel(found[id]))];
        await pricing.AddOfferPricesAsync(models, ct);
        return models;
    }

    public async Task<IReadOnlyList<ProductModel>> ListVariantsAsync(ProductModel product, CancellationToken ct = default)
    {
        if (product is { VariantOfId: null, HasVariants: false }) return [];
        var family = await search.ListFamilyAsync(product.VariantOfId ?? product.Id, ct);
        return family.Count > 1 ? family.ConvertAll(mapper.ToModel) : [];
    }

    public async Task<IReadOnlyList<ProductModel>> ListBoughtTogetherAsync(
        int productId, int count, IReadOnlyCollection<int> without, CancellationToken ct = default)
    {
        // More than asked for, as some of them may be hidden by now.
        var ids = (await search.ListBoughtTogetherAsync(productId, 4 * count, ct)).Except(without);
        return [.. (await ListVisibleAsync([.. ids], ct)).Take(count)];
    }

    public async Task<ProductModel?> FindVisibleAsync(int id, CancellationToken ct = default)
    {
        if (await products.FindAsync(id, ct) is not { Published: true, Deleted: false } product) return null;
        var model = mapper.ToModel(product);
        model.Children.RemoveAll(c => !c.Published || c.Deleted);
        await pricing.AddOfferPricesAsync([model, .. model.Children], ct);
        return model;
    }
}

/// <summary>Adds and removes feature values (such as "Colour: Red") of a product.</summary>
public interface IProductAttributeService
{
    Task AddAsync(int productId, int featureAttributeId, CancellationToken ct = default);
    Task RemoveAsync(int productId, int featureAttributeId, CancellationToken ct = default);
}

public sealed class ProductAttributeService(
    IRepository<Product> products, IRepository<FeatureAttribute> attributes, IUnitOfWork unitOfWork)
    : IProductAttributeService
{
    public async Task AddAsync(int productId, int featureAttributeId, CancellationToken ct = default)
    {
        var product = await FindProductAsync(productId, ct);
        var attribute = await attributes.FindAsync(featureAttributeId, ct)
            ?? throw new DomainException("This attribute no longer exists.");
        product.AddAttribute(attribute);
        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task RemoveAsync(int productId, int featureAttributeId, CancellationToken ct = default)
    {
        (await FindProductAsync(productId, ct)).RemoveAttribute(featureAttributeId);
        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task<Product> FindProductAsync(int id, CancellationToken ct) =>
        await products.FindAsync(id, ct) ?? throw new DomainException("This product no longer exists.");
}

/// <summary>Changes the place of a category in the tree. The database updates the closure table with it.</summary>
public interface ICategoryArranger
{
    /// <param name="parentId">The category to put it below, or null for the top level.</param>
    /// <param name="siblings">All categories that are then directly below the parent, in their new order.</param>
    Task MoveAsync(int id, int? parentId, IReadOnlyCollection<int> siblings, CancellationToken ct = default);
}

public sealed class CategoryArranger(IRepository<ShopCategory> categories, ICategoryTree tree, IUnitOfWork unitOfWork) : ICategoryArranger
{
    public async Task MoveAsync(int id, int? parentId, IReadOnlyCollection<int> siblings, CancellationToken ct = default)
    {
        // The new order only makes sense for the categories that the owner saw.
        var places = await tree.ListPlacesAsync(ct);
        var expected = places.Where(p => p.Id == id || p.ParentId == parentId).Select(p => p.Id).ToHashSet();
        if (!expected.Contains(id) || siblings.Count != expected.Count || !expected.SetEquals(siblings))
            throw new DomainException("The categories were changed in the meantime. Load the page again.");

        var found = (await categories.FindManyAsync(siblings, ct)).ToDictionary(c => c.Id);
        foreach (var (order, sibling) in siblings.Index())
            if (found.TryGetValue(sibling, out var category)) category.Order = order;
        if (found.TryGetValue(id, out var moved)) moved.ParentId = parentId;
        await unitOfWork.SaveChangesAsync(ct);
    }
}

/// <summary>The owner's count of a product.</summary>
public interface IStockService
{
    /// <param name="stock">Null to stop counting.</param>
    /// <param name="expected">What the owner saw.</param>
    /// <returns>False when there is no such product.</returns>
    /// <exception cref="DomainException">The stock is another one by now.</exception>
    Task<bool> CorrectAsync(int productId, int? stock, int? expected, CancellationToken ct = default);
}

public sealed class StockService(IRepository<Product> products, IUnitOfWork unitOfWork) : IStockService
{
    public Task<bool> CorrectAsync(int productId, int? stock, int? expected, CancellationToken ct = default) => unitOfWork.RepeatOnConflictAsync(async () =>
    {
        if (await products.FindManyAsync([productId], ct) is not [var product]) return false;
        product.CorrectStock(stock, expected);
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }, ct);
}

/// <summary>Builds the category tree for the menu of the shop and the owner's lists.</summary>
public interface ICategoryMenuService
{
    /// <summary>What customers see: without hidden categories and all below them.</summary>
    Task<IReadOnlyList<CategoryMenuItem>> GetAsync(CancellationToken ct = default);

    /// <summary>For the owner: hidden categories too.</summary>
    Task<IReadOnlyList<CategoryMenuItem>> GetAllAsync(CancellationToken ct = default);
}

public sealed class CategoryMenuService(ICategoryTree categories) : ICategoryMenuService
{
    public Task<IReadOnlyList<CategoryMenuItem>> GetAsync(CancellationToken ct = default) => BuildAsync(c => c.Visible, ct);

    public Task<IReadOnlyList<CategoryMenuItem>> GetAllAsync(CancellationToken ct = default) => BuildAsync(_ => true, ct);

    private async Task<IReadOnlyList<CategoryMenuItem>> BuildAsync(Func<CategoryPlace, bool> included, CancellationToken ct)
    {
        // One query for the whole tree; grouping by parent avoids a query per category.
        var byParent = (await categories.ListPlacesAsync(ct)).Where(included).ToLookup(c => c.ParentId);
        return Build(null);

        List<CategoryMenuItem> Build(int? parentId) =>
            [.. byParent[parentId].Select(c => new CategoryMenuItem(c.Id, c.Title, Build(c.Id)))];
    }
}
