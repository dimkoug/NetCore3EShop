using ShopProject.Domain.Common;

namespace ShopProject.Application.Common;

/// <summary>Base for entities that have no rules of their own and are simply copied field by field.</summary>
public abstract class ContentMapper<TEntity, TModel> : IEntityMapper<TEntity, TModel>
    where TEntity : ContentEntity, new()
{
    public abstract TModel ToModel(TEntity entity);

    /// <summary>
    /// Copies the fields. Mappers that also have to load related items override <see cref="ApplyAsync"/> instead.
    /// </summary>
    protected virtual void Apply(TModel model, TEntity entity) { }

    public virtual Task ApplyAsync(TModel model, TEntity entity, CancellationToken ct)
    {
        Apply(model, entity);
        return Task.CompletedTask;
    }

    public async Task<TEntity> CreateAsync(TModel model, CancellationToken ct)
    {
        var entity = new TEntity();
        await ApplyAsync(model, entity, ct);
        return entity;
    }
}

internal static class CollectionExtensions
{
    public static void ReplaceWith<T>(this List<T> target, IEnumerable<T> items)
    {
        target.Clear();
        target.AddRange(items);
    }
}
