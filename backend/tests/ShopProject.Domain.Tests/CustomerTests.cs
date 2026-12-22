using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;
using ShopProject.Domain.Customers;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;

namespace ShopProject.Domain.Tests;

public class CustomerTests
{
    private static readonly DateOnly Today = new(2026, 6, 15);

    private static Quote Quote(decimal goods, int points = 0, decimal cashback = 0) =>
        new(goods, 5m, cashback > 0 ? [new(1, "Cashback", OfferEffect.Cashback, cashback)] : [], points);

    [Fact]
    public void An_order_earns_points_and_cashback_but_not_for_delivery()
    {
        var customer = new Customer("u", "ada@example.com");

        customer.RecordOrder(Quote(99.90m, cashback: 10m), creditUsed: 0);

        Assert.Equal((99, 10m, 1), (customer.Points, customer.Credit, customer.OrderCount));
    }

    [Fact]
    public void An_order_takes_the_points_and_credit_it_uses()
    {
        var customer = new Customer("u", "ada@example.com");
        customer.ChangeBalance(400, 20m);
        customer.ChangeBalance(100, 0);

        customer.RecordOrder(Quote(100m, points: 300), creditUsed: 15m);

        Assert.Equal((300, 5m), (customer.Points, customer.Credit));
    }

    [Fact]
    public void Points_and_credit_cannot_be_overdrawn()
    {
        var customer = new Customer("u", "ada@example.com");

        Assert.Throws<DomainException>(() => customer.RecordOrder(Quote(100m, points: 1), 0));
        Assert.Throws<DomainException>(() => customer.RecordOrder(Quote(100m), 0.01m));
        Assert.Equal(0, customer.OrderCount);
    }

    [Fact]
    public void A_birthday_cannot_be_in_the_future() =>
        Assert.Throws<DomainException>(() => new Customer("u", "ada@example.com").EnterBirthday(Today.AddDays(1), Today));

    [Fact]
    public void Groups_are_cleaned_up()
    {
        var customer = new Customer("u", "ada@example.com");

        customer.SetGroups([" Gold", "gold", "", "B2B"]);

        Assert.Equal(["Gold", "B2B"], customer.Groups);
    }

    [Fact]
    public void A_voucher_works_once()
    {
        var voucher = new Voucher(1);
        voucher.Use(DateTime.UnixEpoch);

        Assert.Throws<DomainException>(() => voucher.Use(DateTime.UnixEpoch));
    }
}

public class CartChoiceTests
{
    private static readonly DateTime Now = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Codes_are_kept_once_in_capitals()
    {
        var cart = new ShoppingCart("s");
        cart.EnterCode(" welcome10 ");
        cart.EnterCode("WELCOME10");
        Assert.Equal(["WELCOME10"], cart.Codes);

        cart.RemoveCode("welcome10");
        Assert.Empty(cart.Codes);
    }

    [Fact]
    public void Coming_back_to_an_abandoned_cart_does_not_make_it_forget()
    {
        var cart = new ShoppingCart("s");
        cart.Touch(Now);
        cart.Touch(Now.AddHours(30));

        Assert.Equal(TimeSpan.FromHours(30), cart.PauseUntil(Now.AddHours(31)));
    }

    [Fact]
    public void After_ordering_the_cart_starts_over_but_keeps_the_way_of_paying()
    {
        var cart = new ShoppingCart("s");
        cart.Add(1);
        cart.Touch(Now.AddDays(-3));
        cart.EnterCode("A");
        cart.Redeem(7, true);
        cart.Choose(DeliveryMethod.Express, PaymentMethod.CashOnDelivery, useCredit: true);

        cart.Clear();

        Assert.True(cart.IsEmpty);
        Assert.Empty(cart.Codes);
        Assert.Empty(cart.RedeemedOfferIds);
        Assert.False(cart.UseCredit);
        Assert.Equal(TimeSpan.Zero, cart.PauseUntil(Now));
        Assert.Equal((DeliveryMethod.Express, PaymentMethod.CashOnDelivery), (cart.Delivery, cart.Payment));
    }

    [Fact]
    public void An_order_keeps_list_prices_offers_and_gifts()
    {
        Product Product(int id, decimal price) => new Product(new ProductDetails($"P{id}", null, 1, price, null, 0, true, false, false)).WithId(id);
        var cart = new ShoppingCart("s");
        cart.Add(1);
        var quote = new Quote(100m, 5m, [new(3, "Sale", OfferEffect.Price, 20m), new(4, "Free case", OfferEffect.Gift, 0, 2), new(5, "Free delivery", OfferEffect.Delivery, 5m)], 0);

        var order = Order.Place(new("Ada", "L", "1 St", null, "1", "Athens", "a@example.com", null, null, "Greece"),
            cart, [Product(1, 100m), Product(2, 10m)], Now, quote, creditUsed: 30m, customerId: 9);

        Assert.Equal((80m, 0m, 50m, 9), (order.Total, order.DeliveryCost, order.AmountDue, order.CustomerId));
        Assert.Equal([("P1", 100m), ("P2", 0m)], order.Lines.Select(l => (l.Title, l.Price)));
        Assert.Equal(3, order.Offers.Count);
    }
}
