using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using ShopProject.Domain.Catalog;

namespace ShopProject.IntegrationTests;

public class StorefrontTests(ShopFixture shop) : IAsyncLifetime
{
    private static int _order;
    private int _lastProduct, _lastCategory;

    public async ValueTask InitializeAsync() => (_lastProduct, _lastCategory) = await shop.QueryAsync(async db =>
        (await db.Products.MaxAsync(p => p.Id), await db.ShopCategories.MaxAsync(c => c.Id)));

    /// <summary>Other tests expect only the demo shop, and the order of the classes is not the same everywhere.</summary>
    public async ValueTask DisposeAsync() => await shop.QueryAsync(async db =>
    {
        // Related products first: a product with others below it cannot be deleted.
        await db.Products.Where(p => p.Id > _lastProduct && p.ParentId > _lastProduct).ExecuteDeleteAsync();
        await db.Products.Where(p => p.Id > _lastProduct).ExecuteDeleteAsync();
        return await db.ShopCategories.Where(c => c.Id > _lastCategory).ExecuteDeleteAsync();
    });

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

    /// <summary>Few and many matches are looked up in different ways, which must not differ in what they find.</summary>
    [Theory]
    [InlineData("Smallgroup", 5)]
    [InlineData("Largegroup", 1100)]
    public async Task Search_finds_every_match_once_in_title_description_and_category(string word, int inCategory)
    {
        await shop.QueryAsync(async db =>
        {
            var category = new ShopCategory { Title = $"{word} category" };
            for (var i = 0; i < inCategory; i++) Add($"Article {i}", null, 500, category);
            Add($"{word} in title and category", null, 400, category);
            Add($"{word} in title", null, 300);
            Add("Only described", $"Made for {word.ToUpperInvariant()}", 200);
            return await db.SaveChangesAsync();

            void Add(string title, string? description, int order, params ShopCategory[] categories)
            {
                var product = new Product(new ProductDetails(title, description, 1, 1, null, order, true, false, false));
                if (categories.Length > 0) product.ReplaceCategories(categories);
                db.Add(product);
            }
        });

        var html = await shop.Browser().GetStringAsync($"/?q={word}");

        Assert.Contains($"{inCategory + 3} products", html);
        Assert.Equal(["Only described", $"{word} in title", $"{word} in title and category", "Article 0", "Article 1", "Article 2"],
            Regex.Matches(html, "class=\"shelf-title\"[^>]*>([^<]+)</a>").Select(m => m.Groups[1].Value));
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
    public async Task Category_and_brand_pages_show_one_page_at_a_time()
    {
        var last = await AddProductAsync(published: true, deleted: false);
        for (var i = 0; i < 12; i++) await AddProductAsync(published: true, deleted: false);

        foreach (var url in new[] { "/ShopCategories/Details/3", "/Brands/Details/1" })
        {
            var first = await shop.Browser().GetStringAsync(url);
            Assert.Equal(12, Regex.Count(first, "class=\"shelf-item\""));
            Assert.DoesNotContain($">{last.Title}</a>", first);
            Assert.Contains($"href=\"{url}?pageNumber=2\"", first);

            Assert.Contains($">{last.Title}</a>", await shop.Browser().GetStringAsync($"{url}?pageNumber=2"));
        }
    }

    [Fact]
    public async Task Pages_of_a_category_keep_its_filters()
    {
        await shop.QueryAsync(async db =>
        {
            var attribute = await db.FeatureAttributes.SingleAsync(a => a.Title == "Blue");
            for (var i = 0; i < 13; i++)
            {
                var product = new Product(new ProductDetails($"Blue {i}", null, 1, 1, null, 999, true, false, false));
                product.ReplaceCategories([(await db.ShopCategories.FindAsync(14))!]);
                product.AddAttribute(attribute);
                db.Add(product);
            }
            return await db.SaveChangesAsync();
        });

        var html = await shop.Browser().GetStringAsync("/ShopCategories/Details/3?SelectedItems=Blue");

        Assert.Contains("href=\"/ShopCategories/Details/3?SelectedItems%5B0%5D=Blue&amp;pageNumber=2\"", html);
    }

    [Fact]
    public async Task A_long_list_links_only_to_the_pages_nearby()
    {
        await shop.QueryAsync(async db =>
        {
            for (var i = 0; i < 120; i++)
                db.Add(new Product(new ProductDetails($"Longlist {i}", null, 1, 1, null, 999, true, false, false)));
            return await db.SaveChangesAsync();
        });

        var html = await shop.Browser().GetStringAsync("/?q=longlist&pageNumber=10");

        var pages = Regex.Matches(html, "class=\"page-link\"[^>]*>(\\d+)</a>").Select(m => m.Groups[1].Value);
        Assert.Equal(["1", "8", "9", "10", "11", "12", "20"], pages);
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
        var done = await browser.CheckOutAsync(fields);

        Assert.Contains("Your order number is", done);
        var order = await shop.QueryAsync(db => db.Orders.Include(o => o.Lines).OrderBy(o => o.Id).LastAsync());
        Assert.Equal(738.98m, order.Total);
        Assert.Equal([19.99m, 699m], order.Lines.Select(l => l.Price).Order());
        Assert.DoesNotContain(">Aurora One<", await browser.GetStringAsync("/ShoppingCart"));
    }

    [Fact]
    public async Task Checkout_refuses_a_product_that_was_unpublished_until_it_is_removed()
    {
        var product = await AddProductAsync(published: true, deleted: false);
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Client);
        await browser.GetAsync($"/ShoppingCart/AddToShoppingCart?productId={product.Id}");
        await browser.GetAsync($"/ShoppingCart/AddToShoppingCart?productId={await ProductId("Aurora One Case")}");
        await shop.QueryAsync(db => db.Products.Where(p => p.Id == product.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.Published, false)));

        var refused = await browser.CheckOutAsync(Customer());
        Assert.Contains($"{product.Title}&quot; is no longer available.", refused);

        await browser.GetAsync($"/ShoppingCart/RemoveFromShoppingCart?productId={product.Id}");
        Assert.Contains("Your order number is", await browser.PlaceOrderAsync());
    }

    [Fact]
    public async Task Checkout_with_an_empty_cart_explains_the_problem()
    {
        var browser = shop.Browser();

        foreach (var step in new[] { "Create", "Address", "Delivery", "Review" })
            Assert.Contains("Your cart is empty.", await browser.GetStringAsync($"/Checkout/{step}"));
    }

    [Fact]
    public async Task Visitors_can_order_as_a_guest()
    {
        var browser = await BrowserWithCaseAsync();

        var start = await browser.GetStringAsync("/Checkout/Create");
        Assert.Contains("Continue as guest", start);
        Assert.Contains("/Identity/Account/Login?returnUrl=%2FCheckout%2FAddress", start);
        Assert.Contains("/Identity/Account/Register?returnUrl=%2FCheckout%2FAddress", start);
        var fields = Customer();
        fields["Email"] = $"{Guid.NewGuid():N}@example.com";
        Assert.Contains("Your order number is", await browser.CheckOutAsync(fields));

        var order = await shop.QueryAsync(db => db.Orders.SingleAsync(o => o.Customer.Email == fields["Email"]));
        Assert.Null(order.CustomerId);
        // The next visitor of this browser must not see the address.
        await browser.GetAsync($"/ShoppingCart/AddToShoppingCart?productId={await ProductId("Aurora One Case")}");
        Assert.DoesNotContain("1 Main St", await browser.GetStringAsync("/Checkout/Address"));
    }

    [Fact]
    public async Task Signed_in_customers_start_with_the_address()
    {
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Client);
        await browser.GetAsync($"/ShoppingCart/AddToShoppingCart?productId={await ProductId("Aurora One Case")}");

        var html = await browser.GetStringAsync("/Checkout/Create");

        Assert.DoesNotContain("Continue as guest", html);
        Assert.Contains($"value=\"{ShopFixture.Client}\"", html);
    }

    [Fact]
    public async Task The_checkout_needs_an_address_before_the_later_steps()
    {
        var browser = await BrowserWithCaseAsync();
        foreach (var step in new[] { "Delivery", "Review" })
            Assert.Contains("name=\"AddressLine1\"", await browser.GetStringAsync($"/Checkout/{step}"));

        var fields = Customer();
        fields["City"] = "";
        var refused = await (await browser.SubmitAsync("/Checkout/Address", fields)).Content.ReadAsStringAsync();

        Assert.Contains("The City field is required.", refused);
        Assert.Contains("value=\"Lovelace\"", refused);
    }

    [Fact]
    public async Task The_last_step_shows_the_choices_and_going_back_keeps_them()
    {
        var browser = await BrowserWithCaseAsync();
        await browser.SubmitAsync("/Checkout/Address", Customer());
        await browser.SubmitAsync("/Checkout/Delivery", new() { ["Delivery"] = "Express", ["Payment"] = "CashOnDelivery" });

        var review = await browser.GetStringAsync("/Checkout/Review");

        Assert.Contains("1 Main St", review);
        Assert.Contains("Delivery, next day", review);
        Assert.Contains("Cash on delivery", review);
        Assert.Contains("value=\"1 Main St\"", await browser.GetStringAsync("/Checkout/Address"));
    }

    private async Task<HttpClient> BrowserWithCaseAsync()
    {
        var browser = shop.Browser();
        await browser.GetAsync($"/ShoppingCart/AddToShoppingCart?productId={await ProductId("Aurora One Case")}");
        return browser;
    }

    [Fact]
    public async Task Adding_an_unknown_product_to_the_cart_shows_a_message()
    {
        var html = await shop.Browser().GetStringAsync("/ShoppingCart/AddToShoppingCart?productId=999999");

        Assert.Contains("This product no longer exists.", html);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Unpublished_and_deleted_products_are_not_in_any_list(bool published, bool deleted)
    {
        var hidden = await AddProductAsync(published, deleted);
        var visible = await AddProductAsync(published: true, deleted: false);

        foreach (var page in new[] { "/?q={0}", "/ShopCategories/Details/3", "/Brands/Details/1" })
        {
            Assert.Contains($">{visible.Title}</a>", await PageAsync(page, visible.Title));
            Assert.DoesNotContain($">{hidden.Title}</a>", await PageAsync(page, hidden.Title));
        }

        Task<string> PageAsync(string page, string title) => shop.Browser().GetStringAsync(string.Format(page, title));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Unpublished_and_deleted_products_have_no_page(bool published, bool deleted)
    {
        var hidden = await AddProductAsync(published, deleted);

        Assert.Equal(HttpStatusCode.NotFound, (await shop.Browser().GetAsync($"/Products/Details/{hidden.Id}")).StatusCode);
    }

    [Fact]
    public async Task Owners_still_open_unpublished_products()
    {
        var hidden = await AddProductAsync(published: false, deleted: false);
        var owner = await shop.SignedInBrowserAsync(ShopFixture.Owner);

        Assert.Contains(hidden.Title, await owner.GetStringAsync($"/Products/Details/{hidden.Id}"));
    }

    [Fact]
    public async Task Related_products_leave_out_unpublished_ones()
    {
        var parent = await AddProductAsync(published: true, deleted: false);
        var visible = await AddProductAsync(published: true, deleted: false, parent.Id);
        var hidden = await AddProductAsync(published: false, deleted: false, parent.Id);

        var html = await shop.Browser().GetStringAsync($"/Products/Details/{parent.Id}");

        Assert.Contains($">{visible.Title}</a>", html);
        Assert.DoesNotContain($">{hidden.Title}</a>", html);
    }

    [Fact]
    public async Task An_unpublished_product_cannot_be_added_to_the_cart()
    {
        var hidden = await AddProductAsync(published: false, deleted: false);
        var browser = shop.Browser();

        var html = await browser.GetStringAsync($"/ShoppingCart/AddToShoppingCart?productId={hidden.Id}");

        Assert.Contains("This product no longer exists.", html);
        Assert.DoesNotContain(hidden.Title, await browser.GetStringAsync("/ShoppingCart"));
    }

    /// <summary>A product of brand 1 below category 3, with a title of its own. The newest one is the first in every list.</summary>
    private Task<Product> AddProductAsync(bool published, bool deleted, int? parentId = null) => shop.QueryAsync(async db =>
    {
        var product = new Product(
            new ProductDetails($"Test {Guid.NewGuid():N}", null, 1, 1, parentId, --_order, published, deleted, false));
        product.ReplaceCategories([(await db.ShopCategories.FindAsync(14))!]);
        db.Add(product);
        await db.SaveChangesAsync();
        return product;
    });
}
