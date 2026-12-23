using System.Data.Common;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;
using ShopProject.Domain.Content;
using ShopProject.Domain.Customers;
using ShopProject.Domain.Promotions;

namespace ShopProject.IntegrationTests;

/// <summary>
/// Guards against N+1 queries: a request may not need more queries when the shop holds more data.
/// </summary>
public class QueryCountTests(ShopFixture shop, ITestOutputHelper output)
{
    [Fact]
    public async Task Requests_need_the_same_number_of_queries_however_much_data_there_is()
    {
        var counter = new QueryCounter();
        await using var api = shop.Api.WithWebHostBuilder(web =>
            web.ConfigureTestServices(services => services.AddSingleton<IInterceptor>(counter)));
        var visitor = api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var owner = api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var login = await owner.PostAsJsonAsync("/api/auth/login", new { email = ShopFixture.Owner, password = ShopFixture.Password });
        owner.DefaultRequestHeaders.Authorization = new("Bearer",
            (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString());
        var cart = await ShopApiTests.NewCartAsync(visitor);
        await visitor.PostAsJsonAsync($"{cart}/items", new { productId = 1 });

        (HttpClient Client, string Url)[] requests =
        [
            .. new[] { "products", "products?q=a", "products?categoryId=3", "products?sort=priceUp&brand=1", "brands", "brands?categoryId=3", "products/1", "categories", "filters", "filters?categoryId=3" }
                .Select(url => (visitor, $"/api/{url}")),
            (visitor, cart), (owner, "/api/account"),
            .. new[] { "customers", "customers/options?q=query", "products/options?q=query", "shop-categories/options", "shop-categories/tree", "offers/templates" }
                .Select(url => (owner, $"/api/manage/{url}")),
            // The demo shop has no media of its own.
            .. ManageApiTests.Sections.Select(s => s.Data).Where(s => s != "media")
                .SelectMany(s => new[] { $"/api/manage/{s}", $"/api/manage/{s}/1" }).Select(url => (owner, url))
        ];

        try
        {
            // Some data first: a list without any products skips whole queries.
            await AddDataAsync("first");
            var before = await MeasureAsync();
            await AddDataAsync("second");
            var after = await MeasureAsync();

            foreach (var (url, count) in before) output.WriteLine($"{count,3} -> {after[url],3}  {url}");
            Assert.InRange(before["/api/products"], 1, 6);
            Assert.InRange(before["/api/manage/products/1"], 1, 12);
            Assert.Empty(before.Where(p => after[p.Key] > p.Value).Select(p => $"{p.Key}: {p.Value} -> {after[p.Key]}"));
        }
        finally
        {
            await shop.QueryAsync(async db =>
            {
                await db.Offers.Where(o => o.Title.StartsWith("Query count")).ExecuteDeleteAsync();
                await db.Products.Where(p => p.Title.StartsWith("Query count")).ExecuteDeleteAsync();
                await db.BlogPosts.Where(p => p.Title.StartsWith("Query count")).ExecuteDeleteAsync();
                await db.Tags.Where(t => t.Title.StartsWith("Query count")).ExecuteDeleteAsync();
                await db.ShopCategories.Where(c => c.Title.StartsWith("Query count")).ExecuteDeleteAsync();
                return await db.Users.Where(u => u.UserName!.StartsWith("query-count")).ExecuteDeleteAsync();
            });
        }

        async Task<Dictionary<string, int>> MeasureAsync()
        {
            var counts = new Dictionary<string, int>();
            foreach (var (client, url) in requests)
            {
                counter.Count = 0;
                var response = await client.GetAsync(url);
                Assert.True(response.IsSuccessStatusCode, $"{url}: {response.StatusCode}");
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
    public async Task The_front_page_of_the_api_needs_the_same_number_of_queries_however_much_there_is()
    {
        var counter = new QueryCounter();
        await using var api = shop.Api.WithWebHostBuilder(web =>
            web.ConfigureTestServices(services => services.AddSingleton<IInterceptor>(counter)));
        var visitor = api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        List<Entity> added = [];

        try
        {
            await AddDataAsync("first");
            var before = await MeasureAsync();
            await AddDataAsync("second");
            var after = await MeasureAsync();

            output.WriteLine($"{before.Queries} -> {after.Queries}");
            Assert.Equal(before.Departments + 10, after.Departments);
            Assert.InRange(before.Queries, 1, 12);
            Assert.Equal(before.Queries, after.Queries);
        }
        finally
        {
            // Offers and departments of the other tests stay as they were. Categories go from the lowest up.
            await shop.QueryAsync(async db =>
            {
                foreach (var kind in added.GroupBy(e => e.GetType()).OrderBy(g => g.Key == typeof(ShopCategory)))
                    foreach (var item in kind.Reverse())
                    {
                        db.Remove((await db.FindAsync(kind.Key, item.Id))!);
                        await db.SaveChangesAsync();
                    }
                return 0;
            });
        }

        async Task<(int Queries, int Departments)> MeasureAsync()
        {
            counter.Count = 0;
            var home = await visitor.GetFromJsonAsync<JsonElement>("/api/home");
            return (counter.Count, home.GetProperty("departments").GetArrayLength());
        }

        async Task AddDataAsync(string round) => await shop.QueryAsync(async db =>
        {
            for (var i = 0; i < 10; i++)
            {
                var top = new ShopCategory { Title = $"Front page {round} {i}", Published = true, Order = 900 };
                var category = new ShopCategory { Title = $"Front page {round} {i} below", Parent = top, Published = true };
                var brand = new Brand { Title = $"Front page {round} {i}" };
                var tag = new Tag { Title = $"Front page {round} {i}" };
                db.AddRange(top, category, brand, tag);
                await db.SaveChangesAsync();
                var product = new Product(new ProductDetails($"Front page {round} {i}", null, brand.Id, 10, null, 900, true, false, true));
                product.ReplaceCategories([category]);
                product.ReplaceTags([tag]);
                db.Add(product);
                await db.SaveChangesAsync();
                var offer = new Offer(new OfferDetails($"Front page {round} {i}", "-", DateTime.MinValue, DateTime.MaxValue, true, false,
                    new OfferRule { Type = OfferType.ItemDiscount, Value = 1, Rewarded = new()
                    {
                        Categories = [top.Id], Products = [product.Id], Brands = [brand.Id], Tags = [tag.Id]
                    } }));
                var prices = new Offer(new OfferDetails($"Front page prices {round} {i}", "-", DateTime.MinValue, DateTime.MaxValue, true, false,
                    new OfferRule { Type = OfferType.SpecialPrices }));
                prices.SetPrice(product.Id, 9);
                db.AddRange(offer, prices);
                await db.SaveChangesAsync();
                added.AddRange([top, category, product, offer, prices, brand, tag]);
            }
            return 0;
        });
    }

    [Fact]
    public async Task Content_pages_of_the_api_need_the_same_number_of_queries_however_much_there_is()
    {
        var counter = new QueryCounter();
        await using var api = shop.Api.WithWebHostBuilder(web =>
            web.ConfigureTestServices(services => services.AddSingleton<IInterceptor>(counter)));
        var visitor = api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        List<Entity> added = [];

        try
        {
            await AddDataAsync(1);
            var before = await MeasureAsync();
            await AddDataAsync(8);
            var after = await MeasureAsync();

            foreach (var (url, count) in before) output.WriteLine($"{count,3} -> {after[url],3}  {url}");
            Assert.All(before.Values, count => Assert.InRange(count, 1, 3));
            Assert.Equal(before, after);
        }
        finally
        {
            await shop.QueryAsync(async db =>
            {
                foreach (var item in Enumerable.Reverse(added)) db.Remove((await db.FindAsync(item.GetType(), item.Id))!);
                return await db.SaveChangesAsync();
            });
        }

        async Task<Dictionary<string, int>> MeasureAsync()
        {
            var counts = new Dictionary<string, int>();
            foreach (var url in new[] { "blog", $"blog?categoryId={added[0].Id}", "blog/categories", "events", "press-releases", "offers", "banners?location=TOP" })
            {
                counter.Count = 0;
                (await visitor.GetAsync($"/api/{url}")).EnsureSuccessStatusCode();
                counts[url] = counter.Count;
            }
            return counts;
        }

        async Task AddDataAsync(int count) => await shop.QueryAsync(async db =>
        {
            for (var i = 0; i < count; i++)
            {
                var category = new BlogCategory { Title = "Content count", Published = true };
                var media = new Media { MediaPath = "count.png" };
                var post = new BlogPost { Title = "Content count", Description = "-", Published = true };
                post.Categories.Add(category);
                post.Media.Add(media);
                var item = new Event { Title = "Content count", Description = "-", EventLocationId = 1, Published = true };
                item.Media.Add(media);
                var release = new PressRelease { Title = "Content count", Description = "-", MediaPath = "count.png", Published = true };
                var banner = new Banner { Location = LocationType.TOP, Code = "Content count", Published = true };
                db.AddRange(category, media, post, item, release, banner);
                added.AddRange([category, media, post, item, release, banner]);
            }
            return await db.SaveChangesAsync();
        });
    }

    /// <summary>Whether the token still counts is looked up for every request, so it may not cost more.</summary>
    [Fact]
    public async Task A_token_costs_the_api_one_query_and_no_token_none()
    {
        var counter = new QueryCounter();
        await using var api = shop.Api.WithWebHostBuilder(web =>
            web.ConfigureTestServices(services => services.AddSingleton<IInterceptor>(counter)));
        var client = api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email = ShopFixture.Client, password = ShopFixture.Password });
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();

        Assert.Equal(0, await CountAsync()); // handing out an id needs no database
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        Assert.Equal(1, await CountAsync());

        async Task<int> CountAsync()
        {
            counter.Count = 0;
            (await client.PostAsync("/api/carts", null)).EnsureSuccessStatusCode();
            return counter.Count;
        }
    }

    private sealed class QueryCounter : DbCommandInterceptor
    {
        public int Count;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (!command.CommandText.Contains("OutgoingEmails")) Interlocked.Increment(ref Count); // the mail worker, not the page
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
