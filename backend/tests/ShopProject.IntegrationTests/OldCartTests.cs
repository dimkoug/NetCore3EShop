using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace ShopProject.IntegrationTests;

/// <summary>Visitors who never come back leave carts behind.</summary>
public class OldCartTests(ShopFixture shop)
{
    [Fact]
    public async Task Carts_of_visitors_are_deleted_after_ninety_days_but_not_those_of_accounts()
    {
        var old = await CartAsync(days: 91);
        var recent = await CartAsync(days: 89);
        var saved = await CartAsync(days: 400);
        var email = $"{Guid.NewGuid():N}@example.com";
        (await shop.ApiClient().PostAsJsonAsync("/api/auth/register", new { email, password = ShopFixture.Password })).EnsureSuccessStatusCode();
        await shop.QueryAsync(db => db.ShoppingCarts.Where(c => c.SessionId == saved)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.UserId, db.Users.Single(u => u.Email == email).Id)));

        // It looks when it starts, and then once a day.
        await using var api = shop.Api.WithWebHostBuilder(web => web.UseSetting("Started", "again"));
        api.CreateClient();

        for (var attempt = 0; await ExistsAsync(old); attempt++)
        {
            Assert.True(attempt < 50, "The old cart is still there");
            await Task.Delay(200, TestContext.Current.CancellationToken);
        }
        Assert.True(await ExistsAsync(recent));
        Assert.True(await ExistsAsync(saved));
    }

    private Task<bool> ExistsAsync(string id) => shop.QueryAsync(db => db.ShoppingCarts.AnyAsync(c => c.SessionId == id));

    private async Task<string> CartAsync(int days)
    {
        var visitor = shop.ApiClient();
        var cart = await ShopApiTests.NewCartAsync(visitor);
        (await visitor.PostAsJsonAsync($"{cart}/items", new { productId = 1 })).EnsureSuccessStatusCode();
        var id = cart.Split('/')[^1];
        var changed = DateTime.UtcNow.AddDays(-days);
        await shop.QueryAsync(db => db.ShoppingCarts.Where(c => c.SessionId == id).ExecuteUpdateAsync(set => set.SetProperty(c => c.UpdatedAt, changed)));
        return id;
    }
}
