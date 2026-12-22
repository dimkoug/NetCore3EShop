using System.Collections.Concurrent;
using System.Data.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Content;
using ShopProject.Domain.Customers;
using ShopProject.Domain.Promotions;

namespace ShopProject.IntegrationTests;

/// <summary>
/// Guards against N+1 queries: a page may not need more queries when the shop holds more data.
/// </summary>
public class QueryCountTests(ShopFixture shop, ITestOutputHelper output)
{
    [Fact]
    public async Task Pages_need_the_same_number_of_queries_however_much_data_there_is()
    {
        var counter = new QueryCounter();
        await using var mvc = shop.Mvc.WithWebHostBuilder(web =>
            web.ConfigureTestServices(services => services.AddSingleton<IInterceptor>(counter)));
        var browser = mvc.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        await browser.SubmitAsync("/Identity/Account/Login", new()
        {
            ["Input.Email"] = ShopFixture.Owner, ["Input.Password"] = ShopFixture.Password
        });
        var visitor = mvc.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        await visitor.GetAsync("/ShoppingCart/AddToShoppingCart?productId=1");

        (HttpClient Client, string Url)[] pages =
        [
            (visitor, "/"), (visitor, "/?q=a"), (visitor, "/ShoppingCart"), (visitor, "/Products/Details/1"),
            (visitor, "/ShopCategories/Details/3"), (visitor, "/Brands/Details/1"),
            (browser, "/Customers"), (browser, "/Benefits"),
            .. AdministrationTests.Sections.SelectMany(s =>
                new[] { "", "/Create", "/Edit/1" }.Select(p => (browser, $"/{s.Data}{p}")))
        ];

        // Some data first: a page without any products skips whole queries.
        await AddDataAsync("first");
        var before = await MeasureAsync();
        await AddDataAsync("second");
        var after = await MeasureAsync();

        foreach (var (url, count) in before) output.WriteLine($"{count,3} -> {after[url],3}  {url}");
        Assert.InRange(before["/"], 1, 9);
        Assert.InRange(before["/Products/Create"], 1, 4);
        Assert.InRange(before["/Products/Edit/1"], 1, 12);
        Assert.Empty(before.Where(p => after[p.Key] > p.Value).Select(p => $"{p.Key}: {p.Value} -> {after[p.Key]}"));

        async Task<Dictionary<string, int>> MeasureAsync()
        {
            var counts = new Dictionary<string, int>();
            foreach (var (client, url) in pages)
            {
                counter.Count = 0;
                (await client.GetAsync(url)).EnsureSuccessStatusCode();
                counts[url] = counter.Count;
            }
            return counts;
        }

        async Task AddDataAsync(string round)
        {
            await shop.QueryAsync(async db =>
            {
                var brand = await db.Brands.FindAsync(1);
                var category = await db.ShopCategories.FindAsync(14);
                var attribute = await db.FeatureAttributes.FindAsync(1);
                for (var i = 0; i < 10; i++)
                {
                    var tag = new Tag { Title = $"Query count {round} {i}" };
                    var product = new Product(new ProductDetails($"Query count {round} {i}", null, brand!.Id, 1, 1, 900 + i, true, false, false));
                    product.ReplaceCategories([category!, new ShopCategory { Title = $"Query count {round} {i}", ParentId = 3 }]);
                    product.ReplaceTags([tag]);
                    product.AddAttribute(attribute!);
                    var post = new BlogPost { Title = $"Query count {round} {i}", Description = "-" };
                    post.Tags.Add(tag);
                    // Active, but nobody has a voucher for it, so prices stay the same for the other tests.
                    var offer = new Offer(new OfferDetails($"Query count {round} {i}", "-", DateTime.MinValue, DateTime.MaxValue, true, false,
                        new OfferRule { Type = OfferType.ItemDiscount, Value = 1, Rewarded = new() { Categories = [3] }, Activation = OfferActivation.Voucher }));
                    var user = new IdentityUser($"query-count-{round}-{i}@example.com");
                    db.AddRange(product, post, offer, user, new Customer(user.Id, user.UserName!));
                }
                return await db.SaveChangesAsync();
            });
        }
    }

    [Fact]
    public async Task The_empty_public_product_page_does_not_load_the_products()
    {
        var counter = new QueryCounter();
        await using var mvc = shop.Mvc.WithWebHostBuilder(web =>
            web.ConfigureTestServices(services => services.AddSingleton<IInterceptor>(counter)));

        (await mvc.CreateClient().GetAsync("/Products")).EnsureSuccessStatusCode();

        Assert.DoesNotContain(counter.Commands, sql => sql.Contains("FROM \"Products\""));
    }

    private sealed class QueryCounter : DbCommandInterceptor
    {
        public int Count;
        public readonly ConcurrentBag<string> Commands = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (!command.CommandText.Contains("OutgoingEmails")) Interlocked.Increment(ref Count); // the mail worker, not the page
            Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
        {
            if (!command.CommandText.Contains("OutgoingEmails")) Interlocked.Increment(ref Count); // the mail worker, not the page
            return result;
        }
    }
}
