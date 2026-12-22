using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace ShopProject.IntegrationTests;

public class SessionRenewalTests(ShopFixture shop)
{
    [Fact]
    public async Task A_refresh_token_gives_a_new_access_token()
    {
        var client = shop.ApiClient();
        var signedIn = await RegisterAndLoginAsync(client);

        var response = await RefreshAsync(client, signedIn.GetProperty("refreshToken").GetString()!);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var renewed = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new("Bearer", renewed.GetProperty("accessToken").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/account")).StatusCode);
        Assert.NotEmpty(renewed.GetProperty("refreshToken").GetString()!);
    }

    [Fact]
    public async Task Other_tokens_are_refused()
    {
        var client = shop.ApiClient();
        var signedIn = await RegisterAndLoginAsync(client);

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, "made-up")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, signedIn.GetProperty("accessToken").GetString()!)).StatusCode);
    }

    [Fact]
    public async Task A_new_password_ends_older_sessions()
    {
        var client = shop.ApiClient();
        var email = $"{Guid.NewGuid():N}@example.com";
        var signedIn = await RegisterAndLoginAsync(client, email);
        await using (var scope = shop.Api.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var user = await users.FindByEmailAsync(email);
            Assert.True((await users.ChangePasswordAsync(user!, ShopFixture.Password, "N3w-Passw0rd!")).Succeeded);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, signedIn.GetProperty("refreshToken").GetString()!)).StatusCode);
    }

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string refreshToken) =>
        client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken });

    private static async Task<JsonElement> RegisterAndLoginAsync(HttpClient client, string? email = null)
    {
        email ??= $"{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = ShopFixture.Password })).EnsureSuccessStatusCode();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = ShopFixture.Password });
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
