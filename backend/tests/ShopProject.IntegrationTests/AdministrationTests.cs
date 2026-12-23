using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Customers;
using ShopProject.Domain.Ordering;

namespace ShopProject.IntegrationTests;

/// <summary>The long lists of the owner: pages, search and what is in them.</summary>
public class AdministrationTests(ShopFixture shop)
{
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
            Assert.DoesNotContain("Pagetest 51", (await ListAsync("products")).Titles);
            var (total, first) = await ListAsync("products?q=pageTEST");
            Assert.Equal((51, 50), (total, first.Count));
            Assert.Equal("Pagetest 01", first[0]);
            Assert.Equal(["Pagetest 51"], (await ListAsync("products?q=pageTEST&page=2")).Titles);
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

        // The newest order comes first.
        var (total, first) = await ListAsync("orders?q=pageORDER+number", "lastName");
        Assert.Equal((51, "Number51"), (total, first[0]));
        Assert.DoesNotContain("Number01", first);
        Assert.Equal(["Number01"], (await ListAsync("orders?q=pageORDER+number&page=2", "lastName")).Titles);
        Assert.DoesNotContain("Number01", (await ListAsync("orders", "lastName")).Titles);

        Assert.Equal(["Number07"], (await ListAsync("orders?q=buyer07@pageorder", "lastName")).Titles);
        Assert.Contains("Number09", (await ListAsync($"orders?q={ids[8]}", "lastName")).Titles);
        Assert.Equal(0, (await ListAsync("orders?q=buyer%25pageorder", "lastName")).Total);
    }

    [Fact]
    public async Task The_customer_list_has_pages_and_a_search_by_email()
    {
        await AddCustomersAsync("pagecustomer", 51);

        // The newest customer comes first.
        var (total, first) = await ListAsync("customers?q=pageCUSTOMER", "email");
        Assert.Equal((51, "pagecustomer51@example.com"), (total, first[0]));
        Assert.DoesNotContain("pagecustomer01@example.com", first);
        Assert.Equal(["pagecustomer01@example.com"], (await ListAsync("customers?q=pageCUSTOMER&page=2", "email")).Titles);
        Assert.DoesNotContain("pagecustomer01@example.com", (await ListAsync("customers", "email")).Titles);
    }

    [Fact]
    public async Task Customers_are_looked_up_for_an_offer_twenty_at_a_time()
    {
        var ids = await AddCustomersAsync("lookupcustomer", 25);
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);

        var one = Assert.Single((await owner.GetFromJsonAsync<JsonElement>("/api/manage/customers/options?q=lookupCUSTOMER07")).EnumerateArray());
        Assert.Equal((ids[6], "lookupcustomer07@example.com"), (one.GetProperty("id").GetInt32(), one.GetProperty("title").GetString()));
        Assert.Equal(20, (await owner.GetFromJsonAsync<JsonElement>("/api/manage/customers/options?q=lookupcustomer")).GetArrayLength());
    }

    private async Task<(int Total, List<string> Titles)> ListAsync(string address, string field = "title")
    {
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        var list = await owner.GetFromJsonAsync<JsonElement>($"/api/manage/{address}");
        return (list.GetProperty("totalCount").GetInt32(),
            [.. list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty(field).GetString()!)]);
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
}
