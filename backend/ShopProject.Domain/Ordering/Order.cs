using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;
using ShopProject.Domain.Promotions;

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
    /// <summary>The time that customers in the European Union have for a purchase from a distance.</summary>
    private static readonly TimeSpan ReturnTime = TimeSpan.FromDays(14);

    private readonly List<OrderLine> _lines = [];
    private readonly List<OrderOffer> _offers = [];

    private Order() { }

    private Order(CustomerDetails customer, DateTime placedAt)
    {
        Customer = customer.Validated();
        PlacedAt = placedAt;
    }

    public CustomerDetails Customer { get; private set; } = null!;

    /// <summary>UTC.</summary>
    public DateTime PlacedAt { get; private set; }

    /// <summary>Products after discounts, plus delivery.</summary>
    public decimal Total { get; private set; }
    public IReadOnlyCollection<OrderLine> Lines => _lines;

    /// <summary>Every offer that was used, with its title of that moment.</summary>
    public IReadOnlyCollection<OrderOffer> Offers => _offers;

    /// <summary>What delivery costs after offers. Included in the total.</summary>
    public decimal DeliveryCost { get; private set; }
    public DeliveryMethod Delivery { get; private set; }
    public PaymentMethod Payment { get; private set; }

    /// <summary>The part of the total that was paid with credit.</summary>
    public decimal CreditUsed { get; private set; }
    public decimal AmountDue => Total - CreditUsed;

    /// <summary>What the products cost after discounts, without delivery. This is what earns points.</summary>
    public decimal Goods => Total - DeliveryCost;
    public decimal Cashback => Sum(OfferEffect.Cashback);

    /// <summary>What the friend who brought in this customer received.</summary>
    public decimal ReferralReward => Sum(OfferEffect.Referral);
    public int PointsSpent { get; private set; }

    /// <summary>The vouchers that this order used up.</summary>
    public List<string> VoucherCodes { get; private set; } = [];

    /// <summary>The account that ordered. Null for back-office orders.</summary>
    public int? CustomerId { get; private set; }

    public OrderStatus Status { get; private set; }

    /// <summary>UTC. The time to return it starts here.</summary>
    public DateTime? DeliveredAt { get; private set; }

    /// <summary>What the customer wrote when asking to return it.</summary>
    public string? ReturnReason { get; private set; }

    /// <summary>Whether points, credit, vouchers and offers were already given back.</summary>
    public bool IsUndone => Status is OrderStatus.Cancelled or OrderStatus.Returned;

    /// <summary>What the owner can do now.</summary>
    public IReadOnlyList<OrderStep> Steps => Status switch
    {
        OrderStatus.Received => [OrderStep.Send, OrderStep.Cancel],
        OrderStatus.Sent => [OrderStep.Deliver],
        OrderStatus.ReturnRequested => [OrderStep.AcceptReturn, OrderStep.RefuseReturn],
        _ => []
    };

    /// <summary>For the customer: until it is on its way.</summary>
    public bool CanCancel => Status == OrderStatus.Received;

    public void Take(OrderStep step, DateTime now)
    {
        if (!Steps.Contains(step)) throw new DomainException("This is no longer possible. Look at the order again.");
        if (step == OrderStep.Deliver) DeliveredAt = now;
        Status = step switch
        {
            OrderStep.Send => OrderStatus.Sent,
            OrderStep.Deliver => OrderStatus.Delivered,
            OrderStep.Cancel => OrderStatus.Cancelled,
            OrderStep.AcceptReturn => OrderStatus.Returned,
            _ => DeliveredAt is null ? OrderStatus.Sent : OrderStatus.Delivered
        };
    }

    /// <summary>Also before the owner noted the delivery, which can take a while.</summary>
    public bool CanReturn(DateTime now) =>
        Status == OrderStatus.Sent || Status == OrderStatus.Delivered && now <= DeliveredAt + ReturnTime;

    public void RequestReturn(string? reason, DateTime now)
    {
        if (!CanReturn(now)) throw new DomainException($"This order cannot be returned. You can ask for it until {ReturnTime.Days} days after delivery.");
        ReturnReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        Status = OrderStatus.ReturnRequested;
    }

    private decimal Sum(OfferEffect effect) => _offers.Where(o => o.Effect == effect).Sum(o => o.Amount);

    /// <summary>Turns a cart into an order, fixing each line at the product's current price, and takes the goods from the stock.</summary>
    /// <param name="products">The products of the cart and any gifts.</param>
    /// <param name="quote">The price with offers and delivery; without it the lines are simply added up.</param>
    public static Order Place(
        CustomerDetails customer, ShoppingCart cart, IReadOnlyCollection<Product> products, DateTime placedAt,
        Quote? quote = null, decimal creditUsed = 0, int? customerId = null, IEnumerable<string>? voucherCodes = null)
    {
        if (cart.IsEmpty) throw new DomainException("Your cart is empty.");

        var order = new Order(customer, placedAt) { Delivery = cart.Delivery, Payment = cart.Payment, CustomerId = customerId };
        foreach (var item in cart.Items)
        {
            var product = Find(item.ProductId);
            if (product is not { Published: true, Deleted: false })
                throw new DomainException(
                    $"\"{product.Title}\" is no longer available. Remove it from your cart to order the rest.");
            product.TakeFromStock(item.Quantity);
            order._lines.Add(new OrderLine(product, item.Quantity, product.Price));
        }

        order.Total = order._lines.Sum(l => l.Subtotal);
        if (quote is null) return order;

        foreach (var offer in quote.Offers)
        {
            order._offers.Add(new OrderOffer(offer));
            if (offer.GiftProductId is not { } gift) continue;
            Find(gift).TakeFromStock(1);
            order._lines.Add(new OrderLine(Find(gift), 1, 0));
        }

        order.DeliveryCost = quote.Delivery;
        order.Total = quote.Total;
        order.CreditUsed = creditUsed;
        order.PointsSpent = quote.PointsSpent;
        order.VoucherCodes = [.. voucherCodes ?? []];
        return order;

        Product Find(int id) => products.FirstOrDefault(p => p.Id == id)
            ?? throw new DomainException("A product in your cart is no longer available.");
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

    internal OrderLine(Product product, int quantity, decimal price)
    {
        ProductId = product.Id;
        Title = product.Title;
        Quantity = quantity;
        Price = price;
    }

    public int ProductId { get; private set; }
    public string Title { get; private set; } = "";
    public int Quantity { get; private set; }
    public decimal Price { get; private set; }
    public decimal Subtotal => Price * Quantity;
}

/// <summary>An offer that was used in an order.</summary>
public class OrderOffer : Entity
{
    private OrderOffer() { }

    internal OrderOffer(AppliedOffer offer)
    {
        OfferId = offer.OfferId;
        Title = offer.Title;
        Effect = offer.Effect;
        Amount = offer.Amount;
    }

    /// <summary>Null once the offer has been deleted.</summary>
    public int? OfferId { get; private set; }
    public string Title { get; private set; } = "";
    public OfferEffect Effect { get; private set; }
    public decimal Amount { get; private set; }
}
