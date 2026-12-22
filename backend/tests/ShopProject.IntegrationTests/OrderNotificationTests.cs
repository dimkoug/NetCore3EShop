using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.SignalR.Client;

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
        await customer.PostAsJsonAsync($"{cart}/items", new { productId = 11 });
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
