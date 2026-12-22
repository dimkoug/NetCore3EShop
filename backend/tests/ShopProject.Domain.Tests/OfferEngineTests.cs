using ShopProject.Domain.Common;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;

namespace ShopProject.Domain.Tests;

/// <summary>One test for every kind of offer the shop supports, followed by how offers combine.</summary>
public class OfferEngineTests
{
    private const int Computers = 1, Laptops = 10, Accessories = 11, Monitors = 12, Phones = 13;
    private const int Lenovo = 100, Other = 101, Discontinued = 900;

    private static readonly DateTime Now = new(2026, 6, 15, 12, 0, 0);

    private static readonly PricedProduct
        Laptop = Product(1, 1000m, Lenovo, [Laptops, Computers]), Mouse = Product(2, 20m, Other, [Accessories]),
        Bag = Product(3, 50m, Other, [Accessories]), Monitor = Product(4, 300m, Other, [Monitors, Computers]),
        Phone = Product(5, 600m, Other, [Phones]), Headphones = Product(6, 80m, Other, [Accessories]),
        OldPhone = Product(7, 200m, Other, [Phones], [Discontinued]);

    private static PricedProduct Product(int id, decimal price, int brand, int[] categories, params int[] tags) =>
        new(id, price, brand, categories.ToHashSet(), tags.ToHashSet());

    private static OfferScope Only(params PricedProduct[] products) => new() { Products = [.. products.Select(p => p.Id)] };
    private static OfferScope Category(params int[] ids) => new() { Categories = ids };

    private static int _nextId = 1;

    private static Offer Offer(OfferRule rule, string? code = null, int? maxUses = null, DateTime? start = null, DateTime? end = null) =>
        new Offer(new OfferDetails("Offer", "-", start ?? Now.AddDays(-1), end ?? Now.AddDays(1), true, false, rule, code, maxUses))
            .WithId(_nextId++);

    private static PricingRequest Cart(params PricedProduct[] products) =>
        new([.. products.GroupBy(p => p).Select(g => new PricedItem(g.Key, g.Count()))], Now);

    private static OfferRule Percent(OfferType type, decimal value) => new() { Type = type, Discount = DiscountKind.Percentage, Value = value };
    private static OfferRule Amount(OfferType type, decimal value) => new() { Type = type, Discount = DiscountKind.Amount, Value = value };
    private static OfferRule Fixed(OfferType type, decimal value) => new() { Type = type, Discount = DiscountKind.FixedPrice, Value = value };

    private static void Saves(decimal expected, PricingRequest cart, params Offer[] offers) =>
        Assert.Equal(expected, OfferEngine.Price(cart, offers).Discount);

    // 1. Product-level offers

    [Fact]
    public void Percentage_discount() =>
        Saves(200m, Cart(Laptop, Mouse), Offer(Percent(OfferType.ItemDiscount, 20) with { Rewarded = Only(Laptop) }));

    [Fact]
    public void Fixed_amount_discount() =>
        Saves(200m, Cart(Laptop, Laptop), Offer(Amount(OfferType.ItemDiscount, 100) with { Rewarded = Only(Laptop) }));

    [Fact]
    public void Fixed_promotional_price() =>
        Saves(201m, Cart(Laptop), Offer(Fixed(OfferType.ItemDiscount, 799) with { Rewarded = Only(Laptop) }));

    [Fact]
    public void Special_prices_per_product()
    {
        var offer = Offer(new OfferRule());
        offer.SetPrice(Laptop.Id, 900m);
        offer.SetPrice(Mouse.Id, 25m); // dearer than normal, so ignored

        Saves(100m, Cart(Laptop, Mouse), offer);
    }

    [Fact]
    public void Category_discount() =>
        Saves(45m, Cart(Monitor, Laptop), Offer(Percent(OfferType.ItemDiscount, 15) with { Rewarded = Category(Monitors) }));

    [Fact]
    public void Category_discount_includes_the_categories_below() =>
        Saves(130m, Cart(Monitor, Laptop, Phone), Offer(Percent(OfferType.ItemDiscount, 10) with { Rewarded = Category(Computers) }));

    [Fact]
    public void Brand_discount() =>
        Saves(100m, Cart(Laptop, Monitor), Offer(Percent(OfferType.ItemDiscount, 10) with { Rewarded = new() { Brands = [Lenovo] } }));

    [Fact]
    public void Clearance_discount() =>
        Saves(100m, Cart(OldPhone, Phone), Offer(Percent(OfferType.ItemDiscount, 50) with { Rewarded = new() { Tags = [Discontinued] } }));

    [Fact]
    public void Flash_sale_ends_after_24_hours()
    {
        var sale = Offer(Percent(OfferType.ItemDiscount, 30), start: Now, end: Now.AddHours(24));

        Saves(300m, Cart(Laptop), sale);
        Saves(300m, Cart(Laptop) with { Now = Now.AddHours(24) }, sale);
        Saves(0m, Cart(Laptop) with { Now = Now.AddHours(24).AddSeconds(1) }, sale);
        Saves(0m, Cart(Laptop) with { Now = Now.AddSeconds(-1) }, sale);
    }

    // 2. Quantity-based offers

    private static OfferRule BuyGet(int buy, int get, decimal percent = 100) =>
        Percent(OfferType.BuyXGetY, percent) with { BuyQuantity = buy, GetQuantity = get };

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 20)]
    [InlineData(3, 20)]
    [InlineData(4, 40)]
    public void Buy_one_get_one_free(int quantity, decimal saving) =>
        Saves(saving, Cart([.. Enumerable.Repeat(Mouse, quantity)]), Offer(BuyGet(1, 1) with { Rewarded = Only(Mouse) }));

    [Fact]
    public void Buy_three_get_one_free() =>
        Saves(20m, Cart(Mouse, Mouse, Mouse, Mouse, Mouse), Offer(BuyGet(3, 1) with { Rewarded = Only(Mouse) }));

    [Fact]
    public void Buy_two_get_the_third_at_half_price() =>
        Saves(10m, Cart(Mouse, Mouse, Mouse), Offer(BuyGet(2, 1, 50) with { Rewarded = Only(Mouse) }));

    [Theory]
    [InlineData(4, 0)]
    [InlineData(5, 10)]
    public void Quantity_discount(int quantity, decimal saving) =>
        Saves(saving, Cart([.. Enumerable.Repeat(Mouse, quantity)]), Offer(Percent(OfferType.ItemDiscount, 10) with { MinQuantity = 5 }));

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 3)]
    [InlineData(5, 10)]
    public void Tiered_quantity_discount(int quantity, decimal saving) =>
        Saves(saving, Cart([.. Enumerable.Repeat(Mouse, quantity)]),
            Offer(new OfferRule { Type = OfferType.ItemDiscount, Tiers = [new(3, 5), new(5, 10)] }));

    [Fact]
    public void Cheapest_of_three_is_free() =>
        Saves(20m, Cart(Mouse, Bag, Headphones), Offer(BuyGet(2, 1)));

    [Fact]
    public void Half_price_for_the_cheapest_product_only() =>
        Saves(10m, Cart(Mouse, Bag, Headphones, Phone), Offer(BuyGet(0, 1, 50) with { OncePerOrder = true }));

    // 3. Bundle and combination offers

    [Fact]
    public void Fixed_price_bundle() =>
        Saves(171m, Cart(Laptop, Mouse, Bag, Phone), Offer(Fixed(OfferType.Bundle, 899) with { Required = Only(Laptop, Mouse, Bag) }));

    [Fact]
    public void Bundle_percentage_discount_repeats_for_every_complete_set() =>
        Saves(390m, Cart(Laptop, Laptop, Laptop, Monitor, Monitor), Offer(Percent(OfferType.Bundle, 15) with { Required = Category(Laptops, Monitors) }));

    [Fact]
    public void Bundle_fixed_discount()
    {
        var bundle = Offer(Amount(OfferType.Bundle, 100) with { Required = Only(Laptop, Monitor) });

        Saves(100m, Cart(Laptop, Monitor), bundle);
        Saves(0m, Cart(Laptop, Laptop), bundle);
    }

    [Fact]
    public void Cross_selling_discount()
    {
        var offer = Offer(Percent(OfferType.CrossSell, 30) with { Required = Category(Laptops), Rewarded = Category(Accessories) });

        Saves(21m, Cart(Laptop, Mouse, Bag), offer);
        Saves(0m, Cart(Mouse, Bag), offer);
    }

    [Fact]
    public void Gift_with_purchase()
    {
        var offer = Offer(new OfferRule { Type = OfferType.Gift, Required = Category(Phones), Rewarded = Only(Headphones) });

        var gift = Assert.Single(OfferEngine.Price(Cart(Phone), [offer]).Offers);
        Assert.Equal((OfferEffect.Gift, 0m, Headphones.Id), (gift.Effect, gift.Amount, gift.GiftProductId));
        Assert.Empty(OfferEngine.Price(Cart(Laptop), [offer]).Offers);
    }

    [Fact]
    public void Mix_and_match() =>
        Saves(100m, Cart(Mouse, Bag, Headphones, Laptop),
            Offer(Fixed(OfferType.MixAndMatch, 50) with { BuyQuantity = 3, Rewarded = Category(Accessories) }));

    // 4. Basket-level offers

    [Fact]
    public void Basket_percentage_discount() => Saves(102m, Cart(Laptop, Mouse), Offer(Percent(OfferType.Basket, 10)));

    [Fact]
    public void Basket_fixed_discount_never_exceeds_the_basket()
    {
        Saves(20m, Cart(Laptop), Offer(Amount(OfferType.Basket, 20)));
        Saves(20m, Cart(Mouse), Offer(Amount(OfferType.Basket, 50)));
    }

    [Fact]
    public void Minimum_spend_discount()
    {
        var offer = Offer(Amount(OfferType.Basket, 20) with { MinSpend = 200 });

        Saves(20m, Cart(OldPhone), offer);
        Saves(0m, Cart(Headphones, Bag), offer);
    }

    [Fact]
    public void Tiered_spending_discount()
    {
        var offer = Offer(new OfferRule { Type = OfferType.Basket, Tiers = [new(100, 5), new(200, 10)] });

        Saves(0m, Cart(Headphones), offer);
        Saves(6.50m, Cart(Headphones, Bag), offer);
        Saves(20m, Cart(OldPhone), offer);
    }

    [Fact]
    public void Minimum_item_count()
    {
        var offer = Offer(Percent(OfferType.Basket, 10) with { MinQuantity = 5 });

        Saves(10m, Cart(Mouse, Mouse, Mouse, Mouse, Mouse), offer);
        Saves(0m, Cart(Mouse, Mouse, Mouse, Mouse), offer);
    }

    [Fact]
    public void Cashback_does_not_change_the_price_and_needs_an_account()
    {
        var offer = Offer(Amount(OfferType.Cashback, 50) with { MinSpend = 500 });

        var quote = OfferEngine.Price(Cart(Phone) with { Customer = new(1) }, [offer]);
        Assert.Equal((600m, 50m), (quote.Total, quote.Cashback));
        Assert.Equal(0m, OfferEngine.Price(Cart(Phone), [offer]).Cashback);
        Assert.Equal(0m, OfferEngine.Price(Cart(OldPhone) with { Customer = new(1) }, [offer]).Cashback);
    }

    // 5. Customer-based offers

    private static OfferRule For(OfferAudience audience, decimal percent = 10) => Percent(OfferType.Basket, percent) with { Audience = audience };

    [Fact]
    public void First_order_discount()
    {
        var offer = Offer(For(OfferAudience.FirstOrder));

        Saves(100m, Cart(Laptop) with { Customer = new(1) }, offer);
        Saves(0m, Cart(Laptop) with { Customer = new(1) { OrderCount = 1 } }, offer);
        Saves(0m, Cart(Laptop), offer);
    }

    [Theory]
    [InlineData("Gold", 150)]
    [InlineData("B2B", 0)]
    public void Loyalty_and_customer_group_discount(string group, decimal saving) =>
        Saves(saving, Cart(Laptop) with { Customer = new(1) { Groups = [group] } },
            Offer(For(OfferAudience.CustomerGroup, 15) with { Group = "gold" }));

    [Fact]
    public void Personalized_discount()
    {
        var offer = Offer(Percent(OfferType.Basket, 10) with { Activation = OfferActivation.AssignedCustomer, CustomerIds = [7] });

        Saves(100m, Cart(Laptop) with { Customer = new(7) }, offer);
        Saves(0m, Cart(Laptop) with { Customer = new(8) }, offer);
    }

    [Theory]
    [InlineData("1990-06-15", true)]
    [InlineData("1990-06-09", true)]  // the week that starts on the birthday
    [InlineData("1990-06-08", false)]
    [InlineData("1990-06-16", false)]
    public void Birthday_discount(string birthday, bool applies) =>
        Saves(applies ? 20m : 0m, Cart(Laptop) with { Customer = new(1) { Birthday = DateOnly.Parse(birthday) } },
            Offer(Amount(OfferType.Basket, 20) with { Audience = OfferAudience.Birthday }));

    [Fact]
    public void Birthday_week_can_cross_new_year() =>
        Saves(20m, Cart(Laptop) with { Now = new(2027, 1, 2), Customer = new(1) { Birthday = new(1990, 12, 30) } },
            Offer(Amount(OfferType.Basket, 20) with { Audience = OfferAudience.Birthday }, start: new(2026, 1, 1), end: new(2028, 1, 1)));

    [Fact]
    public void Birthday_discount_can_be_used_once_a_year()
    {
        var offer = Offer(Amount(OfferType.Basket, 20) with { Audience = OfferAudience.Birthday });
        CustomerFacts UsedOn(DateTime date) => new(1) { Birthday = new(1990, 6, 15), Uses = [new(offer.Id, date)] };

        Saves(0m, Cart(Laptop) with { Customer = UsedOn(Now.AddHours(-1)) }, offer);
        Saves(20m, Cart(Laptop) with { Customer = UsedOn(Now.AddYears(-1)) }, offer);
    }

    [Fact]
    public void Referral_reward_comes_with_the_first_order_of_a_referred_customer()
    {
        var offer = Offer(Amount(OfferType.Referral, 10));
        decimal Reward(CustomerFacts? customer) => OfferEngine.Price(Cart(Laptop) with { Customer = customer }, [offer]).ReferralReward;

        Assert.Equal(10m, Reward(new(1) { WasReferred = true }));
        Assert.Equal(0m, Reward(new(1) { WasReferred = true, OrderCount = 1 }));
        Assert.Equal(0m, Reward(new(1)));
    }

    [Theory]
    [InlineData(23, 0)]
    [InlineData(24, 50)]
    public void Abandoned_basket_discount(int hours, decimal saving) =>
        Saves(saving, Cart(Laptop) with { CartPause = TimeSpan.FromHours(hours) },
            Offer(For(OfferAudience.AbandonedCart, 5) with { IdleHours = 24 }));

    [Fact]
    public void Returning_customer_discount()
    {
        var offer = Offer(For(OfferAudience.ReturningCustomer));

        Saves(100m, Cart(Laptop) with { Customer = new(1) { OrderCount = 1 } }, offer);
        Saves(0m, Cart(Laptop) with { Customer = new(1) }, offer);
    }

    // 6. Shipping offers

    private static void DeliveryCosts(decimal expected, PricingRequest cart, OfferRule rule) =>
        Assert.Equal(expected, OfferEngine.Price(cart, [Offer(rule)]).Delivery);

    [Fact]
    public void Free_shipping() => DeliveryCosts(0m, Cart(Mouse) with { DeliveryCost = 5 }, Percent(OfferType.Delivery, 100));

    [Fact]
    public void Conditional_free_shipping()
    {
        DeliveryCosts(0m, Cart(Bag) with { DeliveryCost = 5 }, Percent(OfferType.Delivery, 100) with { MinSpend = 50 });
        DeliveryCosts(5m, Cart(Mouse) with { DeliveryCost = 5 }, Percent(OfferType.Delivery, 100) with { MinSpend = 50 });
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(2, 0)]
    public void Fixed_shipping_discount(decimal cost, decimal expected) =>
        DeliveryCosts(expected, Cart(Mouse) with { DeliveryCost = cost }, Amount(OfferType.Delivery, 3));

    [Fact]
    public void Percentage_shipping_discount() => DeliveryCosts(2.5m, Cart(Mouse) with { DeliveryCost = 5 }, Percent(OfferType.Delivery, 50));

    [Fact]
    public void Free_express_shipping()
    {
        var rule = Percent(OfferType.Delivery, 100) with { Delivery = DeliveryMethod.Express };

        DeliveryCosts(0m, Cart(Mouse) with { DeliveryCost = 10, Delivery = DeliveryMethod.Express }, rule);
        DeliveryCosts(5m, Cart(Mouse) with { DeliveryCost = 5, Delivery = DeliveryMethod.Standard }, rule);
    }

    // 7. Activation

    [Fact]
    public void Coupon_code()
    {
        var offer = Offer(Percent(OfferType.Basket, 10) with { Activation = OfferActivation.CouponCode }, code: " welcome10 ");

        Saves(100m, Cart(Laptop) with { Codes = ["WELCOME10"] }, offer);
        Saves(0m, Cart(Laptop) with { Codes = ["WELCOME"] }, offer);
        Saves(0m, Cart(Laptop), offer);
    }

    [Fact]
    public void Unique_voucher()
    {
        var offer = Offer(Percent(OfferType.Basket, 10) with { Activation = OfferActivation.Voucher });

        Saves(100m, Cart(Laptop) with { VoucherOfferIds = [offer.Id] }, offer);
        Saves(0m, Cart(Laptop), offer);
    }

    [Fact]
    public void Loyalty_points()
    {
        var offer = Offer(Amount(OfferType.Basket, 20) with { Activation = OfferActivation.Points, PointsCost = 500 });
        var cart = Cart(Laptop) with { RedeemedOfferIds = [offer.Id] };

        var quote = OfferEngine.Price(cart with { Customer = new(1) { Points = 500 } }, [offer]);
        Assert.Equal((20m, 500), (quote.Discount, quote.PointsSpent));
        Saves(0m, cart with { Customer = new(1) { Points = 499 } }, offer);
        Saves(0m, Cart(Laptop) with { Customer = new(1) { Points = 500 } }, offer);
    }

    [Fact]
    public void Points_are_not_spent_twice_or_for_nothing()
    {
        var product = Offer(Amount(OfferType.ItemDiscount, 5) with { Activation = OfferActivation.Points, PointsCost = 300 });
        var basket = Offer(Amount(OfferType.Basket, 20) with { Activation = OfferActivation.Points, PointsCost = 300 });
        var phones = Offer(Amount(OfferType.ItemDiscount, 5) with { Activation = OfferActivation.Points, PointsCost = 100, Rewarded = Category(Phones) });
        var cart = Cart(Laptop) with { RedeemedOfferIds = [product.Id, basket.Id, phones.Id], Customer = new(1) { Points = 400 } };

        Assert.Equal(300, OfferEngine.Price(cart, [product, basket, phones]).PointsSpent);
    }

    [Fact]
    public void Payment_method()
    {
        var offer = Offer(Percent(OfferType.Basket, 2) with { Activation = OfferActivation.PaymentMethod, Payment = PaymentMethod.BankTransfer });

        Saves(20m, Cart(Laptop) with { Payment = PaymentMethod.BankTransfer }, offer);
        Saves(0m, Cart(Laptop) with { Payment = PaymentMethod.CashOnDelivery }, offer);
    }

    // How offers combine

    [Fact]
    public void A_product_gets_the_better_of_two_discounts() =>
        Saves(200m, Cart(Laptop),
            Offer(Percent(OfferType.ItemDiscount, 10)), Offer(Percent(OfferType.ItemDiscount, 20)));

    [Fact]
    public void Different_products_can_use_different_offers() =>
        Saves(210m, Cart(Laptop, Phone, Phone), Offer(Amount(OfferType.ItemDiscount, 10) with { Rewarded = Only(Laptop) }),
            Offer(Percent(OfferType.Bundle, 100) with { Required = Only(OldPhone, Mouse) }),
            Offer(Amount(OfferType.ItemDiscount, 100) with { Rewarded = Only(Phone) }));

    [Fact]
    public void A_basket_discount_comes_on_top_of_product_discounts() =>
        Saves(280m, Cart(Laptop), Offer(Percent(OfferType.ItemDiscount, 20)), Offer(Percent(OfferType.Basket, 10)));

    [Fact]
    public void Only_the_best_basket_discount_counts() =>
        Saves(100m, Cart(Laptop), Offer(Percent(OfferType.Basket, 10)), Offer(Amount(OfferType.Basket, 50)));

    [Fact]
    public void The_minimum_spend_is_measured_after_product_discounts() =>
        Saves(500m, Cart(Laptop), Offer(Percent(OfferType.ItemDiscount, 50)), Offer(Amount(OfferType.Basket, 20) with { MinSpend = 501 }));

    [Fact]
    public void Discounts_are_rounded_to_cents() =>
        Saves(3.33m, Cart(Product(50, 9.99m, Other, [])), Offer(Percent(OfferType.ItemDiscount, 33.3m)));

    [Fact]
    public void Nothing_ever_costs_less_than_nothing()
    {
        var quote = OfferEngine.Price(Cart(Mouse) with { DeliveryCost = 5 },
            [Offer(Amount(OfferType.ItemDiscount, 100)), Offer(Amount(OfferType.Basket, 100)), Offer(Amount(OfferType.Delivery, 100))]);

        Assert.Equal(0m, quote.Total);
    }

    [Fact]
    public void Unpublished_deleted_and_used_up_offers_do_not_apply()
    {
        var rule = Percent(OfferType.Basket, 10);
        var details = new OfferDetails("Offer", "-", Now, Now, true, false, rule);
        var usedUp = Offer(rule, maxUses: 1);
        Saves(100m, Cart(Laptop), usedUp);
        usedUp.RecordUse();

        Saves(0m, Cart(Laptop), usedUp, new Offer(details with { Published = false }), new Offer(details with { Deleted = true }));
    }

    [Fact]
    public void Uses_per_customer_are_limited()
    {
        var offer = Offer(Percent(OfferType.Basket, 10) with { UsesPerCustomer = 1 });

        Saves(100m, Cart(Laptop) with { Customer = new(1) }, offer);
        Saves(0m, Cart(Laptop) with { Customer = new(1) { Uses = [new(offer.Id, Now)] } }, offer);
        Saves(0m, Cart(Laptop), offer); // who it is has to be known
    }
}

public class OfferRuleTests
{
    private static void Rejected(OfferRule rule, string? code = null, int? maxUses = null) => Assert.Throws<DomainException>(() =>
        new Offer(new OfferDetails("Offer", "-", DateTime.MinValue, DateTime.MaxValue, true, false, rule, code, maxUses)));

    private static readonly OfferScope Something = new() { Products = [1] };

    [Theory]
    [InlineData(DiscountKind.Percentage, 0)]
    [InlineData(DiscountKind.Percentage, 101)]
    [InlineData(DiscountKind.Amount, 0)]
    [InlineData(DiscountKind.FixedPrice, -1)]
    public void The_discount_has_to_make_sense(DiscountKind kind, decimal value) =>
        Rejected(new OfferRule { Type = OfferType.ItemDiscount, Discount = kind, Value = value });

    [Fact]
    public void Steps_are_checked_like_single_discounts()
    {
        Rejected(new OfferRule { Type = OfferType.Basket, Tiers = [new(100, 101)] });
        Rejected(new OfferRule { Type = OfferType.Basket, Tiers = [new(0, 10)] });
        Rejected(new OfferRule { Type = OfferType.Basket, Tiers = [new(100, 5), new(100, 10)] });
    }

    [Fact]
    public void Every_type_needs_its_own_settings()
    {
        Rejected(new OfferRule { Type = OfferType.BuyXGetY, Value = 100, BuyQuantity = 1 });
        Rejected(new OfferRule { Type = OfferType.BuyXGetY, Value = 100, GetQuantity = 1 });
        Rejected(new OfferRule { Type = OfferType.Bundle, Value = 10, Required = Something });
        Rejected(new OfferRule { Type = OfferType.CrossSell, Value = 10, Required = Something });
        Rejected(new OfferRule { Type = OfferType.CrossSell, Value = 10, Rewarded = Something });
        Rejected(new OfferRule { Type = OfferType.Gift });
        Rejected(new OfferRule { Type = OfferType.MixAndMatch, Discount = DiscountKind.FixedPrice, Value = 50, BuyQuantity = 1 });
        Rejected(new OfferRule { Type = OfferType.Basket, Discount = DiscountKind.FixedPrice, Value = 10 });
        Rejected(new OfferRule { Type = OfferType.Cashback, Discount = DiscountKind.FixedPrice, Value = 10 });
        Rejected(new OfferRule { Type = OfferType.Referral, Discount = DiscountKind.Percentage, Value = 10 });
    }

    [Fact]
    public void Every_activation_and_audience_needs_its_own_settings()
    {
        var rule = new OfferRule { Type = OfferType.Basket, Value = 10 };

        Rejected(rule with { Activation = OfferActivation.CouponCode }, code: " ");
        Rejected(rule with { Activation = OfferActivation.AssignedCustomer });
        Rejected(rule with { Activation = OfferActivation.Points });
        Rejected(rule with { Activation = OfferActivation.PaymentMethod });
        Rejected(rule with { Audience = OfferAudience.CustomerGroup, Group = " " });
        Rejected(rule with { Audience = OfferAudience.AbandonedCart });
        Rejected(rule with { MinSpend = -1 });
        Rejected(rule with { UsesPerCustomer = 0 });
        Rejected(rule, maxUses: 0);
    }
}
