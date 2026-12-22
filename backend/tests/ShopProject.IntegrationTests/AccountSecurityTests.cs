using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ShopProject.IntegrationTests;

/// <summary>Ways in which somebody could try to take over an account.</summary>
public class AccountSecurityTests(ShopFixture shop)
{
    private const string Wrong = "Wr0ng-guess!";
    private readonly string _email = $"{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task Guessing_a_password_in_the_mvc_shop_locks_the_account()
    {
        await RegisterAsync(_email);
        var browser = shop.Browser();
        for (var i = 0; i < 5; i++) await SignInAsync(browser, _email, Wrong);

        var response = await SignInAsync(browser, _email, ShopFixture.Password);

        Assert.EndsWith("/Lockout", response.RequestMessage!.RequestUri!.AbsolutePath);
    }

    /// <summary>With one common password for many accounts, no single account would be locked.</summary>
    [Fact]
    public async Task One_visitor_cannot_try_many_accounts()
    {
        await RegisterAsync(_email);
        await using var api = shop.Api.WithWebHostBuilder(Limited);
        await using var mvc = shop.Mvc.WithWebHostBuilder(Limited);
        var client = Client(api, "203.0.113.20");
        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, $"{i}-{_email}", Wrong)).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginAsync(client, _email, ShopFixture.Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(Client(api, "203.0.113.21"), _email, ShopFixture.Password)).StatusCode);

        var browser = Client(mvc, "203.0.113.20");
        for (var i = 0; i < 2; i++) await SignInAsync(browser, $"{i}-{_email}", Wrong);
        var refused = await (await SignInAsync(browser, _email, ShopFixture.Password)).Content.ReadAsStringAsync();
        Assert.Contains("too many failed", refused);
        Assert.DoesNotContain("id=\"logout\"", refused);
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
    public async Task Changing_the_email_address_needs_the_password()
    {
        await RegisterAsync(_email);
        var browser = await shop.SignedInBrowserAsync(_email);
        var wanted = $"new-{_email}";

        var refused = await (await ChangeEmailAsync(browser, wanted, Wrong)).Content.ReadAsStringAsync();
        Assert.Contains("Incorrect password.", refused);

        await ChangeEmailAsync(browser, wanted, ShopFixture.Password);
        // Only the second request sent an email.
        await browser.GetAsync(await ConfirmationAsync(wanted));
        Assert.Equal(1, await AccountsAsync(wanted));
        Assert.Single(await shop.EmailsAsync(wanted));
    }

    [Fact]
    public async Task Customers_are_told_about_a_new_password_once_it_is_set()
    {
        await RegisterAsync(_email);
        var browser = await shop.SignedInBrowserAsync(_email);
        await ChangePasswordAsync(Wrong);
        await ChangePasswordAsync(ShopFixture.Password);

        // The refused attempt came first, so its message would have arrived too.
        var (subject, html) = Assert.Single(await shop.EmailsAsync(_email));
        Assert.Equal("Your password was changed", subject);
        Assert.Contains("If it was not you", html);

        Task<HttpResponseMessage> ChangePasswordAsync(string old) => browser.SubmitAsync("/Identity/Account/Manage/ChangePassword", new()
        {
            ["Input.OldPassword"] = old, ["Input.NewPassword"] = "N3w-Passw0rd!", ["Input.ConfirmPassword"] = "N3w-Passw0rd!"
        });
    }

    [Fact]
    public async Task Customers_are_told_about_a_password_that_was_reset_in_the_react_shop()
    {
        await RegisterAsync(_email);
        var api = shop.ApiClient();
        await api.PostAsJsonAsync("/api/auth/forgot-password", new { email = _email });
        var link = WebUtility.HtmlDecode(Regex.Match((await shop.EmailsAsync(_email))[0].Html, "code=([^\"&]+)").Groups[1].Value);

        await api.PostAsJsonAsync("/api/auth/reset-password", new { email = _email, code = Uri.UnescapeDataString(link), password = "N3w-Passw0rd!" });

        Assert.Contains(await shop.EmailsAsync(_email, 2), e => e.Subject == "Your password was changed");
    }

    [Fact]
    public async Task The_old_address_is_told_about_a_new_one()
    {
        await RegisterAsync(_email);
        var wanted = $"{Guid.NewGuid():N}@example.com"; // the search for emails also finds longer addresses
        var browser = await shop.SignedInBrowserAsync(_email);
        await ChangeEmailAsync(browser, wanted, ShopFixture.Password);
        await browser.GetAsync(await ConfirmationAsync(wanted));

        var (subject, html) = Assert.Single(await shop.EmailsAsync(_email));
        Assert.Equal("Your email address was changed", subject);
        Assert.DoesNotContain(wanted, html);
    }

    /// <summary>Two accounts with one address: the owner of the address could no longer reset the password.</summary>
    [Fact]
    public async Task An_address_cannot_be_taken_from_another_account()
    {
        var attacker = $"attacker-{_email}";
        await RegisterAsync(_email);
        await RegisterAsync(attacker);
        await ChangeEmailAsync(await shop.SignedInBrowserAsync(attacker), _email, ShopFixture.Password);

        // The victim follows the link that the attacker had sent.
        var victim = shop.Browser();
        var page = await victim.GetStringAsync(await ConfirmationAsync(_email));

        Assert.DoesNotContain("id=\"logout\"", page);
        Assert.Equal(1, await AccountsAsync(_email));
        Assert.Equal(1, await AccountsAsync(attacker));
    }

    /// <summary>A proxy in front handles HTTPS. The browser must still never send the sign-in over plain HTTP.</summary>
    [Fact]
    public async Task Cookies_are_only_for_https_behind_a_proxy_that_handles_it()
    {
        await RegisterAsync(_email);
        await using var mvc = shop.Mvc.WithWebHostBuilder(web => web.ConfigureTestServices(s => s.AddSingleton<IStartupFilter, RequestLimitTests.BehindProxy>()));
        var browser = mvc.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("http://localhost"), AllowAutoRedirect = false });
        browser.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.23");
        browser.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        var response = await SignInAsync(browser, _email, ShopFixture.Password);

        var cookies = response.Headers.GetValues("Set-Cookie").Where(c => c.StartsWith(".AspNetCore.Identity") || c.StartsWith("cart=")).ToList();
        Assert.Equal(2, cookies.Count);
        Assert.All(cookies, c => Assert.Contains("; secure", c));
        Assert.All(cookies, c => Assert.Contains("; httponly", c));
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

    private static Task<HttpResponseMessage> SignInAsync(HttpClient browser, string email, string password) =>
        browser.SubmitAsync("/Identity/Account/Login", new() { ["Input.Email"] = email, ["Input.Password"] = password });

    private static Task<HttpResponseMessage> ChangeEmailAsync(HttpClient browser, string email, string password) =>
        browser.SubmitAsync("/Identity/Account/Manage/Email?handler=ChangeEmail",
            new() { ["Input.NewEmail"] = email, ["Input.Password"] = password }, formPage: "/Identity/Account/Manage/Email");

    /// <summary>The path of the link in the newest email.</summary>
    private async Task<string> ConfirmationAsync(string email)
    {
        var html = (await shop.EmailsAsync(email))[0].Html;
        return WebUtility.HtmlDecode(Regex.Match(html, "href=\"https://shop.example([^\"]+)\"").Groups[1].Value);
    }

    private Task<int> AccountsAsync(string email) =>
        shop.QueryAsync(db => db.Users.CountAsync(u => u.NormalizedEmail == email.ToUpperInvariant()));
}
