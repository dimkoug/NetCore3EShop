using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ShopProject.Application.Models;
using ShopProject.Infrastructure;
using ShopProject.Infrastructure.Files;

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

/// <summary>The pictures that nginx takes from the API, asked for directly.</summary>
public class ApiFileTests(ShopFixture shop)
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];

    /// <summary>Where the running API keeps uploads. The other tests use a temporary folder.</summary>
    private string Uploads => Path.Combine(
        shop.Api.Services.GetRequiredService<IHostEnvironment>().ContentRootPath, "wwwroot", "uploaded_files");

    [Theory]
    [InlineData("/images/placeholder.svg")]
    [InlineData("/images/demo/aurora-one.svg")]
    public async Task The_pictures_of_the_shop_come_from_the_api(string address)
    {
        var response = await shop.ApiClient().GetAsync(address);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/svg+xml", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task An_uploaded_picture_comes_from_the_api()
    {
        var folder = Uploads;
        await using var api = shop.Api.WithWebHostBuilder(web =>
            web.ConfigureTestServices(services => services.AddLocalFileStorage(folder)));
        var owner = api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var login = await owner.PostAsJsonAsync("/api/auth/login", new { email = ShopFixture.Owner, password = ShopFixture.Password });
        owner.DefaultRequestHeaders.Authorization = new("Bearer",
            (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString());

        var response = await owner.PostAsync("/api/manage/uploads",
            new MultipartFormDataContent { { new ByteArrayContent(Png), "file", "photo.png" } });
        response.EnsureSuccessStatusCode();
        var upload = await response.Content.ReadFromJsonAsync<JsonElement>();

        try
        {
            var picture = await shop.ApiClient().GetAsync(upload.GetProperty("url").GetString());
            Assert.Equal(HttpStatusCode.OK, picture.StatusCode);
            Assert.Equal("image/png", picture.Content.Headers.ContentType!.MediaType);
            Assert.Equal("nosniff", picture.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Equal(Png, await picture.Content.ReadAsByteArrayAsync());
        }
        finally
        {
            File.Delete(Path.Combine(folder, upload.GetProperty("name").GetString()!));
        }
    }

    /// <summary>The MVC shop also takes documents. Nothing may be shown as a page or script of the site.</summary>
    [Theory]
    [InlineData(".pdf", "application/pdf")]
    [InlineData(".docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [InlineData(".avif", "image/avif")]
    [InlineData(".html", null)]
    [InlineData(".js", null)]
    [InlineData(".svg", null)]
    public async Task Uploads_are_only_served_as_what_uploads_may_be(string extension, string? type)
    {
        var name = $"{Guid.NewGuid():N}{extension}";
        Directory.CreateDirectory(Uploads);
        await File.WriteAllTextAsync(Path.Combine(Uploads, name), "<script>alert(1)</script>");

        try
        {
            var response = await shop.ApiClient().GetAsync($"/uploaded_files/{name}");

            Assert.Equal(type is null ? HttpStatusCode.NotFound : HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(type, response.Content.Headers.ContentType?.MediaType);
        }
        finally
        {
            File.Delete(Path.Combine(Uploads, name));
        }
    }

    /// <summary>The storage and the server each have a list of their own.</summary>
    [Fact]
    public async Task Every_type_that_can_be_uploaded_is_served_and_no_other()
    {
        Assert.Equal(LocalFileStorage.AllowedExtensions.Order(), Api.PublicFiles.Extensions.Order());
        var client = shop.ApiClient();
        Directory.CreateDirectory(Uploads);
        foreach (var extension in LocalFileStorage.AllowedExtensions)
        {
            var name = $"{Guid.NewGuid():N}{extension}";
            await File.WriteAllTextAsync(Path.Combine(Uploads, name), "x", TestContext.Current.CancellationToken);
            try
            {
                var response = await client.GetAsync($"/uploaded_files/{name}", TestContext.Current.CancellationToken);
                Assert.True(response.StatusCode == HttpStatusCode.OK, $"{extension} is not served");
            }
            finally
            {
                File.Delete(Path.Combine(Uploads, name));
            }
        }
    }

    [Theory]
    [InlineData("/images/nothing.png")]
    [InlineData("/images/")]
    [InlineData("/uploaded_files/")]
    public async Task A_missing_file_is_not_answered_with_a_page(string address)
    {
        var client = shop.ApiClient();
        client.DefaultRequestHeaders.Accept.ParseAdd("text/html");

        var response = await client.GetAsync(address);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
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
