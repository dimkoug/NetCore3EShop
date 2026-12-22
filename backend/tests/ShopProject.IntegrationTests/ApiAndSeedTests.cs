using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using ShopProject.Application.Models;

namespace ShopProject.IntegrationTests;

public class ApiTests(ShopFixture shop)
{
    [Fact]
    public async Task Tags_can_be_read_page_by_page_without_signing_in()
    {
        var response = await shop.ApiClient().GetAsync("/api/tags?pageNumber=2&pageSize=2");

        Assert.Equal(2, (await response.Content.ReadFromJsonAsync<List<TagModel>>())!.Count);
        Assert.Contains("\"currentPage\":2", response.Headers.GetValues("X-Pagination").Single());
    }

    [Fact]
    public async Task Tags_can_be_read_as_xml()
    {
        var client = shop.ApiClient();
        client.DefaultRequestHeaders.Accept.ParseAdd("application/xml");

        Assert.Contains("<Title>New</Title>", await client.GetStringAsync("/api/tags/1"));
    }

    [Fact]
    public async Task Changing_tags_needs_a_signed_in_owner()
    {
        var tag = new TagModel { Title = "Nope" };

        Assert.Equal(HttpStatusCode.Unauthorized, (await shop.ApiClient().PostAsJsonAsync("/api/tags", tag)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await shop.ApiClient().DeleteAsync("/api/tags/1")).StatusCode);

        var client = await shop.SignedInApiClientAsync(ShopFixture.Client);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/tags", tag)).StatusCode);
    }

    [Fact]
    public async Task Wrong_password_is_rejected()
    {
        var response = await shop.ApiClient()
            .PostAsJsonAsync("/api/auth/login", new { email = "nobody@example.com", password = "wrong" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Owner_can_create_replace_patch_and_delete_a_tag()
    {
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);

        var created = await owner.PostAsJsonAsync("/api/tags", new TagModel { Title = "Api" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var url = created.Headers.Location!;

        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync(url, new TagModel { Title = "Put", Published = true })).StatusCode);

        var patch = new StringContent(
            """[{"op":"replace","path":"/title","value":"Patched"}]""", Encoding.UTF8, "application/json-patch+json");
        Assert.Equal(HttpStatusCode.OK, (await owner.PatchAsync(url, patch)).StatusCode);

        var tag = await owner.GetFromJsonAsync<TagModel>(url);
        Assert.Equal(("Patched", true), (tag!.Title, tag.Published));

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Patch_cannot_blank_a_required_field()
    {
        var owner = await shop.SignedInApiClientAsync(ShopFixture.Owner);
        var patch = new StringContent(
            """[{"op":"replace","path":"/title","value":""}]""", Encoding.UTF8, "application/json-patch+json");

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PatchAsync("/api/tags/1", patch)).StatusCode);
    }
}

public class SeedTests(ShopFixture shop)
{
    [Fact]
    public async Task Running_the_migrator_again_adds_nothing()
    {
        var before = await Counts();

        await shop.InitializeDatabaseAsync();

        Assert.Equal(before, await Counts());

        Task<(int, int, int)> Counts() => shop.QueryAsync(async db =>
            (await db.Products.CountAsync(), await db.Orders.CountAsync(), await db.Users.CountAsync()));
    }

    [Fact]
    public async Task Demo_orders_have_priced_lines()
    {
        var order = await shop.QueryAsync(db => db.Orders.Include(o => o.Lines).OrderBy(o => o.Id).FirstAsync());

        Assert.Equal(718.99m, order.Total);
        Assert.Equal(2, order.Lines.Count);
        Assert.NotEqual(default, order.CreatedAt);
    }
}
