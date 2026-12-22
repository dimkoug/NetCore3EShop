using Microsoft.EntityFrameworkCore;
using ShopProject.Application.Abstractions;
using ShopProject.Domain.Common;

namespace ShopProject.Infrastructure.Persistence.Repositories;

/// <summary>
/// Works as is for entities without related data; subclasses say what else to load in <see cref="Aggregate"/>.
/// </summary>
internal class Repository<T>(ApplicationDbContext context) : IRepository<T> where T : Entity
{
    protected ApplicationDbContext Context => context;

    /// <summary>The entity with everything that belongs to it.</summary>
    protected virtual IQueryable<T> Aggregate => context.Set<T>();

    public Task<List<T>> ListAsync(CancellationToken ct = default) =>
        Aggregate.AsNoTrackingWithIdentityResolution().OrderBy(e => e.Id).ToListAsync(ct);

    public Task<List<T>> ListPlainAsync(CancellationToken ct = default) =>
        context.Set<T>().AsNoTracking().OrderBy(e => e.Id).ToListAsync(ct);

    public Task<List<T>> FindManyAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default) =>
        ids.Count == 0
            ? Task.FromResult(new List<T>())
            : context.Set<T>().Where(e => ids.Contains(e.Id)).ToListAsync(ct);

    public Task<T?> FindAsync(int id, CancellationToken ct = default) =>
        Aggregate.FirstOrDefaultAsync(e => e.Id == id, ct);

    public Task<bool> ExistsAsync(int id, CancellationToken ct = default) =>
        context.Set<T>().AnyAsync(e => e.Id == id, ct);

    public async Task<(List<T> Items, int TotalCount)> PageAsync(int page, int pageSize, CancellationToken ct = default)
    {
        var total = await context.Set<T>().CountAsync(ct);
        var items = await Aggregate.AsNoTrackingWithIdentityResolution()
            .OrderBy(e => e.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public void Add(T entity) => context.Add(entity);

    public void Remove(T entity) => context.Remove(entity);
}
