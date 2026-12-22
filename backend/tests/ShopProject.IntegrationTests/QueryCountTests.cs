using System.Data.Common;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Content;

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
            .. AdministrationTests.Sections.SelectMany(s =>
                new[] { "", "/Create", "/Edit/1" }.Select(p => (browser, $"/{s.Data}{p}")))
        ];

        var before = await MeasureAsync();
        await AddDataAsync();
        var after = await MeasureAsync();

        foreach (var (url, count) in before) output.WriteLine($"{count,3} -> {after[url],3}  {url}");
        Assert.InRange(before["/"], 1, 8);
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

        async Task AddDataAsync()
        {
            await shop.QueryAsync(async db =>
            {
                var brand = await db.Brands.FindAsync(1);
                var category = await db.ShopCategories.FindAsync(3);
                var attribute = await db.FeatureAttributes.FindAsync(1);
                for (var i = 0; i < 10; i++)
                {
                    var tag = new Tag { Title = $"Query count {i}" };
                    var product = new Product(new ProductDetails($"Query count {i}", null, brand!.Id, 1, 1, 900 + i, true, false, false));
                    product.ReplaceCategories([category!, new ShopCategory { Title = $"Query count {i}", ParentId = 3 }]);
                    product.ReplaceTags([tag]);
                    product.AddAttribute(attribute!);
                    var post = new BlogPost { Title = $"Query count {i}", Description = "-" };
                    post.Tags.Add(tag);
                    db.AddRange(product, post);
                }
                return await db.SaveChangesAsync();
            });
        }
    }

    private sealed class QueryCounter : DbCommandInterceptor
    {
        public int Count;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Count);
            return ValueTask.FromResult(result);
        }

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
        {
            Interlocked.Increment(ref Count);
            return result;
        }
    }
}
