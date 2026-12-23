using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ShopProject.Application.Common;

namespace ShopProject.IntegrationTests;

public class OrderNotificationTests(ShopFixture shop)
{
    /// <summary>The order comes in through the API, the owner is connected to the shop: two separate programs.</summary>
    [Fact]
    public async Task An_owner_hears_of_an_order_at_once()
    {
        await using var connection = await ConnectionAsync(ShopFixture.Owner);
        var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<JsonElement>("OrderPlaced", received.SetResult);
        await connection.StartAsync();

        var customer = await shop.SignedInApiClientAsync(ShopFixture.Client);
        var cart = await ShopApiTests.NewCartAsync(customer);
        // As a visitor: what the customer adds goes to the saved cart, where other tests may have left something.
        await shop.ApiClient().PostAsJsonAsync($"{cart}/items", new { productId = 11 });
        var response = await customer.PostAsJsonAsync("/api/orders", ShopApiTests.Order(Guid.Parse(cart.Split('/')[^1])));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var message = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(id, message.GetProperty("orderId").GetInt32());
        Assert.Equal("Ada Lovelace", message.GetProperty("customerName").GetString());
        Assert.Equal(24.89m, message.GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task Only_the_management_area_shows_notifications()
    {
        var owner = await shop.SignedInBrowserAsync(ShopFixture.Owner);

        Assert.Contains("order-notifications.js", await owner.GetStringAsync("/Cms"));
        Assert.DoesNotContain("order-notifications.js", await shop.Browser().GetStringAsync("/"));
    }

    [Theory]
    [InlineData(ShopFixture.Client, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Nobody_else_can_listen_in(string? email, HttpStatusCode expected)
    {
        await using var connection = await ConnectionAsync(email);

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => connection.StartAsync());

        Assert.Equal(expected, error.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_owner_connected_to_the_api_hears_of_an_order_in_either_shop(bool inMvc)
    {
        await using var connection = ApiConnection(await TokenAsync(ShopFixture.Owner));
        var name = $"Ada {Guid.NewGuid():N}";
        var received = Received(connection, name);
        await connection.StartAsync(TestContext.Current.CancellationToken);

        var id = inMvc ? await OrderInMvcAsync(name) : await OrderThroughApiAsync(name);

        var message = await received.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(id, message.GetProperty("orderId").GetInt32());
        Assert.Equal(name + " Lovelace", message.GetProperty("customerName").GetString());
    }

    [Fact]
    public async Task The_api_announces_orders_again_after_the_database_connection_broke()
    {
        await using var connection = ApiConnection(await TokenAsync(ShopFixture.Owner));
        var name = $"Ada {Guid.NewGuid():N}";
        var received = Received(connection, name);
        await connection.StartAsync(TestContext.Current.CancellationToken);
        var broken = await ListenersAsync();
        Assert.NotEmpty(broken);

        await shop.QueryAsync(db => db.Database.SqlQuery<bool>(
            $"SELECT pg_terminate_backend(pid) AS \"Value\" FROM unnest({broken}) AS pid").ToListAsync());
        // Both shops listen again after a pause.
        for (var attempt = 0; (await ListenersAsync()).Except(broken).Count() < 2; attempt++)
        {
            Assert.True(attempt < 100, "Nobody listens for orders again");
            await Task.Delay(200, TestContext.Current.CancellationToken);
        }
        await OrderThroughApiAsync(name);

        await received.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(ShopFixture.Client, HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Nobody_else_can_connect_to_the_api(string? email, HttpStatusCode expected)
    {
        await using var connection = ApiConnection(email is null ? null : await TokenAsync(email));

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => connection.StartAsync());

        Assert.Equal(expected, error.StatusCode);
    }

    [Fact]
    public async Task An_ended_sign_in_cannot_connect()
    {
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        var token = owner.DefaultRequestHeaders.Authorization!.Parameter!;
        await AssertConnectsAsync(token);

        (await owner.PostAsync("/api/auth/logout", null)).EnsureSuccessStatusCode();

        await AssertRefusedAsync(token);
    }

    /// <summary>For example after a new password.</summary>
    [Fact]
    public async Task An_outdated_sign_in_cannot_connect()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        (await shop.ApiClient().PostAsJsonAsync("/api/auth/register", new { email, password = ShopFixture.Password })).EnsureSuccessStatusCode();
        await using var scope = shop.Api.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = (await users.FindByEmailAsync(email))!;
        await users.AddToRoleAsync(user, Roles.Owner);
        try
        {
            var token = await TokenAsync(email);
            await AssertConnectsAsync(token);

            await users.UpdateSecurityStampAsync(user);

            await AssertRefusedAsync(token);
        }
        finally
        {
            await users.DeleteAsync(user);
        }
    }

    [Fact]
    public async Task A_connection_ends_with_its_access_token()
    {
        await using var api = shop.Api.WithWebHostBuilder(web => web.ConfigureTestServices(services =>
            services.Configure<BearerTokenOptions>(IdentityConstants.BearerScheme,
                options => options.BearerTokenExpiration = TimeSpan.FromSeconds(10))));
        await using var connection = ApiConnection(await TokenAsync(ShopFixture.Owner, api), api);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.Closed += _ =>
        {
            closed.SetResult();
            return Task.CompletedTask;
        };
        await connection.StartAsync(TestContext.Current.CancellationToken);

        await closed.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("/api/account")]
    [InlineData("/api/manage/orders")]
    public async Task A_token_in_the_address_counts_only_for_the_hub(string address)
    {
        var token = await TokenAsync(ShopFixture.Owner);

        var response = await shop.ApiClient().GetAsync($"{address}?access_token={Uri.EscapeDataString(token)}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>Also not when somebody turns the logs up to look for a problem.</summary>
    [Fact]
    public async Task A_token_in_the_address_is_not_logged()
    {
        var log = new CapturedLog();
        await using var api = shop.Api.WithWebHostBuilder(web => web
            .UseSetting("Logging:LogLevel:Default", "Trace").UseSetting("Logging:LogLevel:Microsoft", "Trace")
            .ConfigureLogging(logging => logging.AddProvider(log)));
        var token = await TokenAsync(ShopFixture.Owner, api);

        await AssertConnectsAsync(token, api);

        Assert.Contains(log.Lines, line => line.Contains("/api/hubs/orders"));
        var escaped = Uri.EscapeDataString(token);
        var leaks = log.Lines.Where(line => line.Contains(token) || line.Contains(escaped))
            .Select(line => line.Replace(token, "<token>").Replace(escaped, "<token>")).ToList();
        Assert.Empty(leaks);
    }

    private async Task<string> TokenAsync(string email, WebApplicationFactory<Api.Program>? api = null)
    {
        var client = (api ?? shop.Api).CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = ShopFixture.Password });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
    }

    /// <summary>
    /// Like the React app in a browser: a WebSocket cannot send headers, so there the token is part of the address.
    /// </summary>
    private HubConnection ApiConnection(string? token, WebApplicationFactory<Api.Program>? api = null, bool negotiate = true)
    {
        var server = (api ?? shop.Api).Server;
        return new HubConnectionBuilder().WithUrl("https://localhost/api/hubs/orders", options =>
        {
            options.Transports = HttpTransportType.WebSockets;
            options.SkipNegotiation = !negotiate;
            options.AccessTokenProvider = () => Task.FromResult(token);
            options.HttpMessageHandlerFactory = _ => server.CreateHandler();
            options.WebSocketFactory = async (context, ct) =>
            {
                var address = new UriBuilder(context.Uri);
                if (token is not null)
                    address.Query = $"{address.Query.TrimStart('?')}&access_token={Uri.EscapeDataString(token)}".TrimStart('&');
                return await server.CreateWebSocketClient().ConnectAsync(address.Uri, ct);
            };
        }).Build();
    }

    private async Task AssertConnectsAsync(string token, WebApplicationFactory<Api.Program>? api = null)
    {
        await using var connection = ApiConnection(token, api, negotiate: false);
        await connection.StartAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>With the token in the address alone.</summary>
    private async Task AssertRefusedAsync(string token)
    {
        await using var connection = ApiConnection(token, negotiate: false);
        var error = await Assert.ThrowsAnyAsync<Exception>(() => connection.StartAsync());
        Assert.Contains("401", error.ToString());
    }

    private static Task<JsonElement> Received(HubConnection connection, string firstName)
    {
        var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<JsonElement>("OrderPlaced", order =>
        {
            if (order.GetProperty("customerName").GetString()!.StartsWith(firstName)) received.TrySetResult(order);
        });
        return received.Task;
    }

    private async Task<int> OrderThroughApiAsync(string firstName)
    {
        var visitor = shop.ApiClient();
        var cart = await ShopApiTests.NewCartAsync(visitor);
        await visitor.PostAsJsonAsync($"{cart}/items", new { productId = 1 });
        var response = await visitor.PostAsJsonAsync("/api/orders", new
        {
            cartId = Guid.Parse(cart.Split('/')[^1]), firstName, lastName = "Lovelace", addressLine1 = "1 Main St",
            zipCode = "12345", city = "Athens", email = "ada@example.com", country = "Greece"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private async Task<int> OrderInMvcAsync(string firstName)
    {
        var browser = shop.Browser();
        await browser.GetAsync("/ShoppingCart/AddToShoppingCart?productId=1");
        await browser.CheckOutAsync(new()
        {
            ["FirstName"] = firstName, ["LastName"] = "Lovelace", ["AddressLine1"] = "1 Main St", ["ZipCode"] = "12345",
            ["City"] = "Athens", ["Email"] = "ada@example.com", ["Country"] = "Greece"
        });
        return await shop.QueryAsync(db => db.Orders.Where(o => o.Customer.FirstName == firstName).Select(o => o.Id).SingleAsync());
    }

    /// <summary>The database connections that wait for new orders.</summary>
    private Task<int[]> ListenersAsync() => shop.QueryAsync(db => db.Database.SqlQuery<int>(
        $"SELECT pid AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND query LIKE 'LISTEN %'")
        .ToArrayAsync());

    private sealed class CapturedLog : ILoggerProvider
    {
        public ConcurrentQueue<string> Lines { get; } = new();

        public ILogger CreateLogger(string categoryName) => new Category(categoryName, Lines);
        public void Dispose() { }

        private sealed class Category(string name, ConcurrentQueue<string> lines) : ILogger
        {
            public bool IsEnabled(LogLevel logLevel) => true;

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull
            {
                lines.Enqueue($"{name} scope: {state}");
                return null;
            }

            public void Log<TState>(LogLevel level, EventId id, TState state, Exception? e, Func<TState, Exception?, string> format) =>
                lines.Enqueue($"{name}: {format(state, e)} {e}");
        }
    }

    private async Task<HubConnection> ConnectionAsync(string? email)
    {
        var address = new Uri("https://localhost");
        var cookies = new CookieContainer();
        if (email is not null)
        {
            using var browser = shop.Mvc.CreateDefaultClient(address, new RedirectHandler(), new CookieContainerHandler(cookies));
            await browser.SubmitAsync("/Identity/Account/Login", new()
            {
                ["Input.Email"] = email, ["Input.Password"] = ShopFixture.Password
            });
        }

        return new HubConnectionBuilder().WithUrl(new Uri(address, "/hubs/orders"), options =>
        {
            options.Transports = HttpTransportType.LongPolling;
            options.HttpMessageHandlerFactory = _ =>
                new CookieContainerHandler(cookies) { InnerHandler = shop.Mvc.Server.CreateHandler() };
        }).Build();
    }
}
