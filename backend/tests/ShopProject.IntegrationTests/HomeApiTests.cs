using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShopProject.Application.Catalog;
using ShopProject.Application.Models;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Content;
using ShopProject.Domain.Promotions;
using ShopProject.Infrastructure.Persistence;

namespace ShopProject.IntegrationTests;

/// <summary>What the front page of the React shop shows: <c>GET /api/home</c>.</summary>
public class HomeApiTests(ShopFixture shop)
{
    [Fact]
    public async Task It_shows_the_departments_offers_and_featured_products_of_the_demo_shop()
    {
        var home = await shop.ApiClient().GetFromJsonAsync<JsonElement>("/api/home", TestContext.Current.CancellationToken);

        var departments = home.GetProperty("departments").EnumerateArray().ToList();
        Assert.Equal(["Electronics", "Fashion", "Home"], departments.Take(3).Select(Title));
        var electronics = departments[0].GetProperty("categories").EnumerateArray().ToList();
        Assert.Equal(["Smartphones", "Tablets", "Laptops", "Accessories"], electronics.Select(Title));
        Assert.Equal("/images/demo/aurora-one.svg", electronics[0].GetProperty("picture").GetString());

        var offers = home.GetProperty("offers").EnumerateArray().ToList();
        // 40 of 329 is a little more than 30 of 249.
        Assert.Equal(["Helios Slate Mini", "Helios Lite"], offers.Select(Title));
        Assert.Equal((329m, 289m), (offers[0].GetProperty("price").GetDecimal(), offers[0].GetProperty("offerPrice").GetDecimal()));
        Assert.Equal("Helios", offers[0].GetProperty("brand").GetString());

        var featured = home.GetProperty("featured").EnumerateArray().Select(Title).ToList();
        Assert.Equal(12, featured.Count);
        // First the five that are marked, then the first of the others.
        Assert.Equal(["Aurora One", "Aurora One Pro", "Northwind Book 14", "Pelagos Organic Tee", "Kallisto Burr Grinder", "Helios Lite"], featured.Take(6));

        static string Title(JsonElement item) => item.GetProperty("title").GetString()!;
    }

    [Fact]
    public Task Departments_and_their_categories_come_in_the_order_of_the_owner() => InTransactionAsync(async (db, home) =>
    {
        var top = Category("Garden", order: -1);
        var tools = Category("Tools", top, order: 2);
        var plants = Category("Plants", top, order: 1);
        // Below "Tools", so after "Plants", although its own number is the smallest.
        var saws = Category("Saws", tools, order: 0);
        var spades = Category("Spades", tools, order: 1);
        var roses = Category("Roses", plants, order: 5);
        var herbs = Category("Herbs", plants, order: 4);
        var trees = Category("Trees", plants, order: 6);
        db.AddRange(top, tools, plants, saws, spades, roses, herbs, trees);
        foreach (var category in new[] { saws, spades, roses, herbs, trees }) await AddProductAsync(db, category);

        var first = (await home.GetAsync()).Departments[0];

        Assert.Equal((top.Id, "Garden"), (first.Id, first.Title));
        Assert.Equal(["Herbs", "Roses", "Trees", "Saws"], first.Categories.Select(c => c.Title));
    });

    [Fact]
    public Task A_department_without_subcategories_shows_itself() => InTransactionAsync(async (db, home) =>
    {
        var cards = Category("Gift cards", order: -1);
        await AddProductAsync(db, cards);

        var category = Assert.Single((await home.GetAsync()).Departments[0].Categories);

        Assert.Equal((cards.Id, "Gift cards"), (category.Id, category.Title));
    });

    [Fact]
    public Task Categories_without_anything_to_see_are_left_out() => InTransactionAsync(async (db, home) =>
    {
        var top = Category("Garden", order: -1);
        db.Add(top);
        await AddProductAsync(db, Category("Seen", top));
        db.Add(Category("Empty", top));
        await AddProductAsync(db, Category("Only drafts", top), published: false);
        await AddProductAsync(db, Category("Only deleted", top), deleted: true);
        await AddProductAsync(db, Category("Unpublished", top, published: false));
        await AddProductAsync(db, Category("Deleted", top, deleted: true));
        await AddProductAsync(db, Category("Below a hidden one", Category("Hidden", top, published: false)));
        db.Add(Category("Empty department", order: -2));
        await AddProductAsync(db, Category("Hidden department", order: -3, published: false));

        var first = (await home.GetAsync()).Departments[0];

        Assert.Equal("Garden", first.Title);
        Assert.Equal(["Seen"], first.Categories.Select(c => c.Title));
    });

    [Fact]
    public Task A_category_has_its_own_picture_or_that_of_its_first_visible_product() => InTransactionAsync(async (db, home) =>
    {
        var top = Category("Garden", order: -1);
        var own = Category("Own", top, order: 1);
        own.Hero = "own.png";
        await AddProductAsync(db, own, picture: "product.png");
        var borrowed = Category("Borrowed", top, order: 2);
        await AddProductAsync(db, borrowed, order: 3, picture: "third.png");
        await AddProductAsync(db, borrowed, order: 2, picture: "second.png");
        await AddProductAsync(db, borrowed, order: 1, picture: "hidden.png", published: false);

        var first = (await home.GetAsync()).Departments[0];

        Assert.Equal(["own.png", "second.png"], first.Categories.Select(c => c.Picture));
    });

    [Fact]
    public Task Featured_products_are_at_most_twelve_and_visible() => InTransactionAsync(async (db, home) =>
    {
        var category = Category("Garden", order: -1);
        await AddProductAsync(db, category, title: "Not marked", order: -100);
        for (var i = 0; i < 13; i++) await AddProductAsync(db, category, title: $"Marked {i}", order: -50 + i, featured: true);
        await AddProductAsync(db, category, title: "Draft", order: -99, featured: true, published: false);
        await AddProductAsync(db, category, title: "Deleted", order: -99, featured: true, deleted: true);

        var featured = (await home.GetAsync()).Featured;

        Assert.Equal(Enumerable.Range(0, 12).Select(i => $"Marked {i}"), featured.Select(p => p.Title));
    });

    [Fact]
    public Task Without_marked_products_the_first_ones_fill_the_row() => InTransactionAsync(async (db, home) =>
    {
        await db.Products.ExecuteUpdateAsync(set => set.SetProperty(p => p.Featured, false));

        var featured = (await home.GetAsync()).Featured;

        Assert.Equal(12, featured.Count);
        Assert.Equal("Aurora One", featured[0].Title);
        Assert.Equal(12, featured.DistinctBy(p => p.Id).Count());
    });

    /// <summary>One product is cheaper through each way in which an offer can name it.</summary>
    [Fact]
    public Task Offers_find_products_by_themselves_their_category_brand_and_tag() => InTransactionAsync(async (db, home) =>
    {
        await db.Offers.ExecuteDeleteAsync();
        var top = Category("Garden");
        var below = Category("Tools", top);
        var brand = new Brand { Title = "Garden brand", Published = true };
        var tag = new Tag { Title = "Garden tag", Published = true };
        db.AddRange(brand, tag);
        var special = await AddProductAsync(db, Category("Other"), title: "Special price", price: 10);
        var named = await AddProductAsync(db, Category("Other"), title: "Named", price: 10);
        await AddProductAsync(db, below, title: "Category above", price: 10);
        await AddProductAsync(db, Category("Other"), title: "Brand", price: 10, brand: brand);
        await AddProductAsync(db, Category("Other"), title: "Tag", price: 10, tag: tag);
        await AddProductAsync(db, below, title: "Draft", price: 10, published: false);
        var prices = NewOffer();
        prices.SetPrice(special.Id, 5); // 50%
        db.AddRange(prices,
            NewOffer(Discount(40, new() { Products = [named.Id] })), NewOffer(Discount(30, new() { Categories = [top.Id] })),
            NewOffer(Discount(20, new() { Brands = [brand.Id] })), NewOffer(Discount(10, new() { Tags = [tag.Id] })));
        await db.SaveChangesAsync();

        var offers = (await home.GetAsync()).Offers;

        Assert.Equal([("Special price", 5m), ("Named", 6m), ("Category above", 7m), ("Brand", 8m), ("Tag", 9m)],
            offers.Select(p => (p.Title, p.OfferPrice!.Value)));
    });

    [Fact]
    public Task An_offer_on_everything_shows_twelve_products() => InTransactionAsync(async (db, home) =>
    {
        db.Add(NewOffer(Discount(5, new())));
        await db.SaveChangesAsync();

        var offers = (await home.GetAsync()).Offers;

        Assert.Equal(12, offers.Count);
        Assert.All(offers, p => Assert.True(p.OfferPrice < p.Price));
    });

    [Fact]
    public Task A_large_saving_late_in_the_shop_comes_before_a_small_one_on_everything() => InTransactionAsync(async (db, home) =>
    {
        var category = Category("Garden");
        await AddManyAsync(db, 60, category);
        var late = await AddProductAsync(db, category, title: "Half price", price: 10);
        var prices = NewOffer();
        prices.SetPrice(late.Id, 5);
        db.AddRange(prices, NewOffer(Discount(5, new())));
        await db.SaveChangesAsync();

        var offers = (await home.GetAsync()).Offers;

        Assert.Equal(12, offers.Count);
        Assert.Equal("Half price", offers[0].Title);
    });

    /// <summary>Offers of the same kind: a small one for many products and a large one for a product after them.</summary>
    [Theory]
    [InlineData("special price")]
    [InlineData("named")]
    [InlineData("category")]
    [InlineData("brand")]
    [InlineData("tag")]
    public Task A_large_saving_is_not_pushed_out_by_a_small_one_on_many_products(string kind) => InTransactionAsync(async (db, home) =>
    {
        var (many, one) = (Category("Many"), Category("One"));
        var (manyBrand, oneBrand) = (new Brand { Title = "Many" }, new Brand { Title = "One" });
        var (manyTag, oneTag) = (new Tag { Title = "Many" }, new Tag { Title = "One" });
        db.AddRange(manyBrand, oneBrand, manyTag, oneTag);
        var first = await AddManyAsync(db, 60, many, manyBrand, manyTag);
        var late = await AddProductAsync(db, one, title: "Half price", price: 10, brand: oneBrand, tag: oneTag);
        var (small, large) = kind switch
        {
            "category" => (new OfferScope { Categories = [many.Id] }, new OfferScope { Categories = [one.Id] }),
            "brand" => (new() { Brands = [manyBrand.Id] }, new() { Brands = [oneBrand.Id] }),
            "tag" => (new() { Tags = [manyTag.Id] }, new() { Tags = [oneTag.Id] }),
            _ => (new() { Products = [.. first.Select(p => p.Id)] }, new() { Products = [late.Id] })
        };
        if (kind == "special price")
        {
            var (little, half) = (NewOffer(), NewOffer());
            foreach (var product in first) little.SetPrice(product.Id, 9.5m);
            half.SetPrice(late.Id, 5);
            db.AddRange(little, half);
        }
        else db.AddRange(NewOffer(Discount(5, small)), NewOffer(Discount(50, large)));
        await db.SaveChangesAsync();

        var offers = (await home.GetAsync()).Offers;

        Assert.Equal(12, offers.Count);
        Assert.Equal("Half price", offers[0].Title);
    });

    /// <summary>Only some products of a very large category or tag are looked at. That must not hide the other ones.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task A_very_large_category_or_tag_leaves_room_for_the_next(bool byTag) => InTransactionAsync(async (db, home) =>
    {
        await db.Offers.ExecuteDeleteAsync();
        var top = Category("Garden");
        var (large, small) = (Category("Large", top), Category("Small", top));
        var (largeTag, smallTag) = (new Tag { Title = "Large" }, new Tag { Title = "Small" });
        db.Add(largeTag);
        await db.SaveChangesAsync(); // in this order, as the rows are read in the order of the ids
        db.Add(smallTag);
        await AddManyAsync(db, 510, large, tag: largeTag);
        await AddProductAsync(db, small, title: "The very first", order: -1000, price: 10, tag: smallTag);
        db.Add(NewOffer(Discount(10, byTag ? new() { Tags = [largeTag.Id, smallTag.Id] } : new() { Categories = [top.Id] })));
        await db.SaveChangesAsync();

        Assert.Equal("The very first", (await home.GetAsync()).Offers[0].Title);
    });

    [Fact]
    public Task Offers_that_are_not_for_everyone_now_are_left_out() => InTransactionAsync(async (db, home) =>
    {
        await db.Offers.ExecuteDeleteAsync();
        var one = new OfferScope { Products = [1] };
        db.AddRange(
            NewOffer(Discount(5, one) with { Activation = OfferActivation.CouponCode }, code: "GARDEN"),
            NewOffer(Discount(5, one) with { Audience = OfferAudience.ReturningCustomer }),
            NewOffer(Discount(5, one) with { MinQuantity = 2 }),
            NewOffer(Discount(5, one), published: false),
            NewOffer(Discount(5, one), from: 1),
            // No longer cheaper than the normal price.
            NewOffer(Discount(5000, one) with { Discount = DiscountKind.FixedPrice }));
        await db.SaveChangesAsync();

        Assert.Empty((await home.GetAsync()).Offers);
    });

    private static ShopCategory Category(string title, ShopCategory? parent = null, int order = 900, bool published = true, bool deleted = false) =>
        new() { Title = title, Parent = parent, Order = order, Published = published, Deleted = deleted };

    private static async Task<Product> AddProductAsync(
        ApplicationDbContext db, ShopCategory category, string title = "Product", int order = 900, decimal price = 1, bool published = true,
        bool deleted = false, bool featured = false, string? picture = null, Brand? brand = null, Tag? tag = null)
    {
        await db.SaveChangesAsync(); // for the id of the brand
        var product = new Product(new ProductDetails(title, null, brand?.Id ?? 1, price, null, order, published, deleted, featured));
        if (picture is not null) product.SetHero(picture);
        product.ReplaceCategories([category]);
        if (tag is not null) product.ReplaceTags([tag]);
        db.Add(product);
        await db.SaveChangesAsync();
        return product;
    }

    /// <summary>They come before the products of the demo shop and cost 10.</summary>
    private static async Task<List<Product>> AddManyAsync(
        ApplicationDbContext db, int count, ShopCategory category, Brand? brand = null, Tag? tag = null)
    {
        db.Add(category);
        await db.SaveChangesAsync(); // for the ids
        List<Product> products = [];
        for (var i = 0; i < count; i++)
        {
            var product = new Product(new ProductDetails($"Early {i}", null, brand?.Id ?? 1, 10, null, -900 + i, true, false, false));
            product.ReplaceCategories([category]);
            if (tag is not null) product.ReplaceTags([tag]);
            products.Add(product);
        }
        db.AddRange(products);
        await db.SaveChangesAsync();
        return products;
    }

    private static OfferRule Discount(decimal percent, OfferScope products) =>
        new() { Type = OfferType.ItemDiscount, Value = percent, Rewarded = products };

    /// <param name="from">In how many days it starts.</param>
    private static Offer NewOffer(OfferRule? rule = null, string? code = null, bool published = true, int from = -2) =>
        new(new OfferDetails("Garden offer", "-", DateTime.Today.AddDays(from), DateTime.Today.AddDays(from + 4), published, false, rule, code));

    /// <summary>Leaves the shop of the other tests as it was.</summary>
    private async Task InTransactionAsync(Func<ApplicationDbContext, IHomePageService, Task> test)
    {
        await using var scope = shop.Api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await test(db, scope.ServiceProvider.GetRequiredService<IHomePageService>());
        await transaction.RollbackAsync();
    }
}
