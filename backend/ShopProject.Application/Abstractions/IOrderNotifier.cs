namespace ShopProject.Application.Abstractions;

/// <summary>What the shop's staff see at once when an order comes in; the rest is on the order page.</summary>
public sealed record OrderPlaced(int OrderId, string CustomerName, decimal Total);

/// <summary>Tells the shop's staff about new orders.</summary>
public interface IOrderNotifier
{
    /// <summary>Never throws: the order is already saved, so a failed message must not look like a failed order.</summary>
    Task OrderPlacedAsync(OrderPlaced order);
}
