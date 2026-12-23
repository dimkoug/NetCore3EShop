using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Customers;
using ShopProject.Domain.Ordering;

namespace ShopProject.IntegrationTests;

public class AdministrationTests(ShopFixture shop)
{
    public static TheoryData<string> Sections =>
    [
        "Appointments", "Banners", "BlogCategories", "BlogPosts", "Brands", "EventLocations", "Events",
        "FeatureAttributes", "Features", "Offers", "Orders", "PressReleases", "Products", "ShopCategories", "Tags"
    ];

    [Theory, MemberData(nameof(Sections))]
    public async Task Owner_can_open_every_management_page(string section)
    {
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Owner);

        foreach (var page in new[] { "", "/Create", "/Details/1", "/Edit/1", "/Delete/1" })
        {
            var response = await browser.GetAsync($"/{section}{page}");
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"/{section}{page}: {response.StatusCode}");
        }
    }

    [Fact]
    public async Task The_product_list_has_pages_and_a_search_that_include_hidden_products()
    {
        await shop.QueryAsync(async db =>
        {
            for (var i = 1; i <= 51; i++)
                db.Add(new Product(new ProductDetails($"Pagetest {i:00}", null, 1, 1, 1, 0, i % 2 == 0, false, false)));
            return await db.SaveChangesAsync();
        });
        try
        {
            var browser = await shop.SignedInBrowserAsync(ShopFixture.Owner);

            Assert.DoesNotContain("Pagetest 51", await browser.GetStringAsync("/Products"));
            var first = await browser.GetStringAsync("/Products?q=pageTEST");
            Assert.Contains("Pagetest 01", first);
            Assert.Contains("<td>Aurora One</td>", first); // its parent
            Assert.DoesNotContain("Pagetest 51", first);
            Assert.Contains("href=\"/Products?q=pageTEST&amp;pageNumber=2\"", first);
            Assert.Contains("Pagetest 51", await browser.GetStringAsync("/Products?q=pageTEST&pageNumber=2"));
        }
        finally
        {
            // They would come first in the lists that other tests look at.
            await shop.QueryAsync(db => db.Products.Where(p => p.Title.StartsWith("Pagetest")).ExecuteDeleteAsync());
        }
    }

    [Fact]
    public async Task The_order_list_has_pages_and_a_search_by_name_email_and_number()
    {
        var ids = await shop.QueryAsync(async db =>
        {
            var orders = Enumerable.Range(1, 51).Select(i => Order.Record(
                new CustomerDetails("Pageorder", $"Number{i:00}", "Street 1", null, "10431", "Athens", $"buyer{i:00}@pageorder.example", null, null, "Greece"),
                10, DateTime.UtcNow)).ToList();
            foreach (var order in orders)
            {
                db.Add(order);
                await db.SaveChangesAsync(); // one by one, so that the ids follow the names
            }
            return orders.Select(o => o.Id).ToList();
        });
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Owner);

        // The newest order comes first.
        var first = await browser.GetStringAsync("/Orders?q=pageORDER+number");
        Assert.Contains("51 orders", first);
        Assert.Contains("Pageorder Number51", first);
        Assert.DoesNotContain("Pageorder Number01", first);
        Assert.Contains("href=\"/Orders?q=pageORDER%20number&amp;pageNumber=2\"", first);
        Assert.Contains("Pageorder Number01", await browser.GetStringAsync("/Orders?q=pageORDER+number&pageNumber=2"));
        Assert.DoesNotContain("Pageorder Number01", await browser.GetStringAsync("/Orders"));

        var byEmail = await browser.GetStringAsync("/Orders?q=buyer07@pageorder");
        Assert.Contains("1 order<", byEmail);
        Assert.Contains("Pageorder Number07", byEmail);
        Assert.Contains("Pageorder Number09", await browser.GetStringAsync($"/Orders?q={ids[8]}"));
        Assert.Contains("0 orders", await browser.GetStringAsync("/Orders?q=buyer%25pageorder"));
    }

    [Fact]
    public async Task The_customer_list_has_pages_and_a_search_by_email()
    {
        await AddCustomersAsync("pagecustomer", 51);
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Owner);

        // The newest customer comes first.
        var first = await browser.GetStringAsync("/Customers?q=pageCUSTOMER");
        Assert.Contains("51 customers", first);
        Assert.Contains("pagecustomer51@", first);
        Assert.DoesNotContain("pagecustomer01@", first);
        Assert.Contains("href=\"/Customers?q=pageCUSTOMER&amp;pageNumber=2\"", first);
        Assert.Contains("pagecustomer01@", await browser.GetStringAsync("/Customers?q=pageCUSTOMER&pageNumber=2"));
        Assert.DoesNotContain("pagecustomer01@", await browser.GetStringAsync("/Customers"));
    }

    [Fact]
    public async Task Owners_can_look_up_customers_for_an_offer_by_email()
    {
        var ids = await AddCustomersAsync("lookupcustomer", 25);
        var owner = await shop.SignedInBrowserAsync(ShopFixture.Owner);

        var one = Assert.Single((await owner.GetFromJsonAsync<JsonElement>("/Customers/Options?q=lookupCUSTOMER07")).EnumerateArray());
        Assert.Equal((ids[6], "lookupcustomer07@example.com"), (one.GetProperty("id").GetInt32(), one.GetProperty("title").GetString()));
        Assert.Equal(20, (await owner.GetFromJsonAsync<JsonElement>("/Customers/Options?q=lookupcustomer")).GetArrayLength());

        var form = await owner.GetStringAsync($"/Offers/Create?CustomerIds={ids[6]}");
        Assert.Contains($"type=\"hidden\" name=\"CustomerIds\" value=\"{ids[6]}\"", form);
        Assert.Contains("lookupcustomer07@example.com", form);
        Assert.DoesNotContain("lookupcustomer08@example.com", form);
    }

    private Task<List<int>> AddCustomersAsync(string name, int count) => shop.QueryAsync(async db =>
    {
        var ids = new List<int>();
        for (var i = 1; i <= count; i++)
        {
            var user = new IdentityUser($"{name}{i:00}@example.com");
            var customer = new Customer(user.Id, user.UserName!);
            db.AddRange(user, customer);
            await db.SaveChangesAsync();
            ids.Add(customer.Id);
        }
        return ids;
    });

    [Fact]
    public async Task Forms_contain_only_the_chosen_products()
    {
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Owner);

        foreach (var url in new[] { "/Products/Create?ParentId=1", "/Offers/Create?RequiredProducts=1" })
        {
            var html = await browser.GetStringAsync(url);
            Assert.Matches("type=\"hidden\" name=\"(ParentId|RequiredProducts)\" value=\"1\"", html);
            Assert.Contains("Aurora One", html);
            Assert.DoesNotContain("Helios Lite", html);
        }
    }

    [Fact]
    public async Task Owners_can_look_up_products_for_a_form_by_title()
    {
        await shop.QueryAsync(async db =>
        {
            for (var i = 1; i <= 25; i++) db.Add(new Product(new ProductDetails($"Lookup {i:00}", null, 1, 1, null, 0, false, false, false)));
            return await db.SaveChangesAsync();
        });
        var owner = await shop.SignedInBrowserAsync(ShopFixture.Owner);

        var one = await owner.GetFromJsonAsync<JsonElement>("/Products/Options?q=lookUP+07");
        Assert.Equal("Lookup 07", Assert.Single(one.EnumerateArray()).GetProperty("title").GetString());
        Assert.True(one[0].GetProperty("id").GetInt32() > 0);
        Assert.Equal(20, (await owner.GetFromJsonAsync<JsonElement>("/Products/Options?q=lookup")).GetArrayLength());

        // Hidden products are nobody else's business.
        var client = await shop.SignedInBrowserAsync(ShopFixture.Client);
        Assert.DoesNotContain("Lookup", await client.GetStringAsync("/Products/Options?q=lookup"));
    }

    [Theory, MemberData(nameof(Sections))]
    public async Task Owner_can_save_an_unchanged_edit_form(string section)
    {
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Owner);
        var html = await browser.GetStringAsync($"/{section}/Edit/1");

        var response = await browser.PostAsync($"/{section}/Edit/1", new FormUrlEncodedContent(HtmlForm.Fields(html)));

        // Success redirects to the list; a rejected form is shown again under the same address.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.EndsWith($"/{section}", response.RequestMessage!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Saving_a_product_keeps_everything_the_form_does_not_show()
    {
        var id = await shop.QueryAsync(db => db.Products.Where(p => p.Title == "Pelagos Organic Tee").Select(p => p.Id).SingleAsync());
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Owner);
        var before = await Load();

        var fields = HtmlForm.Fields(await browser.GetStringAsync($"/Products/Edit/{id}"));
        await browser.PostAsync($"/Products/Edit/{id}", new FormUrlEncodedContent(fields));

        var after = await Load();
        Assert.True(after.UpdatedAt >= before.UpdatedAt);
        Assert.Equal(
            (before.Title, before.Price, before.Order, before.Featured, before.CreatedAt, before.Categories.Count, before.Tags.Count, before.Attributes.Count),
            (after.Title, after.Price, after.Order, after.Featured, after.CreatedAt, after.Categories.Count, after.Tags.Count, after.Attributes.Count));

        Task<Domain.Catalog.Product> Load() => shop.QueryAsync(db => db.Products.AsNoTracking()
            .Include(p => p.Categories).Include(p => p.Tags).Include(p => p.Attributes).SingleAsync(p => p.Id == id));
    }

    [Theory]
    [InlineData("/Cms")]
    [InlineData("/Orders")]
    [InlineData("/Orders/Details/1")]
    [InlineData("/Customers")]
    [InlineData("/Customers/Options?q=a")]
    [InlineData("/Products/Create")]
    [InlineData("/Products/Edit/1")]
    public async Task Clients_are_kept_out_of_management(string url)
    {
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Client);

        var response = await browser.GetAsync(url);

        Assert.StartsWith("/Identity/Account/AccessDenied", response.RequestMessage!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Clients_cannot_delete_by_posting_directly()
    {
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Client);

        await browser.SubmitAsync("/Tags/Delete/1", [], formPage: "/Checkout/Create");

        Assert.True(await shop.QueryAsync(db => db.Tags.AnyAsync(t => t.Id == 1)));
    }

    [Fact]
    public async Task Registering_always_creates_a_client()
    {
        var email = $"{Guid.NewGuid():N}@example.com";

        await shop.Browser().SubmitAsync("/Identity/Account/Register?profiletype=1", new()
        {
            ["Input.Email"] = email, ["Input.Password"] = ShopFixture.Password,
            ["Input.ConfirmPassword"] = ShopFixture.Password, ["Input.ProfileType"] = "1"
        });

        await using var scope = shop.Mvc.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = await users.FindByEmailAsync(email);
        Assert.NotNull(user);
        Assert.Equal(["Client"], await users.GetRolesAsync(user));
    }

    [Fact]
    public async Task A_brand_with_products_cannot_be_deleted()
    {
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Owner);

        var response = await browser.SubmitAsync("/Brands/Delete/1", []);

        Assert.Contains("still used by", await response.Content.ReadAsStringAsync());
        Assert.True(await shop.QueryAsync(db => db.Brands.AnyAsync(b => b.Id == 1)));
    }

    [Fact]
    public async Task An_unused_tag_can_be_created_and_deleted()
    {
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Owner);
        await browser.SubmitAsync("/Tags/Create", new() { ["Title"] = "Temporary" });
        var id = await shop.QueryAsync(db => db.Tags.Where(t => t.Title == "Temporary").Select(t => t.Id).SingleAsync());

        await browser.SubmitAsync($"/Tags/Delete/{id}", []);

        Assert.False(await shop.QueryAsync(db => db.Tags.AnyAsync(t => t.Id == id)));
    }

    [Fact]
    public async Task An_attribute_can_be_added_to_and_removed_from_a_product()
    {
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Owner);
        var (product, red) = await shop.QueryAsync(async db => (
            await db.Products.Where(p => p.Title == "Pelagos Runner").Select(p => p.Id).SingleAsync(),
            await db.FeatureAttributes.Where(a => a.Title == "Red").Select(a => a.Id).SingleAsync()));

        await browser.SubmitAsync($"/Products/AddProductAttribute?productId={product}", new()
        {
            ["ProductId"] = $"{product}", ["FeatureAttributeId"] = $"{red}"
        });
        Assert.True(await HasRed());

        await browser.SubmitAsync($"/Products/DeleteAttribute?productId={product}&featureAttributeId={red}", []);
        Assert.False(await HasRed());

        Task<bool> HasRed() =>
            shop.QueryAsync(db => db.Products.AnyAsync(p => p.Id == product && p.Attributes.Any(a => a.Id == red)));
    }

    [Theory]
    [InlineData("../../evil.png", true)]
    [InlineData("page.html", false)]
    [InlineData("image.svg", false)]
    public async Task Uploads_get_a_new_name_and_only_safe_types_are_kept(string fileName, bool accepted)
    {
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Owner);
        var title = $"Upload {fileName}";
        using var form = new MultipartFormDataContent
        {
            { new StringContent(await browser.TokenAsync("/PressReleases/Create")), "__RequestVerificationToken" },
            { new StringContent(title), "Title" },
            { new StringContent("text"), "Description" },
            { new ByteArrayContent([1, 2, 3]), "file", fileName }
        };

        await browser.PostAsync("/PressReleases/Create", form);

        var stored = await shop.QueryAsync(db => db.PressReleases.SingleOrDefaultAsync(p => p.Title == title));
        Assert.Equal(accepted, stored is not null);
        if (!accepted) return;
        Assert.Matches("^[0-9a-f]{32}\\.png$", stored!.MediaPath!);
        Assert.True(File.Exists(Path.Combine(shop.UploadPath, stored.MediaPath!)));
    }
}
