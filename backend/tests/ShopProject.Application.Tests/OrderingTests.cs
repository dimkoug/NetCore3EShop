using ShopProject.Application.Abstractions;
using ShopProject.Application.Models;
using ShopProject.Application.Ordering;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;
using ShopProject.Domain.Ordering;

namespace ShopProject.Application.Tests;

public class OrderingTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private readonly InMemoryCarts _carts = new();
    private readonly InMemoryRepository<Product> _products = new();
    private readonly InMemoryRepository<Order> _orders = new();
    private readonly CountingUnitOfWork _unitOfWork = new();
    private readonly RecordingNotifier _notifier;
    private readonly ShoppingCartService _cartService;
    private readonly CheckoutService _checkout;

    public OrderingTests()
    {
        _products.With(NewProduct("Phone", 100m), NewProduct("Case", 9.99m));
        _cartService = new ShoppingCartService(_carts, _products, _unitOfWork);
        _notifier = new RecordingNotifier(_unitOfWork);
        _checkout = new CheckoutService(_carts, _products, _orders, _unitOfWork, _notifier, new FixedClock(Now));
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
    public async Task Checkout_without_a_cart_is_rejected()
    {
        await Assert.ThrowsAsync<DomainException>(() => _checkout.PlaceOrderAsync("s", Customer()));
        Assert.Empty(_orders.Items);
    }
}
