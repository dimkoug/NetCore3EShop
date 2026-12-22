using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;

namespace ShopProject.Domain.Ordering;

/// <summary>
/// Who ordered and where it goes. Copied into the order, so later changes elsewhere do not rewrite old orders.
/// </summary>
public sealed record CustomerDetails(
    string FirstName,
    string LastName,
    string AddressLine1,
    string? AddressLine2,
    string ZipCode,
    string City,
    string Email,
    string? State,
    string? PhoneNumber,
    string Country)
{
    internal CustomerDetails Validated() => this with
    {
        FirstName = Guard.Required(FirstName, "First name"),
        LastName = Guard.Required(LastName, "Last name"),
        AddressLine1 = Guard.Required(AddressLine1, "Address"),
        ZipCode = Guard.Required(ZipCode, "Zip code"),
        City = Guard.Required(City, "City"),
        Email = Guard.Required(Email, "Email"),
        Country = Guard.Required(Country, "Country")
    };
}

/// <summary>
/// A completed purchase. It keeps its own prices, so changing a product later does not change what was sold.
/// </summary>
public class Order : Entity
{
    private readonly List<OrderLine> _lines = [];

    private Order() { }

    private Order(CustomerDetails customer, DateTime placedAt)
    {
        Customer = customer.Validated();
        PlacedAt = placedAt;
    }

    public CustomerDetails Customer { get; private set; } = null!;

    /// <summary>UTC.</summary>
    public DateTime PlacedAt { get; private set; }
    public decimal Total { get; private set; }
    public IReadOnlyCollection<OrderLine> Lines => _lines;

    /// <summary>Turns a cart into an order, fixing each line at the product's current price.</summary>
    public static Order Place(
        CustomerDetails customer, ShoppingCart cart, IReadOnlyCollection<Product> products, DateTime placedAt)
    {
        if (cart.IsEmpty) throw new DomainException("Your cart is empty.");

        var order = new Order(customer, placedAt);
        foreach (var item in cart.Items)
        {
            var product = products.FirstOrDefault(p => p.Id == item.ProductId)
                ?? throw new DomainException("A product in your cart is no longer available.");
            order._lines.Add(new OrderLine(product.Id, item.Quantity, product.Price));
        }

        order.Total = order._lines.Sum(l => l.Subtotal);
        return order;
    }

    /// <summary>Back-office entry of an order that was taken outside the shop and has no lines.</summary>
    public static Order Record(CustomerDetails customer, decimal total, DateTime placedAt) =>
        new(customer, placedAt) { Total = Guard.Money(total, "Order total") };

    /// <summary>Corrects an order. The total can only be changed when the order has no lines to follow from.</summary>
    public void Revise(CustomerDetails customer, decimal total, DateTime placedAt)
    {
        var validated = customer.Validated();
        var newTotal = Guard.Money(total, "Order total");
        if (_lines.Count > 0 && newTotal != Total)
            throw new DomainException("The total of an order with products follows from its lines and cannot be changed.");

        Customer = validated;
        Total = newTotal;
        PlacedAt = placedAt;
    }
}

/// <summary>One product in an order, at the price of that moment.</summary>
public class OrderLine : Entity
{
    private OrderLine() { }

    internal OrderLine(int productId, int quantity, decimal price)
    {
        ProductId = productId;
        Quantity = quantity;
        Price = price;
    }

    public int ProductId { get; private set; }
    public int Quantity { get; private set; }
    public decimal Price { get; private set; }
    public decimal Subtotal => Price * Quantity;
}
