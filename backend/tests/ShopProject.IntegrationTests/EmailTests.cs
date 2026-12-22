using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShopProject.Application.Abstractions;
using ShopProject.Domain.Messaging;

namespace ShopProject.IntegrationTests;

public class EmailTests(ShopFixture shop)
{
    private const string NewPassword = "N3w-Passw0rd!";

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task An_order_through_the_api_is_confirmed_by_email()
    {
        var visitor = shop.ApiClient();
        var email = NewEmail();
        var cart = await ShopApiTests.NewCartAsync(visitor);
        await visitor.PostAsJsonAsync($"{cart}/items", new { productId = 1 });

        var response = await visitor.PostAsJsonAsync("/api/orders", new
        {
            cartId = Guid.Parse(cart.Split('/')[^1]), firstName = "Ada", lastName = "Lovelace", addressLine1 = "1 Main St",
            zipCode = "12345", city = "Athens", email, country = "Greece"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var (subject, html) = Assert.Single(await shop.EmailsAsync(email));
        Assert.StartsWith("Your order ", subject);
        Assert.Contains("Aurora One", html);
        // Sent emails are not kept: they hold personal details.
        await Eventually(async () => !await shop.QueryAsync(db => db.OutgoingEmails.AnyAsync(e => e.To == email)));
    }

    [Fact]
    public async Task The_api_sends_the_emails_of_both_shops_once()
    {
        // Only one program may send: the MVC shop just puts its messages in the outbox.
        await using (var scope = shop.Mvc.Services.CreateAsyncScope())
            Assert.Null(scope.ServiceProvider.GetService<IEmailDelivery>());

        var email = NewEmail();
        await shop.Browser().SubmitAsync("/Identity/Account/Register", new()
        {
            ["Input.Email"] = email, ["Input.Password"] = ShopFixture.Password, ["Input.ConfirmPassword"] = ShopFixture.Password
        });

        await Eventually(async () => !await shop.QueryAsync(db => db.OutgoingEmails.AnyAsync(e => e.To == email)));
        Assert.Single(await shop.EmailsAsync(email));
    }

    /// <summary>Accounts from the React shop are not confirmed, and the address in the request can be forged.</summary>
    [Fact]
    public async Task A_forgotten_password_can_be_replaced_through_the_link_in_the_email()
    {
        var email = await RegisteredAsync();
        var browser = shop.Browser();
        var form = new Dictionary<string, string>
        {
            ["Input.Email"] = email, ["__RequestVerificationToken"] = await browser.TokenAsync("/Identity/Account/ForgotPassword")
        };
        var request = new HttpRequestMessage(HttpMethod.Post, "/Identity/Account/ForgotPassword") { Content = new FormUrlEncodedContent(form) };
        request.Headers.Host = "attacker.example";
        await browser.SendAsync(request);

        var link = Link(Assert.Single(await shop.EmailsAsync(email)).Html);
        Assert.StartsWith("https://shop.example/Identity/Account/ResetPassword?code=", link);

        var page = new Uri(link).PathAndQuery;
        var html = await browser.GetStringAsync(page);
        var code = WebUtility.HtmlDecode(Regex.Match(html, "name=\"Input.Code\" value=\"([^\"]+)\"").Groups[1].Value);
        await browser.SubmitAsync("/Identity/Account/ResetPassword", new()
        {
            ["Input.Email"] = email, ["Input.Password"] = NewPassword, ["Input.ConfirmPassword"] = NewPassword, ["Input.Code"] = code
        }, formPage: page);

        Assert.Equal(HttpStatusCode.OK, await LoginAsync(email, NewPassword));
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(email, ShopFixture.Password));
    }

    [Fact]
    public async Task A_forgotten_password_can_be_replaced_in_the_react_shop()
    {
        var email = await RegisteredAsync();
        var visitor = shop.ApiClient();

        Assert.Equal(HttpStatusCode.NoContent, (await visitor.PostAsJsonAsync("/api/auth/forgot-password", new { email })).StatusCode);

        // After the #, so that the code does not end up in the logs of a web server.
        var link = Link(Assert.Single(await shop.EmailsAsync(email)).Html);
        Assert.StartsWith("https://react.example/reset-password#", link);
        var values = link.Split('#')[1].Split('&').Select(p => p.Split('=')).ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));
        Assert.Equal(email, values["email"]);

        var weak = await ResetAsync("weak");
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.Contains("Passwords must", await weak.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await ResetAsync(NewPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, await LoginAsync(email, NewPassword));
        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync("An0ther-one!")).StatusCode); // works once

        Task<HttpResponseMessage> ResetAsync(string password) =>
            visitor.PostAsJsonAsync("/api/auth/reset-password", new { email, code = values["code"], password });
    }

    [Fact]
    public async Task Nobody_learns_whether_an_address_has_an_account()
    {
        var visitor = shop.ApiClient();
        var email = NewEmail();

        Assert.Equal(HttpStatusCode.NoContent, (await visitor.PostAsJsonAsync("/api/auth/forgot-password", new { email })).StatusCode);
        var reset = await visitor.PostAsJsonAsync("/api/auth/reset-password", new { email, code = "x", password = NewPassword });

        Assert.Equal(HttpStatusCode.BadRequest, reset.StatusCode);
        Assert.Contains("Invalid token", await reset.Content.ReadAsStringAsync());
        Assert.False(await shop.QueryAsync(db => db.OutgoingEmails.AnyAsync(e => e.To == email)));
    }

    /// <summary>It used to be shown on this page to anyone who typed an address.</summary>
    [Fact]
    public async Task The_confirmation_link_is_only_in_the_email()
    {
        var email = NewEmail();
        await shop.Browser().SubmitAsync("/Identity/Account/Register", new()
        {
            ["Input.Email"] = email, ["Input.Password"] = ShopFixture.Password, ["Input.ConfirmPassword"] = ShopFixture.Password
        });

        var page = await shop.Browser().GetStringAsync($"/Identity/Account/RegisterConfirmation?email={email}");
        Assert.DoesNotContain("ConfirmEmail", page);

        var link = Link(Assert.Single(await shop.EmailsAsync(email)).Html);
        Assert.StartsWith("https://shop.example/Identity/Account/ConfirmEmail?", link);
        await shop.Browser().GetAsync(new Uri(link).PathAndQuery);
        Assert.True(await shop.QueryAsync(db => db.Users.Where(u => u.Email == email).Select(u => u.EmailConfirmed).SingleAsync()));
    }

    [Fact]
    public async Task An_email_waits_when_the_mail_server_cannot_be_reached()
    {
        // A second shop with a broken mail server, in a future in which only it finds the email due.
        var future = new DateTimeOffset(2100, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var email = NewEmail();
        await shop.QueryAsync(async db =>
        {
            db.Add(new OutgoingEmail(email, "Later", "<p>Hi</p>", future.UtcDateTime));
            return await db.SaveChangesAsync();
        });
        await using var broken = shop.Api.WithWebHostBuilder(web => web
            .UseSetting("Email:Host", "localhost").UseSetting("Email:Port", "1")
            .ConfigureTestServices(services => services.AddSingleton<TimeProvider>(new StoppedClock(future))));
        broken.CreateClient();

        await Eventually(() => shop.QueryAsync(db => db.OutgoingEmails.AnyAsync(e => e.To == email && e.Attempts == 1)));

        var next = await shop.QueryAsync(db => db.OutgoingEmails.Where(e => e.To == email).Select(e => e.NextAttemptAt).SingleAsync());
        Assert.Equal(future.UtcDateTime.AddMinutes(1), next);
    }

    private async Task<string> RegisteredAsync()
    {
        var email = NewEmail();
        (await shop.ApiClient().PostAsJsonAsync("/api/auth/register", new { email, password = ShopFixture.Password })).EnsureSuccessStatusCode();
        return email;
    }

    private async Task<HttpStatusCode> LoginAsync(string email, string password) =>
        (await shop.ApiClient().PostAsJsonAsync("/api/auth/login", new { email, password })).StatusCode;

    private static string Link(string html) => WebUtility.HtmlDecode(Regex.Match(html, "href=['\"]([^'\"]+)").Groups[1].Value);

    private static async Task Eventually(Func<Task<bool>> condition)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            if (await condition()) return;
            await Task.Delay(200);
        }
        Assert.Fail("It did not happen within 10 seconds");
    }

    private sealed class StoppedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
