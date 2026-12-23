using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShopProject.Application.Common;
using ShopProject.Domain.Catalog;

namespace ShopProject.IntegrationTests;

/// <summary>The part of the API that the React shop uses.</summary>
public class ShopApiTests(ShopFixture shop)
{
    [Fact]
    public async Task Products_come_in_pages()
    {
        var page = await GetAsync("/api/products?page=2&pageSize=5");

        Assert.Equal(5, page.GetProperty("items").GetArrayLength());
        Assert.Equal(2, page.GetProperty("page").GetInt32());
        Assert.True(page.GetProperty("totalCount").GetInt32() >= 19);
        Assert.Equal((page.GetProperty("totalCount").GetInt32() + 4) / 5, page.GetProperty("totalPages").GetInt32());
    }

    [Theory]
    [InlineData("q=burr", "Kallisto Burr Grinder")]
    [InlineData("attribute=512 GB", "Northwind Book 14")]
    [InlineData("q=tee&attribute=Red", "Pelagos Logo Tee")]
    public async Task Products_can_be_searched_and_filtered(string query, string expected)
    {
        var item = Assert.Single((await GetAsync($"/api/products?{query}")).GetProperty("items").EnumerateArray());

        Assert.Equal(expected, item.GetProperty("title").GetString());
        Assert.StartsWith("/images/demo/", item.GetProperty("picture").GetString());
        Assert.True(item.GetProperty("price").GetDecimal() > 0);
        Assert.NotEmpty(item.GetProperty("brand").GetString()!);
    }

    [Fact]
    public async Task A_category_lists_its_own_products_and_filters()
    {
        var category = await shop.QueryAsync(db => db.ShopCategories.SingleAsync(c => c.Title == "Shoes"));

        var items = (await GetAsync($"/api/products?categoryId={category.Id}")).GetProperty("items").EnumerateArray();
        var filters = (await GetAsync($"/api/filters?categoryId={category.Id}")).EnumerateArray().ToList();

        Assert.Equal(["Pelagos Deck Shoe", "Pelagos Runner"], items.Select(i => i.GetProperty("title").GetString()!));
        Assert.Equal("Colour", Assert.Single(filters).GetProperty("title").GetString());
        Assert.Equal(4, filters[0].GetProperty("values").GetArrayLength());
    }

    /// <summary>Features are attached to the lowest categories, but customers also look at those above.</summary>
    [Theory]
    [InlineData("Electronics", "Colour, Storage")]
    [InlineData("Phones & Tablets", "Colour, Storage")]
    [InlineData("Fashion", "Colour, Size")]
    [InlineData("Computers", "Storage")]
    [InlineData("Home", "")]
    public async Task A_category_has_the_filters_of_all_below_it_once(string title, string expected)
    {
        var category = await shop.QueryAsync(db => db.ShopCategories.SingleAsync(c => c.Title == title));

        var filters = (await GetAsync($"/api/filters?categoryId={category.Id}")).EnumerateArray().ToList();

        Assert.Equal(expected, string.Join(", ", filters.Select(f => f.GetProperty("title").GetString())));
        Assert.All(filters, f => Assert.Equal(4, f.GetProperty("values").GetArrayLength()));
    }

    [Fact]
    public async Task An_unknown_category_has_no_filters() =>
        Assert.Equal(HttpStatusCode.NotFound, (await shop.ApiClient().GetAsync("/api/filters?categoryId=999999")).StatusCode);

    [Fact]
    public async Task Categories_come_as_a_tree()
    {
        var electronics = (await GetAsync("/api/categories")).EnumerateArray()
            .Single(c => c.GetProperty("title").GetString() == "Electronics");

        var phones = electronics.GetProperty("children")[0];
        Assert.Equal("Phones & Tablets", phones.GetProperty("title").GetString());
        Assert.Equal("Smartphones", phones.GetProperty("children")[0].GetProperty("title").GetString());
    }

    [Fact]
    public async Task A_product_has_its_features_pictures_and_related_products()
    {
        var product = await GetAsync("/api/products/1");

        Assert.Equal("Aurora One", product.GetProperty("title").GetString());
        Assert.Equal("/images/demo/aurora-one.svg", product.GetProperty("pictures")[0].GetString());
        Assert.Contains(product.GetProperty("features").EnumerateArray(),
            f => f.GetProperty("name").GetString() == "Colour" && f.GetProperty("value").GetString() == "Black");
        Assert.Contains(product.GetProperty("related").EnumerateArray(),
            r => r.GetProperty("title").GetString() == "Aurora One Case");
    }

    [Fact]
    public async Task A_product_says_where_it_belongs_and_what_delivery_costs()
    {
        var product = await GetAsync("/api/products/1");

        var category = await shop.QueryAsync(db => db.ShopCategories.SingleAsync(c => c.Title == "Smartphones"));
        Assert.Equal(category.Id, product.GetProperty("categoryId").GetInt32());
        Assert.Equal([("Standard", 4.90m), ("Express", 9.90m)], product.GetProperty("deliveryOptions").EnumerateArray()
            .Select(o => (o.GetProperty("method").GetString()!, o.GetProperty("cost").GetDecimal())));
    }

    [Fact]
    public async Task A_search_can_be_limited_to_a_category_and_all_below_it()
    {
        var categories = await shop.QueryAsync(db => db.ShopCategories.Where(c => c.Title == "Electronics" || c.Title == "Fashion")
            .ToDictionaryAsync(c => c.Title, c => c.Id));

        var phones = await GetAsync($"/api/products?q=Aurora&categoryId={categories["Electronics"]}");
        var clothes = await GetAsync($"/api/products?q=Aurora&categoryId={categories["Fashion"]}");

        Assert.True(phones.GetProperty("totalCount").GetInt32() >= 4);
        Assert.Equal(0, clothes.GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Unpublished_and_deleted_products_are_not_for_the_public(bool published, bool deleted)
    {
        var title = $"Hidden {Guid.NewGuid():N}";
        var id = await shop.QueryAsync(async db =>
        {
            var product = new Product(new ProductDetails(title, null, 1, 1, null, 999, published, deleted, false));
            product.ReplaceCategories([(await db.ShopCategories.FindAsync(14))!]);
            db.Add(product);
            await db.SaveChangesAsync();
            return product.Id;
        });

        Assert.Equal(0, (await GetAsync($"/api/products?q={title}")).GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await shop.ApiClient().GetAsync($"/api/products/{id}")).StatusCode);
        var visitor = shop.ApiClient();
        var added = await visitor.PostAsJsonAsync($"{await NewCartAsync(visitor)}/items", new { productId = id });
        Assert.Equal(HttpStatusCode.BadRequest, added.StatusCode);
    }

    [Fact]
    public async Task A_cart_needs_no_account()
    {
        var visitor = shop.ApiClient();
        var cart = await NewCartAsync(visitor);

        await visitor.PostAsJsonAsync($"{cart}/items", new { productId = 1 });
        await visitor.PostAsJsonAsync($"{cart}/items", new { productId = 1 });
        var filled = await ReadAsync(await visitor.PostAsJsonAsync($"{cart}/items", new { productId = 11 }));
        Assert.Equal(1417.99m, filled.GetProperty("total").GetDecimal());

        var reduced = await ReadAsync(await visitor.DeleteAsync($"{cart}/items/1"));
        Assert.Equal(718.99m, reduced.GetProperty("total").GetDecimal());
        Assert.Equal(1, reduced.GetProperty("lines")[0].GetProperty("quantity").GetInt32());
    }

    [Fact]
    public async Task Several_of_a_product_can_be_added_and_removed_with_one_request()
    {
        var visitor = shop.ApiClient();
        var cart = await NewCartAsync(visitor);

        var filled = await ReadAsync(await visitor.PostAsJsonAsync($"{cart}/items", new { productId = 1, quantity = 10 }));
        Assert.Equal(10, filled.GetProperty("lines")[0].GetProperty("quantity").GetInt32());

        var tooMany = await visitor.PostAsJsonAsync($"{cart}/items", new { productId = 1, quantity = 11 });
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Contains("1 to 10", await tooMany.Content.ReadAsStringAsync());

        var emptied = await ReadAsync(await visitor.DeleteAsync($"{cart}/items/1?quantity=10"));
        Assert.Empty(emptied.GetProperty("lines").EnumerateArray());
    }

    [Fact]
    public async Task A_cart_comes_with_the_pictures_of_its_products()
    {
        var visitor = shop.ApiClient();
        var cart = await NewCartAsync(visitor);

        var filled = await ReadAsync(await visitor.PostAsJsonAsync($"{cart}/items", new { productId = 1 }));

        Assert.Equal("/images/demo/aurora-one.svg", filled.GetProperty("pictures").GetProperty("1").GetString());
    }

    [Fact]
    public async Task Broken_rules_are_explained()
    {
        var visitor = shop.ApiClient();

        var response = await visitor.PostAsJsonAsync($"{await NewCartAsync(visitor)}/items", new { productId = 99999 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("This product no longer exists.",
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Visitors_can_order_without_an_account()
    {
        var visitor = shop.ApiClient();
        var cart = await NewCartAsync(visitor);
        await visitor.PostAsJsonAsync($"{cart}/items", new { productId = 1 });

        var ordered = await visitor.PostAsJsonAsync("/api/orders", Order(Guid.Parse(cart.Split('/')[^1])));

        Assert.Equal(HttpStatusCode.Created, ordered.StatusCode);
        var id = (await ReadAsync(ordered)).GetProperty("id").GetInt32();
        Assert.Null(await shop.QueryAsync(db => db.Orders.Where(o => o.Id == id).Select(o => o.CustomerId).SingleAsync()));
    }

    [Fact]
    public async Task An_expired_sign_in_does_not_turn_into_a_guest_order()
    {
        var customer = shop.ApiClient();
        var cart = await NewCartAsync(customer);
        await customer.PostAsJsonAsync($"{cart}/items", new { productId = 1 });
        customer.DefaultRequestHeaders.Authorization = new("Bearer", "expired");

        var response = await customer.PostAsJsonAsync("/api/orders", Order(Guid.Parse(cart.Split('/')[^1])));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_new_customer_can_register_and_order()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var browser = shop.ApiClient();
        var registered = await browser.PostAsJsonAsync("/api/auth/register", new { email, password = ShopFixture.Password });
        Assert.Equal(HttpStatusCode.NoContent, registered.StatusCode);

        var customer = await shop.SignedInApiClientAsync(email);
        var cart = await NewCartAsync(customer);
        await customer.PostAsJsonAsync($"{cart}/items", new { productId = 1 });
        var ordered = await customer.PostAsJsonAsync("/api/orders", Order(Guid.Parse(cart.Split('/')[^1])));

        Assert.Equal(HttpStatusCode.Created, ordered.StatusCode);
        var id = (await ReadAsync(ordered)).GetProperty("id").GetInt32();
        var order = await shop.QueryAsync(db => db.Orders.Include(o => o.Lines).SingleAsync(o => o.Id == id));
        Assert.Equal((699m, 1), (order.Total, order.Lines.Count));
        Assert.Empty((await ReadAsync(await customer.GetAsync(cart))).GetProperty("lines").EnumerateArray());
    }

    [Fact]
    public async Task An_empty_cart_cannot_be_ordered()
    {
        var customer = await shop.SignedInApiClientAsync(ShopFixture.Client);

        var response = await customer.PostAsJsonAsync("/api/orders", Order(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Your cart is empty.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Registering_checks_the_password_and_never_makes_an_owner()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var weak = await shop.ApiClient().PostAsJsonAsync("/api/auth/register", new { email, password = "abcdef" });
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.Contains("errors", await weak.Content.ReadAsStringAsync());

        await shop.ApiClient().PostAsJsonAsync("/api/auth/register",
            new { email, password = ShopFixture.Password, role = Roles.Owner });
        var client = await shop.SignedInApiClientAsync(email);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync("/api/tags/1")).StatusCode);
    }

    internal static object Order(Guid cartId) => new
    {
        cartId, firstName = "Ada", lastName = "Lovelace", email = "ada@example.com", addressLine1 = "1 Main St",
        zipCode = "12345", city = "Athens", country = "Greece"
    };

    /// <returns>The address of the new cart.</returns>
    internal static async Task<string> NewCartAsync(HttpClient client)
    {
        var response = await client.PostAsync("/api/carts", null);
        return $"/api/carts/{(await ReadAsync(response)).GetProperty("id").GetGuid()}";
    }

    private Task<JsonElement> GetAsync(string url) => shop.ApiClient().GetFromJsonAsync<JsonElement>(url);

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
