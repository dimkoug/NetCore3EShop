using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;
using ShopProject.Domain.Ordering;

namespace ShopProject.Application.Ordering;

/// <summary>Filling and showing the cart of a browser session.</summary>
public interface IShoppingCartService
{
    Task<CartModel> GetAsync(string sessionId, CancellationToken ct = default);
    Task AddAsync(string sessionId, int productId, CancellationToken ct = default);
    Task RemoveOneAsync(string sessionId, int productId, CancellationToken ct = default);
}

public sealed class ShoppingCartService(
    IShoppingCartRepository carts, IRepository<Product> products, IUnitOfWork unitOfWork) : IShoppingCartService
{
    public async Task<CartModel> GetAsync(string sessionId, CancellationToken ct = default)
    {
        var cart = await carts.FindBySessionAsync(sessionId, ct);
        if (cart is null || cart.IsEmpty) return new CartModel([]);

        var byId = (await products.FindManyAsync([.. cart.Items.Select(i => i.ProductId)], ct)).ToDictionary(p => p.Id);
        return new CartModel([.. cart.Items
            // a product may have been removed since it was put in the cart
            .Where(i => byId.ContainsKey(i.ProductId))
            .Select(i => new CartLineModel(i.ProductId, byId[i.ProductId].Title, byId[i.ProductId].Price, i.Quantity))]);
    }

    public async Task AddAsync(string sessionId, int productId, CancellationToken ct = default)
    {
        if (!await products.ExistsAsync(productId, ct)) throw new DomainException("This product no longer exists.");

        var cart = await carts.FindBySessionAsync(sessionId, ct);
        if (cart is null) carts.Add(cart = new ShoppingCart(sessionId));
        cart.Add(productId);
        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task RemoveOneAsync(string sessionId, int productId, CancellationToken ct = default)
    {
        if (await carts.FindBySessionAsync(sessionId, ct) is not { } cart) return;
        cart.RemoveOne(productId);
        await unitOfWork.SaveChangesAsync(ct);
    }
}

/// <summary>Turns a cart into an order.</summary>
public interface ICheckoutService
{
    /// <returns>The id of the new order.</returns>
    /// <exception cref="DomainException">The cart is empty or the customer details are incomplete.</exception>
    Task<int> PlaceOrderAsync(string sessionId, OrderModel customer, CancellationToken ct = default);
}

public sealed class CheckoutService(
    IShoppingCartRepository carts,
    IRepository<Product> products,
    IRepository<Order> orders,
    IUnitOfWork unitOfWork,
    IOrderNotifier notifier,
    TimeProvider clock) : ICheckoutService
{
    public async Task<int> PlaceOrderAsync(string sessionId, OrderModel customer, CancellationToken ct = default)
    {
        var cart = await carts.FindBySessionAsync(sessionId, ct) ?? throw new DomainException("Your cart is empty.");
        var ordered = await products.FindManyAsync([.. cart.Items.Select(i => i.ProductId)], ct);

        var order = Order.Place(OrderMapper.ToCustomer(customer), cart, ordered, clock.GetUtcNow().UtcDateTime);

        // Saved together, so a failure can neither lose the cart nor leave it full after ordering.
        orders.Add(order);
        cart.Clear();
        await unitOfWork.SaveChangesAsync(ct);

        await notifier.OrderPlacedAsync(new OrderPlaced(order.Id, $"{customer.FirstName} {customer.LastName}", order.Total));
        return order.Id;
    }
}

/// <summary>
/// For the owner's order screens. Orders from the shop itself are made by <see cref="CheckoutService"/>.
/// </summary>
public sealed class OrderMapper : IEntityMapper<Order, OrderModel>
{
    public OrderModel ToModel(Order e) => new()
    {
        Id = e.Id, FirstName = e.Customer.FirstName, LastName = e.Customer.LastName,
        AddressLine1 = e.Customer.AddressLine1, AddressLine2 = e.Customer.AddressLine2,
        ZipCode = e.Customer.ZipCode, City = e.Customer.City, Email = e.Customer.Email, State = e.Customer.State,
        PhoneNumber = e.Customer.PhoneNumber, Country = e.Customer.Country,
        OrderTotal = e.Total, OrderPlaced = e.PlacedAt
    };

    public Task<Order> CreateAsync(OrderModel m, CancellationToken ct) =>
        Task.FromResult(Order.Record(ToCustomer(m), m.OrderTotal, AsUtc(m.OrderPlaced)));

    public Task ApplyAsync(OrderModel m, Order e, CancellationToken ct)
    {
        e.Revise(ToCustomer(m), m.OrderTotal, AsUtc(m.OrderPlaced));
        return Task.CompletedTask;
    }

    internal static CustomerDetails ToCustomer(OrderModel m) => new(
        m.FirstName, m.LastName, m.AddressLine1, m.AddressLine2, m.ZipCode, m.City, m.Email, m.State, m.PhoneNumber,
        m.Country);

    /// <summary>The form shows and accepts UTC, but posted values arrive without a kind.</summary>
    private static DateTime AsUtc(DateTime value) =>
        value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
