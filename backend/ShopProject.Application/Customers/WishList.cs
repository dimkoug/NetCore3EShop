using ShopProject.Application.Abstractions;
using ShopProject.Application.Catalog;
using ShopProject.Application.Models;
using ShopProject.Domain.Common;
using ShopProject.Domain.Customers;

namespace ShopProject.Application.Customers;

public interface IWishList
{
    /// <summary>The last one first. Products that the public may not see are left out, but come back with the product.</summary>
    Task<IReadOnlyList<ProductModel>> ListAsync(string userId, CancellationToken ct = default);

    /// <summary>Does nothing if it is already there.</summary>
    /// <returns>False when the public may not see such a product.</returns>
    /// <exception cref="DomainException">The list is full.</exception>
    Task<bool> AddAsync(string userId, string email, int productId, CancellationToken ct = default);

    /// <returns>False when it is not in the list.</returns>
    Task<bool> RemoveAsync(string userId, int productId, CancellationToken ct = default);
}

public sealed class WishList(ICustomerRepository customers, IProductCatalog catalog, IUnitOfWork unitOfWork) : IWishList
{
    public async Task<IReadOnlyList<ProductModel>> ListAsync(string userId, CancellationToken ct = default) =>
        await catalog.ListVisibleAsync([.. (await customers.ListWishesAsync(userId, ct)).Select(w => w.ProductId)], ct);

    public Task<bool> AddAsync(string userId, string email, int productId, CancellationToken ct = default) =>
        unitOfWork.RepeatOnConflictAsync(async () =>
        {
            var wishes = await customers.ListWishesAsync(userId, ct);
            if (wishes.Exists(w => w.ProductId == productId)) return true;
            if ((await catalog.ListVisibleAsync([productId], ct)).Count == 0) return false;
            if (wishes.Count >= Wish.Most) throw new DomainException("Your wish list is full. Remove something first.");
            customers.Add(new Wish(await customers.FindByUserAsync(userId, ct) ?? new Customer(userId, email), productId));
            await unitOfWork.SaveChangesAsync(ct);
            return true;
        }, ct);

    public async Task<bool> RemoveAsync(string userId, int productId, CancellationToken ct = default)
    {
        if ((await customers.ListWishesAsync(userId, ct)).Find(w => w.ProductId == productId) is not { } wish) return false;
        customers.Remove(wish);
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }
}
