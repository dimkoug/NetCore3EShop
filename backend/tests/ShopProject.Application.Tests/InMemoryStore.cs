using ShopProject.Application.Abstractions;
using ShopProject.Domain.Common;
using ShopProject.Domain.Ordering;

namespace ShopProject.Application.Tests;

/// <summary>Assigns ids on add, like the database does; everything else is a plain list.</summary>
internal class InMemoryRepository<T> : IRepository<T> where T : Entity
{
    public List<T> Items { get; } = [];

    public InMemoryRepository<T> With(params T[] entities)
    {
        foreach (var entity in entities) Add(entity);
        return this;
    }

    public Task<List<T>> ListAsync(CancellationToken ct = default) => Task.FromResult(Items.ToList());

    public Task<List<T>> ListPlainAsync(CancellationToken ct = default) => ListAsync(ct);

    public Task<List<T>> FindManyAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default) =>
        Task.FromResult(Items.Where(i => ids.Contains(i.Id)).ToList());

    public Task<T?> FindAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Items.Find(i => i.Id == id));

    public Task<bool> ExistsAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Items.Exists(i => i.Id == id));

    public Task<(List<T> Items, int TotalCount)> PageAsync(int page, int pageSize, CancellationToken ct = default) =>
        Task.FromResult((Items.Skip((page - 1) * pageSize).Take(pageSize).ToList(), Items.Count));

    public void Add(T entity)
    {
        Items.Add(entity);
        typeof(Entity).GetProperty(nameof(Entity.Id))!.SetValue(entity, Items.Count);
    }

    public void Remove(T entity) => Items.Remove(entity);
}

internal sealed class InMemoryCarts : InMemoryRepository<ShoppingCart>, IShoppingCartRepository
{
    public Task<ShoppingCart?> FindBySessionAsync(string sessionId, CancellationToken ct = default) =>
        Task.FromResult(Items.Find(c => c.SessionId == sessionId));
}

internal sealed class CountingUnitOfWork : IUnitOfWork
{
    public int Saves { get; private set; }

    public Task SaveChangesAsync(CancellationToken ct = default)
    {
        Saves++;
        return Task.CompletedTask;
    }
}

internal sealed class RecordingNotifier(CountingUnitOfWork unitOfWork) : IOrderNotifier
{
    public List<(OrderPlaced Order, int SavesBefore)> Sent { get; } = [];

    public Task OrderPlacedAsync(OrderPlaced order)
    {
        Sent.Add((order, unitOfWork.Saves));
        return Task.CompletedTask;
    }
}

internal sealed class FixedClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
