using ShopProject.Domain.Ordering;

namespace ShopProject.Domain.Tests;

public class CartMergeTests
{
    private static readonly DateTime Now = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    private static ShoppingCart Cart(params int[] products)
    {
        var cart = new ShoppingCart(Guid.NewGuid().ToString());
        foreach (var product in products) cart.Add(product);
        return cart;
    }

    [Fact]
    public void Quantities_of_the_same_product_add_up()
    {
        var saved = Cart(1, 1, 2);

        saved.Merge(Cart(1, 3, 3), Now);

        Assert.Equal([(1, 3), (2, 1), (3, 2)], saved.Items.Select(i => (i.ProductId, i.Quantity)));
    }

    [Fact]
    public void Codes_and_points_offers_of_both_count_once_and_the_newer_choices_win()
    {
        var (saved, visitor) = (Cart(1), Cart(2));
        saved.EnterCode("A");
        saved.EnterCode("B");
        visitor.EnterCode("B");
        visitor.EnterCode("C");
        saved.Redeem(7, true);
        visitor.Redeem(7, true);
        visitor.Choose(DeliveryMethod.Express, PaymentMethod.CashOnDelivery, false);

        saved.Merge(visitor, Now);

        Assert.Equal(["A", "B", "C"], saved.Codes.Order());
        Assert.Equal([7], saved.RedeemedOfferIds);
        Assert.Equal((DeliveryMethod.Express, PaymentMethod.CashOnDelivery), (saved.Delivery, saved.Payment));
    }

    [Fact]
    public void No_more_than_ten_codes_are_kept_and_the_newest_first()
    {
        var (saved, visitor) = (Cart(1), Cart(2));
        for (var i = 0; i < 10; i++) saved.EnterCode($"OLD{i}");
        visitor.EnterCode("NEW");

        saved.Merge(visitor, Now);

        Assert.Equal(10, saved.Codes.Count);
        Assert.Contains("NEW", saved.Codes);
    }

    [Fact]
    public void An_abandoned_cart_keeps_its_offer()
    {
        var saved = Cart(1);
        saved.Touch(Now.AddDays(-3));
        var visitor = Cart(2);
        visitor.Touch(Now);

        saved.Merge(visitor, Now);

        Assert.Equal(TimeSpan.FromDays(3), saved.PauseUntil(Now));
    }

    [Fact]
    public void An_empty_cart_changes_nothing()
    {
        var saved = Cart(1);
        saved.Choose(DeliveryMethod.Express, PaymentMethod.CashOnDelivery, true);
        saved.Touch(Now.AddDays(-1));

        saved.Merge(Cart(), Now);

        Assert.Equal((DeliveryMethod.Express, PaymentMethod.CashOnDelivery, true), (saved.Delivery, saved.Payment, saved.UseCredit));
        Assert.Equal(Now.AddDays(-1), saved.LastChangedAt);
    }
}
