using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ShopProject.IntegrationTests;

/// <summary>Whether an email address belongs to the customer who registered with it.</summary>
public class EmailConfirmationTests(ShopFixture shop)
{
    [Fact]
    public async Task A_new_customer_confirms_the_address_with_the_link_and_stays_signed_in()
    {
        var (customer, email) = await NewCustomerAsync();
        Assert.False(await IsConfirmedAsync(customer));
        var link = await shop.WelcomeLinkAsync(email);

        Assert.Equal(HttpStatusCode.BadRequest, (await ConfirmAsync(new(link) { ["code"] = "wrong" })).StatusCode);
        Assert.False(await IsConfirmedAsync(customer));
        Assert.Equal(HttpStatusCode.NoContent, (await ConfirmAsync(link)).StatusCode);
        Assert.True(await IsConfirmedAsync(customer));
        Assert.DoesNotContain(await shop.EmailsAsync(email, 0), e => e.Subject == "Your email address was changed");
    }

    [Fact]
    public async Task The_link_of_one_customer_confirms_nobody_else()
    {
        var (_, email) = await NewCustomerAsync();
        var (other, otherEmail) = await NewCustomerAsync();
        var (link, others) = (await shop.WelcomeLinkAsync(email), await shop.WelcomeLinkAsync(otherEmail));

        Assert.Equal(HttpStatusCode.BadRequest, (await ConfirmAsync(new(others) { ["code"] = link["code"] })).StatusCode);
        Assert.False(await IsConfirmedAsync(other));
    }

    [Fact]
    public async Task The_link_can_be_sent_again_until_it_was_used()
    {
        var (customer, email) = await NewCustomerAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await shop.ApiClient().PostAsync("/api/account/security/email/confirmation", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await customer.PostAsync("/api/account/security/email/confirmation", null)).StatusCode);
        Assert.Equal(2, (await shop.EmailsAsync(email, 2, welcome: true)).Count);

        await shop.ConfirmEmailAsync(email);

        Assert.Equal(HttpStatusCode.BadRequest, (await customer.PostAsync("/api/account/security/email/confirmation", null)).StatusCode);
    }

    [Fact]
    public async Task The_owner_finds_a_customer_under_the_new_address()
    {
        var (customer, email) = await NewCustomerAsync();
        var next = $"{Guid.NewGuid():N}@example.com";
        Assert.True((await customer.PostAsJsonAsync("/api/account/security/email", new { newEmail = next, password = ShopFixture.Password })).IsSuccessStatusCode);
        var html = Assert.Single(await shop.EmailsAsync(next)).Html;
        var link = WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Match(html, "confirm-email#([^\"]+)\"").Groups[1].Value)
            .Split('&').Select(p => p.Split('=')).ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));
        Assert.Equal(HttpStatusCode.NoContent, (await ConfirmAsync(link)).StatusCode);

        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        Assert.Equal(1, (await owner.GetFromJsonAsync<JsonElement>($"/api/manage/customers?q={next}")).GetProperty("totalCount").GetInt32());
        Assert.Equal(0, (await owner.GetFromJsonAsync<JsonElement>($"/api/manage/customers?q={email}")).GetProperty("totalCount").GetInt32());
    }

    private Task<HttpResponseMessage> ConfirmAsync(Dictionary<string, string> link) =>
        shop.ApiClient().PostAsJsonAsync("/api/account/security/email/confirm", link);

    private static async Task<bool> IsConfirmedAsync(HttpClient customer) =>
        (await customer.GetFromJsonAsync<JsonElement>("/api/account/security")).GetProperty("emailConfirmed").GetBoolean();

    private async Task<(HttpClient Client, string Email)> NewCustomerAsync()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        (await shop.ApiClient().PostAsJsonAsync("/api/auth/register", new { email, password = ShopFixture.Password })).EnsureSuccessStatusCode();
        return (await shop.SignedInApiClientAsync(email), email);
    }
}
