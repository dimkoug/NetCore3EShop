using System.Globalization;
using ShopProject.Domain.Common;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;

namespace ShopProject.Application.Promotions;

/// <summary>Offers in words.</summary>
public static class OfferText
{
    public static readonly IReadOnlyDictionary<OfferType, string> Types = new Dictionary<OfferType, string>
    {
        [OfferType.ItemDiscount] = "Discount on products",
        [OfferType.BuyXGetY] = "Buy some, get some free or cheaper",
        [OfferType.Bundle] = "Bundle: a discount when bought together",
        [OfferType.CrossSell] = "Buy one thing, get others cheaper",
        [OfferType.Gift] = "Free gift",
        [OfferType.MixAndMatch] = "Mix and match: any few for one price",
        [OfferType.Basket] = "Discount on the whole cart",
        [OfferType.Cashback] = "Cashback: credit for a later order",
        [OfferType.Delivery] = "Cheaper or free delivery",
        [OfferType.Referral] = "Reward for bringing in a new customer",
        [OfferType.SpecialPrices] = "Special price per product"
    };

    public static readonly IReadOnlyDictionary<DiscountKind, string> Discounts = new Dictionary<DiscountKind, string>
    {
        [DiscountKind.Percentage] = "Percentage off", [DiscountKind.Amount] = "Amount off", [DiscountKind.FixedPrice] = "New price"
    };

    public static readonly IReadOnlyDictionary<OfferActivation, string> Activations = new Dictionary<OfferActivation, string>
    {
        [OfferActivation.Automatic] = "Automatically", [OfferActivation.CouponCode] = "With a coupon code",
        [OfferActivation.Voucher] = "With a single-use voucher", [OfferActivation.AssignedCustomer] = "For selected customers",
        [OfferActivation.Points] = "By paying with points", [OfferActivation.PaymentMethod] = "By choosing a payment method"
    };

    public static readonly IReadOnlyDictionary<OfferAudience, string> Audiences = new Dictionary<OfferAudience, string>
    {
        [OfferAudience.Everyone] = "Everyone", [OfferAudience.FirstOrder] = "Customers without an order",
        [OfferAudience.ReturningCustomer] = "Customers who ordered before", [OfferAudience.CustomerGroup] = "A customer group",
        [OfferAudience.Birthday] = "Customers in the week of their birthday",
        [OfferAudience.AbandonedCart] = "Visitors who come back to an abandoned cart"
    };

    public static readonly IReadOnlyDictionary<DeliveryMethod, string> Deliveries = new Dictionary<DeliveryMethod, string>
    {
        [DeliveryMethod.Standard] = "Standard", [DeliveryMethod.Express] = "Next day"
    };

    public static readonly IReadOnlyDictionary<PaymentMethod, string> Payments = new Dictionary<PaymentMethod, string>
    {
        [PaymentMethod.BankTransfer] = "Bank transfer", [PaymentMethod.CashOnDelivery] = "Cash on delivery"
    };

    /// <summary>What the offer does, for lists. Products, brands and so on are only counted.</summary>
    public static string Describe(Offer offer)
    {
        var rule = offer.Rule;
        var discount = rule.Tiers.Count == 0 ? Discount(rule, rule.Value)
            : string.Join(", ", rule.Tiers.Select(t => $"from {(rule.Type == OfferType.Basket ? Money(t.From) : Number(t.From))}: {Discount(rule, t.Value)}"));
        var text = rule.Type switch
        {
            OfferType.SpecialPrices => $"Special prices for {offer.Lines.Count} products",
            OfferType.ItemDiscount => $"{discount} {Scope(rule.Rewarded)}",
            OfferType.BuyXGetY when rule.OncePerOrder => $"{discount} the cheapest of {Scope(rule.Rewarded)}",
            OfferType.BuyXGetY => $"Buy {rule.BuyQuantity}, get {rule.GetQuantity} {(rule.Value == 100 ? "free" : $"at {discount}")}, {Scope(rule.Rewarded)}",
            OfferType.Bundle => $"{discount} {rule.Required.Parts().Count()} parts together",
            OfferType.CrossSell => $"Buy one of {Scope(rule.Required)}, get {discount} {Scope(rule.Rewarded)}",
            OfferType.Gift => "Free gift",
            OfferType.MixAndMatch => $"Any {rule.BuyQuantity} of {Scope(rule.Rewarded)} for {Money(rule.Value)}",
            OfferType.Basket => $"{discount} the whole cart",
            OfferType.Cashback => $"{(rule.Discount == DiscountKind.Percentage ? $"{Number(rule.Value)}%" : Money(rule.Value))} cashback",
            OfferType.Delivery => rule is { Discount: DiscountKind.Percentage, Value: 100 } ? "Free delivery" : $"{discount} delivery",
            _ => $"{Money(rule.Value)} for the customer who brought in the new one"
        };
        if (rule.MinSpend > 0) text += $", from {Money(rule.MinSpend)}";
        if (rule.MinQuantity > 1) text += $", from {rule.MinQuantity} products";
        return text;
    }

    /// <summary>Steps as the owner types them, such as "3: 5, 5: 10".</summary>
    public static string Format(IReadOnlyList<OfferTier> tiers) =>
        string.Join(", ", tiers.Select(t => $"{Number(t.From)}: {Number(t.Value)}"));

    public static IReadOnlyList<OfferTier> ParseTiers(string? text) =>
    [
        .. (text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(step =>
            step.Split(':') is [var from, var value]
            && decimal.TryParse(from, NumberStyles.Number, CultureInfo.InvariantCulture, out var start)
            && decimal.TryParse(value.Trim().TrimEnd('%'), NumberStyles.Number, CultureInfo.InvariantCulture, out var amount)
                ? new OfferTier(start, amount)
                : throw new DomainException("Enter steps like this: 3: 5, 5: 10"))
    ];

    private static string Discount(OfferRule rule, decimal value) => rule.Discount switch
    {
        DiscountKind.Percentage => $"{Number(value)}% off",
        DiscountKind.Amount => $"{Money(value)} off",
        _ => $"{Money(value)} for"
    };

    private static string Scope(OfferScope scope)
    {
        if (scope.IsEmpty()) return "all products";
        return string.Join(" + ", new[]
        {
            Count(scope.Products, "product", "products"), Count(scope.Categories, "category", "categories"),
            Count(scope.Brands, "brand", "brands"), Count(scope.Tags, "tag", "tags")
        }.OfType<string>());

        static string? Count(IReadOnlyList<int> ids, string one, string many) =>
            ids.Count == 0 ? null : $"{ids.Count} {(ids.Count == 1 ? one : many)}";
    }

    private static string Money(decimal amount) => $"€{Number(amount)}";
    private static string Number(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
