using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ShopProject.Application.Catalog;
using ShopProject.Application.Models;

namespace ShopProject.IntegrationTests;

public class ErrorPageTests(ShopFixture shop)
{
    [Theory]
    [InlineData("/no-such-page")]
    [InlineData("/Products/Details/99999")]
    public async Task Missing_pages_explain_themselves_and_keep_status_404(string url)
    {
        var response = await GetPageAsync(shop.Browser(), url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Page not found", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Missing_pictures_do_not_get_a_whole_page()
    {
        var response = await shop.Browser().GetAsync("/uploaded_files/missing.png");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
    }

    /// <summary>The category menu is on every shop page, so the error page may not use the shop's layout.</summary>
    [Fact]
    public async Task Failures_show_a_page_that_needs_no_database_and_reveals_nothing()
    {
        await using var broken = shop.Mvc.WithWebHostBuilder(web => web
            .UseEnvironment("Production")
            .ConfigureTestServices(services => services.AddScoped<ICategoryMenuService, BrokenMenu>()));
        var browser = broken.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        var response = await GetPageAsync(browser, "/");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("Something went wrong", html);
        Assert.DoesNotContain("secret detail", html);
    }

    /// <summary>Asks for HTML, as a browser does when someone opens a page.</summary>
    private static Task<HttpResponseMessage> GetPageAsync(HttpClient browser, string url) =>
        browser.SendAsync(new HttpRequestMessage(HttpMethod.Get, url) { Headers = { { "Accept", "text/html" } } });

    private sealed class BrokenMenu : ICategoryMenuService
    {
        public Task<IReadOnlyList<CategoryMenuItem>> GetAsync(CancellationToken ct = default) =>
            throw new InvalidOperationException("secret detail");
    }
}
