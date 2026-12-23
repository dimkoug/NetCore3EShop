using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace ShopProject.IntegrationTests;

/// <summary>What customers keep for later, and products that go with others.</summary>
public class WishListTests(ShopFixture shop)
{
    [Fact]
    public async Task A_wish_list_belongs_to_one_customer_and_goes_with_them()
    {
        var (customer, other) = (await NewCustomerAsync(), await NewCustomerAsync());
        foreach (var id in new[] { 1, 4, 1 }) Assert.Equal(HttpStatusCode.NoContent, (await customer.PutAsync($"/api/account/wishes/{id}", null)).StatusCode);

        Assert.Equal([4, 1], await IdsAsync(customer, "/api/account/wishes"));
        Assert.Empty(await IdsAsync(other, "/api/account/wishes"));
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync("/api/account/wishes/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await customer.PutAsync("/api/account/wishes/999999", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await shop.ApiClient().GetAsync("/api/account/wishes")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await shop.ApiClient().PutAsync("/api/account/wishes/1", null)).StatusCode);
        Assert.Contains("Wish list", await customer.GetStringAsync("/api/account/security/personal-data"));

        Assert.Equal(HttpStatusCode.NoContent, (await customer.DeleteAsync("/api/account/wishes/4")).StatusCode);
        Assert.Equal([1], await IdsAsync(customer, "/api/account/wishes"));
        var gone = new HttpRequestMessage(HttpMethod.Delete, "/api/account/security") { Content = JsonContent.Create(new { password = ShopFixture.Password }) };
        Assert.Equal(HttpStatusCode.NoContent, (await customer.SendAsync(gone)).StatusCode);
    }

    [Fact]
    public async Task The_same_wish_at_the_same_moment_is_kept_once()
    {
        var customer = await NewCustomerAsync();

        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => customer.PutAsync("/api/account/wishes/2", null)));

        Assert.All(answers, a => Assert.Equal(HttpStatusCode.NoContent, a.StatusCode));
        Assert.Equal([2], await IdsAsync(customer, "/api/account/wishes"));
    }

    [Fact]
    public async Task Products_are_found_by_id_in_the_order_asked_for_without_hidden_ones()
    {
        var hidden = await shop.QueryAsync(db => db.Products.Where(p => !p.Published || p.Deleted).Select(p => p.Id).FirstOrDefaultAsync());

        Assert.Equal([4, 1, 2], await IdsAsync(shop.ApiClient(), $"/api/products/by-id?ids=4&ids=1&ids=999999&ids=2&ids=4&ids={hidden}"));
        Assert.Empty(await IdsAsync(shop.ApiClient(), "/api/products/by-id"));
        var many = string.Join("&", Enumerable.Range(1, 25).Select(i => $"ids={i}"));
        Assert.Equal(HttpStatusCode.BadRequest, (await shop.ApiClient().GetAsync($"/api/products/by-id?{many}")).StatusCode);
    }

    [Fact]
    public async Task Products_that_at_least_two_orders_have_in_common_are_suggested()
    {
        // Two that no other test orders together.
        const int product = 16, often = 17, once = 18;
        await OrderAsync(product, often, once);
        Assert.DoesNotContain(often, await TogetherAsync(product));

        var last = await OrderAsync(product, often);
        Assert.Contains(often, await TogetherAsync(product));
        Assert.DoesNotContain(once, await TogetherAsync(product));
        Assert.DoesNotContain(product, await TogetherAsync(product));

        // A cancelled order says nothing about what people buy.
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        Assert.True((await owner.PostAsJsonAsync($"/api/manage/orders/{last}/steps", new { step = "Cancel" })).IsSuccessStatusCode);
        Assert.DoesNotContain(often, await TogetherAsync(product));
    }

    private async Task<List<int>> TogetherAsync(int product) =>
        [.. (await shop.ApiClient().GetFromJsonAsync<JsonElement>($"/api/products/{product}")).GetProperty("boughtTogether").EnumerateArray().Select(p => p.GetProperty("id").GetInt32())];

    private static async Task<List<int>> IdsAsync(HttpClient client, string address) =>
        [.. (await client.GetFromJsonAsync<JsonElement>(address)).EnumerateArray().Select(p => p.GetProperty("id").GetInt32())];

    private async Task<HttpClient> NewCustomerAsync()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        (await shop.ApiClient().PostAsJsonAsync("/api/auth/register", new { email, password = ShopFixture.Password })).EnsureSuccessStatusCode();
        return await shop.SignedInApiClientAsync(email);
    }

    private async Task<int> OrderAsync(params int[] products)
    {
        var client = shop.ApiClient();
        var cart = await ShopApiTests.NewCartAsync(client);
        foreach (var productId in products) (await client.PostAsJsonAsync($"{cart}/items", new { productId })).EnsureSuccessStatusCode();
        var response = await client.PostAsJsonAsync("/api/orders", new
        {
            cartId = cart.Split('/')[^1], firstName = "Ada", lastName = "Lovelace", email = $"{Guid.NewGuid():N}@example.com",
            addressLine1 = "1 Main St", zipCode = "10558", city = "Athens", country = "Greece"
        });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }
}
