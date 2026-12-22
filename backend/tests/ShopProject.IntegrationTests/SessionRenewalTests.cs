using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShopProject.Infrastructure.Sessions;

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

    [Fact]
    public async Task Signing_out_ends_the_session_and_all_its_tokens_but_no_other()
    {
        var client = shop.ApiClient();
        var email = $"{Guid.NewGuid():N}@example.com";
        var first = await RegisterAndLoginAsync(client, email);
        var renewed = await (await RefreshAsync(client, Refresh(first))).Content.ReadFromJsonAsync<JsonElement>();
        var other = await (await client.PostAsJsonAsync("/api/auth/login", new { email, password = ShopFixture.Password })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, await AccountAsync(renewed));

        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(HttpMethod.Post, "/api/auth/logout", renewed));

        foreach (var ended in new[] { first, renewed })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await AccountAsync(ended));
            Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, Refresh(ended))).StatusCode);
        }
        Assert.Equal(HttpStatusCode.OK, await AccountAsync(other));
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(client, Refresh(other))).StatusCode);
    }

    [Fact]
    public async Task Ended_sessions_are_forgotten_once_their_tokens_have_expired()
    {
        var old = Guid.NewGuid().ToString();
        await shop.QueryAsync(async db =>
        {
            db.Add(new EndedSession { Id = old, Until = DateTime.UtcNow.AddMinutes(-1) });
            return await db.SaveChangesAsync();
        });

        await SendAsync(HttpMethod.Post, "/api/auth/logout", await RegisterAndLoginAsync(shop.ApiClient()));

        Assert.False(await shop.QueryAsync(db => db.EndedSessions.AnyAsync(s => s.Id == old)));
        var until = await shop.QueryAsync(db => db.EndedSessions.MaxAsync(s => s.Until));
        Assert.InRange(until, DateTime.UtcNow.AddDays(13.9), DateTime.UtcNow.AddDays(14.1));
    }

    [Fact]
    public async Task Signing_out_needs_a_sign_in() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await shop.ApiClient().PostAsync("/api/auth/logout", null)).StatusCode);

    private Task<HttpStatusCode> AccountAsync(JsonElement tokens) => SendAsync(HttpMethod.Get, "/api/account", tokens);

    private async Task<HttpStatusCode> SendAsync(HttpMethod method, string url, JsonElement tokens)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new("Bearer", tokens.GetProperty("accessToken").GetString());
        return (await shop.ApiClient().SendAsync(request)).StatusCode;
    }

    private static string Refresh(JsonElement tokens) => tokens.GetProperty("refreshToken").GetString()!;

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
