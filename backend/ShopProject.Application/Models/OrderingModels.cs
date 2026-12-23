using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using ShopProject.Application.Common;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;

namespace ShopProject.Application.Models;

public class OrderModel : IModel
{
    public int Id { get; set; }
    [Required, DisplayName("First name")] public string FirstName { get; set; } = "";
    [Required, DisplayName("Last name")] public string LastName { get; set; } = "";
    [Required, DisplayName("Address")] public string AddressLine1 { get; set; } = "";
    [DisplayName("Address line 2")] public string? AddressLine2 { get; set; }
    [Required, DisplayName("Zip code")] public string ZipCode { get; set; } = "";
    [Required] public string City { get; set; } = "";
    [Required, EmailAddress] public string Email { get; set; } = "";
    public string? State { get; set; }
    [DisplayName("Phone number")] public string? PhoneNumber { get; set; }
    [Required] public string Country { get; set; } = "";
    [DisplayName("Total")] public decimal OrderTotal { get; set; }
    [DisplayName("Placed at (UTC)")] public DateTime OrderPlaced { get; set; } = DateTime.UtcNow;

    /// <summary>At checkout: the total the customer saw. An order at any other price is refused.</summary>
    [ScaffoldColumn(false)] public decimal? ExpectedTotal { get; set; }

    /// <summary>What was left to pay after credit, if the customer saw it. An order with any other amount is refused.</summary>
    [ScaffoldColumn(false)] public decimal? ExpectedAmountDue { get; set; }

    /// <summary>At checkout: keep the address for the next order. Guests have nowhere to keep it.</summary>
    [ScaffoldColumn(false)] public bool SaveAddress { get; set; }

    /// <summary>Changes only through a step, so what a form sends here is ignored. The same goes for the next two.</summary>
    public OrderStatus Status { get; set; }
    public string? ReturnReason { get; set; }
    public IReadOnlyList<OrderStep> Steps { get; set; } = [];

    /// <summary>What was ordered. Null for an order without products.</summary>
    public OrderContentModel? Content { get; set; }
}

public sealed record OrderContentModel(
    IReadOnlyList<CartLineModel> Lines, IReadOnlyList<CartOfferModel> Offers, decimal DeliveryCost,
    DeliveryMethod Delivery, PaymentMethod Payment, decimal CreditUsed, decimal AmountDue);

public class OfferModel : IModel
{
    public int Id { get; set; }
    [Required] public string Title { get; set; } = "";
    [Required] public string Description { get; set; } = "";
    [Required, DisplayName("Starts at")] public DateTime StartDate { get; set; } = DateTime.Today;
    [Required, DisplayName("Ends at")] public DateTime EndDate { get; set; } = DateTime.Today.AddMonths(1);
    public bool Published { get; set; }
    public bool Deleted { get; set; }

    [EnumDataType(typeof(OfferType))]
    public OfferType Type { get; set; } = OfferType.ItemDiscount;
    [EnumDataType(typeof(DiscountKind))]
    public DiscountKind Discount { get; set; }
    [DisplayName("Percentage or amount")] public decimal Value { get; set; }

    /// <summary>For example "3: 5, 5: 10".</summary>
    [DisplayName("Steps")] public string? Tiers { get; set; }
    [DisplayName("Products to buy")] public int BuyQuantity { get; set; }
    [DisplayName("Products that get the discount")] public int GetQuantity { get; set; }
    [DisplayName("Only once per order")] public bool OncePerOrder { get; set; }

    [DisplayName("Products")] public List<int> RequiredProducts { get; set; } = [];
    [DisplayName("Categories")] public List<int> RequiredCategories { get; set; } = [];
    [DisplayName("Brands")] public List<int> RequiredBrands { get; set; } = [];
    [DisplayName("Tags")] public List<int> RequiredTags { get; set; } = [];
    [DisplayName("Products")] public List<int> RewardedProducts { get; set; } = [];
    [DisplayName("Categories")] public List<int> RewardedCategories { get; set; } = [];
    [DisplayName("Brands")] public List<int> RewardedBrands { get; set; } = [];
    [DisplayName("Tags")] public List<int> RewardedTags { get; set; } = [];

    [DisplayName("Minimum number of products")] public int MinQuantity { get; set; }
    [DisplayName("Minimum spend")] public decimal MinSpend { get; set; }
    [DisplayName("Way of delivery"), EnumDataType(typeof(DeliveryMethod))] public DeliveryMethod? Delivery { get; set; }

    [DisplayName("For"), EnumDataType(typeof(OfferAudience))] public OfferAudience Audience { get; set; }
    [DisplayName("Customer group")] public string? Group { get; set; }
    [DisplayName("Hours without a change")] public int IdleHours { get; set; }

    [DisplayName("Activated"), EnumDataType(typeof(OfferActivation))] public OfferActivation Activation { get; set; }
    [DisplayName("Coupon code")] public string? Code { get; set; }
    [DisplayName("Customers")] public List<int> CustomerIds { get; set; } = [];
    [DisplayName("Points it costs")] public int PointsCost { get; set; }
    [DisplayName("Payment method"), EnumDataType(typeof(PaymentMethod))] public PaymentMethod? Payment { get; set; }
    [DisplayName("Uses per customer")] public int? UsesPerCustomer { get; set; }
    [DisplayName("Uses in total")] public int? MaxUses { get; set; }

    /// <summary>What the offer does, in a few words.</summary>
    [DisplayName("Offer")] public string? Summary { get; set; }
}

/// <param name="Amount">What the customer saves or receives.</param>
public sealed record CartOfferModel(string Title, OfferEffect Effect, decimal Amount);

public sealed record CartGiftModel(int ProductId, string Title);

/// <param name="Applied">False if the cart does not meet the conditions, or another offer saves more.</param>
public sealed record CartCodeModel(string Code, bool Applied);

public sealed record DeliveryOptionModel(DeliveryMethod Method, decimal Cost);

/// <summary>An offer that the customer can pay for with points.</summary>
public sealed record PointsOfferModel(int OfferId, string Title, int Points, bool Chosen, bool Affordable);

/// <summary>A cart with its price. All amounts already include the offers, except the subtotal.</summary>
public record CartModel(IReadOnlyList<CartLineModel> Lines)
{
    public decimal Subtotal => Lines.Sum(l => l.Subtotal);
    public IReadOnlyList<CartOfferModel> Offers { get; init; } = [];
    public IReadOnlyList<CartGiftModel> Gifts { get; init; } = [];
    public IReadOnlyList<CartCodeModel> Codes { get; init; } = [];
    public decimal Delivery { get; init; }
    public decimal Total { get; init; }
    public decimal CreditUsed { get; init; }
    public decimal AmountDue => Total - CreditUsed;
    public decimal Cashback { get; init; }

    public DeliveryMethod DeliveryMethod { get; init; }
    public PaymentMethod Payment { get; init; }
    public bool UseCredit { get; init; }

    public IReadOnlyList<DeliveryOptionModel> DeliveryOptions { get; init; } = [];
    public IReadOnlyList<PointsOfferModel> PointsOffers { get; init; } = [];

    /// <summary>Null while the visitor is not signed in.</summary>
    public int? Points { get; init; }
    public decimal? Credit { get; init; }
}

public sealed record CartLineModel(int ProductId, string Title, decimal Price, int Quantity)
{
    public decimal Subtotal => Price * Quantity;

    /// <summary>In a cart: how many there are, if that is not enough.</summary>
    public int? Left { get; init; }
}
