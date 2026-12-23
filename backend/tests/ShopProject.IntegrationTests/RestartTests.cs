using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ShopProject.IntegrationTests;

/// <summary>Customers must not notice that the API was restarted, or which of several copies answers.</summary>
public class RestartTests(ShopFixture shop)
{
    [Fact]
    public async Task The_cart_and_the_sign_in_survive()
    {
        var before = shop.ApiClient();
        var login = await before.PostAsJsonAsync("/api/auth/login", new { email = ShopFixture.Client, password = ShopFixture.Password });
        var tokens = await login.Content.ReadFromJsonAsync<JsonElement>();
        var cart = await ShopApiTests.NewCartAsync(before);
        await before.PostAsJsonAsync($"{cart}/items", new { productId = 1 });

        await using var restarted = shop.Api.WithWebHostBuilder(web => web.UseSetting("Restarted", "yes"));
        var after = restarted.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        Assert.Equal(1, (await after.GetFromJsonAsync<JsonElement>(cart)).GetProperty("lines").GetArrayLength());
        var renewed = await after.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = tokens.GetProperty("refreshToken").GetString() });
        Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);
        after.DefaultRequestHeaders.Authorization = new("Bearer", tokens.GetProperty("accessToken").GetString());
        Assert.Equal(HttpStatusCode.OK, (await after.GetAsync("/api/account")).StatusCode);
    }
}
