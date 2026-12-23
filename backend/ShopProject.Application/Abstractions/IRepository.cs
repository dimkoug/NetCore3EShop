using ShopProject.Domain.Common;
using ShopProject.Domain.Ordering;

namespace ShopProject.Application.Abstractions;

/// <summary>
/// Loads and stores one kind of entity. Changes are only written by <see cref="IUnitOfWork.SaveChangesAsync"/>.
/// </summary>
public interface IRepository<T> where T : Entity
{
    /// <summary>All items with their related data. For display only: changes to them are not saved.</summary>
    Task<List<T>> ListAsync(CancellationToken ct = default);
    /// <summary>All items without their related data, for menus and select lists.</summary>
    Task<List<T>> ListPlainAsync(CancellationToken ct = default);

    /// <summary>The items with these ids, without related data. Unknown ids are left out.</summary>
    Task<List<T>> FindManyAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);

    /// <summary>One item with everything that belongs to it, ready to be changed and saved.</summary>
    Task<T?> FindAsync(int id, CancellationToken ct = default);
    Task<(List<T> Items, int TotalCount)> PageAsync(int page, int pageSize, CancellationToken ct = default);
    void Add(T entity);
    void Remove(T entity);
}

/// <summary>Carts are found by the browser's cart id or by account.</summary>
public interface IShoppingCartRepository : IRepository<ShoppingCart>
{
    Task<ShoppingCart?> FindBySessionAsync(string sessionId, CancellationToken ct = default);

    /// <summary>The saved cart of an account.</summary>
    Task<ShoppingCart?> FindByUserAsync(string userId, CancellationToken ct = default);
}

/// <summary>Answers questions about the category tree without walking through it.</summary>
public interface ICategoryTree
{
    /// <summary>For each of these categories: itself and all categories above it.</summary>
    Task<ILookup<int, int>> ListAncestorsAsync(IReadOnlyCollection<int> categoryIds, CancellationToken ct = default);

    /// <summary>All categories with the one directly above, in the order the owner chose.</summary>
    Task<List<CategoryPlace>> ListPlacesAsync(CancellationToken ct = default);
}

public sealed record CategoryPlace(int Id, string Title, int? ParentId)
{
    /// <summary>Published and not deleted.</summary>
    public bool Visible { get; init; } = true;
    public string? Picture { get; init; }
}

/// <summary>Writes all changes of one request together: either everything is saved or nothing.</summary>
public interface IUnitOfWork
{
    /// <exception cref="DomainException">Something being removed is still in use.</exception>
    Task SaveChangesAsync(CancellationToken ct = default);

    /// <summary>
    /// Does the work again when another request changed the same data at that moment. Every attempt starts with nothing
    /// loaded, so the work has to read all it needs itself, and may do nothing that a failed save does not undo.
    /// </summary>
    /// <exception cref="DomainException">The work itself was refused, or there was a conflict every time.</exception>
    Task<T> RepeatOnConflictAsync<T>(Func<Task<T>> work, CancellationToken ct = default);

    /// <summary>For work that has to save more than once, for example to learn an id. Still all or nothing.</summary>
    Task InTransactionAsync(Func<Task> work, CancellationToken ct = default);
}
