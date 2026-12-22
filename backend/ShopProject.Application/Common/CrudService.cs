using ShopProject.Application.Abstractions;
using ShopProject.Domain.Common;

namespace ShopProject.Application.Common;

/// <summary>A model with an id, which is all the shared CRUD code needs to know about it.</summary>
public interface IModel
{
    int Id { get; set; }
}

/// <summary>
/// List, read, add, change and remove for one kind of item. Controllers use this instead of a service per entity.
/// </summary>
public interface ICrudService<TModel> where TModel : class, IModel
{
    Task<List<TModel>> GetAllAsync(CancellationToken ct = default);

    /// <summary>All items without their related data, for menus and select lists.</summary>
    Task<List<TModel>> GetAllPlainAsync(CancellationToken ct = default);
    Task<PagedResult<TModel>> GetPageAsync(int page, int pageSize, CancellationToken ct = default);
    Task<TModel?> GetAsync(int id, CancellationToken ct = default);

    /// <returns>The id of the new item.</returns>
    Task<int> AddAsync(TModel model, CancellationToken ct = default);

    /// <returns>False when there is no such item.</returns>
    Task<bool> UpdateAsync(TModel model, CancellationToken ct = default);

    /// <returns>False when there is no such item.</returns>
    Task<bool> RemoveAsync(int id, CancellationToken ct = default);
}

/// <summary>Translates between an entity and the model the outside world sees.</summary>
public interface IEntityMapper<TEntity, TModel>
{
    TModel ToModel(TEntity entity);
    Task<TEntity> CreateAsync(TModel model, CancellationToken ct);
    Task ApplyAsync(TModel model, TEntity entity, CancellationToken ct);
}

/// <summary>
/// The one implementation for all entities. What differs between them is in the mapper and the repository.
/// </summary>
public class CrudService<TEntity, TModel>(
    IRepository<TEntity> repository, IUnitOfWork unitOfWork, IEntityMapper<TEntity, TModel> mapper)
    : ICrudService<TModel>
    where TEntity : Entity
    where TModel : class, IModel
{
    public async Task<List<TModel>> GetAllAsync(CancellationToken ct = default) =>
        [.. (await repository.ListAsync(ct)).Select(mapper.ToModel)];

    public async Task<List<TModel>> GetAllPlainAsync(CancellationToken ct = default) =>
        [.. (await repository.ListPlainAsync(ct)).Select(mapper.ToModel)];

    public async Task<PagedResult<TModel>> GetPageAsync(int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Max(pageSize, 1);
        var (items, total) = await repository.PageAsync(page, pageSize, ct);
        return new PagedResult<TModel>([.. items.Select(mapper.ToModel)], total, page, pageSize);
    }

    public async Task<TModel?> GetAsync(int id, CancellationToken ct = default) =>
        await repository.FindAsync(id, ct) is { } entity ? mapper.ToModel(entity) : null;

    public async Task<int> AddAsync(TModel model, CancellationToken ct = default)
    {
        var entity = await mapper.CreateAsync(model, ct);
        repository.Add(entity);
        await unitOfWork.SaveChangesAsync(ct);
        return entity.Id;
    }

    public async Task<bool> UpdateAsync(TModel model, CancellationToken ct = default)
    {
        if (await repository.FindAsync(model.Id, ct) is not { } entity) return false;
        await mapper.ApplyAsync(model, entity, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> RemoveAsync(int id, CancellationToken ct = default)
    {
        if (await repository.FindAsync(id, ct) is not { } entity) return false;
        await BeforeRemoveAsync(entity, ct);
        repository.Remove(entity);
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>For items whose removal changes others too. Saved together with the removal.</summary>
    protected virtual Task BeforeRemoveAsync(TEntity entity, CancellationToken ct) => Task.CompletedTask;
}
