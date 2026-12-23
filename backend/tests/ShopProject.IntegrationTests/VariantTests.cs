using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace ShopProject.IntegrationTests;

/// <summary>One product in several colours or sizes. Each is a product of its own, and the page of one offers the others.</summary>
public class VariantTests(ShopFixture shop)
{
    private const int Coffee = 14;

    [Fact]
    public async Task Variants_share_a_page_and_lists_show_only_the_main_product()
    {
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        var values = await shop.QueryAsync(db => db.Set<Domain.Catalog.FeatureAttribute>().OrderBy(a => a.Id).Take(3)
            .Select(a => new { a.Id, a.Title, Feature = a.Feature!.Title }).ToListAsync());
        var name = $"Variant {Guid.NewGuid():N}";
        List<int> made = [];
        try
        {
            var main = await AddAsync(owner, made, name, null, values[0].Id);
            var second = await AddAsync(owner, made, $"{name} second", main, values[1].Id);
            var hidden = await AddAsync(owner, made, $"{name} hidden", main, values[2].Id, published: false);
            await OkAsync(owner.PutAsJsonAsync($"/api/manage/products/{second}/stock", new { stock = 0, expected = (int?)null }));

            var list = await ListAsync($"q={name}");
            Assert.Equal((main, true), (Assert.Single(list).GetProperty("id").GetInt32(), list[0].GetProperty("hasVariants").GetBoolean()));
            // Found by what only a variant has.
            Assert.Equal(main, Assert.Single(await ListAsync($"q={name}&attribute={Uri.EscapeDataString(values[1].Title)}")).GetProperty("id").GetInt32());

            foreach (var id in new[] { main, second })
            {
                var variants = (await PageAsync(id)).GetProperty("variants").EnumerateArray().ToList();
                Assert.Equal([main, second], variants.Select(v => v.GetProperty("id").GetInt32()));
                Assert.Equal([false, true], variants.Select(v => v.GetProperty("soldOut").GetBoolean()));
                Assert.Equal(values[1].Title, variants[1].GetProperty("values").EnumerateArray()
                    .Single(v => v.GetProperty("name").GetString() == values[1].Feature).GetProperty("value").GetString());
            }
            // Somebody who put a variant on a list wants exactly that one.
            var chosen = await shop.ApiClient().GetFromJsonAsync<JsonElement>($"/api/products/by-id?ids={second}");
            Assert.Equal((second, false), (chosen[0].GetProperty("id").GetInt32(), chosen[0].GetProperty("hasVariants").GetBoolean()));

            // Without the variant it is a product like others.
            await OkAsync(owner.DeleteAsync($"/api/manage/products/{second}"));
            made.Remove(second);
            Assert.Empty((await PageAsync(main)).GetProperty("variants").EnumerateArray());
            Assert.False(Assert.Single(await ListAsync($"q={name}")).GetProperty("hasVariants").GetBoolean());

            // Variants outlive the main product, and then stand for themselves.
            Assert.Equal(main, (await owner.GetFromJsonAsync<JsonElement>($"/api/manage/products/{hidden}")).GetProperty("variantOfId").GetInt32());
            await OkAsync(owner.DeleteAsync($"/api/manage/products/{main}"));
            made.Remove(main);
            Assert.Equal(JsonValueKind.Null, (await owner.GetFromJsonAsync<JsonElement>($"/api/manage/products/{hidden}")).GetProperty("variantOfId").ValueKind);
        }
        finally
        {
            foreach (var id in Enumerable.Reverse(made)) await owner.DeleteAsync($"/api/manage/products/{id}");
        }
    }

    [Fact]
    public async Task A_variant_has_no_variants()
    {
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        var name = $"Variant {Guid.NewGuid():N}";
        List<int> made = [];
        try
        {
            var main = await AddAsync(owner, made, name, null);
            var variant = await AddAsync(owner, made, $"{name} b", main);
            var other = await AddAsync(owner, made, $"{name} c", null);

            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync("/api/manage/products", Product($"{name} d", variant))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/manage/products/{main}", Product(name, other))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/manage/products/{main}", Product(name, main))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync("/api/manage/products", Product($"{name} e", 999999))).StatusCode);
            await OkAsync(owner.PutAsJsonAsync($"/api/manage/products/{variant}", Product($"{name} b", null)));
            Assert.Equal(3, (await ListAsync($"q={name}")).Count);
        }
        finally
        {
            foreach (var id in Enumerable.Reverse(made)) await owner.DeleteAsync($"/api/manage/products/{id}");
        }
    }

    private static object Product(string title, int? variantOf, bool published = true) =>
        new { title, brandId = 1, price = 10, order = 9999, published, variantOfId = variantOf, selectedCategories = new[] { Coffee } };

    private static async Task<int> AddAsync(HttpClient owner, List<int> made, string title, int? variantOf, int? value = null, bool published = true)
    {
        var response = await OkAsync(owner.PostAsJsonAsync("/api/manage/products", Product(title, variantOf, published)));
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        made.Add(id);
        if (value is not null) await OkAsync(owner.PostAsJsonAsync($"/api/manage/products/{id}/attributes", new { featureAttributeId = value }));
        return id;
    }

    private Task<JsonElement> PageAsync(int id) => shop.ApiClient().GetFromJsonAsync<JsonElement>($"/api/products/{id}");

    private async Task<List<JsonElement>> ListAsync(string query) =>
        [.. (await shop.ApiClient().GetFromJsonAsync<JsonElement>($"/api/products?{query}")).GetProperty("items").EnumerateArray()];

    private static async Task<HttpResponseMessage> OkAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return response;
    }
}
