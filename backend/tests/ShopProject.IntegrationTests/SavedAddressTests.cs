using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace ShopProject.IntegrationTests;

/// <summary>Addresses that customers keep for their next order.</summary>
public class SavedAddressTests(ShopFixture shop)
{
    [Fact]
    public async Task An_address_is_kept_when_the_customer_asks_for_it_the_last_one_first()
    {
        var customer = await NewCustomerAsync();
        await OrderAsync(customer, "Not kept", save: false);
        Assert.Empty(await StreetsAsync(customer));

        await OrderAsync(customer, "1 Main St", save: true);
        await OrderAsync(customer, "2 Side St", save: true);
        Assert.Equal(["2 Side St", "1 Main St"], await StreetsAsync(customer));

        // Used again, also with other spaces, it is the same address and now the last one.
        await OrderAsync(customer, " 1 Main St ", save: true);
        Assert.Equal(["1 Main St", "2 Side St"], await StreetsAsync(customer));

        var personal = await customer.GetStringAsync("/api/account/security/personal-data");
        Assert.Contains("2 Side St", personal);
    }

    [Fact]
    public async Task Only_the_last_ten_are_kept()
    {
        var customer = await NewCustomerAsync();
        for (var i = 1; i <= 11; i++) await OrderAsync(customer, $"{i} Main St", save: true);

        var streets = await StreetsAsync(customer);

        Assert.Equal((10, "11 Main St", "2 Main St"), (streets.Count, streets[0], streets[^1]));
    }

    [Fact]
    public async Task Nobody_else_sees_or_deletes_an_address()
    {
        var (customer, other) = (await NewCustomerAsync(), await NewCustomerAsync());
        await OrderAsync(customer, "1 Main St", save: true);
        var id = (await customer.GetFromJsonAsync<JsonElement>("/api/account/addresses"))[0].GetProperty("id").GetInt32();

        Assert.Empty(await StreetsAsync(other));
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/account/addresses/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await shop.ApiClient().GetAsync("/api/account/addresses")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await shop.ApiClient().DeleteAsync($"/api/account/addresses/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await customer.DeleteAsync($"/api/account/addresses/{id}")).StatusCode);
        Assert.Empty(await StreetsAsync(customer));
    }

    [Fact]
    public async Task A_guest_has_nowhere_to_keep_it_and_a_deleted_account_keeps_nothing()
    {
        await OrderAsync(shop.ApiClient(), "Guest St", save: true);
        var customer = await NewCustomerAsync();
        await OrderAsync(customer, "Gone St", save: true);

        var deleted = await customer.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/account/security") { Content = JsonContent.Create(new { password = ShopFixture.Password }) });

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(0, await shop.QueryAsync(db => db.Database.SqlQuery<int>(
            $"""SELECT count(*)::int AS "Value" FROM "SavedAddresses" WHERE "Details_AddressLine1" IN ('Guest St', 'Gone St')""").SingleAsync()));
    }

    private async Task<HttpClient> NewCustomerAsync()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        (await shop.ApiClient().PostAsJsonAsync("/api/auth/register", new { email, password = ShopFixture.Password })).EnsureSuccessStatusCode();
        return await shop.SignedInApiClientAsync(email);
    }

    private static async Task<List<string?>> StreetsAsync(HttpClient customer) =>
        [.. (await customer.GetFromJsonAsync<JsonElement>("/api/account/addresses")).EnumerateArray().Select(a => a.GetProperty("addressLine1").GetString())];

    private static async Task OrderAsync(HttpClient client, string street, bool save)
    {
        var cart = await ShopApiTests.NewCartAsync(client);
        (await client.PostAsJsonAsync($"{cart}/items", new { productId = 11 })).EnsureSuccessStatusCode();
        var response = await client.PostAsJsonAsync("/api/orders", new
        {
            cartId = cart.Split('/')[^1], firstName = "Ada", lastName = "Lovelace", email = "guest-of-addresses@example.com",
            addressLine1 = street, zipCode = "10558", city = "Athens", country = "Greece", saveAddress = save
        });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }
}
