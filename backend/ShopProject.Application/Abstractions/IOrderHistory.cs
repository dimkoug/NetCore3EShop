using ShopProject.Domain.Ordering;

namespace ShopProject.Application.Abstractions;

/// <summary>The orders of one account. Orders of guests belong to nobody.</summary>
public interface IOrderHistory
{
    /// <summary>Newest first, with their lines.</summary>
    Task<(List<Order> Items, int TotalCount)> ListAsync(string userId, int page, int pageSize, CancellationToken ct = default);

    /// <summary>Ready to be changed. Null if it does not exist or belongs to somebody else.</summary>
    Task<Order?> FindAsync(string userId, int id, CancellationToken ct = default);
}
