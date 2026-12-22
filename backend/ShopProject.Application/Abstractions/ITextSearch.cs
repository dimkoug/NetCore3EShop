using ShopProject.Domain.Common;

namespace ShopProject.Application.Abstractions;

/// <summary>Finds items for the owner's lists, newest first and without their related data.</summary>
public interface ITextSearch<T> where T : Entity
{
    /// <param name="text">What the item has to contain, or null for every item.</param>
    Task<(List<T> Items, int TotalCount)> SearchAsync(string? text, int page, int pageSize, CancellationToken ct = default);
}
