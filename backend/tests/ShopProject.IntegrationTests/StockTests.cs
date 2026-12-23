using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Promotions;

namespace ShopProject.IntegrationTests;

/// <summary>Products whose stock is counted. Each test has products of its own, which it hides at the end.</summary>
public class StockTests(ShopFixture shop) : IAsyncLifetime
{
    private readonly List<int> _products = [];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <summary>They cannot be deleted, because orders refer to them.</summary>
    public async ValueTask DisposeAsync() =>
        await shop.QueryAsync(db => db.Products.Where(p => _products.Contains(p.Id)).ExecuteUpdateAsync(set => set.SetProperty(p => p.Published, false)));

    [Fact]
    public async Task What_is_sold_out_can_no_longer_be_bought()
    {
        var id = await ProductAsync(stock: 2);
        var (visitor, slow) = (shop.ApiClient(), shop.ApiClient());
        Assert.Equal((false, 2), await ShownAsync(id));
        var slowCart = await CartAsync(slow, (id, 1));
        var cart = await CartAsync(visitor, (id, 2));
        await RefusedAsync(visitor.PostAsJsonAsync($"{cart}/items", new { productId = id }), "Only 2 of");

        await OkAsync(OrderAsync(visitor, cart));

        Assert.Equal(0, await StockAsync(id));
        Assert.Equal((true, null), await ShownAsync(id));
        var found = await visitor.GetFromJsonAsync<JsonElement>($"/api/products?q={await TitleAsync(id)}");
        Assert.True(found.GetProperty("items")[0].GetProperty("soldOut").GetBoolean());
        Assert.Equal(0, (await slow.GetFromJsonAsync<JsonElement>(slowCart)).GetProperty("lines")[0].GetProperty("left").GetInt32());
        await RefusedAsync(OrderAsync(slow, slowCart), "is sold out");
        await RefusedAsync(visitor.PostAsJsonAsync($"{await ShopApiTests.NewCartAsync(visitor)}/items", new { productId = id }), "is sold out");
    }

    [Fact]
    public async Task Orders_at_the_same_moment_never_sell_more_than_there_is()
    {
        var id = await ProductAsync(stock: 3);
        var visitors = Enumerable.Range(0, 6).Select(_ => shop.ApiClient()).ToList();
        var carts = new List<string>();
        foreach (var visitor in visitors) carts.Add(await CartAsync(visitor, (id, 1)));

        var answers = await Task.WhenAll(visitors.Select((visitor, i) => OrderAsync(visitor, carts[i])));

        Assert.Equal(3, answers.Count(a => a.StatusCode == HttpStatusCode.Created));
        Assert.Equal(3, answers.Count(a => a.StatusCode == HttpStatusCode.BadRequest));
        Assert.Equal(0, await StockAsync(id));
    }

    [Theory]
    [InlineData("Cancel", 5)]
    [InlineData("Send,Delete", 3)] // it has left the shop
    [InlineData("Delete", 5)]
    [InlineData("Cancel,Delete", 5)]
    public async Task Cancelled_goods_can_be_sold_again(string steps, int expected)
    {
        var id = await ProductAsync(stock: 5);
        var visitor = shop.ApiClient();
        var order = await OrderIdAsync(visitor, await CartAsync(visitor, (id, 2)));
        Assert.Equal(3, await StockAsync(id));

        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        foreach (var step in steps.Split(','))
            await OkAsync(step == "Delete" ? owner.DeleteAsync($"/api/manage/orders/{order}") : owner.PostAsJsonAsync($"/api/manage/orders/{order}/steps", new { step }));

        Assert.Equal(expected, await StockAsync(id));
    }

    [Fact]
    public async Task A_gift_that_ran_out_is_left_out_and_does_not_stop_the_order()
    {
        int bought = await ProductAsync(stock: null), gift = await ProductAsync(stock: 1);
        var offer = await shop.QueryAsync(async db =>
        {
            var added = new Offer(new OfferDetails("Gift of stock test", "-", DateTime.Today.AddDays(-1), DateTime.Today.AddDays(1), true, false,
                new OfferRule { Type = OfferType.Gift, Required = new OfferScope { Products = [bought] }, Rewarded = new OfferScope { Products = [gift] } }));
            db.Add(added);
            await db.SaveChangesAsync();
            return added.Id;
        });
        try
        {
            var visitor = shop.ApiClient();
            var first = await CartAsync(visitor, (bought, 1));
            Assert.Equal(1, (await visitor.GetFromJsonAsync<JsonElement>(first)).GetProperty("gifts").GetArrayLength());
            await OkAsync(OrderAsync(visitor, first));
            Assert.Equal(0, await StockAsync(gift));

            var second = await CartAsync(visitor, (bought, 1));
            Assert.Equal(0, (await visitor.GetFromJsonAsync<JsonElement>(second)).GetProperty("gifts").GetArrayLength());
            await OkAsync(OrderAsync(visitor, second));
        }
        finally
        {
            await shop.QueryAsync(db => db.Offers.Where(o => o.Id == offer).ExecuteDeleteAsync());
        }
    }

    [Fact]
    public async Task Owners_correct_the_stock_without_undoing_an_order_of_that_moment()
    {
        var id = await ProductAsync(stock: null);
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        Assert.Equal((false, null), await ShownAsync(id));

        await OkAsync(SetAsync(owner, 10, null));
        await RefusedAsync(SetAsync(owner, 12, 9), "changed");
        await RefusedAsync(SetAsync(owner, -1, 10), "Stock");
        Assert.Equal(10, await StockAsync(id));
        Assert.Equal(HttpStatusCode.Forbidden, (await SetAsync(await shop.SignedInApiClientAsync(ShopFixture.Client), 1, 10)).StatusCode);

        // The form of the product sends back what it once loaded.
        var form = await owner.GetFromJsonAsync<Dictionary<string, object?>>($"/api/manage/products/{id}");
        Assert.Equal(10, ((JsonElement)form!["stock"]!).GetInt32());
        (form["stock"], form["selectedCategories"]) = (99, new[] { await shop.QueryAsync(db => db.ShopCategories.Where(c => c.Title == "Accessories").Select(c => c.Id).SingleAsync()) });
        await OkAsync(owner.PutAsJsonAsync($"/api/manage/products/{id}", form));
        Assert.Equal(10, await StockAsync(id));

        await OkAsync(SetAsync(owner, null, 10));
        Assert.Null(await StockAsync(id));

        Task<HttpResponseMessage> SetAsync(HttpClient client, int? stock, int? expected) =>
            client.PutAsJsonAsync($"/api/manage/products/{id}/stock", new { stock, expected });
    }

    private async Task<int> ProductAsync(int? stock)
    {
        var id = await shop.QueryAsync(async db =>
        {
            var product = new Product(new ProductDetails($"Stock {Guid.NewGuid():N}", null, 1, 5, null, 9999, true, false, false));
            db.Add(product);
            await db.SaveChangesAsync();
            return product.Id;
        });
        _products.Add(id);
        if (stock is not null)
            await OkAsync((await shop.SignedInApiClientAsync(ShopFixture.Owner)).PutAsJsonAsync($"/api/manage/products/{id}/stock", new { stock, expected = (int?)null }));
        return id;
    }

    private Task<string> TitleAsync(int id) => shop.QueryAsync(db => db.Products.Where(p => p.Id == id).Select(p => p.Title).SingleAsync());

    private Task<int?> StockAsync(int id) =>
        shop.QueryAsync(db => db.Database.SqlQuery<int?>($"""SELECT "Stock" AS "Value" FROM "Products" WHERE "Id" = {id}""").SingleAsync());

    private async Task<(bool SoldOut, int? Left)> ShownAsync(int id)
    {
        var page = await shop.ApiClient().GetFromJsonAsync<JsonElement>($"/api/products/{id}");
        return (page.GetProperty("soldOut").GetBoolean(), page.GetProperty("left").Deserialize<int?>());
    }

    private static async Task<string> CartAsync(HttpClient client, (int ProductId, int Quantity) item)
    {
        var cart = await ShopApiTests.NewCartAsync(client);
        await OkAsync(client.PostAsJsonAsync($"{cart}/items", new { productId = item.ProductId, quantity = item.Quantity }));
        return cart;
    }

    private static Task<HttpResponseMessage> OrderAsync(HttpClient client, string cart) => client.PostAsJsonAsync("/api/orders", new
    {
        cartId = cart.Split('/')[^1], firstName = "Ada", lastName = "Lovelace", email = $"{Guid.NewGuid():N}@example.com",
        addressLine1 = "1 Main St", zipCode = "10558", city = "Athens", country = "Greece"
    });

    private static async Task<int> OrderIdAsync(HttpClient client, string cart) =>
        (await (await OkAsync(OrderAsync(client, cart))).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

    private static async Task<HttpResponseMessage> OkAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return response;
    }

    private static async Task RefusedAsync(Task<HttpResponseMessage> request, string reason)
    {
        var response = await request;
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(reason, await response.Content.ReadAsStringAsync());
    }
}
