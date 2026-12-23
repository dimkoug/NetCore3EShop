using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Content;

namespace ShopProject.IntegrationTests;

/// <summary>Narrowing down and sorting the product list.</summary>
public class ProductListTests(ShopFixture shop)
{
    [Theory]
    [InlineData("", "Organic, Striped, Logo")]
    [InlineData("&sort=recommended", "Organic, Striped, Logo")]
    [InlineData("&sort=priceUp", "Logo, Organic, Striped")]
    [InlineData("&sort=priceDown", "Striped, Organic, Logo")]
    [InlineData("&sort=newest", "Logo, Striped, Organic")]
    [InlineData("&sort=priceUp&q=tee", "Logo, Organic, Striped")]
    [InlineData("&minPrice=24", "Organic, Striped")]
    [InlineData("&maxPrice=24", "Organic, Logo")]
    [InlineData("&minPrice=23.50&maxPrice=26.99", "Organic")]
    [InlineData("&minPrice=30&maxPrice=20", "")]
    public async Task A_category_can_be_sorted_and_limited_by_price(string query, string expected)
    {
        var titles = await TitlesAsync($"categoryId={await CategoryAsync("T-Shirts")}{query}");

        Assert.Equal(expected, string.Join(", ", titles.Select(t => t.Split(' ')[1])));
    }

    [Fact]
    public async Task Products_of_any_chosen_brand_are_shown()
    {
        int aurora = await BrandAsync("Aurora"), helios = await BrandAsync("Helios"), smartphones = await CategoryAsync("Smartphones");

        Assert.Equal(["Helios Lite"], await TitlesAsync($"categoryId={smartphones}&brand={helios}"));
        Assert.Equal(["Aurora One", "Aurora One Pro", "Helios Lite"], await TitlesAsync($"categoryId={smartphones}&brand={helios}&brand={aurora}"));
        Assert.Empty(await TitlesAsync("brand=999999"));
    }

    [Theory]
    [InlineData("sort=cheapest")]
    [InlineData("sort=99")]
    [InlineData("minPrice=cheap")]
    public async Task An_unknown_choice_is_refused(string query) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await shop.ApiClient().GetAsync($"/api/products?{query}")).StatusCode);

    [Fact]
    public async Task Only_brands_with_something_to_sell_there_are_offered()
    {
        var category = await CategoryAsync("Shoes");
        var names = new[] { "Zeta hidden", "Zeta deleted", "Alpha sold" };
        await shop.QueryAsync(async db =>
        {
            var shoes = await db.ShopCategories.SingleAsync(c => c.Id == category);
            foreach (var name in names)
            {
                var brand = new Brand { Title = name, Published = true };
                db.Add(brand);
                await db.SaveChangesAsync();
                var product = new Product(new ProductDetails(name, null, brand.Id, 5, null, 99, name != "Zeta hidden", name == "Zeta deleted", false));
                product.ReplaceCategories([shoes]);
                db.Add(product);
            }
            return await db.SaveChangesAsync();
        });
        try
        {
            Assert.Equal(["Alpha sold", "Pelagos"], await BrandsAsync($"?categoryId={category}"));
            Assert.Equal(["Alpha sold", "Pelagos"], await BrandsAsync($"?categoryId={await CategoryAsync("Clothing")}"));
            var all = await BrandsAsync("");
            Assert.Contains("Kallisto", all);
            Assert.DoesNotContain(all, t => t.StartsWith("Zeta"));
        }
        finally
        {
            await shop.QueryAsync(db => db.Products.Where(p => names.Contains(p.Title)).ExecuteDeleteAsync());
            await shop.QueryAsync(db => db.Brands.Where(b => names.Contains(b.Title)).ExecuteDeleteAsync());
        }
    }

    private Task<int> CategoryAsync(string title) => shop.QueryAsync(db => db.ShopCategories.Where(c => c.Title == title).Select(c => c.Id).SingleAsync());

    private Task<int> BrandAsync(string title) => shop.QueryAsync(db => db.Brands.Where(b => b.Title == title).Select(b => b.Id).SingleAsync());

    private async Task<List<string>> TitlesAsync(string query) => Titles(
        (await shop.ApiClient().GetFromJsonAsync<JsonElement>($"/api/products?{query}")).GetProperty("items"));

    private async Task<List<string>> BrandsAsync(string query) => Titles(await shop.ApiClient().GetFromJsonAsync<JsonElement>($"/api/brands{query}"));

    private static List<string> Titles(JsonElement items) => [.. items.EnumerateArray().Select(i => i.GetProperty("title").GetString()!)];
}
