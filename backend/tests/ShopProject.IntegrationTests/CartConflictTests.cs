using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ShopProject.Application.Abstractions;
using ShopProject.Domain.Common;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;
using ShopProject.Infrastructure.Persistence;

namespace ShopProject.IntegrationTests;

/// <summary>
/// Two requests that change one cart at the same moment. Most tests force the worst order: the second request does all its
/// work after the first has read the cart and before it saves.
/// </summary>
public sealed class CartConflictTests : IAsyncDisposable
{
    private const int Phone = 1, Tee = 11; // 699.00 and 19.99
    private const string Conflict = "changed at the same moment";
    private const string Moved = "moved to your account";
    private readonly ShopFixture _shop;
    private readonly BeforeSave _beforeSave = new();
    private readonly WarningLog _log = new();
    private readonly WebApplicationFactory<Api.Program> _api;
    private readonly HttpClient _client;
    private readonly HttpClient _rival;
    private readonly string _email = $"{Guid.NewGuid():N}@example.com";

    public CartConflictTests(ShopFixture shop)
    {
        _shop = shop;
        _api = shop.Api.WithWebHostBuilder(web =>
            web.ConfigureTestServices(services => services.AddSingleton<IInterceptor>(_beforeSave).AddSingleton<ILoggerProvider>(_log)));
        _client = _api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        _rival = shop.ApiClient();
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Theory]
    [InlineData(new[] { Phone }, 3)]
    [InlineData(new[] { Tee }, 2)] // a new line for both
    [InlineData(new int[0], 2)] // a new cart for both
    public async Task Both_added_products_count(int[] before, int phones)
    {
        var cart = await CartWithAsync(before);
        _beforeSave.Once(() => AddAsync(_rival, cart, Phone));

        await AddAsync(_client, cart, Phone);

        Assert.Equal(phones, (await LinesAsync(cart)).Single(l => l.Product == Phone).Quantity);
    }

    [Fact]
    public async Task Both_removed_products_count()
    {
        var cart = await CartWithAsync(Phone, Phone, Phone);
        _beforeSave.Once(() => RemoveAsync(_rival, cart, Phone));

        await RemoveAsync(_client, cart, Phone);

        Assert.Equal([(Phone, 1)], await LinesAsync(cart));
    }

    /// <param name="old">Carts from before the time of the last change was kept: emptying one changes nothing but its items.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Removing_the_last_one_leaves_one_that_was_just_added(bool old)
    {
        var cart = await CartWithAsync(Phone);
        var id = cart.Split('/')[^1];
        if (old) await _shop.QueryAsync(db => db.ShoppingCarts.Where(c => c.SessionId == id)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.LastChangedAt, (DateTime?)null)));
        _beforeSave.Once(() => AddAsync(_rival, cart, Phone));

        await RemoveAsync(_client, cart, Phone);

        Assert.Equal([(Phone, 1)], await LinesAsync(cart));
    }

    [Fact]
    public async Task Codes_points_and_choices_keep_each_other()
    {
        var codes = new[] { await NewCodeAsync(), await NewCodeAsync() };
        var cart = await CartWithAsync(Phone);

        _beforeSave.Once(() => OkAsync(_rival.PostAsJsonAsync($"{cart}/codes", new { code = codes[0] })));
        await OkAsync(_client.PostAsJsonAsync($"{cart}/codes", new { code = codes[1] }));
        _beforeSave.Once(() => OkAsync(_rival.PutAsync($"{cart}/points/900001", null)));
        await OkAsync(_client.PutAsync($"{cart}/points/900002", null));
        _beforeSave.Once(() => AddAsync(_rival, cart, Tee));
        await OkAsync(_client.PutAsJsonAsync($"{cart}/choices", new { delivery = "Express", payment = "CashOnDelivery" }));

        var saved = await FindAsync(cart);
        Assert.Equal(codes.Order(), saved!.Codes.Order());
        Assert.Equal([900001, 900002], saved.RedeemedOfferIds.Order());
        Assert.Equal((DeliveryMethod.Express, PaymentMethod.CashOnDelivery, 2), (saved.Delivery, saved.Payment, saved.Items.Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)] // both create the saved cart
    public async Task Two_sign_ins_keep_both_carts(bool saved)
    {
        await RegisterAsync();
        if (saved) await MergeAsync(_rival, await CartWithAsync(Phone));
        var (first, second) = (await CartWithAsync(Phone), await CartWithAsync(Phone, Tee));
        _beforeSave.Once(() => MergeAsync(_rival, first));

        var merged = await MergeAsync(_client, second);

        Assert.Equal([(Phone, saved ? 3 : 2), (Tee, 1)], await LinesAsync(merged));
    }

    [Fact]
    public async Task Signing_in_twice_with_the_same_cart_adds_it_once()
    {
        await RegisterAsync();
        await MergeAsync(_rival, await CartWithAsync(Phone));
        var visitor = await CartWithAsync(Phone);
        _beforeSave.Once(() => MergeAsync(_rival, visitor));

        Assert.Equal([(Phone, 2)], await LinesAsync(await MergeAsync(_client, visitor)));
    }

    [Theory]
    [InlineData(Phone)]
    [InlineData(Tee)]
    public async Task A_product_added_while_signing_in_moves_along(int product)
    {
        await RegisterAsync();
        var visitor = await CartWithAsync(Phone);
        _beforeSave.Once(() => AddAsync(_rival, visitor, product));

        var lines = await LinesAsync(await MergeAsync(_client, visitor));

        Assert.Equal(2, lines.Sum(l => l.Quantity));
        Assert.Contains(lines, l => l.Product == product);
    }

    /// <summary>The visitor's cart is gone when the change is tried again. Without a sign-in nobody may touch the saved one.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_visitor_whose_cart_moves_during_a_change_is_told(bool add)
    {
        await RegisterAsync();
        _client.DefaultRequestHeaders.Authorization = null;
        var visitor = await CartWithAsync(Phone, Phone);
        var saved = "";
        _beforeSave.Once(async () => saved = await MergeAsync(_rival, visitor));

        var response = add
            ? await _client.PostAsJsonAsync($"{visitor}/items", new { productId = Tee })
            : await _client.DeleteAsync($"{visitor}/items/{Phone}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(Moved, await response.Content.ReadAsStringAsync());
        Assert.Null(await FindAsync(visitor));
        Assert.Equal([(Phone, 2)], await LinesAsync(saved));
    }

    /// <param name="during">The cart moves while the change runs, or has moved before it began, for example in another tab.</param>
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task A_customer_whose_cart_has_moved_changes_the_saved_one(bool add, bool during)
    {
        await RegisterAsync();
        var visitor = await CartWithAsync(Phone, Phone);
        var saved = "";
        if (during) _beforeSave.Once(async () => saved = await MergeAsync(_rival, visitor));
        else saved = await MergeAsync(_rival, visitor);

        var response = await OkAsync(add
            ? _client.PostAsJsonAsync($"{visitor}/items", new { productId = Tee })
            : _client.DeleteAsync($"{visitor}/items/{Phone}"));

        // The answer names the cart that was changed, so that the browser goes on with it.
        Assert.Equal(saved, AddressOf(await response.Content.ReadFromJsonAsync<JsonElement>()));
        Assert.Null(await FindAsync(visitor));
        Assert.Equal(add ? [(Phone, 2), (Tee, 1)] : [(Phone, 1)], await LinesAsync(saved));
    }

    [Fact]
    public async Task The_mvc_shop_goes_on_with_the_saved_cart_too()
    {
        await RegisterAsync();
        var browser = await _shop.SignedInBrowserAsync(_email);
        // Another id than the one in the browser's cookie.
        var saved = Guid.NewGuid().ToString();
        Assert.Equal(1, await _shop.QueryAsync(db => db.ShoppingCarts.Where(c => db.Users.Any(u => u.Email == _email && u.Id == c.UserId))
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.SessionId, saved))));

        var page = await browser.GetStringAsync($"/ShoppingCart/AddToShoppingCart?productId={Tee}");

        Assert.Equal([(Tee, 1)], await LinesAsync($"/api/carts/{saved}"));
        // The page after it shows the saved cart, so the browser has its id.
        Assert.Contains("Aurora One Case", page);
    }

    /// <summary>The total is the same as before, but the credit is gone.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Credit_that_another_order_used_is_not_charged_unseen(bool during)
    {
        await RegisterAsync();
        await _shop.QueryAsync(db => db.Customers.Where(c => c.Email == _email).ExecuteUpdateAsync(set => set.SetProperty(c => c.Credit, 50m)));
        var (first, second) = (await CartWithAsync(Phone), await CartWithAsync(Phone));
        foreach (var cart in new[] { first, second })
            await OkAsync(_rival.PutAsJsonAsync($"{cart}/choices", new { delivery = "Standard", payment = "BankTransfer", useCredit = true }));
        if (during) _beforeSave.Once(() => OkAsync(OrderAsync(_rival, first, 699m)));
        else await OkAsync(OrderAsync(_rival, first, 699m, 649m));

        var response = await OrderAsync(_client, second, 699m, during ? null : 649m);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Check the new total", await response.Content.ReadAsStringAsync());
        Assert.Equal(649m, Assert.Single(await OrdersAsync()).AmountDue);
        Assert.Equal([(Phone, 1)], await LinesAsync(second));
    }

    [Fact]
    public async Task The_last_gift_that_another_order_took_is_not_missing_unseen()
    {
        var code = await NewCodeAsync(new OfferRule
        {
            Type = OfferType.Gift, Required = new() { Products = [Phone] }, Rewarded = new() { Products = [Tee] },
            Activation = OfferActivation.CouponCode
        }, maxUses: 1);
        var (first, second) = (await CartWithAsync(Phone), await CartWithAsync(Phone));
        foreach (var cart in new[] { first, second }) await OkAsync(_rival.PostAsJsonAsync($"{cart}/codes", new { code }));
        _beforeSave.Once(() => OkAsync(OrderAsync(_rival, first, 699m)));

        var response = await OrderAsync(_client, second, 699m);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Check the new total", await response.Content.ReadAsStringAsync());
        Assert.Single(await OrdersAsync());
        Assert.Equal([(Phone, 1)], await LinesAsync(second));
    }

    /// <summary>PostgreSQL refuses the save itself, as it does with a deadlock. No cart is involved, so the text must not name one.</summary>
    [Fact]
    public async Task A_conflict_that_postgresql_finds_is_told_without_naming_an_order()
    {
        var code = await NewCodeAsync();
        await using var scope = _shop.Api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead);
        var offer = await db.Offers.SingleAsync(o => o.Code == code);
        await _shop.QueryAsync(other => other.Offers.Where(o => o.Code == code).ExecuteUpdateAsync(set => set.SetProperty(o => o.Title, "Rival")));
        db.Entry(offer).Property(o => o.Title).IsModified = true;

        var refused = await Assert.ThrowsAnyAsync<DomainException>(() =>
            scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync());

        Assert.Equal(Npgsql.PostgresErrorCodes.SerializationFailure, Assert.IsType<Npgsql.PostgresException>(refused.GetBaseException()).SqlState);
        Assert.Contains(Conflict, refused.Message);
        Assert.DoesNotContain("order", refused.Message);
    }

    [Theory]
    [InlineData(Phone)]
    [InlineData(Tee)]
    public async Task An_order_at_the_old_price_is_refused_and_the_added_product_stays(int product)
    {
        var cart = await CartWithAsync(Phone);
        _beforeSave.Once(() => AddAsync(_rival, cart, product));

        var response = await OrderAsync(_client, cart, 699m);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("price of your cart has changed", await response.Content.ReadAsStringAsync());
        Assert.Equal(2, (await LinesAsync(cart)).Sum(l => l.Quantity));
        Assert.Empty(await OrdersAsync());
    }

    [Fact]
    public async Task An_order_without_an_expected_price_is_refused_too_when_a_product_is_added_meanwhile()
    {
        var cart = await CartWithAsync(Phone);
        _beforeSave.Once(() => AddAsync(_rival, cart, Phone));

        var response = await OrderAsync(_client, cart);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Check the new total", await response.Content.ReadAsStringAsync());
        Assert.Equal([(Phone, 2)], await LinesAsync(cart));
        Assert.Empty(await OrdersAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)] // an account that never needed benefits before: both requests add them
    public async Task Two_orders_from_one_cart_are_one_order(bool hasBenefits)
    {
        await RegisterAsync();
        if (!hasBenefits) await _shop.QueryAsync(db => db.Customers.Where(c => c.Email == _email).ExecuteDeleteAsync());
        var cart = await CartWithAsync(Phone);
        _beforeSave.Once(() => OkAsync(OrderAsync(_rival, cart, 699m)));

        var response = await OrderAsync(_client, cart, 699m);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Your cart is empty.", await response.Content.ReadAsStringAsync());
        Assert.Single(await OrdersAsync());
        Assert.Equal(699, await _shop.QueryAsync(db => db.Customers.Where(c => c.Email == _email).Select(c => c.Points).SingleAsync()));
        Assert.Single(await _shop.EmailsAsync(_email), e => e.Subject.StartsWith("Your order"));
    }

    /// <summary>The repeated attempt must not send the email or count the points of the first one as well.</summary>
    [Fact]
    public async Task A_repeated_order_counts_once()
    {
        await RegisterAsync();
        var cart = await CartWithAsync(Phone);
        // A change that leaves the price alone.
        _beforeSave.Once(() => OkAsync(_rival.PutAsJsonAsync($"{cart}/choices", new { delivery = "Standard", payment = "CashOnDelivery" })));

        await OkAsync(OrderAsync(_client, cart, 699m));

        Assert.Equal(PaymentMethod.CashOnDelivery, Assert.Single(await OrdersAsync()).Payment);
        Assert.Equal(699, await _shop.QueryAsync(db => db.Customers.Where(c => c.Email == _email).Select(c => c.Points).SingleAsync()));
        Assert.Single(await _shop.EmailsAsync(_email), e => e.Subject.StartsWith("Your order"));
    }

    [Fact]
    public async Task After_too_many_conflicts_the_customer_is_told()
    {
        var cart = await CartWithAsync(Phone);
        var attempts = 0;
        _beforeSave.Always(() =>
        {
            attempts++;
            return AddAsync(_rival, cart, Tee);
        });

        var response = await _client.PostAsJsonAsync($"{cart}/items", new { productId = Phone });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(Conflict, await response.Content.ReadAsStringAsync());
        Assert.InRange(attempts, 2, 20);
        Assert.Contains(_log.Warnings, w => w.Contains($"{attempts} attempts"));
        Assert.Equal([(Phone, 1), (Tee, attempts)], await LinesAsync(cart));
    }

    [Fact]
    public async Task The_mvc_shop_tells_it_too_also_when_removing()
    {
        await using var mvc = _shop.Mvc.WithWebHostBuilder(web =>
            web.ConfigureTestServices(services => services.AddSingleton<IInterceptor>(_beforeSave)));
        var browser = mvc.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var added = await browser.GetAsync($"/ShoppingCart/AddToShoppingCart?productId={Phone}");
        added.EnsureSuccessStatusCode();
        var id = await _shop.QueryAsync(db => db.ShoppingCarts.OrderByDescending(c => c.Id).Select(c => c.SessionId).FirstAsync());
        _beforeSave.Always(() => AddAsync(_rival, $"/api/carts/{id}", Tee));

        var response = await browser.GetAsync($"/ShoppingCart/RemoveFromShoppingCart?productId={Phone}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(Conflict, await response.Content.ReadAsStringAsync());
        Assert.Contains((Phone, 1), await LinesAsync($"/api/carts/{id}"));
    }

    [Fact]
    public async Task Many_quick_clicks_all_count_in_both_shops()
    {
        var cart = await CartWithAsync();
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => AddAsync(_rival, cart, Phone)));
        Assert.Equal([(Phone, 8)], await LinesAsync(cart));

        var browser = _shop.Browser();
        await browser.GetAsync($"/ShoppingCart/AddToShoppingCart?productId={Tee}");
        await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
            (await browser.GetAsync($"/ShoppingCart/AddToShoppingCart?productId={Tee}")).EnsureSuccessStatusCode()));
        var id = await _shop.QueryAsync(db => db.ShoppingCarts.OrderByDescending(c => c.Id).Select(c => c.SessionId).FirstAsync());
        Assert.Equal([(Tee, 9)], await LinesAsync($"/api/carts/{id}"));
    }

    [Fact]
    public async Task Many_sign_ins_keep_every_cart()
    {
        await RegisterAsync();
        var saved = await MergeAsync(_rival, await CartWithAsync(Phone));
        var visitors = new List<string>();
        for (var i = 0; i < 6; i++) visitors.Add(await CartWithAsync(Phone, Tee));

        await Task.WhenAll(visitors.Select(v => MergeAsync(_rival, v)));

        Assert.Equal([(Phone, 7), (Tee, 6)], await LinesAsync(saved));
    }

    /// <summary>Everything at once: what was put in is either in an order or still in the cart.</summary>
    [Fact]
    public async Task Orders_and_clicks_at_once_lose_nothing()
    {
        var cart = await CartWithAsync(Phone);

        await Task.WhenAll([
            .. Enumerable.Range(0, 5).Select(_ => AddAsync(_rival, cart, Phone)),
            .. Enumerable.Range(0, 3).Select(_ => OrderAsync(_rival, cart))]);

        var ordered = (await OrdersAsync()).SelectMany(o => o.Lines).Sum(l => l.Quantity);
        Assert.Equal(6, ordered + (await LinesAsync(cart)).Sum(l => l.Quantity));
    }

    /// <summary>A visitor's cart. What a signed-in client adds to an unknown cart goes to the saved one.</summary>
    private async Task<string> CartWithAsync(params int[] products)
    {
        var visitor = _shop.ApiClient();
        var cart = await ShopApiTests.NewCartAsync(visitor);
        foreach (var product in products) await AddAsync(visitor, cart, product);
        return cart;
    }

    private static Task AddAsync(HttpClient client, string cart, int productId) =>
        OkAsync(client.PostAsJsonAsync($"{cart}/items", new { productId }));

    private static Task RemoveAsync(HttpClient client, string cart, int productId) =>
        OkAsync(client.DeleteAsync($"{cart}/items/{productId}"));

    /// <summary>What both shops do after signing in. Answers with the address of the saved cart.</summary>
    private static async Task<string> MergeAsync(HttpClient client, string cart)
    {
        var response = await OkAsync(client.PostAsJsonAsync("/api/carts/mine", new { cartId = Guid.Parse(cart.Split('/')[^1]) }));
        return AddressOf(await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    private static string AddressOf(JsonElement cart) => $"/api/carts/{cart.GetProperty("id").GetGuid()}";

    private Task<HttpResponseMessage> OrderAsync(HttpClient client, string cart, decimal? expectedTotal = null, decimal? expectedAmountDue = null) =>
        client.PostAsJsonAsync("/api/orders", new
        {
            cartId = Guid.Parse(cart.Split('/')[^1]), firstName = "Ada", lastName = "Lovelace", email = _email,
            addressLine1 = "1 Main St", zipCode = "12345", city = "Athens", country = "Greece", expectedTotal, expectedAmountDue
        });

    /// <summary>A new account, to which both clients are signed in.</summary>
    private async Task RegisterAsync()
    {
        var account = new { email = _email, password = ShopFixture.Password };
        await OkAsync(_rival.PostAsJsonAsync("/api/auth/register", account));
        foreach (var client in new[] { _client, _rival })
        {
            var login = await OkAsync(client.PostAsJsonAsync("/api/auth/login", account));
            var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
            client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        }
    }

    private Task<string> NewCodeAsync(OfferRule? rule = null, int? maxUses = null) => _shop.QueryAsync(async db =>
    {
        var code = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        db.Add(new Offer(new OfferDetails($"Offer {code}", "-", DateTime.Today.AddDays(-2), DateTime.Today.AddDays(2), true, false,
            rule ?? new OfferRule { Type = OfferType.Basket, Value = 10, Activation = OfferActivation.CouponCode }, code, maxUses)));
        await db.SaveChangesAsync();
        return code;
    });

    private static async Task<HttpResponseMessage> OkAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return response;
    }

    private Task<ShoppingCart?> FindAsync(string cart)
    {
        var id = cart.Split('/')[^1];
        return _shop.QueryAsync(db => db.ShoppingCarts.Include(c => c.Items).SingleOrDefaultAsync(c => c.SessionId == id));
    }

    private async Task<List<(int Product, int Quantity)>> LinesAsync(string cart) =>
        [.. ((await FindAsync(cart))?.Items ?? []).Select(i => (i.ProductId, i.Quantity)).Order()];

    private Task<List<Order>> OrdersAsync() =>
        _shop.QueryAsync(db => db.Orders.Include(o => o.Lines).Where(o => o.Customer.Email == _email).ToListAsync());

    private sealed class WarningLog : ILoggerProvider, ILogger
    {
        public System.Collections.Concurrent.ConcurrentQueue<string> Warnings { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => level == LogLevel.Warning;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> text)
        {
            if (IsEnabled(level)) Warnings.Enqueue(text(state, error));
        }

        public void Dispose() { }
    }

    /// <summary>Lets something else happen just before a request saves the cart it has read.</summary>
    private sealed class BeforeSave : SaveChangesInterceptor
    {
        private Func<Task>? _always;
        private Func<Task>? _once;

        public void Once(Func<Task> work) => _once = work;
        public void Always(Func<Task> work) => _always = work;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!eventData.Context!.ChangeTracker.Entries<ShoppingCart>().Any()) return result;
            var work = Interlocked.Exchange(ref _once, null) ?? _always;
            if (work is not null) await work();
            return result;
        }
    }
}
