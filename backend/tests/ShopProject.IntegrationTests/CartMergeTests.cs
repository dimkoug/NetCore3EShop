using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace ShopProject.IntegrationTests;

/// <summary>Every account has one saved cart. What a visitor collected is added to it when signing in.</summary>
public class CartMergeTests(ShopFixture shop)
{
    private const int Phone = 1;
    private const int Tee = 11;
    private readonly string _email = $"{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task Signing_in_adds_the_visitors_cart_to_the_saved_one_on_every_device()
    {
        await RegisterAsync();
        var first = await shop.SignedInApiClientAsync(_email);
        var saved = await ClaimAsync(first, await VisitorCartAsync(Phone));
        Assert.Equal([(Phone, 1)], await SavedAsync());

        var second = await shop.SignedInApiClientAsync(_email);
        var merged = await ClaimAsync(second, await VisitorCartAsync(Phone, Tee));

        Assert.Equal([(Phone, 2), (Tee, 1)], Lines(merged));
        Assert.Equal([(Phone, 2), (Tee, 1)], await SavedAsync());
        // The first device has the same cart.
        Assert.Equal([(Phone, 2), (Tee, 1)], Lines(await first.GetFromJsonAsync<JsonElement>($"/api/carts/{Id(saved)}")));
        Assert.Equal([(Phone, 2), (Tee, 1)], Lines(await ClaimAsync(await shop.SignedInApiClientAsync(_email), null)));
    }

    [Fact]
    public async Task Signing_in_again_adds_nothing_twice()
    {
        await RegisterAsync();
        var visitor = await VisitorCartAsync(Phone, Tee);
        var api = await shop.SignedInApiClientAsync(_email);
        var merged = await ClaimAsync(api, visitor);

        Assert.Empty(Lines(await api.GetFromJsonAsync<JsonElement>($"/api/carts/{visitor}")));
        // Once more, also with the saved cart itself or with none.
        foreach (var again in new Guid?[] { visitor, Id(merged), null })
        {
            var cart = await ClaimAsync(api, again);
            Assert.Equal(Id(merged), Id(cart));
            Assert.Equal([(Phone, 1), (Tee, 1)], Lines(cart));
        }
    }

    [Fact]
    public async Task Signing_out_leaves_the_cart_with_the_account()
    {
        await RegisterAsync();
        var api = await shop.SignedInApiClientAsync(_email);
        await ClaimAsync(api, await VisitorCartAsync(Phone));

        (await api.PostAsync("/api/auth/logout", null)).EnsureSuccessStatusCode();

        Assert.Equal([(Phone, 1)], await SavedAsync());
    }

    [Fact]
    public async Task The_merged_cart_can_be_ordered()
    {
        await RegisterAsync();
        await ClaimAsync(await shop.SignedInApiClientAsync(_email), await VisitorCartAsync(Tee));
        var api = await shop.SignedInApiClientAsync(_email);
        var cart = await ClaimAsync(api, await VisitorCartAsync(Phone));

        var response = await api.PostAsJsonAsync("/api/orders", ShopApiTests.Order(Id(cart)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var order = await shop.QueryAsync(db => db.Orders.Include(o => o.Lines).SingleAsync(o => o.Id == id));
        Assert.Equal([Phone, Tee], order.Lines.Select(l => l.ProductId).Order());
        Assert.Empty(await SavedAsync());
    }

    [Fact]
    public async Task The_cart_of_another_account_is_left_alone()
    {
        await RegisterAsync();
        var visitor = await VisitorCartAsync(Phone);
        var api = await shop.SignedInApiClientAsync(_email);
        var first = (await ClaimAsync(api, visitor)).GetProperty("id").GetGuid();

        var second = await shop.SignedInApiClientAsync(ShopFixture.Client);
        var other = await ClaimAsync(second, first);

        Assert.NotEqual(first, other.GetProperty("id").GetGuid());
        Assert.Equal([(Phone, 1)], await SavedAsync());
    }

    [Fact]
    public async Task Only_signed_in_customers_have_a_saved_cart()
    {
        var response = await shop.ApiClient().PostAsJsonAsync("/api/carts/mine", new { cartId = (Guid?)null });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task RegisterAsync() =>
        (await shop.ApiClient().PostAsJsonAsync("/api/auth/register", new { email = _email, password = ShopFixture.Password })).EnsureSuccessStatusCode();

    private async Task<Guid> VisitorCartAsync(params int[] products)
    {
        var visitor = shop.ApiClient();
        var cart = await ShopApiTests.NewCartAsync(visitor);
        foreach (var productId in products) (await visitor.PostAsJsonAsync($"{cart}/items", new { productId })).EnsureSuccessStatusCode();
        return Guid.Parse(cart.Split('/')[^1]);
    }

    private static Guid Id(JsonElement cart) => cart.GetProperty("id").GetGuid();

    private static async Task<JsonElement> ClaimAsync(HttpClient api, Guid? cart)
    {
        var response = await api.PostAsJsonAsync("/api/carts/mine", new { cartId = cart });
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static List<(int, int)> Lines(JsonElement cart) =>
        [.. cart.GetProperty("lines").EnumerateArray().Select(l => (l.GetProperty("productId").GetInt32(), l.GetProperty("quantity").GetInt32())).Order()];

    private async Task<List<(int, int)>> SavedAsync()
    {
        var cart = await shop.QueryAsync(async db =>
        {
            var user = await db.Users.Where(u => u.Email == _email).Select(u => u.Id).SingleAsync();
            return await db.ShoppingCarts.Include(c => c.Items).SingleAsync(c => c.UserId == user);
        });
        return [.. cart.Items.Select(i => (i.ProductId, i.Quantity)).Order()];
    }
}
