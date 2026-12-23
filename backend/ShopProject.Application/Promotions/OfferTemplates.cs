namespace ShopProject.Application.Promotions;

/// <param name="Fields">Values of <see cref="Models.OfferModel"/> to start from.</param>
/// <param name="ToDo">What the owner still has to choose, if anything.</param>
public sealed record OfferTemplate(string Title, string Example, IReadOnlyDictionary<string, string> Fields, string? ToDo = null);

public sealed record OfferTemplateGroup(string Title, IReadOnlyList<OfferTemplate> Templates);

/// <summary>Every kind of offer by the name owners know it by, as a filled-in form.</summary>
public static class OfferTemplates
{
    private const string Reward = "Choose the products, categories, brands or tags that get the discount.";

    public static readonly IReadOnlyList<OfferTemplateGroup> Groups =
    [
        new("Products",
        [
            T("Percentage discount", "20% off a laptop", "Type=ItemDiscount Value=20", Reward),
            T("Fixed amount discount", "€100 off a laptop", "Type=ItemDiscount Discount=Amount Value=100", Reward),
            T("Fixed promotional price", "€799 instead of €999", "Type=ItemDiscount Discount=FixedPrice Value=799", Reward),
            T("Category discount", "15% off all monitors", "Type=ItemDiscount Value=15", "Choose the categories."),
            T("Brand discount", "10% off all products of a brand", "Type=ItemDiscount Value=10", "Choose the brands."),
            T("Clearance discount", "50% off discontinued products", "Type=ItemDiscount Value=50", "Give the products a tag such as \"Discontinued\" and choose that tag."),
            T("Flash sale", "30% off for 24 hours", "Type=ItemDiscount Value=30 Hours=24", Reward)
        ]),
        new("Quantity",
        [
            T("Buy one, get one free", "Buy 1, get 1 free", "Type=BuyXGetY Value=100 BuyQuantity=1 GetQuantity=1", Reward),
            T("Buy X, get Y free", "Buy 3, get 1 free", "Type=BuyXGetY Value=100 BuyQuantity=3 GetQuantity=1", Reward),
            T("Buy X, get Y cheaper", "Buy 2, get the third at 50% off", "Type=BuyXGetY Value=50 BuyQuantity=2 GetQuantity=1", Reward),
            T("Quantity discount", "Buy 5 or more, get 10% off", "Type=ItemDiscount Value=10 MinQuantity=5"),
            T("Tiered quantity discount", "3 items: 5%, 5 items: 10%", "Type=ItemDiscount Tiers=3:5,5:10"),
            T("Cheapest item free", "Buy 3 products, get the cheapest free", "Type=BuyXGetY Value=100 BuyQuantity=2 GetQuantity=1"),
            T("Cheapest item discount", "50% off the cheapest product", "Type=BuyXGetY Value=50 BuyQuantity=0 GetQuantity=1 OncePerOrder=true")
        ]),
        new("Bundles and combinations",
        [
            T("Fixed-price bundle", "Laptop, mouse and bag for €899", "Type=Bundle Discount=FixedPrice Value=899", "Choose the parts of the bundle."),
            T("Bundle percentage discount", "Laptop and monitor, 15% off both", "Type=Bundle Value=15", "Choose the parts of the bundle."),
            T("Bundle fixed discount", "Laptop and monitor, save €100", "Type=Bundle Discount=Amount Value=100", "Choose the parts of the bundle."),
            T("Cross-selling discount", "Buy a laptop, get 30% off accessories", "Type=CrossSell Value=30", "Choose what has to be bought and what becomes cheaper."),
            T("Gift with purchase", "Buy a smartphone, get free headphones", "Type=Gift", "Choose what has to be bought and the gift."),
            T("Mix and match", "Any 3 accessories for €50", "Type=MixAndMatch Discount=FixedPrice Value=50 BuyQuantity=3", "Choose which products can be combined.")
        ]),
        new("Whole cart",
        [
            T("Basket percentage discount", "10% off the entire basket", "Type=Basket Value=10"),
            T("Basket fixed discount", "€20 off the entire basket", "Type=Basket Discount=Amount Value=20"),
            T("Minimum spend discount", "Spend €200, save €20", "Type=Basket Discount=Amount Value=20 MinSpend=200"),
            T("Tiered spending discount", "Spend €100: 5%, €200: 10%", "Type=Basket Tiers=100:5,200:10"),
            T("Minimum item count", "Buy at least 5 products, get 10% off", "Type=Basket Value=10 MinQuantity=5"),
            T("Cashback", "Spend €500, receive €50", "Type=Cashback Discount=Amount Value=50 MinSpend=500")
        ]),
        new("Customers",
        [
            T("First order discount", "10% off the first purchase", "Type=Basket Value=10 Audience=FirstOrder"),
            T("Loyalty discount", "15% off for Gold members", "Type=Basket Value=15 Audience=CustomerGroup Group=Gold", "Put customers in the group under Customers."),
            T("Customer group discount", "20% off for B2B customers", "Type=Basket Value=20 Audience=CustomerGroup Group=B2B", "Put customers in the group under Customers."),
            T("Personalized discount", "A discount for one customer", "Type=Basket Value=10 Activation=AssignedCustomer", "Choose the customers."),
            T("Birthday discount", "€20 for the birthday", "Type=Basket Discount=Amount Value=20 Audience=Birthday"),
            T("Referral discount", "Refer a friend and receive €10", "Type=Referral Discount=Amount Value=10"),
            T("Abandoned basket discount", "Complete your purchase and save 5%", "Type=Basket Value=5 Audience=AbandonedCart IdleHours=24"),
            T("Returning customer discount", "10% off the next purchase", "Type=Basket Value=10 Audience=ReturningCustomer")
        ]),
        new("Delivery",
        [
            T("Free shipping", "Free delivery on all orders", "Type=Delivery Value=100"),
            T("Conditional free shipping", "Free delivery above €50", "Type=Delivery Value=100 MinSpend=50"),
            T("Fixed shipping discount", "€3 off shipping costs", "Type=Delivery Discount=Amount Value=3"),
            T("Percentage shipping discount", "50% off shipping", "Type=Delivery Value=50"),
            T("Free express shipping", "Free next-day delivery", "Type=Delivery Value=100 Delivery=Express")
        ]),
        new("Ways to activate an offer",
        [
            T("Automatic", "Applied to every cart by itself", "Type=Basket Value=10 Activation=Automatic"),
            T("Coupon code", "Customers enter WELCOME10", "Type=Basket Value=10 Activation=CouponCode Code=WELCOME10"),
            T("Unique voucher", "Single-use generated codes", "Type=Basket Value=10 Activation=Voucher", "Save the offer, then open it to generate the codes."),
            T("Customer assignment", "Assigned to specific accounts", "Type=Basket Value=10 Activation=AssignedCustomer", "Choose the customers."),
            T("Loyalty points", "€20 off for 500 points", "Type=Basket Discount=Amount Value=20 Activation=Points PointsCost=500"),
            T("Payment method", "2% off when paying by bank transfer", "Type=Basket Value=2 Activation=PaymentMethod Payment=BankTransfer")
        ])
    ];

    /// <summary>The values of the form by the name of the field, with those that every template has.</summary>
    /// <param name="now">In the time zone of the shop, like the dates of an offer.</param>
    public static Dictionary<string, string> Values(OfferTemplate template, DateTime now)
    {
        var values = new Dictionary<string, string>(template.Fields)
        {
            ["Title"] = template.Title, ["Description"] = template.Example, ["Published"] = "true"
        };
        if (values.Remove("Hours", out var hours))
        {
            values["StartDate"] = now.ToString("yyyy-MM-ddTHH:mm");
            values["EndDate"] = now.AddHours(int.Parse(hours)).ToString("yyyy-MM-ddTHH:mm");
        }
        return values;
    }

    private static OfferTemplate T(string title, string example, string fields, string? toDo = null) =>
        new(title, example, fields.Split(' ').Select(f => f.Split('=')).ToDictionary(f => f[0], f => f[1]), toDo);
}
