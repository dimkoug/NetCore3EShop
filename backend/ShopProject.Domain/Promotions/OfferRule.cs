using ShopProject.Domain.Common;
using ShopProject.Domain.Ordering;

namespace ShopProject.Domain.Promotions;

/// <summary>What an offer does. Everything else about it is a condition or a setting that combines with any type.</summary>
public enum OfferType
{
    /// <summary>Its own price for each product, see <see cref="Offer.Lines"/>.</summary>
    SpecialPrices,
    /// <summary>A discount on every matching product, optionally from a quantity on or in steps.</summary>
    ItemDiscount,
    /// <summary>Of every group of matching products, the cheapest are free or cheaper.</summary>
    BuyXGetY,
    /// <summary>A discount on a set of products that are bought together.</summary>
    Bundle,
    /// <summary>One product makes others cheaper.</summary>
    CrossSell,
    /// <summary>A product for free.</summary>
    Gift,
    /// <summary>Any few of the matching products for one price.</summary>
    MixAndMatch,
    /// <summary>A discount on the whole cart, optionally in steps by amount.</summary>
    Basket,
    /// <summary>Credit for a later order.</summary>
    Cashback,
    /// <summary>Cheaper or free delivery.</summary>
    Delivery,
    /// <summary>Credit for the customer who brought in this new one.</summary>
    Referral
}

public enum DiscountKind { Percentage, Amount, FixedPrice }

public enum OfferActivation { Automatic, CouponCode, Voucher, AssignedCustomer, Points, PaymentMethod }

public enum OfferAudience { Everyone, FirstOrder, ReturningCustomer, CustomerGroup, Birthday, AbandonedCart }

/// <summary>From this quantity or amount on, this discount applies.</summary>
public sealed record OfferTier(decimal From, decimal Value);

/// <summary>A choice of products. A product belongs to it if any of the lists names it, its category, brand or tag.</summary>
public sealed record OfferScope
{
    public IReadOnlyList<int> Products { get; init; } = [];

    /// <summary>Includes the products of all categories below.</summary>
    public IReadOnlyList<int> Categories { get; init; } = [];
    public IReadOnlyList<int> Brands { get; init; } = [];
    public IReadOnlyList<int> Tags { get; init; } = [];

    public bool IsEmpty() => Products.Count + Categories.Count + Brands.Count + Tags.Count == 0;

    public bool Contains(PricedProduct product) =>
        Products.Contains(product.Id) || Brands.Contains(product.BrandId)
        || Categories.Any(product.CategoryIds.Contains) || Tags.Any(product.TagIds.Contains);

    /// <summary>Every entry on its own, the most specific first: the parts of a bundle.</summary>
    public IEnumerable<OfferScope> Parts() =>
    [
        .. Products.Select(id => new OfferScope { Products = [id] }), .. Tags.Select(id => new OfferScope { Tags = [id] }),
        .. Categories.Select(id => new OfferScope { Categories = [id] }), .. Brands.Select(id => new OfferScope { Brands = [id] })
    ];
}

/// <summary>What an offer gives, for what, to whom and how it is activated.</summary>
public sealed record OfferRule
{
    public OfferType Type { get; init; }

    public DiscountKind Discount { get; init; }
    public decimal Value { get; init; }

    /// <summary>Replace <see cref="Value"/>: by quantity for products, by amount for the whole cart.</summary>
    public IReadOnlyList<OfferTier> Tiers { get; init; } = [];

    public int BuyQuantity { get; init; }
    public int GetQuantity { get; init; }

    /// <summary>Do not repeat for every further group of products.</summary>
    public bool OncePerOrder { get; init; }

    /// <summary>What has to be in the cart.</summary>
    public OfferScope Required { get; init; } = new();

    /// <summary>What becomes cheaper, or the gift. Empty means every product.</summary>
    public OfferScope Rewarded { get; init; } = new();

    public int MinQuantity { get; init; }
    public decimal MinSpend { get; init; }

    /// <summary>Limits a delivery offer to one way of delivery.</summary>
    public DeliveryMethod? Delivery { get; init; }

    public OfferAudience Audience { get; init; }
    public string? Group { get; init; }

    /// <summary>After how many hours without a change a cart counts as abandoned.</summary>
    public int IdleHours { get; init; }

    public OfferActivation Activation { get; init; }
    public IReadOnlyList<int> CustomerIds { get; init; } = [];
    public int PointsCost { get; init; }
    public PaymentMethod? Payment { get; init; }
    public int? UsesPerCustomer { get; init; }

    internal OfferRule Validated()
    {
        ValidateDiscount();
        ValidateType();
        ValidateConditions();
        return this with { Group = Group?.Trim(), Tiers = [.. Tiers.OrderBy(t => t.From)] };
    }

    /// <summary>The value for a quantity or amount, or null if it does not reach the first step.</summary>
    internal decimal? ValueFor(decimal reached) =>
        Tiers.Count == 0 ? Value : Tiers.Where(t => t.From <= reached).MaxBy(t => t.From)?.Value;

    /// <summary>What the discount takes off an amount, at most all of it.</summary>
    internal decimal Off(decimal amount, decimal value) => Discount switch
    {
        DiscountKind.Percentage => Math.Round(amount * value / 100, 2, MidpointRounding.AwayFromZero),
        DiscountKind.Amount => Math.Min(value, amount),
        _ => Math.Max(amount - value, 0)
    };

    private void ValidateDiscount()
    {
        if (Type is OfferType.SpecialPrices or OfferType.Gift) return;

        Require(Tiers.All(t => t.From > 0), "A step has to start above 0.");
        Require(Tiers.DistinctBy(t => t.From).Count() == Tiers.Count, "Two steps start at the same point.");
        foreach (var value in Tiers.Count > 0 ? Tiers.Select(t => t.Value) : [Value])
            Require(Discount switch
            {
                DiscountKind.Percentage => value is > 0 and <= 100,
                DiscountKind.Amount => value > 0,
                _ => value >= 0
            }, Discount == DiscountKind.Percentage ? "The percentage has to be between 0 and 100." : "The amount is missing.");
    }

    private void ValidateType()
    {
        switch (Type)
        {
            case OfferType.BuyXGetY:
                Require(Discount == DiscountKind.Percentage, "Enter the discount as a percentage; 100 makes the product free.");
                Require(GetQuantity > 0, "Enter how many products get the discount.");
                Require(BuyQuantity > 0 || (OncePerOrder && BuyQuantity == 0), "Enter how many products have to be bought.");
                break;
            case OfferType.Bundle:
                Require(Required.Parts().Count() > 1, "A bundle needs at least two parts.");
                break;
            case OfferType.CrossSell:
                Require(!Required.IsEmpty(), "Select what has to be bought.");
                Require(!Rewarded.IsEmpty(), "Select what becomes cheaper.");
                break;
            case OfferType.Gift:
                Require(Rewarded.Products.Count > 0, "Select the gift.");
                break;
            case OfferType.MixAndMatch:
                Require(Discount == DiscountKind.FixedPrice, "Enter one price for all products together.");
                Require(BuyQuantity > 1, "Enter how many products can be combined.");
                break;
            case OfferType.Basket or OfferType.Cashback:
                Require(Discount != DiscountKind.FixedPrice, "Choose a percentage or an amount.");
                break;
            case OfferType.Referral:
                Require(Discount == DiscountKind.Amount && Tiers.Count == 0, "Enter the reward as an amount.");
                break;
        }
    }

    private void ValidateConditions()
    {
        Require(MinSpend >= 0 && MinQuantity >= 0, "A minimum cannot be negative.");
        Require(UsesPerCustomer is null or > 0, "The number of uses has to be above 0.");
        Require(Activation != OfferActivation.AssignedCustomer || CustomerIds.Count > 0, "Select the customers.");
        Require(Activation != OfferActivation.Points || PointsCost > 0, "Enter how many points the offer costs.");
        Require(Activation != OfferActivation.PaymentMethod || Payment is not null, "Select the payment method.");
        Require(Audience != OfferAudience.CustomerGroup || !string.IsNullOrWhiteSpace(Group), "Enter the customer group.");
        Require(Audience != OfferAudience.AbandonedCart || IdleHours > 0, "Enter after how many hours a cart is abandoned.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new DomainException(message);
    }
}
