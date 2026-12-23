using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace ShopProject.IntegrationTests;

/// <summary>Ways in which somebody could try to take over an account.</summary>
public class AccountSecurityTests(ShopFixture shop)
{
    private const string Wrong = "Wr0ng-guess!";
    private readonly string _email = $"{Guid.NewGuid():N}@example.com";

    /// <summary>With one common password for many accounts, no single account would be locked.</summary>
    [Fact]
    public async Task One_visitor_cannot_try_many_accounts()
    {
        await RegisterAsync(_email);
        await using var api = shop.Api.WithWebHostBuilder(Limited);
        var client = Client(api, "203.0.113.20");
        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, $"{i}-{_email}", Wrong)).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginAsync(client, _email, ShopFixture.Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(Client(api, "203.0.113.21"), _email, ShopFixture.Password)).StatusCode);
    }

    [Fact]
    public async Task Signing_in_correctly_is_not_limited()
    {
        await RegisterAsync(_email);
        await using var api = shop.Api.WithWebHostBuilder(Limited);
        var client = Client(api, "203.0.113.22");

        for (var i = 0; i < 4; i++)
            Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, _email, ShopFixture.Password)).StatusCode);
    }

    /// <summary>Somebody may have planted the id of a cart in the browser, or used the browser before.</summary>
    [Fact]
    public async Task A_cart_id_known_from_before_does_not_open_the_saved_cart()
    {
        await RegisterAsync(_email);
        var attacker = shop.ApiClient();
        var known = await ShopApiTests.NewCartAsync(attacker);
        await attacker.PostAsJsonAsync($"{known}/items", new { productId = 1 });
        var id = Guid.Parse(known.Split('/')[^1]);

        var customer = await shop.SignedInApiClientAsync(_email);
        var response = await customer.PostAsJsonAsync("/api/carts/mine", new { cartId = id });

        var saved = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual(id, saved.GetProperty("id").GetGuid());
        Assert.Equal(1, saved.GetProperty("lines").GetArrayLength());
        Assert.Equal(0, (await attacker.GetFromJsonAsync<JsonElement>(known)).GetProperty("lines").GetArrayLength());
    }

    [Fact]
    public async Task Customers_are_told_about_a_password_that_was_reset()
    {
        await RegisterAsync(_email);
        var api = shop.ApiClient();
        await api.PostAsJsonAsync("/api/auth/forgot-password", new { email = _email });
        var link = WebUtility.HtmlDecode(Regex.Match((await shop.EmailsAsync(_email))[0].Html, "code=([^\"&]+)").Groups[1].Value);

        await api.PostAsJsonAsync("/api/auth/reset-password", new { email = _email, code = Uri.UnescapeDataString(link), password = "N3w-Passw0rd!" });

        Assert.Contains(await shop.EmailsAsync(_email, 2), e => e.Subject == "Your password was changed");
    }

    private static void Limited(IWebHostBuilder web) => web
        .UseSetting("Shop:RequestsPerVisitorPerHour", "2")
        .ConfigureTestServices(services => services.AddSingleton<IStartupFilter, RequestLimitTests.BehindProxy>());

    private static HttpClient Client<T>(WebApplicationFactory<T> app, string visitor) where T : class
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Forwarded-For", visitor);
        return client;
    }

    private async Task RegisterAsync(string email) =>
        (await shop.ApiClient().PostAsJsonAsync("/api/auth/register", new { email, password = ShopFixture.Password })).EnsureSuccessStatusCode();

    private static Task<HttpResponseMessage> LoginAsync(HttpClient api, string email, string password) =>
        api.PostAsJsonAsync("/api/auth/login", new { email, password });
}
