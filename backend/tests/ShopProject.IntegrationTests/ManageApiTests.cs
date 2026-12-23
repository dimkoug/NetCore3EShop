using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;
using ShopProject.Domain.Content;
using ShopProject.Domain.Customers;

namespace ShopProject.IntegrationTests;

/// <summary>The owner's REST API under /api/manage, which the React management pages use.</summary>
public class ManageApiTests(ShopFixture shop)
{
    private static readonly Dictionary<string, string> Tables = new()
    {
        ["orders"] = "Orders", ["offers"] = "Offers", ["products"] = "Products", ["shop-categories"] = "ShopCategories",
        ["brands"] = "Brands", ["features"] = "Features", ["feature-attributes"] = "FeatureAttributes", ["tags"] = "Tags",
        ["blog-posts"] = "BlogPosts", ["blog-categories"] = "BlogCategories", ["events"] = "Events",
        ["event-locations"] = "EventLocations", ["appointments"] = "Appointments", ["press-releases"] = "PressReleases",
        ["banners"] = "Banners", ["media"] = "Media", ["loyalty-levels"] = "LoyaltyLevels"
    };

    public static TheoryData<string> Sections => [.. Tables.Keys];

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];

    [Theory, MemberData(nameof(Sections))]
    public async Task A_section_is_for_owners_only(string section)
    {
        var requests = new (HttpMethod, string)[]
        {
            (HttpMethod.Get, section), (HttpMethod.Get, $"{section}/1"), (HttpMethod.Post, section),
            (HttpMethod.Put, $"{section}/1"), (HttpMethod.Delete, $"{section}/1")
        };

        await AssertOwnersOnlyAsync(requests);
    }

    [Fact]
    public Task The_other_management_requests_are_for_owners_only() => AssertOwnersOnlyAsync(
    [
        (HttpMethod.Get, "brands/options"), (HttpMethod.Get, "shop-categories/options"), (HttpMethod.Get, "shop-categories/tree"),
        (HttpMethod.Post, "shop-categories/1/move"), (HttpMethod.Get, "products/options"), (HttpMethod.Post, "products/1/attributes"),
        (HttpMethod.Delete, "products/1/attributes/1"), (HttpMethod.Get, "offers/templates"), (HttpMethod.Get, "offers/1/vouchers"), (HttpMethod.Post, "offers/1/vouchers"),
        (HttpMethod.Get, "customers"), (HttpMethod.Get, "customers/1"), (HttpMethod.Put, "customers/1"),
        (HttpMethod.Get, "customers/options"), (HttpMethod.Post, "uploads")
    ]);

    private static HttpContent Body(string url) =>
        url == "uploads" ? new MultipartFormDataContent { { new ByteArrayContent(Png), "file", "a.png" } } : JsonContent.Create(new { });

    private async Task AssertOwnersOnlyAsync((HttpMethod Method, string Url)[] requests)
    {
        var visitor = shop.ApiClient();
        var client = await shop.SignedInApiClientAsync(ShopFixture.Client);

        foreach (var (method, url) in requests)
        {
            var anonymous = await visitor.SendAsync(new(method, $"/api/manage/{url}") { Content = Body(url) });
            var customer = await client.SendAsync(new(method, $"/api/manage/{url}") { Content = Body(url) });

            Assert.True(anonymous.StatusCode == HttpStatusCode.Unauthorized, $"{method} {url}: {anonymous.StatusCode}");
            Assert.True(customer.StatusCode == HttpStatusCode.Forbidden, $"{method} {url}: {customer.StatusCode}");
        }
    }

    [Theory, MemberData(nameof(Sections))]
    public async Task Owner_can_list_read_and_save_an_unchanged_item(string section)
    {
        // The demo shop has no media of its own.
        var media = section == "media" ? await AddAsync(new Media { MediaPath = "unchanged.png", Published = true }) : (int?)null;
        var owner = await OwnerAsync();

        var list = await GetAsync(owner, section);
        Assert.Equal(1, list.GetProperty("page").GetInt32());
        Assert.True(list.GetProperty("totalPages").GetInt32() >= 1);
        Assert.InRange(list.GetProperty("items").GetArrayLength(), 1, Math.Min(50, list.GetProperty("totalCount").GetInt32()));
        var id = list.GetProperty("items")[0].GetProperty("id").GetInt32();

        var item = await owner.GetStringAsync($"/api/manage/{section}/{id}");
        var row = await RowAsync(section, id);

        await AssertStatusAsync(HttpStatusCode.NoContent, await owner.PutAsync($"/api/manage/{section}/{id}", Json(item)));

        Assert.Equal(row, await RowAsync(section, id));
        Assert.Equal(item, await owner.GetStringAsync($"/api/manage/{section}/{id}"));

        await AssertStatusAsync(HttpStatusCode.NotFound, await owner.GetAsync($"/api/manage/{section}/999999"));
        await AssertStatusAsync(HttpStatusCode.NotFound, await owner.PutAsync($"/api/manage/{section}/999999", Json(item)));
        await AssertStatusAsync(HttpStatusCode.NotFound, await owner.DeleteAsync($"/api/manage/{section}/999999"));
        if (media is not null) await AssertStatusAsync(HttpStatusCode.NoContent, await owner.DeleteAsync($"/api/manage/media/{media}"));
    }

    [Fact]
    public async Task A_brand_can_be_created_changed_and_deleted()
    {
        var owner = await OwnerAsync();

        var created = await owner.PostAsJsonAsync("/api/manage/brands", new { title = "Managed brand" });
        await AssertStatusAsync(HttpStatusCode.Created, created);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.Equal($"/api/manage/brands/{id}", created.Headers.Location!.AbsolutePath, ignoreCase: true);

        await AssertStatusAsync(HttpStatusCode.NoContent,
            await owner.PutAsJsonAsync($"/api/manage/brands/{id}", new { title = "Renamed brand", published = true }));
        var brand = await GetAsync(owner, $"brands/{id}");
        Assert.Equal(("Renamed brand", true), (brand.GetProperty("title").GetString(), brand.GetProperty("published").GetBoolean()));

        await AssertStatusAsync(HttpStatusCode.NoContent, await owner.DeleteAsync($"/api/manage/brands/{id}"));
        await AssertStatusAsync(HttpStatusCode.NotFound, await owner.GetAsync($"/api/manage/brands/{id}"));
    }

    [Fact]
    public async Task Invalid_values_are_named_field_by_field()
    {
        var owner = await OwnerAsync();

        await AssertInvalidAsync(await owner.PostAsJsonAsync("/api/manage/brands", new { }), "Title");
        await AssertInvalidAsync(await owner.PostAsJsonAsync("/api/manage/events",
            new { title = "x", description = "x", eventLocationId = 1, startDate = "2030-01-02T10:00:00", endDate = "2030-01-01T10:00:00" }), "EndDate");
    }

    [Fact]
    public async Task A_list_set_to_null_is_an_invalid_value_and_not_a_crash()
    {
        var owner = await OwnerAsync();

        // Leaving a list out keeps it empty; null is a mistake of the caller.
        await AssertInvalidAsync(await owner.PostAsJsonAsync("/api/manage/blog-posts",
            new { title = "x", description = "x", selectedTags = (int[]?)null }), "SelectedTags");
    }

    [Theory]
    [InlineData("banners", "location")]
    [InlineData("offers", "type")]
    [InlineData("offers", "discount")]
    [InlineData("offers", "delivery")]
    [InlineData("offers", "audience")]
    [InlineData("offers", "activation")]
    [InlineData("offers", "payment")]
    public async Task A_number_that_names_no_choice_is_an_invalid_value(string section, string field)
    {
        var item = new JsonObject { ["title"] = "x", ["description"] = "x", ["value"] = 5, [field] = 99 };

        await AssertInvalidAsync(await (await OwnerAsync()).PostAsync($"/api/manage/{section}", Json(item.ToJsonString())), field);
    }

    [Fact]
    public async Task Saving_an_unchanged_product_keeps_its_related_products_attributes_and_pictures()
    {
        var owner = await OwnerAsync();
        var (hero, picture) = (await UploadedAsync(owner), await UploadedAsync(owner));
        var id = await CreateAsync(owner, "products",
            new { title = "Complete", brandId = 1, price = 3, selectedCategories = new[] { 14 }, selectedTags = new[] { 1 }, hero, newMedia = new[] { picture } });
        var child = await CreateAsync(owner, "products",
            new { title = "Goes with it", brandId = 1, price = 1, parentId = id, selectedCategories = new[] { 14 } });
        var red = await shop.QueryAsync(db => db.FeatureAttributes.Where(a => a.Title == "Red").Select(a => a.Id).SingleAsync());
        await AssertStatusAsync(HttpStatusCode.NoContent,
            await owner.PostAsJsonAsync($"/api/manage/products/{id}/attributes", new { featureAttributeId = red }));

        var saved = await SaveUnchangedAsync(owner, $"products/{id}");

        foreach (var list in new[] { "children", "attributes", "media", "selectedCategories", "selectedTags" })
            Assert.Equal(1, saved.GetProperty(list).GetArrayLength());
        await owner.DeleteAsync($"/api/manage/products/{child}");
        await owner.DeleteAsync($"/api/manage/products/{id}");
        await shop.QueryAsync(db => db.Media.Where(m => m.MediaPath == picture).ExecuteDeleteAsync());
    }

    [Fact]
    public async Task Saving_an_unchanged_category_keeps_its_features()
    {
        var id = await shop.QueryAsync(db => db.ShopCategories.Where(c => c.Title == "Smartphones").Select(c => c.Id).SingleAsync());

        var saved = await SaveUnchangedAsync(await OwnerAsync(), $"shop-categories/{id}");

        Assert.True(saved.GetProperty("features").GetArrayLength() >= 2);
    }

    [Fact]
    public async Task Saving_an_unchanged_order_keeps_its_lines()
    {
        var id = await shop.QueryAsync(db => db.Orders
            .Where(o => o.Customer.LastName == "Demou" && o.Lines.Count > 1).Select(o => o.Id).FirstAsync());

        var saved = await SaveUnchangedAsync(await OwnerAsync(), $"orders/{id}");

        Assert.Equal(2, saved.GetProperty("content").GetProperty("lines").GetArrayLength());
    }

    /// <summary>Sends back what was read and checks that reading it again gives the same.</summary>
    private static async Task<JsonElement> SaveUnchangedAsync(HttpClient owner, string url)
    {
        var before = await owner.GetStringAsync($"/api/manage/{url}");
        await AssertStatusAsync(HttpStatusCode.NoContent, await owner.PutAsync($"/api/manage/{url}", Json(before)));
        var after = await owner.GetStringAsync($"/api/manage/{url}");
        Assert.Equal(before, after);
        return JsonSerializer.Deserialize<JsonElement>(after);
    }

    [Fact]
    public async Task A_broken_rule_is_explained_in_the_detail()
    {
        var owner = await OwnerAsync();

        // Home (3) has categories below it.
        var product = await owner.PostAsJsonAsync("/api/manage/products",
            new { title = "Misplaced", brandId = 1, price = 1, selectedCategories = new[] { 3 } });
        Assert.StartsWith("Products go only in the lowest categories.", await DetailAsync(product));

        Assert.Contains("still used by", await DetailAsync(await owner.DeleteAsync("/api/manage/brands/1")));
    }

    [Fact]
    public async Task A_list_of_products_names_their_brands()
    {
        var owner = await OwnerAsync();

        var found = await GetAsync(owner, "products?q=Aurora One Case");

        Assert.Equal("Aurora", found.GetProperty("items")[0].GetProperty("brandTitle").GetString());
    }

    [Fact]
    public async Task Products_and_orders_can_be_searched_and_far_pages_are_empty()
    {
        var owner = await OwnerAsync();

        var products = await GetAsync(owner, "products?q=aurora%20one%20pro");
        Assert.Equal("Aurora One Pro", Assert.Single(products.GetProperty("items").EnumerateArray()).GetProperty("title").GetString());

        var orders = (await GetAsync(owner, "orders?q=eleni@example.com")).GetProperty("items");
        Assert.All(orders.EnumerateArray(), o => Assert.Equal("eleni@example.com", o.GetProperty("email").GetString()));
        var number = orders[0].GetProperty("id").GetInt32();
        Assert.Contains((await GetAsync(owner, "orders?q=demou")).GetProperty("items").EnumerateArray(),
            o => o.GetProperty("lastName").GetString() == "Demou");
        Assert.Contains((await GetAsync(owner, $"orders?q={number}")).GetProperty("items").EnumerateArray(),
            o => o.GetProperty("id").GetInt32() == number);
        Assert.Equal(0, (await GetAsync(owner, "orders?q=nobody-at-all")).GetProperty("totalCount").GetInt32());

        foreach (var section in new[] { "brands", "products", "orders", "customers" })
            Assert.Equal(0, (await GetAsync(owner, $"{section}?page={int.MaxValue}")).GetProperty("items").GetArrayLength());
    }

    [Theory]
    [InlineData("brands", "Aurora")]
    [InlineData("tags", "Eco")]
    [InlineData("features", "Colour")]
    [InlineData("event-locations", "Athens store")]
    [InlineData("blog-categories", "Guides")]
    public async Task Options_name_every_item(string section, string title)
    {
        var options = await GetAsync(await OwnerAsync(), $"{section}/options");

        var found = options.EnumerateArray().Single(o => o.GetProperty("title").GetString() == title);
        Assert.Equal(["id", "title"], found.EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public async Task Categories_come_as_options_in_tree_order_and_as_a_tree()
    {
        var owner = await OwnerAsync();

        var options = (await GetAsync(owner, "shop-categories/options")).EnumerateArray()
            .Select(o => (Title: o.GetProperty("title").GetString(), Lowest: o.GetProperty("lowest").GetBoolean())).ToList();
        var electronics = options.FindIndex(o => o.Title == "Electronics");
        Assert.Equal(
            [("Electronics", false), ("Phones & Tablets", false), ("Smartphones", true), ("Tablets", true), ("Computers", false)],
            options.GetRange(electronics, 5).Select(o => (o.Title!, o.Lowest)));

        var root = (await GetAsync(owner, "shop-categories/tree")).EnumerateArray()
            .Single(c => c.GetProperty("title").GetString() == "Electronics");
        Assert.True(root.GetProperty("published").GetBoolean());
        Assert.False(root.GetProperty("deleted").GetBoolean());
        Assert.Equal("Smartphones", root.GetProperty("children")[0].GetProperty("children")[0].GetProperty("title").GetString());
    }

    [Fact]
    public async Task A_category_can_be_moved_but_not_from_an_outdated_page()
    {
        var owner = await OwnerAsync();
        var parent = await CreateAsync(owner, "shop-categories", new { title = "Movers" });
        var first = await CreateAsync(owner, "shop-categories", new { title = "First", parentId = parent, order = 1 });
        var second = await CreateAsync(owner, "shop-categories", new { title = "Second", parentId = parent, order = 2 });

        await AssertStatusAsync(HttpStatusCode.NoContent,
            await owner.PostAsJsonAsync($"/api/manage/shop-categories/{second}/move", new { parentId = parent, siblings = new[] { second, first } }));
        Assert.Equal(["Second", "First"], await ChildrenAsync());

        var stale = await owner.PostAsJsonAsync($"/api/manage/shop-categories/{second}/move", new { parentId = parent, siblings = new[] { second } });
        Assert.Equal("The categories were changed in the meantime. Load the page again.", await DetailAsync(stale));
        await AssertInvalidAsync(await owner.PostAsJsonAsync($"/api/manage/shop-categories/{second}/move",
            new { parentId = parent, siblings = (int[]?)null }), "Siblings");

        foreach (var id in new[] { first, second, parent })
            await AssertStatusAsync(HttpStatusCode.NoContent, await owner.DeleteAsync($"/api/manage/shop-categories/{id}"));

        async Task<IEnumerable<string?>> ChildrenAsync() => (await GetAsync(owner, "shop-categories/tree")).EnumerateArray()
            .Single(c => c.GetProperty("id").GetInt32() == parent)
            .GetProperty("children").EnumerateArray().Select(c => c.GetProperty("title").GetString()).ToList();
    }

    [Fact]
    public async Task Products_can_be_looked_up_for_a_form()
    {
        var owner = await OwnerAsync();
        var added = new List<int>();
        for (var i = 1; i <= 21; i++)
            added.Add(await CreateAsync(owner, "products", new { title = $"Pick {i:00}", brandId = 1, price = 1, selectedCategories = new[] { 14 } }));

        Assert.Equal(20, (await GetAsync(owner, "products/options?q=pick")).GetArrayLength());
        var one = Assert.Single((await GetAsync(owner, "products/options?q=pick%2007")).EnumerateArray());
        Assert.Equal((added[6], "Pick 07"), (one.GetProperty("id").GetInt32(), one.GetProperty("title").GetString()));
        var chosen = await GetAsync(owner, $"products/options?ids={added[0]}&ids={added[20]}&ids=999999");
        Assert.Equal(["Pick 01", "Pick 21"], chosen.EnumerateArray().Select(o => o.GetProperty("title").GetString()));

        foreach (var id in added) await owner.DeleteAsync($"/api/manage/products/{id}");
    }

    [Fact]
    public async Task Customers_can_be_found_and_changed_but_not_created_or_deleted()
    {
        const string email = "managed.customer@example.com";
        var (id, userId) = await shop.QueryAsync(async db =>
        {
            var user = new IdentityUser(email);
            var customer = new Customer(user.Id, email);
            db.AddRange(user, customer);
            await db.SaveChangesAsync();
            return (customer.Id, user.Id);
        });
        var owner = await OwnerAsync();

        var list = await GetAsync(owner, "customers?q=managed.CUSTOMER");
        Assert.Equal(email, Assert.Single(list.GetProperty("items").EnumerateArray()).GetProperty("email").GetString());
        var byText = Assert.Single((await GetAsync(owner, "customers/options?q=managed.customer")).EnumerateArray());
        var byId = Assert.Single((await GetAsync(owner, $"customers/options?ids={id}")).EnumerateArray());
        Assert.Equal((id, email), (byText.GetProperty("id").GetInt32(), byText.GetProperty("title").GetString()));
        Assert.Equal(email, byId.GetProperty("title").GetString());

        await AssertStatusAsync(HttpStatusCode.NoContent,
            await owner.PutAsJsonAsync($"/api/manage/customers/{id}", new { groups = "Gold, B2B", pointsChange = 5 }));
        var changed = await GetAsync(owner, $"customers/{id}");
        Assert.Equal(("Gold, B2B", 5), (changed.GetProperty("groups").GetString(), changed.GetProperty("points").GetInt32()));
        Assert.Equal("Points cannot be negative.",
            await DetailAsync(await owner.PutAsJsonAsync($"/api/manage/customers/{id}", new { pointsChange = -10 })));

        await AssertStatusAsync(HttpStatusCode.NotFound, await owner.GetAsync("/api/manage/customers/999999"));
        await AssertStatusAsync(HttpStatusCode.NotFound, await owner.PutAsJsonAsync("/api/manage/customers/999999", new { }));
        await AssertStatusAsync(HttpStatusCode.MethodNotAllowed, await owner.PostAsJsonAsync("/api/manage/customers", new { }));
        await AssertStatusAsync(HttpStatusCode.MethodNotAllowed, await owner.DeleteAsync($"/api/manage/customers/{id}"));
        await shop.QueryAsync(db => db.Users.Where(u => u.Id == userId).ExecuteDeleteAsync());
    }

    [Fact]
    public async Task Attributes_can_be_added_to_and_removed_from_a_product()
    {
        var owner = await OwnerAsync();
        var product = await CreateAsync(owner, "products", new { title = "Attributed", brandId = 1, price = 1, selectedCategories = new[] { 14 } });
        var red = await shop.QueryAsync(db => db.FeatureAttributes.Where(a => a.Title == "Red").Select(a => a.Id).SingleAsync());

        await AssertStatusAsync(HttpStatusCode.NoContent,
            await owner.PostAsJsonAsync($"/api/manage/products/{product}/attributes", new { featureAttributeId = red }));
        var added = Assert.Single((await GetAsync(owner, $"products/{product}")).GetProperty("attributes").EnumerateArray());
        Assert.Equal(("Colour", "Red"), (added.GetProperty("featureTitle").GetString(), added.GetProperty("title").GetString()));
        Assert.Equal("This attribute no longer exists.",
            await DetailAsync(await owner.PostAsJsonAsync($"/api/manage/products/{product}/attributes", new { featureAttributeId = 999999 })));

        await AssertStatusAsync(HttpStatusCode.NoContent, await owner.DeleteAsync($"/api/manage/products/{product}/attributes/{red}"));
        Assert.Equal(0, (await GetAsync(owner, $"products/{product}")).GetProperty("attributes").GetArrayLength());

        await AssertStatusAsync(HttpStatusCode.NotFound,
            await owner.PostAsJsonAsync("/api/manage/products/999999/attributes", new { featureAttributeId = red }));
        await AssertStatusAsync(HttpStatusCode.NotFound, await owner.DeleteAsync($"/api/manage/products/999999/attributes/{red}"));
        await owner.DeleteAsync($"/api/manage/products/{product}");
    }

    [Fact]
    public async Task Ready_made_offers_fill_in_the_fields_of_an_offer()
    {
        var owner = await OwnerAsync();

        var templates = (await GetAsync(owner, "offers/templates")).EnumerateArray()
            .SelectMany(g => g.GetProperty("templates").EnumerateArray()).ToDictionary(t => t.GetProperty("title").GetString()!);

        Assert.Equal(45, templates.Count);
        // Every name is that of a field of an offer, so that none is lost on the way to the form.
        var offer = (await GetAsync(owner, "offers")).GetProperty("items")[0];
        Assert.All(templates.Values.SelectMany(t => t.GetProperty("values").EnumerateObject()), v => Assert.True(offer.TryGetProperty(v.Name, out _), v.Name));
        var brand = templates["Brand discount"];
        Assert.Equal("Choose the brands.", brand.GetProperty("toDo").GetString());
        Assert.Equal("10% off all products of a brand", brand.GetProperty("example").GetString());
        Assert.Equal(("Brand discount", "10% off all products of a brand", "true", "ItemDiscount", "10"), (Value(brand, "title"),
            Value(brand, "description"), Value(brand, "published"), Value(brand, "type"), Value(brand, "value")));

        // Starts now in the time zone of the shop, whatever that of the server or the browser is.
        var (start, end) = (DateTime.Parse(Value(templates["Flash sale"], "startDate")), DateTime.Parse(Value(templates["Flash sale"], "endDate")));
        Assert.Equal(TimeSpan.FromHours(24), end - start);
        var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Athens"));
        Assert.InRange(start, now.AddMinutes(-2), now);

        static string Value(JsonElement template, string name) => template.GetProperty("values").GetProperty(name).GetString()!;
    }

    [Fact]
    public async Task Vouchers_can_be_made_for_an_offer()
    {
        var owner = await OwnerAsync();
        var offer = await CreateAsync(owner, "offers",
            new { title = "Voucher offer", description = "x", type = "Basket", discount = "Amount", value = 5, activation = "Voucher" });
        var stored = await GetAsync(owner, $"offers/{offer}");
        Assert.Equal(("Basket", "Amount", "Voucher"), (stored.GetProperty("type").GetString(),
            stored.GetProperty("discount").GetString(), stored.GetProperty("activation").GetString()));

        await AssertStatusAsync(HttpStatusCode.NoContent,
            await owner.PostAsJsonAsync($"/api/manage/offers/{offer}/vouchers", new { count = 3 }));

        var vouchers = await GetAsync(owner, $"offers/{offer}/vouchers");
        Assert.Equal(3, vouchers.EnumerateArray().Select(v => v.GetProperty("code").GetString()).Distinct().Count());
        Assert.StartsWith("Enter a number",
            await DetailAsync(await owner.PostAsJsonAsync($"/api/manage/offers/{offer}/vouchers", new { count = 0 })));
        await AssertStatusAsync(HttpStatusCode.NotFound, await owner.GetAsync("/api/manage/offers/999999/vouchers"));
        await AssertStatusAsync(HttpStatusCode.NotFound,
            await owner.PostAsJsonAsync("/api/manage/offers/999999/vouchers", new { count = 1 }));
        await AssertStatusAsync(HttpStatusCode.NoContent, await owner.DeleteAsync($"/api/manage/offers/{offer}"));
    }

    public static TheoryData<string, byte[]> Pictures => new()
    {
        { "a.png", Png },
        { "a.jpg", [0xFF, 0xD8, 0xFF, 0xE0, 1, 2] },
        { "a.JPEG", [0xFF, 0xD8, 0xFF, 0xE1, 1, 2] },
        { "a.gif", [.. "GIF89a"u8, 1, 2] },
        { "a.webp", [.. "RIFF"u8, 4, 0, 0, 0, .. "WEBPVP8 "u8] },
        { "a.avif", [0, 0, 0, 0x1C, .. "ftypavif"u8, 0, 0, 0, 0, .. "avifmif1miaf"u8] }
    };

    [Theory, MemberData(nameof(Pictures))]
    public async Task An_uploaded_picture_is_stored_under_a_new_name(string fileName, byte[] content)
    {
        var response = await UploadAsync(await OwnerAsync(), content, fileName);

        await AssertStatusAsync(HttpStatusCode.OK, response);
        var upload = await response.Content.ReadFromJsonAsync<JsonElement>();
        var name = upload.GetProperty("name").GetString()!;
        Assert.Matches($"^[0-9a-f]{{32}}{Path.GetExtension(fileName).ToLowerInvariant()}$", name);
        Assert.Equal($"/uploaded_files/{name}", upload.GetProperty("url").GetString());
        Assert.Equal(content, await File.ReadAllBytesAsync(Path.Combine(shop.UploadPath, name), TestContext.Current.CancellationToken));
        // Both web servers leave out files whose type they do not know.
        Assert.True(new FileExtensionContentTypeProvider().TryGetContentType(name, out var type));
        Assert.StartsWith("image/", type);
    }

    public static TheoryData<string, byte[]> Refused => new()
    {
        { "drawing.svg", [.. "<svg xmlns='http://www.w3.org/2000/svg'/>"u8] },
        { "text.png", [.. "just some text, long enough"u8] },
        { "page.html", Png },
        { "paper.pdf", [.. "%PDF-1.7"u8] },
        { "short.png", [0x89] },
        { "empty.png", [] },
        { "../x.png", Png },
        { "..\\x.png", Png },
        { "large.png", [.. Png, .. new byte[10 * 1024 * 1024]] }
    };

    [Theory, MemberData(nameof(Refused), DisableDiscoveryEnumeration = true)]
    public async Task Other_uploads_are_refused_with_a_text(string fileName, byte[] content)
    {
        Directory.CreateDirectory(shop.UploadPath);
        var before = Directory.GetFiles(shop.UploadPath).Length;

        var response = await UploadAsync(await OwnerAsync(), content, fileName);

        Assert.NotEmpty(await DetailAsync(response));
        Assert.Equal(before, Directory.GetFiles(shop.UploadPath).Length);
    }

    [Fact]
    public async Task An_upload_without_a_file_is_refused()
    {
        var owner = await OwnerAsync();
        using var form = new MultipartFormDataContent { { new StringContent("x"), "other" } };

        Assert.NotEmpty(await DetailAsync(await owner.PostAsync("/api/manage/uploads", form)));
    }

    [Theory]
    [InlineData("products", "hero", """{"title":"x","brandId":1,"price":1,"selectedCategories":[14],"hero":"?"}""")]
    [InlineData("products", "newMedia", """{"title":"x","brandId":1,"price":1,"selectedCategories":[14],"newMedia":["?"]}""")]
    [InlineData("shop-categories", "hero", """{"title":"x","hero":"?"}""")]
    [InlineData("blog-categories", "hero", """{"title":"x","hero":"?"}""")]
    [InlineData("blog-posts", "newMedia", """{"title":"x","description":"x","newMedia":["?"]}""")]
    [InlineData("events", "newMedia", """{"title":"x","description":"x","eventLocationId":1,"newMedia":["?"]}""")]
    [InlineData("banners", "imagePath", """{"imagePath":"?"}""")]
    [InlineData("press-releases", "mediaPath", """{"title":"x","description":"x","mediaPath":"?"}""")]
    [InlineData("media", "mediaPath", """{"mediaPath":"?"}""")]
    public async Task A_picture_has_to_be_an_uploaded_file(string section, string field, string json)
    {
        var owner = await OwnerAsync();
        var uploaded = await UploadedAsync(owner);
        var outside = Path.Combine(shop.UploadPath, "..", "outside.png");
        await File.WriteAllBytesAsync(outside, Png, TestContext.Current.CancellationToken);
        var count = (await GetAsync(owner, section)).GetProperty("totalCount").GetInt32();

        foreach (var value in new[] { "missing.png", "../outside.png", "/images/placeholder.svg", "https://example.com/a.png", "" })
            await AssertInvalidAsync(await owner.PostAsync($"/api/manage/{section}", Json(json.Replace("?", value))), field);
        Assert.Equal(count, (await GetAsync(owner, section)).GetProperty("totalCount").GetInt32());

        var created = await owner.PostAsync($"/api/manage/{section}", Json(json.Replace("?", uploaded)));
        await AssertStatusAsync(HttpStatusCode.Created, created);
        var url = created.Headers.Location!;
        // The same rule holds when changing.
        await AssertInvalidAsync(await owner.PutAsync(url, Json(json.Replace("?", "../outside.png"))), field);
        await AssertStatusAsync(HttpStatusCode.NoContent, await owner.DeleteAsync(url));
        await shop.QueryAsync(db => db.Media.Where(m => m.MediaPath == uploaded).ExecuteDeleteAsync());
        File.Delete(outside);
    }

    [Fact]
    public async Task Saving_without_new_pictures_keeps_the_existing_ones()
    {
        var owner = await OwnerAsync();
        var (hero, second) = (await UploadedAsync(owner), await UploadedAsync(owner));
        var id = await CreateAsync(owner, "products",
            new { title = "Pictured", brandId = 1, price = 1, selectedCategories = new[] { 14 }, hero, newMedia = new[] { second } });

        await AssertStatusAsync(HttpStatusCode.NoContent, await owner.PutAsJsonAsync($"/api/manage/products/{id}", new
        {
            title = "Pictured", brandId = 1, price = 2, selectedCategories = new[] { 14 }, hero = (string?)null, newMedia = Array.Empty<string>()
        }));

        var product = await GetAsync(owner, $"products/{id}");
        Assert.Equal(hero, product.GetProperty("hero").GetString());
        Assert.Equal(second, Assert.Single(product.GetProperty("media").EnumerateArray()).GetProperty("mediaPath").GetString());
        await owner.DeleteAsync($"/api/manage/products/{id}");
        await shop.QueryAsync(db => db.Media.Where(m => m.MediaPath == second).ExecuteDeleteAsync());
    }

    [Theory]
    [InlineData("products", "hero", """{"title":"Bare","brandId":1,"price":1,"selectedCategories":[14],"hero":"?"}""")]
    [InlineData("shop-categories", "hero", """{"title":"Bare","hero":"?"}""")]
    [InlineData("blog-categories", "hero", """{"title":"Bare","hero":"?"}""")]
    [InlineData("banners", "imagePath", """{"imagePath":"?"}""")]
    [InlineData("press-releases", "mediaPath", """{"title":"Bare","description":"x","mediaPath":"?"}""")]
    public async Task An_empty_text_takes_the_picture_away_and_null_keeps_it(string section, string field, string json)
    {
        var owner = await OwnerAsync();
        var picture = await UploadedAsync(owner);
        var created = await owner.PostAsync($"/api/manage/{section}", Json(json.Replace("?", picture)));
        await AssertStatusAsync(HttpStatusCode.Created, created);
        var url = created.Headers.Location!;

        await AssertStatusAsync(HttpStatusCode.NoContent, await owner.PutAsync(url, Json(json.Replace("\"?\"", "null"))));
        Assert.Equal(picture, (await owner.GetFromJsonAsync<JsonElement>(url)).GetProperty(field).GetString());

        await AssertStatusAsync(HttpStatusCode.NoContent, await owner.PutAsync(url, Json(json.Replace("?", ""))));
        Assert.Equal(JsonValueKind.Null, (await owner.GetFromJsonAsync<JsonElement>(url)).GetProperty(field).ValueKind);
        await AssertStatusAsync(HttpStatusCode.NoContent, await owner.DeleteAsync(url));
    }

    private Task<HttpClient> OwnerAsync() => shop.SignedInApiClientAsync(ShopFixture.Owner);

    private Task<int> AddAsync(Media media) => shop.QueryAsync(async db =>
    {
        db.Add(media);
        await db.SaveChangesAsync();
        return media.Id;
    });

    /// <summary>Everything in the row but the time of the last save.</summary>
    private Task<string> RowAsync(string section, int id) => shop.QueryAsync(async db =>
    {
        // A table name cannot be a parameter. It is one of the fixed names above, never a text from outside.
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = $"""SELECT (to_jsonb(t) - 'UpdatedAt')::text FROM "{Tables[section]}" t WHERE "Id" = @id""";
        var parameter = command.CreateParameter();
        (parameter.ParameterName, parameter.Value) = ("id", id);
        command.Parameters.Add(parameter);
        return (string)(await command.ExecuteScalarAsync())!;
    });

    private static Task<JsonElement> GetAsync(HttpClient owner, string url) =>
        owner.GetFromJsonAsync<JsonElement>($"/api/manage/{url}");

    private static StringContent Json(string json) => new(json, new MediaTypeHeaderValue("application/json"));

    private static async Task<int> CreateAsync(HttpClient owner, string section, object item)
    {
        var response = await owner.PostAsJsonAsync($"/api/manage/{section}", item);
        await AssertStatusAsync(HttpStatusCode.Created, response);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient owner, byte[] content, string fileName)
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(content), "file", fileName } };
        return await owner.PostAsync("/api/manage/uploads", form);
    }

    private static async Task<string> UploadedAsync(HttpClient owner) =>
        (await (await UploadAsync(owner, Png, "picture.png")).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("name").GetString()!;

    private static async Task AssertStatusAsync(HttpStatusCode expected, HttpResponseMessage response) =>
        Assert.True(expected == response.StatusCode,
            $"{response.RequestMessage!.Method} {response.RequestMessage.RequestUri!.PathAndQuery}: {response.StatusCode} " +
            await response.Content.ReadAsStringAsync());

    private static async Task<string> DetailAsync(HttpResponseMessage response)
    {
        await AssertStatusAsync(HttpStatusCode.BadRequest, response);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString()!;
    }

    private static async Task AssertInvalidAsync(HttpResponseMessage response, string field)
    {
        await AssertStatusAsync(HttpStatusCode.BadRequest, response);
        var errors = (await response.Content.ReadFromJsonAsync<JsonNode>())!["errors"]!.AsObject();
        Assert.Contains(errors, e => e.Key.Equals(field, StringComparison.OrdinalIgnoreCase));
    }
}
