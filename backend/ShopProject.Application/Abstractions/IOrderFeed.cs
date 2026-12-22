namespace ShopProject.Application.Abstractions;

/// <summary>The receiving end of <see cref="IOrderNotifier"/>, whichever program the order came in through.</summary>
public interface IOrderFeed
{
    /// <summary>New orders as they come in. Ends with an exception when the connection is lost.</summary>
    IAsyncEnumerable<OrderPlaced> ListenAsync(CancellationToken ct);
}
