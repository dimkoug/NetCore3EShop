using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShopProject.Domain.Promotions;
using ShopProject.Infrastructure.Email;

namespace ShopProject.IntegrationTests;

/// <summary>Emails that customers did not ask for with an order: only for those who want them.</summary>
public class NewsTests(ShopFixture shop)
{
    [Fact]
    public async Task Customers_get_such_emails_only_when_they_say_so()
    {
        var (silent, _) = await NewCustomerAsync(wantsNews: false, confirmed: false);
        Assert.False(await WantsNewsAsync(silent));
        Assert.Equal(HttpStatusCode.Unauthorized, (await shop.ApiClient().PutAsJsonAsync("/api/account/news", new { wanted = true })).StatusCode);

        (await silent.PutAsJsonAsync("/api/account/news", new { wanted = true })).EnsureSuccessStatusCode();
        Assert.True(await WantsNewsAsync(silent));
        (await silent.PutAsJsonAsync("/api/account/news", new { wanted = false })).EnsureSuccessStatusCode();
        Assert.False(await WantsNewsAsync(silent));

        Assert.True(await WantsNewsAsync((await NewCustomerAsync(wantsNews: true, confirmed: false)).Client));
    }

    [Fact]
    public async Task A_cart_that_was_left_brings_one_email_with_a_link_that_ends_them()
    {
        var (customer, email) = await NewCustomerAsync();
        await LeaveCartAsync(customer, email, hours: 30);

        await RemindAsync();
        await RemindAsync();

        var (_, html) = Assert.Single(await shop.EmailsAsync(email), e => e.Subject == "You left something in your cart");
        Assert.Contains("2 × Aurora One", html);
        Assert.Contains("https://react.example/cart", html);

        var key = Regex.Match(html, "https://react.example/unsubscribe#key=([A-Z0-9]+)").Groups[1].Value;
        Assert.Equal(HttpStatusCode.BadRequest, (await StopAsync("WRONG")).StatusCode);
        Assert.True(await WantsNewsAsync(customer));
        Assert.Equal(HttpStatusCode.NoContent, (await StopAsync(key)).StatusCode);
        Assert.False(await WantsNewsAsync(customer));
        Assert.Equal(HttpStatusCode.NoContent, (await StopAsync(key)).StatusCode); // twice does no harm

        Task<HttpResponseMessage> StopAsync(string k) => shop.ApiClient().PostAsJsonAsync("/api/account/news/stop", new { key = k });
    }

    [Fact]
    public async Task Simultaneous_looks_send_one_email()
    {
        var (customer, email) = await NewCustomerAsync();
        await LeaveCartAsync(customer, email, hours: 30);

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => RemindAsync()));

        await Task.Delay(1000, TestContext.Current.CancellationToken);
        Assert.Single(await shop.EmailsAsync(email));
    }

    [Theory]
    [InlineData(false, true, 30)] // does not want them
    [InlineData(true, false, 30)] // the address may be somebody else's
    [InlineData(true, true, 5)] // may still be shopping
    [InlineData(true, true, 24 * 30)] // long forgotten
    public async Task No_email_about_a_cart_goes_to_others(bool wantsNews, bool confirmed, int hours)
    {
        var (customer, email) = await NewCustomerAsync(wantsNews, confirmed);
        await LeaveCartAsync(customer, email, hours);

        await RemindAsync();

        await Task.Delay(1000, TestContext.Current.CancellationToken);
        Assert.Empty(await shop.EmailsAsync(email, 0));
    }

    [Fact]
    public async Task A_birthday_brings_one_email_while_there_is_an_offer_for_it()
    {
        var (_, email) = await NewCustomerAsync();
        var (_, later) = await NewCustomerAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await SetBirthdayAsync(email, today.AddYears(-30).AddDays(-1));
        await SetBirthdayAsync(later, today.AddYears(-30).AddDays(20));
        var offer = await AddOfferAsync(new OfferRule { Type = OfferType.Basket, Value = 10, Audience = OfferAudience.Birthday }, "Cake <b>for</b> all");

        await RemindAsync();
        await RemindAsync();

        var (_, html) = Assert.Single(await shop.EmailsAsync(email), e => e.Subject == "Happy birthday");
        Assert.Contains("Cake &lt;b&gt;for&lt;/b&gt; all", html);
        Assert.Empty(await shop.EmailsAsync(later, 0));
        await shop.QueryAsync(db => db.Offers.Where(o => o.Id == offer).ExecuteDeleteAsync());
    }

    [Fact]
    public async Task Vouchers_go_once_to_every_customer_of_a_group_who_wants_them()
    {
        var group = Guid.NewGuid().ToString("N")[..12];
        var (_, email) = await NewCustomerAsync();
        var (_, silent) = await NewCustomerAsync(wantsNews: false);
        var (_, outsider) = await NewCustomerAsync();
        await shop.QueryAsync(async db =>
        {
            foreach (var c in await db.Customers.Where(c => c.Email == email || c.Email == silent).ToListAsync()) c.SetGroups([group]);
            return await db.SaveChangesAsync();
        });
        var offer = await AddOfferAsync(new OfferRule { Type = OfferType.Basket, Value = 10, Activation = OfferActivation.Voucher }, "Ten off");
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);

        // At the same moment, as with a double click. Capitals in the name of a group do not matter anywhere.
        var answers = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => SendAsync(owner, offer, group.ToUpperInvariant())));

        Assert.Equal(1, (await Task.WhenAll(answers.Select(async a => (await a.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sent").GetInt32()))).Sum());
        var (_, html) = Assert.Single(await shop.EmailsAsync(email), e => e.Subject == "A voucher for you");
        var code = Assert.Single((await owner.GetFromJsonAsync<JsonElement>($"/api/manage/offers/{offer}/vouchers")).EnumerateArray()).GetProperty("code").GetString()!;
        Assert.Contains(code, html);
        Assert.Contains("Ten off", html);
        Assert.Empty(await shop.EmailsAsync(silent, 0));
        Assert.Empty(await shop.EmailsAsync(outsider, 0));

        var client = await shop.SignedInApiClientAsync(ShopFixture.Client);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, offer, group)).StatusCode);
        await shop.QueryAsync(db => db.Offers.Where(o => o.Id == offer).ExecuteDeleteAsync());
    }

    [Fact]
    public async Task Vouchers_of_an_offer_that_is_over_are_not_sent()
    {
        var offer = await AddOfferAsync(new OfferRule { Type = OfferType.Basket, Value = 10, Activation = OfferActivation.Voucher }, "Over", daysLeft: -1);
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(owner, offer, null)).StatusCode);
        await shop.QueryAsync(db => db.Offers.Where(o => o.Id == offer).ExecuteDeleteAsync());
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient owner, int offer, string? group) =>
        owner.PostAsJsonAsync($"/api/manage/offers/{offer}/vouchers/email", new { group });

    private async Task RemindAsync()
    {
        await using var scope = shop.Api.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<Reminders>().SendAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<bool> WantsNewsAsync(HttpClient customer) =>
        (await customer.GetFromJsonAsync<JsonElement>("/api/account")).GetProperty("wantsNews").GetBoolean();

    private Task<int> SetBirthdayAsync(string email, DateOnly birthday) => shop.QueryAsync(db =>
        db.Customers.Where(c => c.Email == email).ExecuteUpdateAsync(set => set.SetProperty(c => c.Birthday, birthday)));

    private async Task LeaveCartAsync(HttpClient customer, string email, int hours)
    {
        var cart = $"/api/carts/{(await (await customer.PostAsJsonAsync("/api/carts/mine", new { cartId = (Guid?)null })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()}";
        (await customer.PostAsJsonAsync($"{cart}/items", new { productId = 1, quantity = 2 })).EnsureSuccessStatusCode();
        var changed = DateTime.UtcNow.AddHours(-hours);
        Assert.Equal(1, await shop.QueryAsync(db => db.ShoppingCarts.Where(c => db.Users.Any(u => u.Id == c.UserId && u.Email == email))
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.LastChangedAt, changed))));
    }

    private Task<int> AddOfferAsync(OfferRule rule, string title, int daysLeft = 2) => shop.QueryAsync(async db =>
    {
        var offer = new Offer(new OfferDetails(title, "-", DateTime.Today.AddDays(-3), DateTime.Today.AddDays(daysLeft), true, false, rule));
        db.Add(offer);
        await db.SaveChangesAsync();
        return offer.Id;
    });

    private async Task<(HttpClient Client, string Email)> NewCustomerAsync(bool wantsNews = true, bool confirmed = true)
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        (await shop.ApiClient().PostAsJsonAsync("/api/auth/register", new { email, password = ShopFixture.Password, wantsNews })).EnsureSuccessStatusCode();
        if (confirmed) await shop.ConfirmEmailAsync(email);
        return (await shop.SignedInApiClientAsync(email), email);
    }
}
