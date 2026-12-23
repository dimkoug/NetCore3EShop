using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;

namespace ShopProject.IntegrationTests;

/// <summary>What happens to an order after it was placed, for the customer and the owner.</summary>
public class OrderProgressTests(ShopFixture shop)
{
    private const int Phone = 1; // 699

    [Fact]
    public async Task Customers_see_their_own_orders_newest_first()
    {
        var (customer, _) = await NewCustomerAsync();
        int first = await OrderAsync(customer), second = await OrderAsync(customer, Phone, Phone);

        var list = await customer.GetFromJsonAsync<JsonElement>("/api/account/orders");
        Assert.Equal([second, first], list.GetProperty("items").EnumerateArray().Select(o => o.GetProperty("id").GetInt32()));
        var newest = list.GetProperty("items")[0];
        Assert.Equal((1398m, "Received", 2), (newest.GetProperty("total").GetDecimal(), newest.GetProperty("status").GetString(), newest.GetProperty("quantity").GetInt32()));
        Assert.Equal("Aurora One", newest.GetProperty("titles")[0].GetString());

        var order = await customer.GetFromJsonAsync<JsonElement>($"/api/account/orders/{second}");
        Assert.Equal((true, false), (order.GetProperty("canCancel").GetBoolean(), order.GetProperty("canReturn").GetBoolean()));
        Assert.Equal(1398m, order.GetProperty("content").GetProperty("lines")[0].GetProperty("subtotal").GetDecimal());
        Assert.Equal("Athens", order.GetProperty("address").GetProperty("city").GetString());
    }

    [Fact]
    public async Task Nobody_else_can_see_or_change_an_order()
    {
        var (customer, _) = await NewCustomerAsync();
        var (other, _) = await NewCustomerAsync();
        var id = await OrderAsync(customer);
        var guests = await OrderAsync(shop.ApiClient());

        Assert.Equal(0, (await other.GetFromJsonAsync<JsonElement>("/api/account/orders")).GetProperty("totalCount").GetInt32());
        foreach (var order in new[] { id, guests })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/account/orders/{order}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await CancelAsync(other, order)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await ReturnAsync(other, order)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await shop.ApiClient().GetAsync("/api/account/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await CancelAsync(shop.ApiClient(), id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await StepAsync(customer, id, "Send")).StatusCode);
        Assert.Equal("Received", await StatusAsync(customer, id));
    }

    [Fact]
    public async Task A_cancelled_order_is_undone_once_and_stays_in_the_list()
    {
        var (customer, email) = await NewCustomerAsync();
        var id = await OrderAsync(customer);
        await OrderAsync(customer);
        Assert.Equal(1398, await PointsAsync(customer));

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => CancelAsync(customer, id)));

        Assert.Single(answers, a => a.IsSuccessStatusCode);
        Assert.All(answers.Where(a => !a.IsSuccessStatusCode), a => Assert.Equal(HttpStatusCode.BadRequest, a.StatusCode));
        Assert.Equal(699, await PointsAsync(customer));
        Assert.Equal("Cancelled", await StatusAsync(customer, id));
        Assert.Contains(await shop.EmailsAsync(email, 3), e => e.Subject == $"Your order {id} is cancelled");

        // Deleting it afterwards must not take the points a second time.
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        Assert.True((await owner.DeleteAsync($"/api/manage/orders/{id}")).IsSuccessStatusCode);
        Assert.Equal(699, await PointsAsync(customer));
    }

    [Fact]
    public async Task An_order_goes_on_its_way_and_comes_back()
    {
        var (customer, email) = await NewCustomerAsync();
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        var id = await OrderAsync(customer);

        Assert.Equal(["Send", "Cancel"], await StepsAsync(owner, id));
        await OkAsync(StepAsync(owner, id, "Send"));
        Assert.Equal(HttpStatusCode.BadRequest, (await CancelAsync(customer, id)).StatusCode);
        Assert.Equal(["Deliver"], await StepsAsync(owner, id));
        await OkAsync(StepAsync(owner, id, "Deliver"));
        Assert.Equal(HttpStatusCode.BadRequest, (await StepAsync(owner, id, "Send")).StatusCode);

        await OkAsync(ReturnAsync(customer, id, "Too large <b>"));
        Assert.Equal("ReturnRequested", await StatusAsync(customer, id));
        Assert.Equal("Too large <b>", (await owner.GetFromJsonAsync<JsonElement>($"/api/manage/orders/{id}")).GetProperty("returnReason").GetString());
        Assert.Equal(["AcceptReturn", "RefuseReturn"], await StepsAsync(owner, id));
        await OkAsync(StepAsync(owner, id, "RefuseReturn"));
        Assert.Equal("Delivered", await StatusAsync(customer, id));

        await OkAsync(ReturnAsync(customer, id));
        await OkAsync(StepAsync(owner, id, "AcceptReturn"));
        Assert.Equal("Returned", await StatusAsync(customer, id));
        Assert.Equal(0, await PointsAsync(customer));
        Assert.Empty(await StepsAsync(owner, id));
        Assert.Equivalent(
            new[] { $"Your order {id}", $"Your order {id} is on its way", $"We cannot take back your order {id}", $"Your return of order {id} is accepted" },
            (await shop.EmailsAsync(email, 4)).Select(e => e.Subject), strict: true);
    }

    [Fact]
    public async Task Saving_the_address_of_an_order_does_not_change_its_status()
    {
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        var id = await OrderAsync(shop.ApiClient());
        var order = await owner.GetFromJsonAsync<Dictionary<string, object?>>($"/api/manage/orders/{id}");
        (order!["status"], order["city"]) = ("Delivered", "Patras");

        await OkAsync(owner.PutAsJsonAsync($"/api/manage/orders/{id}", order));

        var saved = await owner.GetFromJsonAsync<JsonElement>($"/api/manage/orders/{id}");
        Assert.Equal(("Received", "Patras"), (saved.GetProperty("status").GetString(), saved.GetProperty("city").GetString()));
    }

    /// <summary>Otherwise a customer could spend the cashback of an order, cancel it, and start again.</summary>
    [Fact]
    public async Task An_order_whose_rewards_are_spent_can_only_be_cancelled_by_the_owner()
    {
        var (customer, email) = await NewCustomerAsync();
        var id = await OrderAsync(customer);
        await shop.QueryAsync(db => db.Customers.Where(c => c.Email == email).ExecuteUpdateAsync(set => set.SetProperty(c => c.Points, 698)));

        var refused = await CancelAsync(customer, id);

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("contact us", await refused.Content.ReadAsStringAsync());
        Assert.Equal(698, await PointsAsync(customer));
        await OkAsync(StepAsync(await shop.SignedInApiClientAsync(ShopFixture.Owner), id, "Cancel"));
        Assert.Equal(0, await PointsAsync(customer));
    }

    [Fact]
    public async Task An_offer_for_one_use_is_free_again_after_cancelling()
    {
        var code = Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        await shop.QueryAsync(async db =>
        {
            var today = DateTime.Today;
            db.Add(new Offer(new OfferDetails(code, "Text", today.AddDays(-1), today.AddDays(1), true, false,
                new OfferRule { Type = OfferType.Basket, Value = 10, Activation = OfferActivation.CouponCode, UsesPerCustomer = 1 }, code)));
            return await db.SaveChangesAsync();
        });
        var (customer, _) = await NewCustomerAsync();
        var id = await OrderAsync(customer, code, Phone);
        Assert.Equal(699m, await TotalAsync());

        await OkAsync(CancelAsync(customer, id));

        Assert.Equal(629.10m, await TotalAsync());

        async Task<decimal> TotalAsync() =>
            (await customer.GetFromJsonAsync<JsonElement>(await CartAsync(customer, code, Phone))).GetProperty("total").GetDecimal();
    }

    [Fact]
    public async Task Upgrading_a_shop_treats_old_orders_as_delivered()
    {
        await using var db = await shop.NewDatabaseAsync();
        await db.Database.MigrateAsync();
        var customer = new CustomerDetails("Ada", "Lovelace", "1 Main St", null, "10558", "Athens", "ada@example.com", null, null, "Greece");
        Order recent = Order.Record(customer, 10, DateTime.UtcNow.AddDays(-13)), old = Order.Record(customer, 10, DateTime.UtcNow.AddDays(-15));
        db.AddRange(recent, old);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await db.GetService<IMigrator>().MigrateAsync("ProductPriceIndex");
        await db.Database.MigrateAsync();

        Assert.Equal(OrderStatus.Received, (await db.Orders.SingleAsync(o => o.Id == recent.Id)).Status);
        var upgraded = await db.Orders.SingleAsync(o => o.Id == old.Id);
        Assert.Equal((OrderStatus.Delivered, false), (upgraded.Status, upgraded.CanReturn(DateTime.UtcNow)));
    }

    private async Task<(HttpClient Client, string Email)> NewCustomerAsync()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await OkAsync(shop.ApiClient().PostAsJsonAsync("/api/auth/register", new { email, password = ShopFixture.Password }));
        return (await shop.SignedInApiClientAsync(email), email);
    }

    private static async Task<string> CartAsync(HttpClient client, string? code, params int[] products)
    {
        var cart = await ShopApiTests.NewCartAsync(client);
        foreach (var productId in products) await OkAsync(client.PostAsJsonAsync($"{cart}/items", new { productId }));
        if (code is not null) await OkAsync(client.PostAsJsonAsync($"{cart}/codes", new { code }));
        return cart;
    }

    private static Task<int> OrderAsync(HttpClient client, params int[] products) => OrderAsync(client, null, products.Length > 0 ? products : [Phone]);

    private static async Task<int> OrderAsync(HttpClient client, string? code, params int[] products)
    {
        var cart = await CartAsync(client, code, products);
        // The emails go to the address of the order. A guest has no account to take it from.
        var email = client.DefaultRequestHeaders.Authorization is null ? $"{Guid.NewGuid():N}@example.com"
            : (await client.GetFromJsonAsync<JsonElement>("/api/account")).GetProperty("email").GetString();
        var response = await OkAsync(client.PostAsJsonAsync("/api/orders", new
        {
            cartId = cart.Split('/')[^1], firstName = "Ada", lastName = "Lovelace", email,
            addressLine1 = "1 Main St", zipCode = "10558", city = "Athens", country = "Greece"
        }));
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private static Task<HttpResponseMessage> CancelAsync(HttpClient client, int id) => client.PostAsync($"/api/account/orders/{id}/cancel", null);

    private static Task<HttpResponseMessage> ReturnAsync(HttpClient client, int id, string? reason = null) =>
        client.PostAsJsonAsync($"/api/account/orders/{id}/return", new { reason });

    private static Task<HttpResponseMessage> StepAsync(HttpClient client, int id, string step) =>
        client.PostAsJsonAsync($"/api/manage/orders/{id}/steps", new { step });

    private static async Task<IEnumerable<string?>> StepsAsync(HttpClient owner, int id) =>
        [.. (await owner.GetFromJsonAsync<JsonElement>($"/api/manage/orders/{id}")).GetProperty("steps").EnumerateArray().Select(s => s.GetString())];

    private static async Task<string?> StatusAsync(HttpClient customer, int id) =>
        (await customer.GetFromJsonAsync<JsonElement>($"/api/account/orders/{id}")).GetProperty("status").GetString();

    private static async Task<int> PointsAsync(HttpClient customer) =>
        (await customer.GetFromJsonAsync<JsonElement>("/api/account")).GetProperty("points").GetInt32();

    private static async Task<HttpResponseMessage> OkAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return response;
    }
}
