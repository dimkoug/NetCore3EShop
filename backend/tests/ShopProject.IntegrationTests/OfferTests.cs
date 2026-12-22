using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShopProject.Domain.Promotions;

namespace ShopProject.IntegrationTests;

/// <summary>Offers from the owner's form to the order. Which offers save how much is tested in OfferEngineTests.</summary>
public class OfferTests(ShopFixture shop)
{
    private const int Phone = 1, Case = 11; // 699.00 and 19.99

    private static OfferRule Basket(decimal percent, OfferActivation activation = OfferActivation.CouponCode) =>
        new() { Type = OfferType.Basket, Value = percent, Activation = activation };

    private static string NewCode() => Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();

    private Task<int> AddOfferAsync(OfferRule rule, string? code = null, int? maxUses = null) => shop.QueryAsync(async db =>
    {
        var offer = new Offer(new OfferDetails($"Offer {code}", "-", DateTime.Today.AddDays(-2), DateTime.Today.AddDays(2), true, false, rule, code, maxUses));
        db.Add(offer);
        await db.SaveChangesAsync();
        return offer.Id;
    });

    private async Task<(HttpClient Client, string Email)> NewCustomerAsync(object? extra = null)
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var details = JsonSerializer.SerializeToNode(extra ?? new { })!.AsObject();
        details["email"] = email;
        details["password"] = ShopFixture.Password;
        var response = await shop.ApiClient().PostAsJsonAsync("/api/auth/register", details);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await shop.SignedInApiClientAsync(email), email);
    }

    private static async Task<string> CartWithAsync(HttpClient client, params int[] products)
    {
        var cart = await ShopApiTests.NewCartAsync(client);
        foreach (var productId in products) (await client.PostAsJsonAsync($"{cart}/items", new { productId })).EnsureSuccessStatusCode();
        return cart;
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static Task<HttpResponseMessage> OrderAsync(HttpClient client, string cart, decimal? expectedTotal = null)
    {
        var order = JsonSerializer.SerializeToNode(ShopApiTests.Order(Guid.Parse(cart.Split('/')[^1])))!.AsObject();
        order["expectedTotal"] = expectedTotal;
        return client.PostAsJsonAsync("/api/orders", order);
    }

    private static decimal Number(JsonElement json, string name) => json.GetProperty(name).GetDecimal();

    private static Task<JsonElement> AccountAsync(HttpClient client) => client.GetFromJsonAsync<JsonElement>("/api/account");

    [Fact]
    public async Task Products_show_their_offer_price()
    {
        var found = await shop.ApiClient().GetFromJsonAsync<JsonElement>("/api/products?q=Helios Lite");
        var lite = found.GetProperty("items")[0];
        Assert.Equal((249m, 219m), (Number(lite, "price"), Number(lite, "offerPrice")));

        var phone = await shop.ApiClient().GetFromJsonAsync<JsonElement>("/api/products/1");
        Assert.Equal(JsonValueKind.Null, phone.GetProperty("offerPrice").ValueKind);

        Assert.Contains("219.00", await shop.Browser().GetStringAsync("/?q=Helios+Lite"));
        Assert.Contains("219.00", await shop.Browser().GetStringAsync($"/Products/Details/{lite.GetProperty("id").GetInt32()}"));
    }

    [Fact]
    public async Task Delivery_costs_money_until_the_order_is_large_enough()
    {
        var visitor = shop.ApiClient();
        var cart = await CartWithAsync(visitor, Case);

        var small = await visitor.GetFromJsonAsync<JsonElement>(cart);
        Assert.Equal((19.99m, 4.90m, 24.89m), (Number(small, "subtotal"), Number(small, "delivery"), Number(small, "total")));

        var express = await JsonAsync(await visitor.PutAsJsonAsync($"{cart}/choices", new { delivery = "Express", payment = "CashOnDelivery" }));
        Assert.Equal(29.89m, Number(express, "total"));

        await visitor.PutAsJsonAsync($"{cart}/choices", new { delivery = "Standard", payment = "CashOnDelivery" });
        var large = await JsonAsync(await visitor.PostAsJsonAsync($"{cart}/items", new { productId = Phone }));
        Assert.Equal((718.99m, 0m), (Number(large, "total"), Number(large, "delivery")));
    }

    [Fact]
    public async Task A_coupon_code_lowers_the_total_and_is_kept_with_the_order()
    {
        var code = NewCode();
        var offer = await AddOfferAsync(Basket(10), code);
        var (customer, _) = await NewCustomerAsync();
        var cart = await CartWithAsync(customer, Phone);

        var priced = await JsonAsync(await customer.PostAsJsonAsync($"{cart}/codes", new { code = $" {code.ToLowerInvariant()} " }));
        Assert.Equal(629.10m, Number(priced, "total"));
        Assert.True(priced.GetProperty("codes")[0].GetProperty("applied").GetBoolean());

        var id = (await JsonAsync(await OrderAsync(customer, cart, 629.10m))).GetProperty("id").GetInt32();
        var order = await shop.QueryAsync(db => db.Orders.Include(o => o.Lines).Include(o => o.Offers).SingleAsync(o => o.Id == id));
        Assert.Equal((629.10m, 699m), (order.Total, Assert.Single(order.Lines).Price));
        Assert.Contains(order.Offers, o => o.OfferId == offer && o.Amount == 69.90m);
        Assert.Empty((await customer.GetFromJsonAsync<JsonElement>(cart)).GetProperty("codes").EnumerateArray());

        var owner = await shop.SignedInBrowserAsync(ShopFixture.Owner);
        var page = await owner.GetStringAsync($"/Orders/Details/{id}");
        Assert.Contains($"Offer {code}", page);
        Assert.Contains("Aurora One", page);
    }

    [Fact]
    public async Task A_code_can_be_removed_and_a_wrong_one_is_refused()
    {
        var code = NewCode();
        await AddOfferAsync(Basket(10), code);
        var visitor = shop.ApiClient();
        var cart = await CartWithAsync(visitor, Phone);

        var refused = await visitor.PostAsJsonAsync($"{cart}/codes", new { code = "NO-SUCH-CODE" });
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("This code is not valid.", await refused.Content.ReadAsStringAsync());

        await visitor.PostAsJsonAsync($"{cart}/codes", new { code });
        Assert.Equal(699m, Number(await JsonAsync(await visitor.DeleteAsync($"{cart}/codes/{code}")), "total"));
    }

    [Fact]
    public async Task A_code_that_does_not_count_says_so()
    {
        var code = NewCode();
        await AddOfferAsync(Basket(10) with { MinSpend = 5000 }, code);
        var visitor = shop.ApiClient();
        var cart = await CartWithAsync(visitor, Phone);

        var entered = (await JsonAsync(await visitor.PostAsJsonAsync($"{cart}/codes", new { code }))).GetProperty("codes")[0];

        Assert.False(entered.GetProperty("applied").GetBoolean());
    }

    [Fact]
    public async Task A_voucher_made_by_the_owner_works_once()
    {
        var offer = await AddOfferAsync(Basket(10, OfferActivation.Voucher));
        var owner = await shop.SignedInBrowserAsync(ShopFixture.Owner);
        await owner.SubmitAsync($"/Offers/CreateVouchers/{offer}", new() { ["count"] = "2" }, formPage: $"/Offers/Details/{offer}");
        var codes = await shop.QueryAsync(db => db.Vouchers.Where(v => v.OfferId == offer).Select(v => v.Code).ToListAsync());
        Assert.Equal(2, codes.Count);
        Assert.Contains(codes[0], await owner.GetStringAsync($"/Offers/Details/{offer}"));

        var (customer, _) = await NewCustomerAsync();
        var first = await CartWithAsync(customer, Phone);
        await JsonAsync(await customer.PostAsJsonAsync($"{first}/codes", new { code = codes[0] }));
        var second = await CartWithAsync(customer, Phone);
        await JsonAsync(await customer.PostAsJsonAsync($"{second}/codes", new { code = codes[0] }));

        // Entered in two carts at the same time, it may still only count for one order.
        await JsonAsync(await OrderAsync(customer, first, 629.10m));
        Assert.Equal(HttpStatusCode.BadRequest, (await OrderAsync(customer, second, 629.10m)).StatusCode);
        Assert.Equal(699m, Number(await customer.GetFromJsonAsync<JsonElement>(second), "total"));
    }

    [Fact]
    public async Task Simultaneous_orders_cannot_use_the_last_use_twice()
    {
        var code = NewCode();
        await AddOfferAsync(Basket(10), code, maxUses: 1);
        var carts = new List<(HttpClient Client, string Cart)>();
        for (var i = 0; i < 4; i++)
        {
            var (client, _) = await NewCustomerAsync();
            var cart = await CartWithAsync(client, Phone);
            await JsonAsync(await client.PostAsJsonAsync($"{cart}/codes", new { code }));
            carts.Add((client, cart));
        }

        var responses = await Task.WhenAll(carts.Select(c => OrderAsync(c.Client, c.Cart, 629.10m)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(3, responses.Count(r => r.StatusCode == HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task Nobody_pays_a_price_they_have_not_seen()
    {
        var (customer, _) = await NewCustomerAsync();
        var cart = await CartWithAsync(customer, Phone);

        var response = await OrderAsync(customer, cart, 600m);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("price of your cart has changed", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_first_order_offer_stops_after_the_first_order()
    {
        var code = NewCode();
        await AddOfferAsync(Basket(10) with { Audience = OfferAudience.FirstOrder }, code);
        var (customer, _) = await NewCustomerAsync();
        var cart = await CartWithAsync(customer, Phone);
        await customer.PostAsJsonAsync($"{cart}/codes", new { code });
        await JsonAsync(await OrderAsync(customer, cart, 629.10m));

        var next = await CartWithAsync(customer, Phone);
        var priced = await JsonAsync(await customer.PostAsJsonAsync($"{next}/codes", new { code }));

        Assert.Equal(699m, Number(priced, "total"));
    }

    [Fact]
    public async Task Cashback_and_points_are_earned_and_can_be_spent()
    {
        var code = NewCode();
        await AddOfferAsync(new OfferRule { Type = OfferType.Cashback, Discount = DiscountKind.Amount, Value = 50, MinSpend = 500, Activation = OfferActivation.CouponCode }, code);
        var pointsOffer = await AddOfferAsync(Basket(10, OfferActivation.Points) with { PointsCost = 600 });
        var (customer, _) = await NewCustomerAsync();
        var cart = await CartWithAsync(customer, Phone);
        await customer.PostAsJsonAsync($"{cart}/codes", new { code });
        await JsonAsync(await OrderAsync(customer, cart, 699m));

        var account = await AccountAsync(customer);
        Assert.Equal((50m, 699), (Number(account, "credit"), account.GetProperty("points").GetInt32()));

        var next = await CartWithAsync(customer, Phone);
        await JsonAsync(await customer.PutAsync($"{next}/points/{pointsOffer}", null));
        var priced = await JsonAsync(await customer.PutAsJsonAsync($"{next}/choices", new { delivery = "Standard", payment = "BankTransfer", useCredit = true }));
        Assert.Equal((629.10m, 50m, 579.10m), (Number(priced, "total"), Number(priced, "creditUsed"), Number(priced, "amountDue")));
        await JsonAsync(await OrderAsync(customer, next, 629.10m));

        account = await AccountAsync(customer);
        Assert.Equal((0m, 699 - 600 + 629), (Number(account, "credit"), account.GetProperty("points").GetInt32()));
        await shop.QueryAsync(db => db.Offers.Where(o => o.Id == pointsOffer).ExecuteDeleteAsync());
    }

    [Fact]
    public async Task Bringing_in_a_friend_is_rewarded_once()
    {
        var reward = await AddOfferAsync(new OfferRule { Type = OfferType.Referral, Discount = DiscountKind.Amount, Value = 10 });
        var (referrer, _) = await NewCustomerAsync();
        var referralCode = (await AccountAsync(referrer)).GetProperty("referralCode").GetString();
        var (friend, _) = await NewCustomerAsync(new { referralCode });

        foreach (var _ in new[] { 1, 2 }) await JsonAsync(await OrderAsync(friend, await CartWithAsync(friend, Phone)));

        Assert.Equal(10m, Number(await AccountAsync(referrer), "credit"));
        await shop.QueryAsync(db => db.Offers.Where(o => o.Id == reward).ExecuteDeleteAsync());
    }

    private async Task DeleteOrderAsync(JsonElement order)
    {
        var owner = await shop.SignedInBrowserAsync(ShopFixture.Owner);
        var response = await owner.SubmitAsync($"/Orders/Delete/{order.GetProperty("id").GetInt32()}", []);
        Assert.True(response.IsSuccessStatusCode);
    }

    private static async Task<(int Points, decimal Credit)> BalanceAsync(HttpClient customer)
    {
        var account = await AccountAsync(customer);
        return (account.GetProperty("points").GetInt32(), Number(account, "credit"));
    }

    [Fact]
    public async Task Deleting_an_order_takes_back_what_it_earned_and_returns_what_it_used()
    {
        var code = NewCode();
        await AddOfferAsync(new OfferRule { Type = OfferType.Cashback, Discount = DiscountKind.Amount, Value = 50, MinSpend = 500, Activation = OfferActivation.CouponCode }, code);
        var pointsOffer = await AddOfferAsync(Basket(10, OfferActivation.Points) with { PointsCost = 600 });
        var (customer, _) = await NewCustomerAsync();
        var cart = await CartWithAsync(customer, Phone);
        await customer.PostAsJsonAsync($"{cart}/codes", new { code });
        var first = await JsonAsync(await OrderAsync(customer, cart, 699m));
        Assert.Equal((699, 50m), await BalanceAsync(customer));

        var next = await CartWithAsync(customer, Phone);
        await JsonAsync(await customer.PutAsync($"{next}/points/{pointsOffer}", null));
        await JsonAsync(await customer.PutAsJsonAsync($"{next}/choices", new { delivery = "Standard", payment = "BankTransfer", useCredit = true }));
        var second = await JsonAsync(await OrderAsync(customer, next, 629.10m));
        Assert.Equal((728, 0m), await BalanceAsync(customer));

        await DeleteOrderAsync(second);
        Assert.Equal((699, 50m), await BalanceAsync(customer));

        await DeleteOrderAsync(first);
        Assert.Equal((0, 0m), await BalanceAsync(customer));
        await shop.QueryAsync(db => db.Offers.Where(o => o.Id == pointsOffer).ExecuteDeleteAsync());
    }

    [Fact]
    public async Task Balances_stop_at_zero_when_the_rewards_of_a_deleted_order_are_already_spent()
    {
        var (customer, email) = await NewCustomerAsync();
        var order = await JsonAsync(await OrderAsync(customer, await CartWithAsync(customer, Phone)));
        await shop.QueryAsync(db => db.Customers.Where(c => c.Email == email)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.Points, 100)));

        await DeleteOrderAsync(order);

        Assert.Equal((0, 0m), await BalanceAsync(customer));
    }

    [Fact]
    public async Task Deleting_an_order_makes_its_voucher_and_limited_offer_usable_again()
    {
        var code = NewCode();
        var limited = await AddOfferAsync(Basket(10), code, maxUses: 1);
        var voucherOffer = await AddOfferAsync(new OfferRule { Type = OfferType.ItemDiscount, Value = 10, Activation = OfferActivation.Voucher });
        var voucher = await shop.QueryAsync(async db =>
        {
            var added = new Voucher(voucherOffer);
            db.Add(added);
            await db.SaveChangesAsync();
            return added.Code;
        });
        var (customer, _) = await NewCustomerAsync();
        var order = await JsonAsync(await OrderAsync(customer, await CartWithCodesAsync(), 566.19m));
        Assert.Equal((1, false), await UsesAsync());

        await DeleteOrderAsync(order);

        Assert.Equal((0, true), await UsesAsync());
        await JsonAsync(await OrderAsync(customer, await CartWithCodesAsync(), 566.19m));

        async Task<string> CartWithCodesAsync()
        {
            var cart = await CartWithAsync(customer, Phone);
            foreach (var entered in new[] { code, voucher }) await JsonAsync(await customer.PostAsJsonAsync($"{cart}/codes", new { code = entered }));
            return cart;
        }

        async Task<(int UseCount, bool VoucherIsFree)> UsesAsync() => (
            await shop.QueryAsync(db => db.Offers.Where(o => o.Id == limited).Select(o => o.UseCount).SingleAsync()),
            await shop.QueryAsync(db => db.Vouchers.Where(v => v.Code == voucher).Select(v => v.UsedAt == null).SingleAsync()));
    }

    [Fact]
    public async Task Deleting_the_first_order_of_a_friend_takes_back_the_referral_reward()
    {
        var reward = await AddOfferAsync(new OfferRule { Type = OfferType.Referral, Discount = DiscountKind.Amount, Value = 10 });
        var (referrer, _) = await NewCustomerAsync();
        var referralCode = (await AccountAsync(referrer)).GetProperty("referralCode").GetString();
        var (friend, _) = await NewCustomerAsync(new { referralCode });
        var order = await JsonAsync(await OrderAsync(friend, await CartWithAsync(friend, Phone)));

        await DeleteOrderAsync(order);
        Assert.Equal(0m, Number(await AccountAsync(referrer), "credit"));

        // The next order is the friend's first one again.
        await JsonAsync(await OrderAsync(friend, await CartWithAsync(friend, Phone)));
        Assert.Equal(10m, Number(await AccountAsync(referrer), "credit"));
        await shop.QueryAsync(db => db.Offers.Where(o => o.Id == reward).ExecuteDeleteAsync());
    }

    [Fact]
    public async Task An_unknown_referral_code_creates_no_account()
    {
        var email = $"{Guid.NewGuid():N}@example.com";

        var response = await shop.ApiClient().PostAsJsonAsync("/api/auth/register", new { email, password = ShopFixture.Password, referralCode = "NOBODY" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(await shop.QueryAsync(db => db.Users.AnyAsync(u => u.Email == email)));
    }

    [Fact]
    public async Task A_customer_can_enter_the_birthday_only_once()
    {
        var (customer, _) = await NewCustomerAsync();

        await JsonAsync(await customer.PutAsJsonAsync("/api/account/birthday", new { birthday = "1990-05-17" }));
        var again = await customer.PutAsJsonAsync("/api/account/birthday", new { birthday = "1990-06-17" });

        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal("1990-05-17", (await AccountAsync(customer)).GetProperty("birthday").GetString());
    }

    [Fact]
    public async Task The_owner_can_put_a_customer_in_a_group()
    {
        var group = NewCode();
        await AddOfferAsync(Basket(15, OfferActivation.Automatic) with { Audience = OfferAudience.CustomerGroup, Group = group });
        var (customer, email) = await NewCustomerAsync();
        var id = await shop.QueryAsync(db => db.Customers.Where(c => c.Email == email).Select(c => c.Id).SingleAsync());

        var owner = await shop.SignedInBrowserAsync(ShopFixture.Owner);
        Assert.Contains(email, await owner.GetStringAsync("/Customers"));
        var fields = HtmlForm.Fields(await owner.GetStringAsync($"/Customers/Edit/{id}"));
        fields[fields.FindIndex(f => f.Key == "Groups")] = new("Groups", $"Gold, {group}");
        await owner.PostAsync($"/Customers/Edit/{id}", new FormUrlEncodedContent(fields));

        Assert.Equal(594.15m, Number(await customer.GetFromJsonAsync<JsonElement>(await CartWithAsync(customer, Phone)), "total"));
    }

    [Fact]
    public async Task A_gift_is_ordered_at_no_cost()
    {
        var code = NewCode();
        await AddOfferAsync(new OfferRule { Type = OfferType.Gift, Required = new() { Products = [Phone] }, Rewarded = new() { Products = [Case] }, Activation = OfferActivation.CouponCode }, code);
        var (customer, _) = await NewCustomerAsync();
        var cart = await CartWithAsync(customer, Phone);

        var priced = await JsonAsync(await customer.PostAsJsonAsync($"{cart}/codes", new { code }));
        Assert.Equal("Aurora One Case", priced.GetProperty("gifts")[0].GetProperty("title").GetString());

        var id = (await JsonAsync(await OrderAsync(customer, cart, 699m))).GetProperty("id").GetInt32();
        var lines = await shop.QueryAsync(db => db.Orders.Where(o => o.Id == id).SelectMany(o => o.Lines).OrderBy(l => l.ProductId).ToListAsync());
        Assert.Equal([(Phone, 699m), (Case, 0m)], lines.Select(l => (l.ProductId, l.Price)));
    }

    [Fact]
    public async Task Categories_include_the_products_below_them()
    {
        var code = NewCode();
        var electronics = await shop.QueryAsync(db => db.ShopCategories.Where(c => c.Title == "Electronics").Select(c => c.Id).SingleAsync());
        await AddOfferAsync(new OfferRule { Type = OfferType.ItemDiscount, Value = 10, Rewarded = new() { Categories = [electronics] }, Activation = OfferActivation.CouponCode }, code);
        var visitor = shop.ApiClient();
        var cart = await CartWithAsync(visitor, Phone);

        Assert.Equal(629.10m, Number(await JsonAsync(await visitor.PostAsJsonAsync($"{cart}/codes", new { code })), "total"));
    }

    [Fact]
    public async Task The_mvc_shop_has_the_same_offers()
    {
        var code = NewCode();
        await AddOfferAsync(Basket(10), code);
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Client);
        await browser.GetAsync($"/ShoppingCart/AddToShoppingCart?productId={Phone}");

        var cart = await (await browser.SubmitAsync("/ShoppingCart/EnterCode", new() { ["code"] = code }, formPage: "/ShoppingCart")).Content.ReadAsStringAsync();
        Assert.Contains("629.10", cart);
        Assert.Contains($"Offer {code}", cart);
        await browser.SubmitAsync("/ShoppingCart/Choose", new() { ["Delivery"] = "Express", ["Payment"] = "BankTransfer" }, formPage: "/ShoppingCart");

        var checkout = await browser.GetStringAsync("/Checkout/Create");
        Assert.Contains("639.00", checkout);
        var fields = new Dictionary<string, string>
        {
            ["FirstName"] = "Ada", ["LastName"] = "Lovelace", ["AddressLine1"] = "1 Main St", ["ZipCode"] = "12345",
            ["City"] = "Athens", ["Email"] = "ada@example.com", ["Country"] = "Greece", ["ExpectedTotal"] = "639.00"
        };
        Assert.Contains("Your order number is", await (await browser.SubmitAsync("/Checkout/Create", fields)).Content.ReadAsStringAsync());

        Assert.Contains("Referral code", await browser.GetStringAsync("/Benefits"));
    }

    [Fact]
    public async Task Every_kind_of_offer_has_a_template()
    {
        var owner = await shop.SignedInBrowserAsync(ShopFixture.Owner);

        var page = await owner.GetStringAsync("/Offers/Templates");

        var links = System.Text.RegularExpressions.Regex.Matches(page, "href=\"(/Offers/Create\\?[^\"]+)\"")
            .Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).ToList();
        Assert.Equal(45, links.Count);
        foreach (var link in links) Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(link)).StatusCode);
    }

    [Fact]
    public async Task Saving_an_offer_keeps_its_rule()
    {
        var rule = new OfferRule
        {
            Type = OfferType.ItemDiscount, Tiers = [new(3, 5), new(5, 10.5m)], Rewarded = new() { Categories = [3], Brands = [1], Tags = [2], Products = [1, 2] },
            Audience = OfferAudience.CustomerGroup, Group = "Gold", Activation = OfferActivation.CouponCode, UsesPerCustomer = 2, MinSpend = 12.5m
        };
        var id = await AddOfferAsync(rule, NewCode(), maxUses: 100);
        var before = await Load();
        var owner = await shop.SignedInBrowserAsync(ShopFixture.Owner);

        var response = await owner.PostAsync($"/Offers/Edit/{id}", new FormUrlEncodedContent(HtmlForm.Fields(await owner.GetStringAsync($"/Offers/Edit/{id}"))));

        Assert.EndsWith("/Offers", response.RequestMessage!.RequestUri!.AbsolutePath);
        var after = await Load();
        Assert.Equal(JsonSerializer.Serialize(before.Rule), JsonSerializer.Serialize(after.Rule));
        Assert.Equal((before.Code, before.MaxUses), (after.Code, after.MaxUses));

        Task<Offer> Load() => shop.QueryAsync(db => db.Offers.AsNoTracking().SingleAsync(o => o.Id == id));
    }
}
