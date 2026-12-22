using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Application.Ordering;
using ShopProject.Application.Promotions;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;

namespace ShopProject.Application.Tests;

public class OrderingTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private static readonly ShopSettings Settings = new() { StandardDelivery = 0, ExpressDelivery = 10 };

    private readonly InMemoryCarts _carts = new();
    private readonly InMemoryOffers _offers = new();
    private readonly InMemoryCustomers _customers = new();
    private readonly FixedClock _clock;
    private readonly InMemoryRepository<Product> _products = new();
    private readonly InMemoryRepository<Order> _orders = new();
    private readonly CountingUnitOfWork _unitOfWork = new();
    private readonly RecordingNotifier _notifier;
    private readonly RecordingOutbox _outbox = new();
    private readonly ShoppingCartService _cartService;
    private readonly CheckoutService _checkout;

    public OrderingTests()
    {
        _products.With(NewProduct("Phone", 100m), NewProduct("Case", 9.99m));
        _clock = new FixedClock(Now);
        var pricing = new CartPricing(
            new InMemorySearch(_products), new InMemoryRepository<ShopCategory>(), _offers, _customers, Settings, _clock);
        _cartService = new ShoppingCartService(_carts, _products, _offers, pricing, _unitOfWork, Settings, _clock);
        _notifier = new RecordingNotifier(_unitOfWork);
        _checkout = new CheckoutService(
            _carts, _products, _orders, _offers, _customers, pricing, _unitOfWork, _notifier, _outbox, _clock);
    }

    private static Product NewProduct(string title, decimal price) =>
        new(new ProductDetails(title, null, 1, price, null, 0, true, false, false));

    private static OrderModel Customer() => new()
    {
        FirstName = "Ada", LastName = "Lovelace", AddressLine1 = "1 Main St", ZipCode = "12345",
        City = "Athens", Email = "ada@example.com", Country = "Greece",
        OrderTotal = 0.01m // must be ignored at checkout
    };

    [Fact]
    public async Task Cart_shows_titles_prices_and_total()
    {
        await _cartService.AddAsync("s", 1);
        await _cartService.AddAsync("s", 2);
        await _cartService.AddAsync("s", 2);

        var cart = await _cartService.GetAsync("s");

        Assert.Equal(["Phone", "Case"], cart.Lines.Select(l => l.Title));
        Assert.Equal(119.98m, cart.Total);
    }

    [Fact]
    public async Task The_customer_gets_an_email_with_the_order()
    {
        await _cartService.AddAsync("s", 1);
        await _cartService.AddAsync("s", 2);
        await _cartService.AddAsync("s", 2);
        var customer = Customer();
        customer.FirstName = "Ada <b>";

        var id = await _checkout.PlaceOrderAsync("s", customer);

        var email = Assert.Single(_outbox.Messages);
        Assert.Equal("ada@example.com", email.To);
        Assert.Equal($"Your order {id}", email.Subject);
        foreach (var text in new[] { "Ada &lt;b&gt;", "Phone", "€100.00", "2 × Case", "€19.98", "€119.98", "Bank transfer", "1 Main St", "Athens" })
            Assert.Contains(text, email.Html);
        Assert.DoesNotContain("<b>", email.Html);
    }

    [Fact]
    public async Task A_refused_order_sends_no_email()
    {
        await _cartService.AddAsync("s", 1);
        var customer = Customer();
        customer.ExpectedTotal = 1;

        await Assert.ThrowsAsync<DomainException>(() => _checkout.PlaceOrderAsync("s", customer));

        Assert.Empty(_outbox.Messages);
    }

    [Fact]
    public async Task Carts_of_different_sessions_are_separate()
    {
        await _cartService.AddAsync("one", 1);

        Assert.Empty((await _cartService.GetAsync("two")).Lines);
    }

    [Fact]
    public async Task Unknown_product_cannot_be_added()
    {
        await Assert.ThrowsAsync<DomainException>(() => _cartService.AddAsync("s", 999));
        Assert.Empty(_carts.Items);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Unpublished_and_deleted_products_cannot_be_added(bool published, bool deleted)
    {
        _products.With(new Product(new ProductDetails("Hidden", null, 1, 5m, null, 0, published, deleted, false)));

        await Assert.ThrowsAsync<DomainException>(() => _cartService.AddAsync("s", _products.Items[^1].Id));
        Assert.Empty(_carts.Items);
    }

    [Fact]
    public async Task Removing_from_a_cart_that_does_not_exist_does_nothing()
    {
        await _cartService.RemoveOneAsync("nobody", 1);

        Assert.Empty(_carts.Items);
    }

    [Fact]
    public async Task Checkout_creates_a_priced_order_and_empties_the_cart_in_one_save()
    {
        await _cartService.AddAsync("s", 1);
        var savesBefore = _unitOfWork.Saves;

        await _checkout.PlaceOrderAsync("s", Customer());

        var order = Assert.Single(_orders.Items);
        Assert.Equal(100m, order.Total);
        Assert.Equal(100m, Assert.Single(order.Lines).Price);
        Assert.Equal(Now.UtcDateTime, order.PlacedAt);
        Assert.True(Assert.Single(_carts.Items).IsEmpty);
        Assert.Equal(savesBefore + 1, _unitOfWork.Saves);
    }

    [Fact]
    public async Task Checkout_announces_the_order_once_it_is_saved()
    {
        await _cartService.AddAsync("s", 1);

        var id = await _checkout.PlaceOrderAsync("s", Customer());

        var (order, savesBefore) = Assert.Single(_notifier.Sent);
        Assert.Equal(new OrderPlaced(id, "Ada Lovelace", 100m), order);
        Assert.Equal(_unitOfWork.Saves, savesBefore);
    }

    [Fact]
    public async Task A_rejected_order_is_not_announced()
    {
        await _cartService.AddAsync("s", 1);
        var customer = Customer();
        customer.City = "";

        await Assert.ThrowsAsync<DomainException>(() => _checkout.PlaceOrderAsync("s", customer));

        Assert.Empty(_notifier.Sent);
    }

    [Fact]
    public async Task Offers_start_and_end_in_the_time_zone_of_the_shop()
    {
        // 03:04 UTC is 05:04 in Athens.
        var start = new DateTime(2026, 1, 2, 5, 0, 0);
        _offers.Add(new Offer(new OfferDetails("Morning", "-", start, start.AddHours(1), true, false,
            new OfferRule { Type = OfferType.Basket, Value = 10 })));
        await _cartService.AddAsync("s", 1);
        Assert.Equal(90m, (await _cartService.GetAsync("s")).Total);

        _clock.Now = Now.AddHours(1);
        Assert.Equal(100m, (await _cartService.GetAsync("s")).Total);
    }

    [Fact]
    public async Task Coming_back_to_an_abandoned_cart_is_rewarded_even_after_adding_more()
    {
        _offers.Add(new Offer(new OfferDetails("Back again", "-", DateTime.MinValue, DateTime.MaxValue, true, false,
            new OfferRule { Type = OfferType.Basket, Value = 5, Audience = OfferAudience.AbandonedCart, IdleHours = 24 })));
        await _cartService.AddAsync("s", 1);
        Assert.Equal(100m, (await _cartService.GetAsync("s")).Total);

        _clock.Now = Now.AddHours(25);
        await _cartService.AddAsync("s", 1);

        Assert.Equal(190m, (await _cartService.GetAsync("s")).Total);
    }

    [Fact]
    public async Task Every_template_becomes_a_valid_offer_once_its_blanks_are_filled_in()
    {
        var mapper = new OfferMapper();
        foreach (var template in OfferTemplates.Groups.SelectMany(g => g.Templates))
        {
            var model = new OfferModel
            {
                Title = template.Title, Description = template.Example, RequiredProducts = [1, 2], RewardedProducts = [3], CustomerIds = [1]
            };
            foreach (var (name, value) in template.Fields.Where(f => f.Key != "Hours"))
            {
                var property = typeof(OfferModel).GetProperty(name)!;
                property.SetValue(model, System.ComponentModel.TypeDescriptor.GetConverter(property.PropertyType).ConvertFromInvariantString(value));
            }

            var offer = await mapper.CreateAsync(model, default);

            Assert.NotEmpty(OfferText.Describe(offer));
        }
    }

    [Fact]
    public async Task Checkout_without_a_cart_is_rejected()
    {
        await Assert.ThrowsAsync<DomainException>(() => _checkout.PlaceOrderAsync("s", Customer()));
        Assert.Empty(_orders.Items);
    }
}
