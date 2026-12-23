using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using ShopProject.Domain.Catalog;

namespace ShopProject.IntegrationTests;

/// <summary>What customers find, and what they can order.</summary>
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

    [Theory]
    [InlineData("q=AURORA+one", "Aurora One Pro", "Helios Lite")]
    [InlineData("q=laptops", "Northwind Book 14", "Aurora One")] // by category
    [InlineData("q=kallisto", "Kallisto Briki", "Aurora One")] // by brand
    [InlineData("attribute=Red", "Pelagos Logo Tee", "Aurora One")]
    public async Task Products_are_found_by_title_category_brand_and_feature(string query, string expected, string unexpected)
    {
        var titles = await TitlesAsync(query);

        Assert.Contains(expected, titles);
        Assert.DoesNotContain(unexpected, titles);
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

        Assert.Equal(inCategory + 3, (await GetAsync($"/api/products?q={word}")).GetProperty("totalCount").GetInt32());
        Assert.Equal(["Only described", $"{word} in title", $"{word} in title and category", "Article 0", "Article 1", "Article 2"],
            (await TitlesAsync($"q={word}")).Take(6));
    }

    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    public async Task Search_treats_wildcards_as_plain_text(string text) =>
        Assert.Empty(await TitlesAsync($"q={Uri.EscapeDataString(text)}"));

    [Fact]
    public async Task A_category_shows_one_page_at_a_time()
    {
        var last = await AddProductAsync(published: true, deleted: false);
        for (var i = 0; i < 12; i++) await AddProductAsync(published: true, deleted: false);

        var first = await TitlesAsync("categoryId=3&pageSize=12");

        Assert.Equal(12, first.Count);
        Assert.DoesNotContain(last.Title, first);
        Assert.Contains(last.Title, await TitlesAsync("categoryId=3&pageSize=12&page=2"));
    }

    [Fact]
    public async Task A_category_can_be_filtered_by_feature()
    {
        var category = await shop.QueryAsync(db => db.ShopCategories.SingleAsync(c => c.Title == "Smartphones"));

        var titles = await TitlesAsync($"categoryId={category.Id}&attribute=Blue");

        Assert.Contains("Aurora One Pro", titles);
        Assert.DoesNotContain("Helios Lite", titles);
    }

    [Fact]
    public async Task An_order_has_the_prices_of_the_shop_whatever_the_request_says()
    {
        var visitor = shop.ApiClient();
        var cart = await CartWithAsync(visitor, 1, 11, 11); // 699.00 and twice 19.99
        var order = Order(cart);
        foreach (var name in new[] { "orderTotal", "total", "price" }) order[name] = 1;

        var response = await visitor.PostAsJsonAsync("/api/orders", order);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var stored = await shop.QueryAsync(db => db.Orders.Include(o => o.Lines).SingleAsync(o => o.Id == id));
        Assert.Equal(738.98m, stored.Total);
        Assert.Equal([19.99m, 699m], stored.Lines.Select(l => l.Price).Order());
        Assert.Empty((await visitor.GetFromJsonAsync<JsonElement>(cart)).GetProperty("lines").EnumerateArray());
    }

    [Fact]
    public async Task A_product_that_was_unpublished_cannot_be_ordered_until_it_is_removed()
    {
        var product = await AddProductAsync(published: true, deleted: false);
        var visitor = shop.ApiClient();
        var cart = await CartWithAsync(visitor, product.Id, 11);
        await shop.QueryAsync(db => db.Products.Where(p => p.Id == product.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.Published, false)));

        var refused = await visitor.PostAsJsonAsync("/api/orders", Order(cart));
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains($"{product.Title}\" is no longer available.",
            (await refused.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());

        (await visitor.DeleteAsync($"{cart}/items/{product.Id}")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Created, (await visitor.PostAsJsonAsync("/api/orders", Order(cart))).StatusCode);
    }

    [Theory]
    [InlineData("city", "City")]
    [InlineData("lastName", "LastName")]
    [InlineData("email", "Email")]
    public async Task An_order_needs_a_whole_address(string field, string name)
    {
        var visitor = shop.ApiClient();
        var cart = await CartWithAsync(visitor, 11);
        var order = Order(cart);
        order[field] = "";

        var refused = await visitor.PostAsJsonAsync("/api/orders", order);

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains($"The {name} field is required.", await refused.Content.ReadAsStringAsync());
        Assert.Equal(1, (await visitor.GetFromJsonAsync<JsonElement>(cart)).GetProperty("lines").GetArrayLength());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Unpublished_and_deleted_products_are_not_in_any_list(bool published, bool deleted)
    {
        var hidden = await AddProductAsync(published, deleted);
        var visible = await AddProductAsync(published: true, deleted: false);

        foreach (var list in new[] { "q={0}", "categoryId=3", "categoryId=14" })
        {
            Assert.Contains(visible.Title, await TitlesAsync(string.Format(list, visible.Title)));
            Assert.DoesNotContain(hidden.Title, await TitlesAsync(string.Format(list, hidden.Title)));
        }
    }

    [Fact]
    public async Task Owners_still_open_unpublished_products()
    {
        var hidden = await AddProductAsync(published: false, deleted: false);
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);

        var product = await owner.GetFromJsonAsync<JsonElement>($"/api/manage/products/{hidden.Id}");

        Assert.Equal(hidden.Title, product.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Related_products_leave_out_unpublished_ones()
    {
        var parent = await AddProductAsync(published: true, deleted: false);
        var visible = await AddProductAsync(published: true, deleted: false, parent.Id);
        await AddProductAsync(published: false, deleted: false, parent.Id);

        var related = (await GetAsync($"/api/products/{parent.Id}")).GetProperty("related").EnumerateArray();

        Assert.Equal(visible.Title, Assert.Single(related).GetProperty("title").GetString());
    }

    private Task<JsonElement> GetAsync(string url) => shop.ApiClient().GetFromJsonAsync<JsonElement>(url);

    private async Task<List<string>> TitlesAsync(string query) =>
        [.. (await GetAsync($"/api/products?{query}")).GetProperty("items").EnumerateArray().Select(p => p.GetProperty("title").GetString()!)];

    private static async Task<string> CartWithAsync(HttpClient client, params int[] products)
    {
        var cart = await ShopApiTests.NewCartAsync(client);
        foreach (var productId in products) (await client.PostAsJsonAsync($"{cart}/items", new { productId })).EnsureSuccessStatusCode();
        return cart;
    }

    private static JsonObject Order(string cart) =>
        JsonSerializer.SerializeToNode(ShopApiTests.Order(Guid.Parse(cart.Split('/')[^1])))!.AsObject();

    /// <summary>A product below category 3, with a title of its own. The newest one is the first in every list.</summary>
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
