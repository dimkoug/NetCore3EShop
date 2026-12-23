using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using ShopProject.Domain.Promotions;

namespace ShopProject.IntegrationTests;

/// <summary>Groups that customers earn by what they spend. High amounts, so that no other test reaches them.</summary>
public class LoyaltyTests(ShopFixture shop)
{
    private const int Phone = 1; // 699.00

    [Fact]
    public async Task Spending_enough_within_a_year_gives_the_highest_level_until_it_no_longer_does()
    {
        var (silver, gold) = (NewName(), NewName());
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        int[] levels = [await AddLevelAsync(owner, silver, 6000), await AddLevelAsync(owner, gold, 13000)];
        var offer = await shop.QueryAsync(async db =>
        {
            var added = new Offer(new OfferDetails($"For {silver}", "-", DateTime.Today.AddDays(-2), DateTime.Today.AddDays(2), true, false,
                new OfferRule { Type = OfferType.Basket, Value = 50, Audience = OfferAudience.CustomerGroup, Group = silver }));
            db.Add(added);
            await db.SaveChangesAsync();
            return added.Id;
        });
        var email = $"{Guid.NewGuid():N}@example.com";
        (await shop.ApiClient().PostAsJsonAsync("/api/auth/register", new { email, password = ShopFixture.Password, wantsNews = true })).EnsureSuccessStatusCode();
        await shop.ConfirmEmailAsync(email);
        var customer = await shop.SignedInApiClientAsync(email);

        Assert.Empty(await GroupsAsync(customer));
        var first = await OrderAsync(customer, 9); // 6291
        Assert.Equal([silver], await GroupsAsync(customer));
        Assert.Equal(349.5m, await PriceOfOnePhoneAsync(customer));

        // Emails by group reach whoever earned it, too.
        var vouchers = await VoucherOfferAsync();
        Assert.Equal(1, await SentAsync(vouchers, silver));
        Assert.Equal(0, await SentAsync(vouchers, gold));

        // What was bought more than a year ago no longer counts.
        await shop.QueryAsync(db => db.Orders.Where(o => o.Id == first).ExecuteUpdateAsync(set => set.SetProperty(o => o.PlacedAt, DateTime.UtcNow.AddDays(-366))));
        Assert.Empty(await GroupsAsync(customer));
        await shop.QueryAsync(db => db.Orders.Where(o => o.Id == first).ExecuteUpdateAsync(set => set.SetProperty(o => o.PlacedAt, DateTime.UtcNow.AddDays(-300))));
        Assert.Equal([silver], await GroupsAsync(customer));

        // Nor does a cancelled order.
        (await customer.PostAsync($"/api/account/orders/{first}/cancel", null)).EnsureSuccessStatusCode();
        Assert.Empty(await GroupsAsync(customer));

        await shop.QueryAsync(db => db.Offers.Where(o => o.Id == offer || o.Id == vouchers).ExecuteDeleteAsync());
        foreach (var level in levels) Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/manage/loyalty-levels/{level}")).StatusCode);

        async Task<int> SentAsync(int id, string group)
        {
            var answer = await owner.PostAsJsonAsync($"/api/manage/offers/{id}/vouchers/email", new { group });
            return (await answer.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sent").GetInt32();
        }
        Task<int> VoucherOfferAsync() => shop.QueryAsync(async db =>
        {
            var added = new Offer(new OfferDetails("Post", "-", DateTime.Today.AddDays(-2), DateTime.Today.AddDays(2), true, false,
                new OfferRule { Type = OfferType.Basket, Value = 10, Activation = OfferActivation.Voucher }));
            db.Add(added);
            await db.SaveChangesAsync();
            return added.Id;
        });
    }

    [Fact]
    public async Task The_highest_level_joins_the_groups_that_the_owner_gave()
    {
        var (silver, gold) = (NewName(), NewName());
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        int[] levels = [await AddLevelAsync(owner, silver, 5000), await AddLevelAsync(owner, gold, 5500)];
        var email = $"{Guid.NewGuid():N}@example.com";
        (await shop.ApiClient().PostAsJsonAsync("/api/auth/register", new { email, password = ShopFixture.Password })).EnsureSuccessStatusCode();
        var customer = await shop.SignedInApiClientAsync(email);
        await shop.QueryAsync(async db =>
        {
            (await db.Customers.SingleAsync(c => c.Email == email)).SetGroups(["B2B", gold.ToLowerInvariant()]);
            return await db.SaveChangesAsync();
        });

        await OrderAsync(customer, 9);

        Assert.Equal(["B2B", gold.ToLowerInvariant()], await GroupsAsync(customer)); // not a second time
        var twice = await owner.PostAsJsonAsync("/api/manage/loyalty-levels", new { title = gold, minSpend = 9 });
        Assert.Equal(HttpStatusCode.BadRequest, twice.StatusCode);
        Assert.Contains("already a level", await twice.Content.ReadAsStringAsync());
        foreach (var level in levels) await owner.DeleteAsync($"/api/manage/loyalty-levels/{level}");
    }

    private static string NewName() => $"L{Guid.NewGuid():N}"[..12];

    private static async Task<int> AddLevelAsync(HttpClient owner, string title, decimal minSpend)
    {
        var response = await owner.PostAsJsonAsync("/api/manage/loyalty-levels", new { title, minSpend });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private static async Task<List<string?>> GroupsAsync(HttpClient customer) =>
        [.. (await customer.GetFromJsonAsync<JsonElement>("/api/account")).GetProperty("groups").EnumerateArray().Select(g => g.GetString())];

    private static async Task<string> CartAsync(HttpClient customer, int phones)
    {
        var cart = await ShopApiTests.NewCartAsync(customer);
        (await customer.PostAsJsonAsync($"{cart}/items", new { productId = Phone, quantity = phones })).EnsureSuccessStatusCode();
        return cart;
    }

    private static async Task<decimal> PriceOfOnePhoneAsync(HttpClient customer)
    {
        var cart = await customer.GetFromJsonAsync<JsonElement>(await CartAsync(customer, 1));
        return cart.GetProperty("total").GetDecimal() - cart.GetProperty("delivery").GetDecimal();
    }

    private static async Task<int> OrderAsync(HttpClient customer, int phones)
    {
        var cart = await CartAsync(customer, phones);
        var order = JsonSerializer.SerializeToNode(ShopApiTests.Order(Guid.Parse(cart.Split('/')[^1])))!.AsObject();
        var response = await customer.PostAsJsonAsync("/api/orders", order);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }
}
