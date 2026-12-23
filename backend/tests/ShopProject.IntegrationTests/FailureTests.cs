using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ShopProject.Application.Catalog;
using ShopProject.Application.Models;

namespace ShopProject.IntegrationTests;

public class FailureTests(ShopFixture shop)
{
    [Fact]
    public async Task An_unexpected_failure_reveals_nothing()
    {
        await using var broken = shop.Api.WithWebHostBuilder(web => web
            .UseEnvironment("Production")
            .ConfigureTestServices(services => services.AddScoped<ICategoryMenuService, BrokenMenu>()));
        var visitor = broken.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        var response = await visitor.GetAsync("/api/categories");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("secret detail", text);
        Assert.DoesNotContain(nameof(InvalidOperationException), text);
    }

    private sealed class BrokenMenu : ICategoryMenuService
    {
        public Task<IReadOnlyList<CategoryMenuItem>> GetAsync(CancellationToken ct = default) =>
            throw new InvalidOperationException("secret detail");

        public Task<IReadOnlyList<CategoryMenuItem>> GetAllAsync(CancellationToken ct = default) => GetAsync(ct);
    }
}
