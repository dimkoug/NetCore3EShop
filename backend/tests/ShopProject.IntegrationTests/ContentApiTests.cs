using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ShopProject.Application.Common;
using ShopProject.Domain.Common;
using ShopProject.Domain.Content;
using ShopProject.Domain.Promotions;

namespace ShopProject.IntegrationTests;

/// <summary>Blog, events, press releases, offers and banners as visitors see them.</summary>
public class ContentApiTests(ShopFixture shop) : IAsyncLifetime
{
    private readonly List<Entity> _added = [];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <summary>The other tests expect only the content of the demo shop.</summary>
    public async ValueTask DisposeAsync() => await shop.QueryAsync(async db =>
    {
        foreach (var item in Enumerable.Reverse(_added))
        {
            db.Remove((await db.FindAsync(item.GetType(), item.Id))!);
            await db.SaveChangesAsync();
        }
        return 0;
    });

    [Theory, InlineData("blog"), InlineData("events"), InlineData("press-releases")]
    public async Task Hidden_and_deleted_content_is_in_no_list_and_has_no_page(string kind)
    {
        var seen = await AddAsync(New(kind, "Content seen"));
        var draft = await AddAsync(New(kind, "Content draft", published: false));
        var deleted = await AddAsync(New(kind, "Content deleted", deleted: true));

        var titles = await TitlesAsync($"/api/{kind}");

        Assert.Contains("Content seen", titles);
        Assert.DoesNotContain("Content draft", titles);
        Assert.DoesNotContain("Content deleted", titles);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync($"/api/{kind}/{seen.Id}"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync($"/api/{kind}/{draft.Id}"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync($"/api/{kind}/{deleted.Id}"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync($"/api/{kind}/999999"));
    }

    [Theory, InlineData("blog"), InlineData("press-releases")]
    public async Task The_newest_come_first_twelve_on_a_page(string kind)
    {
        for (var i = 1; i <= 13; i++) await AddAsync(New(kind, $"Content {i}"));

        var first = await GetAsync($"/api/{kind}");
        var second = await GetAsync($"/api/{kind}?page=2");

        Assert.Equal(Enumerable.Range(2, 12).Reverse().Select(i => $"Content {i}"), Titles(first));
        Assert.Equal("Content 1", Titles(second)[0]);
        Assert.True(first.GetProperty("totalCount").GetInt32() >= 13);
        Assert.Equal(2, first.GetProperty("totalPages").GetInt32());
        Assert.Empty(Titles(await GetAsync($"/api/{kind}?page=2147483647")));
        Assert.Equal(1, (await GetAsync($"/api/{kind}?page=-1")).GetProperty("page").GetInt32());
    }

    [Fact]
    public async Task A_list_has_the_beginning_of_a_text_and_the_page_all_of_it()
    {
        // The emoji lies across the limit, and half of one would not be a character.
        var text = "<b>Bold</b> " + new string('x', 227) + "😀" + new string('y', 300);
        var post = await AddAsync(new BlogPost { Title = "Content long", Description = text, Published = true });
        var shortOne = await AddAsync(new BlogPost { Title = "Content short", Description = "All of it.", Published = true });

        var items = (await GetAsync("/api/blog")).GetProperty("items").EnumerateArray().ToList();

        var excerpt = items.Single(i => i.GetProperty("id").GetInt32() == post.Id).GetProperty("excerpt").GetString()!;
        Assert.StartsWith("<b>Bold</b>", excerpt);
        Assert.EndsWith("…", excerpt);
        Assert.InRange(excerpt.Length, 10, 241);
        Assert.DoesNotContain('\uFFFD', excerpt);
        Assert.Equal("All of it.", items.Single(i => i.GetProperty("id").GetInt32() == shortOne.Id).GetProperty("excerpt").GetString());
        Assert.Equal(text, (await GetAsync($"/api/blog/{post.Id}")).GetProperty("text").GetString());
    }

    [Fact]
    public async Task Pictures_have_addresses_and_other_or_deleted_files_are_left_out()
    {
        var post = new BlogPost { Title = "Content pictures", Description = "-", Published = true };
        post.Media.AddRange([
            new Media { MediaPath = "price-list.pdf" }, new Media { MediaPath = "gone.png", Deleted = true },
            new Media { MediaPath = "first.png" }, new Media { MediaPath = "second.JPG" }]);
        await AddAsync(post);
        _added.InsertRange(0, post.Media);

        var item = (await GetAsync("/api/blog")).GetProperty("items")[0];
        var page = await GetAsync($"/api/blog/{post.Id}");

        Assert.Equal("/uploaded_files/first.png", item.GetProperty("picture").GetString());
        Assert.Equal(["/uploaded_files/first.png", "/uploaded_files/second.JPG"],
            page.GetProperty("pictures").EnumerateArray().Select(p => p.GetString()));
    }

    [Fact]
    public async Task A_blog_category_includes_those_below_it()
    {
        var top = await AddAsync(new BlogCategory { Title = "Content top", Published = true });
        var below = await AddAsync(new BlogCategory { Title = "Content below", ParentId = top.Id, Published = true });
        var other = await AddAsync(new BlogCategory { Title = "Content other", Published = true });
        foreach (var category in new[] { top, below, other })
        {
            await shop.QueryAsync(async db =>
            {
                var post = new BlogPost { Title = $"In {category.Title}", Description = "-", Published = true };
                post.Categories.Add((await db.BlogCategories.FindAsync(category.Id))!);
                db.Add(post);
                await db.SaveChangesAsync();
                _added.Add(post);
                return 0;
            });
        }

        Assert.Equal(["In Content below", "In Content top"], await TitlesAsync($"/api/blog?categoryId={top.Id}"));
        Assert.Equal(["In Content below"], await TitlesAsync($"/api/blog?categoryId={below.Id}"));
    }

    [Fact]
    public async Task Hidden_blog_categories_and_those_below_them_do_not_exist_for_visitors()
    {
        var hidden = await AddAsync(new BlogCategory { Title = "Content hidden" });
        var below = await AddAsync(new BlogCategory { Title = "Content below hidden", ParentId = hidden.Id, Published = true });
        var seen = await AddAsync(new BlogCategory { Title = "Content seen", Published = true, Order = -1 });

        var categories = (await GetAsync("/api/blog/categories")).EnumerateArray().Select(Title).ToList();

        Assert.Equal("Content seen", categories[0]);
        // Each directly before those below it.
        Assert.Equal(categories.IndexOf("Guides") + 1, categories.IndexOf("Coffee guides"));
        Assert.DoesNotContain("Content hidden", categories);
        Assert.DoesNotContain("Content below hidden", categories);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync($"/api/blog?categoryId={seen.Id}"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync($"/api/blog?categoryId={hidden.Id}"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync($"/api/blog?categoryId={below.Id}"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync("/api/blog?categoryId=999999"));
    }

    [Fact]
    public async Task Events_that_are_not_over_come_first_the_next_one_at_the_top()
    {
        var now = Now();
        await AddAsync(Event("Content over long ago", now.AddDays(-9), now.AddDays(-8)));
        await AddAsync(Event("Content over", now.AddHours(-3), now.AddMinutes(-10)));
        await AddAsync(Event("Content next", now.AddHours(1), now.AddHours(2)));
        await AddAsync(Event("Content running", now.AddDays(-1), now.AddMinutes(10)));

        var events = (await GetAsync("/api/events")).GetProperty("items").EnumerateArray()
            .Where(e => Title(e).StartsWith("Content ")).ToList();

        Assert.Equal(["Content running", "Content next", "Content over", "Content over long ago"], events.Select(Title));
        Assert.Equal([false, false, true, true], events.Select(e => e.GetProperty("over").GetBoolean()));
    }

    [Fact]
    public async Task An_event_has_its_times_as_typed_and_its_place_unless_that_is_hidden()
    {
        var hall = await AddAsync(new EventLocation { Title = "Content hall", Published = true });
        var secret = await AddAsync(new EventLocation { Title = "Content secret" });
        var start = new DateTime(2030, 5, 1, 18, 30, 0);
        var open = await AddAsync(Event("Content open", start, start.AddHours(2), hall.Id));
        var closed = await AddAsync(Event("Content closed", start, start.AddHours(2), secret.Id));

        var page = await GetAsync($"/api/events/{open.Id}");

        Assert.Equal("2030-05-01T18:30:00", page.GetProperty("start").GetString());
        Assert.Equal("2030-05-01T20:30:00", page.GetProperty("end").GetString());
        Assert.Equal("Content hall", page.GetProperty("location").GetString());
        Assert.Equal(JsonValueKind.Null, (await GetAsync($"/api/events/{closed.Id}")).GetProperty("location").ValueKind);
    }

    [Fact]
    public async Task Only_offers_that_everyone_can_use_now_are_shown_and_never_a_code()
    {
        var now = Now();
        await AddOfferAsync("Content for everyone");
        await AddOfferAsync("Content with points", new() { Activation = OfferActivation.Points, PointsCost = 10 });
        await AddOfferAsync("Content coupon", new() { Activation = OfferActivation.CouponCode }, code: "CONTENTSECRET");
        await AddOfferAsync("Content voucher", new() { Activation = OfferActivation.Voucher });
        await AddOfferAsync("Content group", new() { Audience = OfferAudience.CustomerGroup, Group = "Contentgold" });
        await AddOfferAsync("Content first order", new() { Audience = OfferAudience.FirstOrder });
        await AddOfferAsync("Content later", start: now.AddDays(1));
        await AddOfferAsync("Content past", end: now.AddDays(-1));
        await AddOfferAsync("Content draft", published: false);

        var response = await shop.ApiClient().GetStringAsync("/api/offers", TestContext.Current.CancellationToken);
        var offers = JsonDocument.Parse(response).RootElement.EnumerateArray().ToList();

        Assert.Equal(["Content for everyone", "Content with points"], offers.Select(Title).Where(t => t.StartsWith("Content ")).Order());
        Assert.Contains("Tech weeks", offers.Select(Title));
        Assert.DoesNotContain("CONTENTSECRET", response);
        Assert.DoesNotContain("WELCOME10", response);
        Assert.DoesNotContain("Contentgold", response);
        // Whatever an offer gets later stays inside until somebody decides to show it.
        Assert.Equal(["description", "end", "id", "title"], offers[0].EnumerateObject().Select(p => p.Name).Order());
    }

    [Fact]
    public async Task Banners_are_those_of_one_place_in_their_order_without_dangerous_links()
    {
        await AddAsync(new Banner { Location = LocationType.BOTTOM, Order = 2, Code = "Second", Url = "javascript:alert(1)", Published = true });
        await AddAsync(new Banner { Location = LocationType.BOTTOM, Order = 1, Code = "First", Url = "/products", ImagePath = "banner.png", Published = true });
        await AddAsync(new Banner { Location = LocationType.BOTTOM, Order = 3, Code = "Third", Url = "https://example.com/a", Published = true });
        await AddAsync(new Banner { Location = LocationType.BOTTOM, Order = 4, Code = "Fourth", Url = "/\t/example.com", Published = true });
        await AddAsync(new Banner { Location = LocationType.BOTTOM, Order = 5, Code = "Fifth", Url = "//example.com", Published = true });
        await AddAsync(new Banner { Location = LocationType.BOTTOM, Code = "Draft" });
        await AddAsync(new Banner { Location = LocationType.BOTTOM, Code = "Deleted", Published = true, Deleted = true });
        await AddAsync(new Banner { Location = LocationType.BOTTOM, Code = " ", Published = true });

        var banners = (await GetAsync("/api/banners?location=BOTTOM")).EnumerateArray().ToList();

        Assert.Equal(["First", "Second", "Third", "Fourth", "Fifth"], banners.Select(b => b.GetProperty("text").GetString()));
        Assert.Equal(["/products", null, "https://example.com/a", null, null], banners.Select(b => b.GetProperty("url").GetString()));
        Assert.Equal("/uploaded_files/banner.png", banners[0].GetProperty("picture").GetString());
        Assert.Equal(JsonValueKind.Null, banners[1].GetProperty("picture").ValueKind);
        Assert.Contains("Free delivery for orders over €50",
            (await GetAsync("/api/banners?location=TOP")).EnumerateArray().Select(b => b.GetProperty("text").GetString()));
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync("/api/banners?location=nowhere"));
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync("/api/banners?location=9"));
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync("/api/banners"));
    }

    private static ContentEntity New(string kind, string title, bool published = true, bool deleted = false) => kind switch
    {
        "blog" => new BlogPost { Title = title, Description = "-", Published = published, Deleted = deleted },
        "events" => Event(title, new DateTime(2020, 1, 1), new DateTime(2100, 1, 1), published: published, deleted: deleted),
        _ => new PressRelease { Title = title, Description = "-", Published = published, Deleted = deleted }
    };

    /// <summary>At the first location of the demo shop unless there is another.</summary>
    private static Event Event(string title, DateTime start, DateTime end, int location = 1, bool published = true, bool deleted = false) => new()
    {
        Title = title, Description = "-", StartDate = start, EndDate = end, EventLocationId = location, Published = published, Deleted = deleted
    };

    private Task AddOfferAsync(string title, OfferRule? rule = null, string? code = null, DateTime? start = null, DateTime? end = null, bool published = true) =>
        // Delivery that is a little cheaper from an amount that no other test reaches.
        AddAsync(new Offer(new OfferDetails(title, "-", start ?? Now().AddDays(-2), end ?? Now().AddDays(2), published, false,
            (rule ?? new()) with { Type = OfferType.Delivery, Discount = DiscountKind.Percentage, Value = 1, MinSpend = 900000 }, code)));

    private DateTime Now() => shop.Api.Services.GetRequiredService<ShopSettings>().LocalNow(TimeProvider.System);

    private async Task<T> AddAsync<T>(T item) where T : Entity
    {
        await shop.QueryAsync(db => { db.Add(item); return db.SaveChangesAsync(); });
        _added.Add(item);
        return item;
    }

    private Task<JsonElement> GetAsync(string address) =>
        shop.ApiClient().GetFromJsonAsync<JsonElement>(address, TestContext.Current.CancellationToken);

    private async Task<HttpStatusCode> StatusAsync(string address) =>
        (await shop.ApiClient().GetAsync(address, TestContext.Current.CancellationToken)).StatusCode;

    private async Task<List<string>> TitlesAsync(string address) => Titles(await GetAsync(address));

    private static List<string> Titles(JsonElement list) => [.. list.GetProperty("items").EnumerateArray().Select(Title)];

    private static string Title(JsonElement item) => item.GetProperty("title").GetString()!;
}
