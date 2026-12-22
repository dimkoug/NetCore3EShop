using ShopProject.Domain.Ordering;

namespace ShopProject.Domain.Promotions;

/// <summary>What the offers need to know about a product.</summary>
/// <param name="CategoryIds">Its categories and all categories above them.</param>
public sealed record PricedProduct(
    int Id, decimal Price, int BrandId, IReadOnlySet<int> CategoryIds, IReadOnlySet<int> TagIds);

public sealed record PricedItem(PricedProduct Product, int Quantity);

public sealed record OfferUse(int OfferId, DateTime UsedAt);

/// <summary>What the offers need to know about a customer.</summary>
public sealed record CustomerFacts(int Id)
{
    public int OrderCount { get; init; }
    public IReadOnlyCollection<string> Groups { get; init; } = [];
    public DateOnly? Birthday { get; init; }
    public int Points { get; init; }
    public bool WasReferred { get; init; }
    public IReadOnlyCollection<OfferUse> Uses { get; init; } = [];
}

/// <summary>A cart and everything around it that decides which offers apply.</summary>
public sealed record PricingRequest(IReadOnlyCollection<PricedItem> Items, DateTime Now)
{
    /// <summary>Null while the visitor is not signed in.</summary>
    public CustomerFacts? Customer { get; init; }

    /// <summary>Entered coupon codes, in capitals.</summary>
    public IReadOnlyCollection<string> Codes { get; init; } = [];

    /// <summary>Offers for which an unused voucher was entered.</summary>
    public IReadOnlyCollection<int> VoucherOfferIds { get; init; } = [];

    /// <summary>Offers the customer wants to pay for with points.</summary>
    public IReadOnlyCollection<int> RedeemedOfferIds { get; init; } = [];

    public PaymentMethod Payment { get; init; }
    public DeliveryMethod Delivery { get; init; }
    public decimal DeliveryCost { get; init; }

    /// <summary>The longest time the cart was left alone.</summary>
    public TimeSpan CartPause { get; init; }
}

public enum OfferEffect { Price, Delivery, Gift, Cashback, Referral }

/// <param name="Amount">What the customer saves or receives; 0 for a gift.</param>
/// <param name="GiftProductId">Only for a gift.</param>
public sealed record AppliedOffer(int OfferId, string Title, OfferEffect Effect, decimal Amount, int? GiftProductId = null);

/// <summary>What a cart costs and why.</summary>
public sealed record Quote(decimal Subtotal, decimal DeliveryCost, IReadOnlyList<AppliedOffer> Offers, int PointsSpent)
{
    public decimal Discount => Sum(OfferEffect.Price);
    public decimal Goods => Subtotal - Discount;
    public decimal Delivery => DeliveryCost - Sum(OfferEffect.Delivery);
    public decimal Total => Goods + Delivery;
    public decimal Cashback => Sum(OfferEffect.Cashback);
    public decimal ReferralReward => Sum(OfferEffect.Referral);

    private decimal Sum(OfferEffect effect) => Offers.Where(o => o.Effect == effect).Sum(o => o.Amount);
}
