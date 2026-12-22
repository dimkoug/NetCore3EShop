using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace ShopProject.IntegrationTests;

public class RequestLimitTests(ShopFixture shop)
{
    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task A_mailbox_cannot_be_flooded_and_the_answer_does_not_tell()
    {
        var api = shop.ApiClient();
        var flooded = NewEmail();
        var last = NewEmail();
        foreach (var email in new[] { flooded, last })
            (await api.PostAsJsonAsync("/api/auth/register", new { email, password = ShopFixture.Password })).EnsureSuccessStatusCode();

        for (var i = 0; i < 6; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await api.PostAsJsonAsync("/api/auth/forgot-password", new { email = flooded })).StatusCode);
        for (var i = 0; i < 6; i++)
        {
            var response = await shop.Browser().SubmitAsync("/Identity/Account/ForgotPassword", new() { ["Input.Email"] = last });
            Assert.EndsWith("/ForgotPasswordConfirmation", response.RequestMessage!.RequestUri!.AbsolutePath);
        }

        // Emails go out in the order they were written, so nothing for the first address is still on its way.
        await shop.EmailsAsync(last, 3);
        Assert.Equal(3, (await shop.EmailsAsync(flooded, 3)).Count);
    }

    [Fact]
    public async Task Guests_can_place_only_so_many_orders_but_customers_can_go_on()
    {
        await using var api = shop.Api.WithWebHostBuilder(web => web.UseSetting("Shop:GuestOrdersPerHour", "1"));
        var email = NewEmail();
        var client = Client(api);
        Assert.Equal(HttpStatusCode.Created, (await OrderAsync(client, email)).StatusCode);

        var refused = await OrderAsync(client, email);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Contains("Try again in an hour, or sign in", await refused.Content.ReadAsStringAsync());

        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = ShopFixture.Password })).EnsureSuccessStatusCode();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = ShopFixture.Password });
        var token = (await login.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        Assert.Equal(HttpStatusCode.Created, (await OrderAsync(client, email)).StatusCode);
    }

    [Fact]
    public async Task The_mvc_shop_tells_a_guest_too()
    {
        await using var mvc = shop.Mvc.WithWebHostBuilder(web => web.UseSetting("Shop:GuestOrdersPerHour", "0"));
        var browser = mvc.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        await browser.GetAsync("/ShoppingCart/AddToShoppingCart?productId=1");

        var html = await browser.CheckOutAsync(new()
        {
            ["FirstName"] = "Ada", ["LastName"] = "Lovelace", ["AddressLine1"] = "1 Main St", ["ZipCode"] = "12345",
            ["City"] = "Athens", ["Email"] = NewEmail(), ["Country"] = "Greece"
        });

        Assert.Contains("Try again in an hour, or sign in", html);
    }

    /// <summary>nginx adds the address it sees at the end; what the visitor writes before it is not to be believed.</summary>
    [Fact]
    public async Task A_visitor_is_recognised_behind_the_proxy_and_cannot_pretend_to_be_another()
    {
        await using var api = shop.Api.WithWebHostBuilder(web => web
            .UseSetting("Shop:RequestsPerVisitorPerHour", "2")
            .ConfigureTestServices(services => services.AddSingleton<IStartupFilter, BehindProxy>()));

        Assert.Equal(HttpStatusCode.NoContent, await RegisterAsync("198.51.100.1, 203.0.113.7"));
        Assert.Equal(HttpStatusCode.NoContent, await RegisterAsync("198.51.100.2, 203.0.113.7, 172.18.0.1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await RegisterAsync("198.51.100.3, 203.0.113.7"));
        Assert.Equal(HttpStatusCode.NoContent, await RegisterAsync("203.0.113.8"));

        async Task<HttpStatusCode> RegisterAsync(string forwardedFor)
        {
            var client = Client(api);
            client.DefaultRequestHeaders.Add("X-Forwarded-For", forwardedFor);
            return (await client.PostAsJsonAsync("/api/auth/register", new { email = NewEmail(), password = ShopFixture.Password })).StatusCode;
        }
    }

    private static HttpClient Client(WebApplicationFactory<Api.Program> api) =>
        api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static async Task<HttpResponseMessage> OrderAsync(HttpClient client, string email)
    {
        var cart = await ShopApiTests.NewCartAsync(client);
        await client.PostAsJsonAsync($"{cart}/items", new { productId = 1 });
        return await client.PostAsJsonAsync("/api/orders", new
        {
            cartId = Guid.Parse(cart.Split('/')[^1]), firstName = "Ada", lastName = "Lovelace", addressLine1 = "1 Main St",
            zipCode = "12345", city = "Athens", email, country = "Greece"
        });
    }

    internal sealed class BehindProxy : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, rest) =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse("172.18.0.9");
                return rest(context);
            });
            next(app);
        };
    }
}
