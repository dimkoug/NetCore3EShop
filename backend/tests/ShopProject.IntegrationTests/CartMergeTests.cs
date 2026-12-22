using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace ShopProject.IntegrationTests;

/// <summary>Every account has one saved cart. What a visitor collected is added to it when signing in, in both shops.</summary>
public class CartMergeTests(ShopFixture shop)
{
    private const int Phone = 1;
    private const int Tee = 11;
    private readonly string _email = $"{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task Signing_in_to_the_mvc_shop_adds_the_visitors_cart_to_the_saved_one()
    {
        var first = shop.Browser();
        await AddAsync(first, Phone);
        await RegisterAsync(first);
        Assert.Equal([(Phone, 1)], await SavedAsync());

        var second = shop.Browser();
        await AddAsync(second, Phone);
        await AddAsync(second, Tee);
        await SignInAsync(second);

        Assert.Equal([(Phone, 2), (Tee, 1)], await SavedAsync());
        var title = await shop.QueryAsync(db => db.Products.Where(p => p.Id == Tee).Select(p => p.Title).SingleAsync());
        Assert.Contains(title, await second.GetStringAsync("/ShoppingCart"));
        // The first browser is signed in to the same account and sees the same cart.
        Assert.Contains(title, await first.GetStringAsync("/ShoppingCart"));
    }

    [Fact]
    public async Task Signing_in_again_adds_nothing_twice_and_an_empty_browser_gets_the_saved_cart()
    {
        var browser = shop.Browser();
        await AddAsync(browser, Phone);
        await RegisterAsync(browser);
        await SignInAsync(browser);
        Assert.Equal([(Phone, 1)], await SavedAsync());

        var other = shop.Browser();
        await SignInAsync(other);

        Assert.Contains("Aurora One", await other.GetStringAsync("/ShoppingCart"));
    }

    /// <summary>For example two tabs, or a double click. Neither cart may get lost, whichever comes first.</summary>
    [Fact]
    public async Task Signing_in_twice_at_the_same_moment_keeps_both_carts()
    {
        (await shop.ApiClient().PostAsJsonAsync("/api/auth/register", new { email = _email, password = ShopFixture.Password })).EnsureSuccessStatusCode();
        var browsers = Enumerable.Range(0, 3).Select(_ => shop.Browser()).ToList();
        foreach (var browser in browsers) await AddAsync(browser, Phone);

        await Task.WhenAll(browsers.Select(SignInAsync));

        Assert.Equal([(Phone, 3)], await SavedAsync());
    }

    [Fact]
    public async Task Signing_out_leaves_the_cart_with_the_account()
    {
        var browser = shop.Browser();
        await RegisterAsync(browser);
        await AddAsync(browser, Phone);

        await browser.SubmitAsync("/Identity/Account/Logout", new(), formPage: "/");

        Assert.Contains("Your cart is empty.", await browser.GetStringAsync("/ShoppingCart"));
        Assert.Equal([(Phone, 1)], await SavedAsync());
    }

    [Fact]
    public async Task The_mvc_checkout_continues_with_the_merged_cart()
    {
        var browser = shop.Browser();
        await RegisterAsync(browser);
        await AddAsync(browser, Tee);
        await browser.SubmitAsync("/Identity/Account/Logout", new(), formPage: "/");
        await AddAsync(browser, Phone);
        await SignInAsync(browser);

        var html = await browser.CheckOutAsync(new()
        {
            ["FirstName"] = "Ada", ["LastName"] = "Lovelace", ["AddressLine1"] = "1 Main St", ["ZipCode"] = "12345",
            ["City"] = "Athens", ["Email"] = _email, ["Country"] = "Greece"
        });

        Assert.Contains("Your order number is", html);
        var order = await shop.QueryAsync(db => db.Orders.Include(o => o.Lines).SingleAsync(o => o.Customer.Email == _email));
        Assert.Equal([Phone, Tee], order.Lines.Select(l => l.ProductId).Order());
        Assert.Empty(await SavedAsync());
    }

    [Fact]
    public async Task The_api_merges_into_the_same_saved_cart()
    {
        var browser = shop.Browser();
        await RegisterAsync(browser);
        await AddAsync(browser, Phone);

        var visitor = await VisitorCartAsync(shop.ApiClient(), Tee);
        var api = await shop.SignedInApiClientAsync(_email);
        var merged = await ClaimAsync(api, visitor);

        Assert.Equal([(Phone, 1), (Tee, 1)], Lines(merged));
        Assert.Empty(Lines(await api.GetFromJsonAsync<JsonElement>($"/api/carts/{visitor}")));
        // Once more, also with the saved cart itself or with none.
        var id = merged.GetProperty("id").GetGuid();
        foreach (var again in new Guid?[] { visitor, id, null })
        {
            var cart = await ClaimAsync(api, again);
            Assert.Equal(id, cart.GetProperty("id").GetGuid());
            Assert.Equal([(Phone, 1), (Tee, 1)], Lines(cart));
        }
    }

    [Fact]
    public async Task The_cart_of_another_account_is_left_alone()
    {
        await RegisterAsync(shop.Browser());
        var visitor = await VisitorCartAsync(shop.ApiClient(), Phone);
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

    private static async Task AddAsync(HttpClient browser, int product) =>
        (await browser.GetAsync($"/ShoppingCart/AddToShoppingCart?productId={product}")).EnsureSuccessStatusCode();

    private async Task RegisterAsync(HttpClient browser)
    {
        var response = await browser.SubmitAsync("/Identity/Account/Register", new()
        {
            ["Input.Email"] = _email, ["Input.Password"] = ShopFixture.Password, ["Input.ConfirmPassword"] = ShopFixture.Password
        });
        Assert.Contains("id=\"logout\"", await response.Content.ReadAsStringAsync());
    }

    private async Task SignInAsync(HttpClient browser)
    {
        var response = await browser.SubmitAsync("/Identity/Account/Login", new()
        {
            ["Input.Email"] = _email, ["Input.Password"] = ShopFixture.Password
        });
        Assert.Contains("id=\"logout\"", await response.Content.ReadAsStringAsync());
    }

    private static async Task<Guid> VisitorCartAsync(HttpClient api, int product)
    {
        var cart = await ShopApiTests.NewCartAsync(api);
        (await api.PostAsJsonAsync($"{cart}/items", new { productId = product })).EnsureSuccessStatusCode();
        return Guid.Parse(cart.Split('/')[^1]);
    }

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
