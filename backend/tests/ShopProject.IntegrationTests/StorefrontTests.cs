using System.Net;
using Microsoft.EntityFrameworkCore;

namespace ShopProject.IntegrationTests;

public class StorefrontTests(ShopFixture shop)
{
    private static Dictionary<string, string> Customer() => new()
    {
        ["FirstName"] = "Ada", ["LastName"] = "Lovelace", ["AddressLine1"] = "1 Main St", ["ZipCode"] = "12345",
        ["City"] = "Athens", ["Email"] = "ada@example.com", ["Country"] = "Greece"
    };

    private Task<int> ProductId(string title) =>
        shop.QueryAsync(db => db.Products.Where(p => p.Title == title).Select(p => p.Id).SingleAsync());

    [Theory]
    [InlineData("/")]
    [InlineData("/Home/Privacy")]
    [InlineData("/Products")]
    [InlineData("/Brands")]
    [InlineData("/BlogPosts")]
    [InlineData("/Events")]
    [InlineData("/ShoppingCart")]
    [InlineData("/Identity/Account/Login")]
    [InlineData("/Identity/Account/Register")]
    [InlineData("/Brands/Details/1")]
    [InlineData("/ShopCategories/Details/3")]
    [InlineData("/Products/Details/1")]
    public async Task Public_pages_open_without_signing_in(string url) =>
        Assert.Equal(HttpStatusCode.OK, (await shop.Browser().GetAsync(url)).StatusCode);

    [Theory]
    [InlineData("/?q=AURORA+one", "Aurora One Pro", "Helios Lite")]
    [InlineData("/?q=laptops", "Northwind Book 14", "Aurora One")] // by category
    [InlineData("/?q=kallisto", "Kallisto Briki", "Aurora One")] // by brand
    [InlineData("/?SelectedItems=Red", "Pelagos Logo Tee", "Aurora One")]
    public async Task Home_page_finds_products(string url, string expected, string unexpected)
    {
        var html = await shop.Browser().GetStringAsync(url);

        Assert.Contains($">{expected}</a>", html);
        Assert.DoesNotContain($">{unexpected}</a>", html);
    }

    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    public async Task Search_treats_wildcards_as_plain_text(string text) =>
        Assert.DoesNotContain("shelf-item", await shop.Browser().GetStringAsync($"/?q={Uri.EscapeDataString(text)}"));

    [Fact]
    public async Task Paging_keeps_the_search_and_filters()
    {
        var html = await shop.Browser().GetStringAsync("/?q=e&SelectedItems=Black&SelectedItems=White&SelectedItems=Blue");

        var next = html[html.IndexOf("rel=\"next\"", StringComparison.Ordinal)..];
        Assert.Contains("SelectedItems%5B0%5D=Black&amp;SelectedItems%5B1%5D=White", next);
        Assert.Contains("q=e", next);
        Assert.Contains("pageNumber=2", next);
    }

    [Fact]
    public async Task Category_page_filters_by_attribute()
    {
        var category = await shop.QueryAsync(db => db.ShopCategories.SingleAsync(c => c.Title == "Smartphones"));

        var html = await shop.Browser().GetStringAsync($"/ShopCategories/Details/{category.Id}?SelectedItems=Blue");

        Assert.Contains(">Aurora One Pro</a>", html);
        Assert.DoesNotContain(">Helios Lite</a>", html);
    }

    [Fact]
    public async Task Prices_are_shown_in_euro() =>
        Assert.Contains("&#x20AC;699.00", await shop.Browser().GetStringAsync("/?q=Aurora+One"));

    [Fact]
    public async Task Checkout_stores_an_order_with_prices_and_empties_the_cart()
    {
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Client);
        var (phone, cover) = (await ProductId("Aurora One"), await ProductId("Aurora One Case"));
        await browser.GetAsync($"/ShoppingCart/AddToShoppingCart?productId={phone}");
        await browser.GetAsync($"/ShoppingCart/AddToShoppingCart?productId={cover}");
        var cart = await (await browser.GetAsync($"/ShoppingCart/AddToShoppingCart?productId={cover}")).Content.ReadAsStringAsync();
        Assert.Contains("738.98", cart);

        var fields = Customer();
        fields["OrderTotal"] = "1"; // must not be trusted
        var done = await browser.SubmitAsync("/Checkout/Create", fields);

        Assert.Contains("Your order number is", await done.Content.ReadAsStringAsync());
        var order = await shop.QueryAsync(db => db.Orders.Include(o => o.Lines).OrderBy(o => o.Id).LastAsync());
        Assert.Equal(738.98m, order.Total);
        Assert.Equal([19.99m, 699m], order.Lines.Select(l => l.Price).Order());
        Assert.DoesNotContain(">Aurora One<", await browser.GetStringAsync("/ShoppingCart"));
    }

    [Fact]
    public async Task Checkout_with_an_empty_cart_explains_the_problem()
    {
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Client);

        var response = await browser.SubmitAsync("/Checkout/Create", Customer());

        Assert.Contains("Your cart is empty.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Adding_an_unknown_product_to_the_cart_shows_a_message()
    {
        var html = await shop.Browser().GetStringAsync("/ShoppingCart/AddToShoppingCart?productId=999999");

        Assert.Contains("This product no longer exists.", html);
    }
}
