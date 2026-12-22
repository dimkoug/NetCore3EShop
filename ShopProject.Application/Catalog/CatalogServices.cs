using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;

namespace ShopProject.Application.Catalog;

public interface IProductCatalog
{
    Task<PagedResult<ProductModel>> SearchAsync(
        ProductFilter filter, int page = 1, int pageSize = int.MaxValue, CancellationToken ct = default);
}

public sealed class ProductCatalog(IProductSearch search, IEntityMapper<Product, ProductModel> mapper) : IProductCatalog
{
    public async Task<PagedResult<ProductModel>> SearchAsync(
        ProductFilter filter, int page = 1, int pageSize = int.MaxValue, CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        var (items, total) = await search.SearchAsync(filter, page, pageSize, ct);
        return new PagedResult<ProductModel>([.. items.Select(mapper.ToModel)], total, page, pageSize);
    }
}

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

public interface ICategoryMenuService
{
    Task<IReadOnlyList<CategoryMenuItem>> GetAsync(CancellationToken ct = default);
}

public sealed class CategoryMenuService(IRepository<ShopCategory> categories) : ICategoryMenuService
{
    public async Task<IReadOnlyList<CategoryMenuItem>> GetAsync(CancellationToken ct = default)
    {
        var byParent = (await categories.ListPlainAsync(ct)).ToLookup(c => c.ParentId);
        return Build(null);

        List<CategoryMenuItem> Build(int? parentId) =>
            [.. byParent[parentId].OrderBy(c => c.Order).ThenBy(c => c.Title)
                .Select(c => new CategoryMenuItem(c.Id, c.Title, Build(c.Id)))];
    }
}
