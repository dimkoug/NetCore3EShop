using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace ShopProject.IntegrationTests;

/// <summary>Reviews of products: written by buyers, shown after the owner approved them.</summary>
public class ReviewTests(ShopFixture shop)
{
    [Fact]
    public async Task Only_who_received_the_product_can_review_it()
    {
        const int product = 2;
        var customer = await NewCustomerAsync();
        Assert.False((await MineAsync(customer, product)).GetProperty("canReview").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(customer, product)).StatusCode);

        var order = await OrderAsync(customer, product);
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(customer, product)).StatusCode); // not there yet
        await DeliverAsync(order);

        Assert.True((await MineAsync(customer, product)).GetProperty("canReview").GetBoolean());
        await OkAsync(WriteAsync(customer, product));
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(customer, 4)).StatusCode); // another product
        Assert.Equal(HttpStatusCode.BadRequest, (await WriteAsync(customer, product, stars: 6)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await WriteAsync(shop.ApiClient(), product)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await shop.ApiClient().GetAsync($"/api/account/reviews/{product}")).StatusCode);
    }

    [Fact]
    public async Task A_review_is_public_only_while_it_is_approved()
    {
        const int product = 5;
        var (ada, bob) = (await BuyerAsync(product), await BuyerAsync(product));
        await OkAsync(WriteAsync(ada, product, 5, "Ada", "Very <b>good</b>"));
        await OkAsync(WriteAsync(bob, product, 2, "Bob", null));
        Assert.Equal((0, null), await PublicAsync(product));

        await OkAsync(DecideAsync(await IdAsync(ada, product), "Approved"));
        await OkAsync(DecideAsync(await IdAsync(bob, product), "Approved"));
        Assert.Equal((2, 3.5), await PublicAsync(product));
        var newest = (await ReviewsAsync(product)).GetProperty("items")[0];
        Assert.Equal(("Bob", 2), (newest.GetProperty("name").GetString(), newest.GetProperty("stars").GetInt32()));
        // Nothing that leads to the person behind the name.
        Assert.Equal(["id", "name", "stars", "text", "writtenAt"], newest.EnumerateObject().Select(p => p.Name).Order());

        // Something else than what was approved needs a new decision.
        await OkAsync(WriteAsync(ada, product, 1, "Ada", "It broke"));
        Assert.Equal((1, 2.0), await PublicAsync(product));
        await OkAsync(DecideAsync(await IdAsync(bob, product), "Refused"));
        Assert.Equal((0, null), await PublicAsync(product));
        Assert.Equal("Refused", (await MineAsync(bob, product)).GetProperty("review").GetProperty("status").GetString());
    }

    [Fact]
    public async Task The_owner_decides_about_what_they_saw_and_cannot_rewrite_it()
    {
        const int product = 6;
        var customer = await BuyerAsync(product);
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        await OkAsync(WriteAsync(customer, product, 5, "Ada", "Good"));
        var id = await IdAsync(customer, product);
        var seen = await owner.GetFromJsonAsync<Dictionary<string, object?>>($"/api/manage/reviews/{id}");
        Assert.Equal("Waiting", seen!["status"]!.ToString());
        Assert.NotEqual("", seen["productTitle"]!.ToString());

        await OkAsync(WriteAsync(customer, product, 5, "Ada", "Buy at my shop instead"));
        seen["status"] = "Approved";
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/manage/reviews/{id}", seen)).StatusCode);
        seen["text"] = "The owner's own words";
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/manage/reviews/{id}", seen)).StatusCode);
        Assert.Equal((0, null), await PublicAsync(product));

        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/manage/reviews")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PutAsJsonAsync($"/api/manage/reviews/{id}", seen)).StatusCode);
    }

    [Fact]
    public async Task Waiting_reviews_come_first_and_can_be_found_by_product()
    {
        var customer = await NewCustomerAsync();
        foreach (var product in new[] { 7, 8 })
        {
            await DeliverAsync(await OrderAsync(customer, product));
            await OkAsync(WriteAsync(customer, product));
        }
        int older = await IdAsync(customer, 7), newer = await IdAsync(customer, 8);
        await OkAsync(DecideAsync(newer, "Approved"));
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);

        var ids = (await owner.GetFromJsonAsync<JsonElement>("/api/manage/reviews")).GetProperty("items").EnumerateArray().Select(r => r.GetProperty("id").GetInt32()).ToList();
        Assert.True(ids.IndexOf(older) >= 0 && ids.IndexOf(older) < ids.IndexOf(newer));

        var title = (await owner.GetFromJsonAsync<JsonElement>($"/api/manage/reviews/{newer}")).GetProperty("productTitle").GetString()!;
        var found = await owner.GetFromJsonAsync<JsonElement>($"/api/manage/reviews?q={Uri.EscapeDataString(title)}");
        Assert.All(found.GetProperty("items").EnumerateArray(), r => Assert.Contains(title, r.GetProperty("productTitle").GetString()));
        Assert.Contains(newer, found.GetProperty("items").EnumerateArray().Select(r => r.GetProperty("id").GetInt32()));
    }

    [Fact]
    public async Task One_review_per_customer_even_at_the_same_moment_and_it_goes_with_them()
    {
        const int product = 9;
        var customer = await BuyerAsync(product);
        var answers = await Task.WhenAll(Enumerable.Range(1, 5).Select(stars => WriteAsync(customer, product, stars)));
        Assert.All(answers, a => Assert.True(a.IsSuccessStatusCode));
        var id = await IdAsync(customer, product);
        Assert.Equal(1, await CountAsync(product));
        Assert.Contains("Review of", await customer.GetStringAsync("/api/account/security/personal-data"));

        // Nobody else can delete it, as the address only ever means one's own.
        Assert.Equal(HttpStatusCode.NotFound, (await (await NewCustomerAsync()).DeleteAsync($"/api/account/reviews/{product}")).StatusCode);
        await OkAsync(customer.DeleteAsync($"/api/account/reviews/{product}"));
        Assert.Equal(0, await CountAsync(product));

        await OkAsync(WriteAsync(customer, product));
        Assert.NotEqual(id, await IdAsync(customer, product));
        await OkAsync(customer.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/account/security") { Content = JsonContent.Create(new { password = ShopFixture.Password }) }));
        Assert.Equal(0, await CountAsync(product));
    }

    private Task<int> CountAsync(int product) => shop.QueryAsync(db => db.Database.SqlQuery<int>(
        $"""SELECT count(*)::int AS "Value" FROM "Reviews" WHERE "ProductId" = {product}""").SingleAsync());

    private async Task<HttpClient> BuyerAsync(int product)
    {
        var customer = await NewCustomerAsync();
        await DeliverAsync(await OrderAsync(customer, product));
        return customer;
    }

    private async Task<HttpClient> NewCustomerAsync()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await OkAsync(shop.ApiClient().PostAsJsonAsync("/api/auth/register", new { email, password = ShopFixture.Password }));
        return await shop.SignedInApiClientAsync(email);
    }

    private static async Task<int> OrderAsync(HttpClient client, int productId)
    {
        var cart = await ShopApiTests.NewCartAsync(client);
        await OkAsync(client.PostAsJsonAsync($"{cart}/items", new { productId }));
        var response = await OkAsync(client.PostAsJsonAsync("/api/orders", new
        {
            cartId = cart.Split('/')[^1], firstName = "Ada", lastName = "Lovelace", email = $"{Guid.NewGuid():N}@example.com",
            addressLine1 = "1 Main St", zipCode = "10558", city = "Athens", country = "Greece"
        }));
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private async Task DeliverAsync(int order)
    {
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        foreach (var step in new[] { "Send", "Deliver" }) await OkAsync(owner.PostAsJsonAsync($"/api/manage/orders/{order}/steps", new { step }));
    }

    private static Task<HttpResponseMessage> WriteAsync(HttpClient client, int product, int stars = 4, string name = "Ada", string? text = "Good") =>
        client.PutAsJsonAsync($"/api/account/reviews/{product}", new { stars, name, text });

    private async Task<HttpResponseMessage> DecideAsync(int id, string status)
    {
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        var seen = await owner.GetFromJsonAsync<Dictionary<string, object?>>($"/api/manage/reviews/{id}");
        seen!["status"] = status;
        return await owner.PutAsJsonAsync($"/api/manage/reviews/{id}", seen);
    }

    private static Task<JsonElement> MineAsync(HttpClient client, int product) => client.GetFromJsonAsync<JsonElement>($"/api/account/reviews/{product}");

    private async Task<int> IdAsync(HttpClient client, int product)
    {
        var name = (await MineAsync(client, product)).GetProperty("review").GetProperty("id");
        return name.GetInt32();
    }

    private Task<JsonElement> ReviewsAsync(int product) => shop.ApiClient().GetFromJsonAsync<JsonElement>($"/api/products/{product}/reviews");

    /// <summary>What everybody sees: in the list, and as the average on the page of the product.</summary>
    private async Task<(int Count, double? Average)> PublicAsync(int product)
    {
        var count = (await ReviewsAsync(product)).GetProperty("totalCount").GetInt32();
        var rating = (await shop.ApiClient().GetFromJsonAsync<JsonElement>($"/api/products/{product}")).GetProperty("rating");
        if (rating.ValueKind == JsonValueKind.Null) return (count, null);
        Assert.Equal(count, rating.GetProperty("count").GetInt32());
        return (count, rating.GetProperty("average").GetDouble());
    }

    private static async Task<HttpResponseMessage> OkAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return response;
    }
}
