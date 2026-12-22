using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;

namespace ShopProject.IntegrationTests;

/// <summary>Visitors must not notice that the MVC shop was restarted, or which of several copies answers.</summary>
public class RestartTests(ShopFixture shop)
{
    private readonly CookieContainer _cookies = new();

    private HttpClient Browser(WebApplicationFactory<MVC.Program> mvc) =>
        mvc.CreateDefaultClient(new Uri("https://localhost"), new RedirectHandler(), new CookieContainerHandler(_cookies));

    [Fact]
    public async Task The_cart_and_a_started_checkout_survive()
    {
        var before = Browser(shop.Mvc);
        await before.GetAsync("/ShoppingCart/AddToShoppingCart?productId=1");
        await before.SubmitAsync("/Checkout/Address", new()
        {
            ["FirstName"] = "Ελένη", ["LastName"] = "Demou", ["AddressLine1"] = "1 Main St", ["ZipCode"] = "12345",
            ["City"] = "Athens", ["Email"] = "eleni@example.com", ["Country"] = "Greece"
        });

        await using var restarted = shop.Mvc.WithWebHostBuilder(web => web.UseSetting("Restarted", "yes"));
        var after = Browser(restarted);

        Assert.Contains("Aurora One", await after.GetStringAsync("/ShoppingCart"));
        await after.SubmitAsync("/Checkout/Delivery", new() { ["Delivery"] = "Standard", ["Payment"] = "BankTransfer" });
        Assert.Contains("Demou", await after.GetStringAsync("/Checkout/Review"));
        Assert.Contains("Your order number is", await after.PlaceOrderAsync());
    }

    [Fact]
    public async Task The_cart_is_kept_for_weeks_but_the_address_only_while_the_browser_is_open()
    {
        var browser = Browser(shop.Mvc);
        await browser.GetAsync("/ShoppingCart/AddToShoppingCart?productId=1");
        await browser.SubmitAsync("/Checkout/Address", new()
        {
            ["FirstName"] = "Ada", ["LastName"] = "Lovelace", ["AddressLine1"] = "1 Main St", ["ZipCode"] = "12345",
            ["City"] = "Athens", ["Email"] = "ada@example.com", ["Country"] = "Greece"
        });

        var cookies = _cookies.GetAllCookies();
        Assert.InRange(cookies["cart"]!.Expires, DateTime.Now.AddDays(29), DateTime.Now.AddDays(31));
        Assert.Equal(DateTime.MinValue, cookies["checkout"]!.Expires);
        Assert.All(new[] { cookies["cart"]!, cookies["checkout"]! }, c => Assert.True(c.HttpOnly && c.Secure));
        Assert.DoesNotContain("Lovelace", cookies["checkout"]!.Value);
    }

    [Fact]
    public async Task An_address_too_long_to_remember_is_refused()
    {
        var browser = Browser(shop.Mvc);
        await browser.GetAsync("/ShoppingCart/AddToShoppingCart?productId=1");

        var response = await browser.SubmitAsync("/Checkout/Address", new()
        {
            ["FirstName"] = "Ada", ["LastName"] = "Lovelace", ["AddressLine1"] = new string('x', 5000), ["ZipCode"] = "12345",
            ["City"] = "Athens", ["Email"] = "ada@example.com", ["Country"] = "Greece"
        });

        Assert.Contains("too long", await response.Content.ReadAsStringAsync());
    }
}
