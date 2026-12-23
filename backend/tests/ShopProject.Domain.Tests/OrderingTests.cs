using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;
using ShopProject.Domain.Ordering;

namespace ShopProject.Domain.Tests;

public class ShoppingCartTests
{
    [Fact]
    public void Cart_needs_a_session() => Assert.Throws<DomainException>(() => new ShoppingCart(" "));

    [Fact]
    public void Adding_a_product_again_increases_its_quantity()
    {
        var cart = new ShoppingCart("s");
        cart.Add(1);
        cart.Add(1);
        cart.Add(2);

        Assert.Equal(2, cart.Items.Count);
        Assert.Equal(2, cart.Items.Single(i => i.ProductId == 1).Quantity);
    }

    [Fact]
    public void Several_of_a_product_can_be_added_at_once()
    {
        var cart = new ShoppingCart("s");
        cart.Add(1, 3);
        cart.Add(1, 10);

        Assert.Equal(13, Assert.Single(cart.Items).Quantity);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(11)]
    public void One_to_ten_can_be_added_at_once(int quantity)
    {
        var cart = new ShoppingCart("s");

        Assert.Throws<DomainException>(() => cart.Add(1, quantity));

        Assert.True(cart.IsEmpty);
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(3, 0)]
    [InlineData(99, 0)]
    public void Several_can_be_removed_at_once(int quantity, int left)
    {
        var cart = new ShoppingCart("s");
        cart.Add(1);
        cart.Add(1);
        cart.Add(1);

        cart.Remove(1, quantity);

        Assert.Equal(left, cart.Items.Sum(i => i.Quantity));
    }

    [Fact]
    public void Removing_less_than_one_is_refused()
    {
        var cart = new ShoppingCart("s");
        cart.Add(1);

        Assert.Throws<DomainException>(() => cart.Remove(1, 0));
    }

    [Fact]
    public void Removing_one_decreases_the_quantity()
    {
        var cart = new ShoppingCart("s");
        cart.Add(1);
        cart.Add(1);

        cart.Remove(1);

        Assert.Equal(1, Assert.Single(cart.Items).Quantity);
    }

    [Fact]
    public void Removing_the_last_one_removes_the_line()
    {
        var cart = new ShoppingCart("s");
        cart.Add(1);

        cart.Remove(1);

        Assert.True(cart.IsEmpty);
    }

    [Fact]
    public void Removing_an_unknown_product_does_nothing()
    {
        var cart = new ShoppingCart("s");
        cart.Add(1);

        cart.Remove(99);

        Assert.Single(cart.Items);
    }
}

public class OrderTests
{
    private static readonly DateTime Now = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    private static readonly CustomerDetails Customer =
        new("Ada", "Lovelace", "1 Main St", null, "12345", "Athens", "ada@example.com", null, "2100000000", "Greece");

    private static Product Product(int id, decimal price) =>
        new Product(new ProductDetails($"P{id}", null, 1, price, null, 0, true, false, false)).WithId(id);

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void A_product_that_was_unpublished_or_deleted_cannot_be_ordered(bool published, bool deleted)
    {
        var hidden = new Product(new ProductDetails("Old phone", null, 1, 5m, null, 0, published, deleted, false)).WithId(2);

        var error = Assert.Throws<DomainException>(() => Order.Place(Customer, Cart(1, 2), [Product(1, 10m), hidden], Now));

        Assert.Equal("\"Old phone\" is no longer available. Remove it from your cart to order the rest.", error.Message);
    }

    private static ShoppingCart Cart(params int[] productIds)
    {
        var cart = new ShoppingCart("s");
        foreach (var id in productIds) cart.Add(id);
        return cart;
    }

    [Fact]
    public void Placing_an_order_captures_the_price_of_every_line()
    {
        var order = Order.Place(Customer, Cart(1, 1, 2), [Product(1, 10m), Product(2, 5.50m)], Now);

        Assert.Equal(10m, order.Lines.Single(l => l.ProductId == 1).Price);
        Assert.Equal(5.50m, order.Lines.Single(l => l.ProductId == 2).Price);
        Assert.Equal(25.50m, order.Total);
        Assert.Equal(Now, order.PlacedAt);
    }

    [Fact]
    public void Later_price_changes_do_not_affect_a_placed_order()
    {
        var product = Product(1, 10m);
        var order = Order.Place(Customer, Cart(1), [product], Now);

        product.Update(new ProductDetails("P1", null, 1, 99m, null, 0, true, false, false));

        Assert.Equal(10m, order.Total);
    }

    [Fact]
    public void An_empty_cart_cannot_be_ordered() =>
        Assert.Throws<DomainException>(() => Order.Place(Customer, Cart(), [], Now));

    [Fact]
    public void A_product_that_no_longer_exists_cannot_be_ordered() =>
        Assert.Throws<DomainException>(() => Order.Place(Customer, Cart(1), [], Now));

    [Fact]
    public void Customer_name_is_required() =>
        Assert.Throws<DomainException>(() => Order.Record(Customer with { FirstName = "" }, 5m, Now));

    [Fact]
    public void Total_of_an_order_with_lines_cannot_be_overwritten()
    {
        var order = Order.Place(Customer, Cart(1), [Product(1, 10m)], Now);

        Assert.Throws<DomainException>(() => order.Revise(Customer, 1m, Now));
    }

    [Fact]
    public void Customer_of_an_order_with_lines_can_be_corrected()
    {
        var order = Order.Place(Customer, Cart(1), [Product(1, 10m)], Now);

        order.Revise(Customer with { City = "Patras" }, 10m, Now);

        Assert.Equal("Patras", order.Customer.City);
    }

    [Fact]
    public void Total_of_a_manually_recorded_order_can_be_changed()
    {
        var order = Order.Record(Customer, 5m, Now);

        order.Revise(Customer, 7m, Now);

        Assert.Equal(7m, order.Total);
    }

    [Fact]
    public void Recorded_total_cannot_be_negative() =>
        Assert.Throws<DomainException>(() => Order.Record(Customer, -1m, Now));
}
