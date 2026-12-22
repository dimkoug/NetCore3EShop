using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Networks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShopProject.Infrastructure;
using ShopProject.Infrastructure.Persistence;
using ShopProject.Infrastructure.Seeding;
using ShopProject.IntegrationTests;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(ShopFixture))]
// The tests share one shop and some of them count its contents.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace ShopProject.IntegrationTests;

/// <summary>PostgreSQL and PgBouncer as in docker-compose.yml, a migrated and seeded database, and both apps.</summary>
public sealed class ShopFixture : IAsyncLifetime
{
    public const string Owner = "owner@example.com";
    public const string Client = "client@example.com";
    public const string Password = "Passw0rd!23";

    public static readonly SeedOptions Seed = new()
    {
        OwnerEmail = Owner, OwnerPassword = Password, DemoData = true, ClientEmail = Client, ClientPassword = Password
    };

    private readonly INetwork _network = new NetworkBuilder().Build();
    private PostgreSqlContainer _postgres = null!;
    private IContainer _pgBouncer = null!;
    private readonly IContainer _mailpit = new ContainerBuilder("axllent/mailpit:v1.35.1")
        .WithPortBinding(1025, true).WithPortBinding(8025, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(8025).ForPath("/readyz")))
        .Build();

    public string UploadPath { get; } = Path.Combine(Path.GetTempPath(), $"shop-uploads-{Guid.NewGuid():N}");
    public WebApplicationFactory<MVC.Program> Mvc { get; private set; } = null!;
    public WebApplicationFactory<Api.Program> Api { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        _postgres = new PostgreSqlBuilder("postgres:19")
            .WithDatabase("shop").WithUsername("shop").WithPassword("shop")
            .WithNetwork(_network).WithNetworkAliases("db")
            .Build();
        await Task.WhenAll(_postgres.StartAsync(), _mailpit.StartAsync());

        _pgBouncer = new ContainerBuilder("edoburu/pgbouncer:v1.26.2-p0")
            .WithNetwork(_network)
            .WithEnvironment(new Dictionary<string, string>
            {
                ["DB_HOST"] = "db", ["DB_NAME"] = "shop", ["DB_USER"] = "shop", ["DB_PASSWORD"] = "shop",
                ["LISTEN_PORT"] = "6432", ["AUTH_TYPE"] = "scram-sha-256", ["POOL_MODE"] = "transaction",
                ["MAX_PREPARED_STATEMENTS"] = "200"
            })
            .WithPortBinding(6432, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("process up"))
            .Build();
        await _pgBouncer.StartAsync();

        await InitializeDatabaseAsync();

        var pooled = $"Host={_pgBouncer.Hostname};Port={_pgBouncer.GetMappedPublicPort(6432)};" +
                     "Database=shop;Username=shop;Password=shop;No Reset On Close=true";
        Mvc = new WebApplicationFactory<MVC.Program>().WithWebHostBuilder(web => web
            .UseSetting("ConnectionStrings:DefaultContext", pooled)
            .UseSetting("ConnectionStrings:Notifications", _postgres.GetConnectionString())
            // As in docker-compose.yml: this shop writes emails and has no settings to send them.
            .UseSetting("Email:Host", _mailpit.Hostname)
            .UseSetting("Email:SiteAddress", "https://shop.example")
            .UseSetting("Shop:GuestOrdersPerHour", "1000")
            .ConfigureTestServices(services => services.AddLocalFileStorage(UploadPath)));
        Api = new WebApplicationFactory<Api.Program>().WithWebHostBuilder(web => web
            .UseSetting("ConnectionStrings:DefaultContext", pooled)
            .UseSetting("ConnectionStrings:Notifications", _postgres.GetConnectionString())
            .UseSetting("Email:Host", _mailpit.Hostname)
            .UseSetting("Email:Port", _mailpit.GetMappedPublicPort(1025).ToString())
            .UseSetting("Email:Security", "None")
            .UseSetting("Email:From", "shop@example.com")
            .UseSetting("Email:SiteAddress", "https://react.example")
            .UseSetting("Email:Interval", "00:00:00.2")
            .UseSetting("Shop:GuestOrdersPerHour", "1000")
            .ConfigureTestServices(services => services.AddLocalFileStorage(UploadPath)));
        // Both apps run, as in docker-compose.yml, also in tests that only use one of them.
        _ = Api.Server;
    }

    /// <summary>What ShopProject.DbMigrator does, over a direct connection like in production.</summary>
    public async Task InitializeDatabaseAsync()
    {
        var services = new ServiceCollection().AddLogging().AddSingleton(TimeProvider.System);
        services.AddInfrastructure(_postgres.GetConnectionString());
        services.AddIdentityCore<IdentityUser>(IdentityRules.Apply).AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        services.AddScoped<DatabaseInitializer>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().RunAsync(Seed);
    }

    /// <summary>An empty database next to that of the shop, without PgBouncer.</summary>
    public async Task<ApplicationDbContext> NewDatabaseAsync()
    {
        var name = $"empty_{Guid.NewGuid():N}";
        await _postgres.ExecAsync(["createdb", "-U", "shop", name]);
        return new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(_postgres.GetConnectionString().Replace("Database=shop", $"Database={name}")).Options);
    }

    public async Task<T> QueryAsync<T>(Func<ApplicationDbContext, Task<T>> query)
    {
        await using var scope = Mvc.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    /// <summary>The emails that arrived at this address, once there are as many as expected.</summary>
    public async Task<List<(string Subject, string Html)>> EmailsAsync(string to, int count = 1)
    {
        using var mailpit = new HttpClient { BaseAddress = new Uri($"http://{_mailpit.Hostname}:{_mailpit.GetMappedPublicPort(8025)}") };
        for (var attempt = 0; attempt < 50; attempt++)
        {
            var found = (await mailpit.GetFromJsonAsync<JsonElement>($"/api/v1/search?query=to:%22{Uri.EscapeDataString(to)}%22"))
                .GetProperty("messages").EnumerateArray().Select(m => m.GetProperty("ID").GetString()).ToList();
            if (found.Count >= count)
            {
                var emails = new List<(string, string)>();
                foreach (var id in found)
                {
                    var message = await mailpit.GetFromJsonAsync<JsonElement>($"/api/v1/message/{id}");
                    emails.Add((message.GetProperty("Subject").GetString()!, message.GetProperty("HTML").GetString()!));
                }
                return emails;
            }
            await Task.Delay(200);
        }
        throw new TimeoutException($"No {count} emails for {to}");
    }

    public HttpClient Browser() =>
        Mvc.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    public async Task<HttpClient> SignedInBrowserAsync(string email)
    {
        // The account's saved cart would bring along what other tests left in it.
        await QueryAsync(db => db.ShoppingCarts
            .Where(c => db.Users.Any(u => u.Id == c.UserId && u.Email == email)).ExecuteDeleteAsync());
        var browser = Browser();
        var response = await browser.SubmitAsync("/Identity/Account/Login", new()
        {
            ["Input.Email"] = email, ["Input.Password"] = Password
        });
        Assert.Contains("id=\"logout\"", await response.Content.ReadAsStringAsync());
        return browser;
    }

    public HttpClient ApiClient() =>
        Api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    public async Task<HttpClient> SignedInApiClientAsync(string email)
    {
        var client = ApiClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        response.EnsureSuccessStatusCode();
        var token = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return client;
    }

    public async ValueTask DisposeAsync()
    {
        if (Mvc is not null) await Mvc.DisposeAsync();
        if (Api is not null) await Api.DisposeAsync();
        if (_pgBouncer is not null) await _pgBouncer.DisposeAsync();
        if (_postgres is not null) await _postgres.DisposeAsync();
        await _mailpit.DisposeAsync();
        await _network.DisposeAsync();
        if (Directory.Exists(UploadPath)) Directory.Delete(UploadPath, recursive: true);
    }
}

internal static partial class BrowserExtensions
{
    /// <summary>Opens a page with a form and posts the fields to the same address with its anti-forgery token.</summary>
    public static async Task<HttpResponseMessage> SubmitAsync(
        this HttpClient browser, string url, Dictionary<string, string> fields, string? formPage = null)
    {
        fields["__RequestVerificationToken"] = await browser.TokenAsync(formPage ?? url);
        return await browser.PostAsync(url, new FormUrlEncodedContent(fields));
    }

    /// <summary>Goes through the steps of the MVC checkout. Answers with the page after "Place order".</summary>
    public static async Task<string> CheckOutAsync(this HttpClient browser, Dictionary<string, string> address)
    {
        await browser.SubmitAsync("/Checkout/Address", address);
        await browser.SubmitAsync("/Checkout/Delivery", new() { ["Delivery"] = "Standard", ["Payment"] = "BankTransfer" });
        return await browser.PlaceOrderAsync();
    }

    /// <summary>The last step, with the total that the page shows.</summary>
    public static async Task<string> PlaceOrderAsync(this HttpClient browser)
    {
        var html = await browser.GetStringAsync("/Checkout/Review");
        var total = Regex.Match(html, "name=\"ExpectedTotal\" value=\"([^\"]+)\"");
        Assert.True(total.Success, "The checkout did not reach its last step");
        var response = await browser.SubmitAsync("/Checkout/Review", new() { ["ExpectedTotal"] = total.Groups[1].Value });
        return await response.Content.ReadAsStringAsync();
    }

    public static async Task<string> TokenAsync(this HttpClient browser, string page)
    {
        var html = await browser.GetStringAsync(page);
        var match = TokenPattern().Match(html);
        Assert.True(match.Success, $"No form on {page}");
        return match.Groups[1].Value;
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenPattern();
}
