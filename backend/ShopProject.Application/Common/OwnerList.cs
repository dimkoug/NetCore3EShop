using ShopProject.Application.Abstractions;
using ShopProject.Domain.Common;

namespace ShopProject.Application.Common;

/// <summary>The owner's list of items that can become very many, such as orders: in pages and with a search.</summary>
public interface IOwnerList<TModel> where TModel : class, IModel
{
    Task<PagedResult<TModel>> SearchAsync(string? text, int page, int pageSize, CancellationToken ct = default);

    /// <summary>The items with these ids. Unknown ids are left out.</summary>
    Task<List<TModel>> FindManyAsync(IEnumerable<int> ids, CancellationToken ct = default);
}

public sealed class OwnerList<TEntity, TModel>(
    ITextSearch<TEntity> search, IRepository<TEntity> repository, IEntityMapper<TEntity, TModel> mapper) : IOwnerList<TModel>
    where TEntity : Entity
    where TModel : class, IModel
{
    public async Task<PagedResult<TModel>> SearchAsync(string? text, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        var (items, total) = await search.SearchAsync(text, page, pageSize, ct);
        return new PagedResult<TModel>([.. items.Select(mapper.ToModel)], total, page, pageSize);
    }

    public async Task<List<TModel>> FindManyAsync(IEnumerable<int> ids, CancellationToken ct = default) =>
        [.. (await repository.FindManyAsync([.. ids.Distinct()], ct)).Select(mapper.ToModel)];
}
