using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace ShopProject.IntegrationTests;

/// <summary>The owner gives single products another price for a while.</summary>
public class SpecialPriceTests(ShopFixture shop)
{
    [Fact]
    public async Task The_owner_sets_changes_and_removes_special_prices()
    {
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        var product = await CreateAsync(owner, "products", new { title = $"Priced {Guid.NewGuid():N}", brandId = 1, price = 100, selectedCategories = new[] { 14 }, published = true });
        var offer = await CreateAsync(owner, "offers", Offer("SpecialPrices"));
        var prices = $"/api/manage/offers/{offer}/prices";

        Assert.Equal(HttpStatusCode.NoContent, (await PutAsync(80)).StatusCode);
        Assert.Equal(80, await PriceAsync());
        // At the same moment, as with a double click.
        var both = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => PutAsync(75)));
        Assert.All(both, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
        Assert.Equal(75, await PriceAsync());
        var listed = Assert.Single((await owner.GetFromJsonAsync<JsonElement>(prices)).EnumerateArray());
        Assert.Equal((product, 100m, 75m), (listed.GetProperty("productId").GetInt32(), listed.GetProperty("price").GetDecimal(), listed.GetProperty("offerPrice").GetDecimal()));

        foreach (var wrong in new[] { 100m, 120m, -1m }) Assert.Equal(HttpStatusCode.BadRequest, (await PutAsync(wrong)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PutAsJsonAsync($"{prices}/999999", new { price = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PutAsJsonAsync($"/api/manage/offers/999999/prices/{product}", new { price = 1 })).StatusCode);

        // The form of the offer keeps them.
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PutAsJsonAsync($"/api/manage/offers/{offer}", await owner.GetFromJsonAsync<JsonElement>($"/api/manage/offers/{offer}"))).StatusCode);
        Assert.Equal(75, await PriceAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"{prices}/{product}")).StatusCode);
        Assert.Null(await PriceAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await owner.DeleteAsync($"{prices}/{product}")).StatusCode);

        foreach (var path in new[] { $"offers/{offer}", $"products/{product}" }) await owner.DeleteAsync($"/api/manage/{path}");

        Task<HttpResponseMessage> PutAsync(decimal price) => owner.PutAsJsonAsync($"{prices}/{product}", new { price });
        async Task<decimal?> PriceAsync() =>
            (await shop.ApiClient().GetFromJsonAsync<JsonElement>($"/api/products/{product}")).GetProperty("offerPrice") is { ValueKind: JsonValueKind.Number } p ? p.GetDecimal() : null;
    }

    [Fact]
    public async Task Two_products_can_get_their_first_price_at_the_same_moment()
    {
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        var offer = await CreateAsync(owner, "offers", Offer("SpecialPrices", published: false));

        // Each twice, so that some meet the unique index.
        var answers = await Task.WhenAll(new[] { 1, 1, 1, 2, 2, 2 }.Select(id => owner.PutAsJsonAsync($"/api/manage/offers/{offer}/prices/{id}", new { price = 1 })));

        Assert.All(answers, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
        Assert.Equal(2, (await owner.GetFromJsonAsync<JsonElement>($"/api/manage/offers/{offer}/prices")).GetArrayLength());
        await owner.DeleteAsync($"/api/manage/offers/{offer}");
    }

    [Fact]
    public async Task Other_offers_have_no_special_prices_and_customers_cannot_set_them()
    {
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        var offer = await CreateAsync(owner, "offers", Offer("Basket", published: false));
        var client = await shop.SignedInApiClientAsync(ShopFixture.Client);

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/manage/offers/{offer}/prices/1", new { price = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/manage/offers/{offer}/prices/1", new { price = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/manage/offers/{offer}/prices")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"/api/manage/offers/{offer}/prices/1")).StatusCode);
        await owner.DeleteAsync($"/api/manage/offers/{offer}");
    }

    private static object Offer(string type, bool published = true) => new
    {
        title = "Prices", description = "-", startDate = "2020-01-01T00:00:00", endDate = "2100-01-01T00:00:00", published, type, value = 10
    };

    private static async Task<int> CreateAsync(HttpClient owner, string section, object body)
    {
        var response = await owner.PostAsJsonAsync($"/api/manage/{section}", body);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }
}
