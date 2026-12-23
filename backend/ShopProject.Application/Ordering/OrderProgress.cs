using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Domain.Common;
using ShopProject.Domain.Ordering;

namespace ShopProject.Application.Ordering;

/// <param name="Quantity">Of all products together, gifts included.</param>
/// <param name="Titles">Of the first products.</param>
public sealed record MyOrderSummary(
    int Id, DateTime PlacedAt, decimal Total, OrderStatus Status, int Quantity, IReadOnlyList<string> Titles);

public sealed record MyOrder(
    int Id, DateTime PlacedAt, decimal Total, OrderStatus Status, DateTime? DeliveredAt, bool CanCancel, bool CanReturn,
    CustomerDetails Address, OrderContentModel? Content);

/// <summary>
/// The orders of one account. An order of somebody else is treated as one that does not exist, so that nobody learns which
/// numbers are taken.
/// </summary>
public interface IMyOrders
{
    Task<PagedResult<MyOrderSummary>> ListAsync(string userId, int page, int pageSize, CancellationToken ct = default);
    Task<MyOrder?> FindAsync(string userId, int id, CancellationToken ct = default);

    /// <returns>False when there is no such order.</returns>
    /// <exception cref="DomainException">It is already on its way, or what it earned is already spent.</exception>
    Task<bool> CancelAsync(string userId, int id, CancellationToken ct = default);

    /// <returns>False when there is no such order.</returns>
    /// <exception cref="DomainException">It was not sent yet, or the time for it is over.</exception>
    Task<bool> RequestReturnAsync(string userId, int id, string? reason, CancellationToken ct = default);
}

/// <summary>What the owner does with an order after it came in.</summary>
public interface IOrderProgress
{
    /// <returns>False when there is no such order.</returns>
    /// <exception cref="DomainException">The order is not at the point where this can be done.</exception>
    Task<bool> TakeStepAsync(int id, OrderStep step, CancellationToken ct = default);
}

public sealed class OrderProgress(
    IRepository<Order> orders, IOrderHistory history, OrderUndo undo, IEmailOutbox outbox, IUnitOfWork unitOfWork, TimeProvider clock)
    : IMyOrders, IOrderProgress
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<PagedResult<MyOrderSummary>> ListAsync(string userId, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        var (items, total) = await history.ListAsync(userId, page, pageSize, ct);
        return new([.. items.Select(o => new MyOrderSummary(o.Id, o.PlacedAt, o.Total, o.Status, o.Lines.Sum(l => l.Quantity),
            [.. o.Lines.OrderBy(l => l.Id).Take(3).Select(l => l.Title)]))], total, page, pageSize);
    }

    public async Task<MyOrder?> FindAsync(string userId, int id, CancellationToken ct = default) =>
        await history.FindAsync(userId, id, ct) is { } o
            ? new MyOrder(o.Id, o.PlacedAt, o.Total, o.Status, o.DeliveredAt, o.CanCancel, o.CanReturn(Now), o.Customer, OrderMapper.ToContent(o))
            : null;

    public Task<bool> CancelAsync(string userId, int id, CancellationToken ct = default) =>
        ChangeAsync(() => history.FindAsync(userId, id, ct), async order =>
        {
            if (!order.CanCancel) throw new DomainException("This order can no longer be cancelled.");
            if (!await undo.IsWithoutLossAsync(order, ct))
                throw new DomainException("The points or credit from this order are already spent. Please contact us to cancel it.");
            await TakeAsync(order, OrderStep.Cancel, ct);
        }, ct);

    public Task<bool> RequestReturnAsync(string userId, int id, string? reason, CancellationToken ct = default) =>
        ChangeAsync(() => history.FindAsync(userId, id, ct), order =>
        {
            order.RequestReturn(reason, Now);
            return Task.CompletedTask;
        }, ct);

    public Task<bool> TakeStepAsync(int id, OrderStep step, CancellationToken ct = default) =>
        ChangeAsync(() => orders.FindAsync(id, ct), order => TakeAsync(order, step, ct), ct);

    private async Task TakeAsync(Order order, OrderStep step, CancellationToken ct)
    {
        if (order.Steps.Contains(step) && step is OrderStep.Cancel or OrderStep.AcceptReturn) await undo.UndoAsync(order, goodsAreBack: true, ct);
        order.Take(step, Now);
        if (OrderEmail.After(step, order) is { } email) outbox.Add(email);
    }

    /// <summary>Repeated when the owner and the customer act at the same moment: the second then meets the new status.</summary>
    private Task<bool> ChangeAsync(Func<Task<Order?>> find, Func<Order, Task> change, CancellationToken ct) =>
        unitOfWork.RepeatOnConflictAsync(async () =>
        {
            if (await find() is not { } order) return false;
            await change(order);
            await unitOfWork.SaveChangesAsync(ct);
            return true;
        }, ct);
}
