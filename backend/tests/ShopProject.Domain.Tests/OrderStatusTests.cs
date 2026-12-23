using ShopProject.Domain.Common;
using ShopProject.Domain.Ordering;

namespace ShopProject.Domain.Tests;

public class OrderStatusTests
{
    private static readonly DateTime Now = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

    private static Order NewOrder(params OrderStep[] steps)
    {
        var order = Order.Record(new CustomerDetails("Ada", "Lovelace", "1 Main St", null, "10558", "Athens", "ada@example.com", null, null, "Greece"), 10m, Now);
        foreach (var step in steps) order.Take(step, Now);
        return order;
    }

    [Theory]
    [InlineData(14, true)]
    [InlineData(14.1, false)]
    public void A_delivered_order_can_be_returned_for_two_weeks(double days, bool possible)
    {
        var order = NewOrder(OrderStep.Send, OrderStep.Deliver);

        Assert.Equal(possible, order.CanReturn(Now.AddDays(days)));
        if (possible) order.RequestReturn(null, Now.AddDays(days));
        else Assert.Throws<DomainException>(() => order.RequestReturn(null, Now.AddDays(days)));
    }

    [Fact]
    public void An_order_that_was_not_sent_is_cancelled_and_not_returned()
    {
        var order = NewOrder();
        Assert.True(order.CanCancel);
        Assert.Throws<DomainException>(() => order.RequestReturn("No", Now));

        order.Take(OrderStep.Cancel, Now);

        Assert.True(order.IsUndone);
        Assert.False(order.CanCancel);
        Assert.Empty(order.Steps);
    }

    [Theory]
    [InlineData(OrderStatus.Sent, new[] { OrderStep.Send })]
    [InlineData(OrderStatus.Delivered, new[] { OrderStep.Send, OrderStep.Deliver })]
    public void A_refused_return_goes_back_to_where_the_order_was(OrderStatus before, OrderStep[] steps)
    {
        var order = NewOrder(steps);
        order.RequestReturn("  Broken  ", Now);
        Assert.Equal((OrderStatus.ReturnRequested, "Broken"), (order.Status, order.ReturnReason));

        order.Take(OrderStep.RefuseReturn, Now.AddDays(20));

        Assert.Equal(before, order.Status);
        // Refusing does not start the two weeks again.
        Assert.Equal(before == OrderStatus.Sent, order.CanReturn(Now.AddDays(20)));
    }

    [Fact]
    public void Only_the_next_steps_are_possible() =>
        Assert.Throws<DomainException>(() => NewOrder(OrderStep.Send).Take(OrderStep.Cancel, Now));
}
