using ShopProject.Domain.Common;
using ShopProject.Domain.Ordering;

namespace ShopProject.Application.Abstractions;

public interface IRepository<T> where T : Entity
{
    Task<List<T>> ListAsync(CancellationToken ct = default);
    /// <summary>All items without their related data, for menus and select lists.</summary>
    Task<List<T>> ListPlainAsync(CancellationToken ct = default);
    Task<List<T>> FindManyAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);
    Task<T?> FindAsync(int id, CancellationToken ct = default);
    Task<bool> ExistsAsync(int id, CancellationToken ct = default);
    Task<(List<T> Items, int TotalCount)> PageAsync(int page, int pageSize, CancellationToken ct = default);
    void Add(T entity);
    void Remove(T entity);
}

public interface IShoppingCartRepository : IRepository<ShoppingCart>
{
    Task<ShoppingCart?> FindBySessionAsync(string sessionId, CancellationToken ct = default);
}

public interface IUnitOfWork
{
    /// <exception cref="DomainException">Something being removed is still in use.</exception>
    Task SaveChangesAsync(CancellationToken ct = default);
}
