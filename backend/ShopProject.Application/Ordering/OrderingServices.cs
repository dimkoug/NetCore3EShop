using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Application.Promotions;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;
using ShopProject.Domain.Customers;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;

namespace ShopProject.Application.Ordering;

/// <summary>Filling, pricing and showing a cart.</summary>
public interface IShoppingCartService
{
    /// <param name="userId">The signed-in account, for offers that depend on the customer.</param>
    Task<CartModel> GetAsync(string sessionId, string? userId = null, CancellationToken ct = default);

    /// <summary>The number of products, without working out the price.</summary>
    Task<int> CountAsync(string sessionId, CancellationToken ct = default);

    /// <exception cref="DomainException">The product does not exist, or the public may not see it.</exception>
    Task AddAsync(string sessionId, int productId, int quantity = 1, CancellationToken ct = default);
    Task RemoveAsync(string sessionId, int productId, int quantity = 1, CancellationToken ct = default);

    Task ChooseAsync(
        string sessionId, DeliveryMethod delivery, PaymentMethod payment, bool useCredit, CancellationToken ct = default);

    /// <summary>Adds a coupon code or voucher.</summary>
    /// <exception cref="DomainException">No active offer has this code.</exception>
    Task EnterCodeAsync(string sessionId, string code, CancellationToken ct = default);
    Task RemoveCodeAsync(string sessionId, string code, CancellationToken ct = default);

    /// <summary>Chooses, or no longer chooses, an offer that costs points. They are taken when the order is placed.</summary>
    Task RedeemAsync(string sessionId, int offerId, bool redeem, CancellationToken ct = default);

    /// <summary>
    /// To be called when a customer signs in. Moves what the visitor collected to the account's saved cart.
    /// </summary>
    /// <param name="sessionId">The visitor's cart, if any. The saved cart of another account is left alone.</param>
    /// <returns>The session id of the saved cart, for the browser to use from now on.</returns>
    /// <exception cref="DomainException">The cart was changed at the same moment.</exception>
    Task<string> SignInAsync(string? sessionId, string userId, CancellationToken ct = default);
}

public sealed class ShoppingCartService(
    IShoppingCartRepository carts, IRepository<Product> products, IOfferRepository offers, CartPricing pricing,
    IUnitOfWork unitOfWork, ShopSettings settings, TimeProvider clock) : IShoppingCartService
{
    public async Task<CartModel> GetAsync(string sessionId, string? userId = null, CancellationToken ct = default)
    {
        var cart = await carts.FindBySessionAsync(sessionId, ct);
        if (cart is null || cart.IsEmpty) return new CartModel([]);

        var (quote, scopes, active, vouchers, customer) = await pricing.PriceAsync(cart, userId, ct);
        var used = quote.Offers.Select(o => o.OfferId).ToHashSet();
        return new CartModel([.. cart.Items.Where(i => scopes.ContainsKey(i.ProductId)).Select(i =>
            new CartLineModel(i.ProductId, scopes[i.ProductId].Title, scopes[i.ProductId].Price, i.Quantity))])
        {
            Offers = [.. quote.Offers.Where(o => o.Effect != OfferEffect.Gift).Select(o => new CartOfferModel(o.Title, o.Effect, o.Amount))],
            Gifts = [.. quote.Offers.Where(o => o.GiftProductId is not null)
                .Select(o => new CartGiftModel(o.GiftProductId!.Value, scopes[o.GiftProductId.Value].Title))],
            Codes = [.. cart.Codes.Select(code => new CartCodeModel(code,
                active.Any(o => o.Code == code && used.Contains(o.Id)) || vouchers.Any(v => v.Code == code && used.Contains(v.OfferId))))],
            Delivery = quote.Delivery,
            Total = quote.Total,
            CreditUsed = CheckoutService.CreditFor(cart, customer, quote),
            Cashback = quote.Cashback,
            DeliveryMethod = cart.Delivery,
            Payment = cart.Payment,
            UseCredit = cart.UseCredit,
            DeliveryOptions = [.. Enum.GetValues<DeliveryMethod>().Select(m => new DeliveryOptionModel(m, settings.DeliveryCost(m)))],
            PointsOffers = customer is null ? [] : [.. active.Where(o => o.Rule.Activation == OfferActivation.Points)
                .Select(o => new PointsOfferModel(o.Id, o.Title, o.Rule.PointsCost, cart.RedeemedOfferIds.Contains(o.Id),
                    o.Rule.PointsCost <= customer.Points))],
            Points = customer?.Points,
            Credit = customer?.Credit
        };
    }

    public async Task<int> CountAsync(string sessionId, CancellationToken ct = default) =>
        (await carts.FindBySessionAsync(sessionId, ct))?.Items.Sum(i => i.Quantity) ?? 0;

    public Task AddAsync(string sessionId, int productId, int quantity = 1, CancellationToken ct = default) => unitOfWork.RepeatOnConflictAsync(async () =>
    {
        if (await products.FindManyAsync([productId], ct) is not [{ Published: true, Deleted: false }])
            throw new DomainException("This product no longer exists.");

        var cart = await carts.FindBySessionAsync(sessionId, ct);
        if (cart is null) carts.Add(cart = new ShoppingCart(sessionId));
        cart.Add(productId, quantity);
        cart.Touch(clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(ct);
        return cart;
    }, ct);

    public Task RemoveAsync(string sessionId, int productId, int quantity = 1, CancellationToken ct = default) =>
        ChangeAsync(sessionId, cart =>
        {
            cart.Remove(productId, quantity);
            if (!cart.IsEmpty) cart.Touch(clock.GetUtcNow().UtcDateTime);
        }, ct);

    public Task ChooseAsync(
        string sessionId, DeliveryMethod delivery, PaymentMethod payment, bool useCredit, CancellationToken ct = default) =>
        ChangeAsync(sessionId, cart => cart.Choose(delivery, payment, useCredit), ct);

    public async Task EnterCodeAsync(string sessionId, string code, CancellationToken ct = default)
    {
        code = Offer.NormalizeCode(code ?? "");
        var known = (await offers.ListActiveAsync(settings.LocalNow(clock), ct)).Exists(o => o.Code == code)
            || (await offers.FindVouchersAsync([code], ct)).Count > 0;
        if (!known) throw new DomainException("This code is not valid.");
        await ChangeAsync(sessionId, cart => cart.EnterCode(code), ct);
    }

    public Task RemoveCodeAsync(string sessionId, string code, CancellationToken ct = default) =>
        ChangeAsync(sessionId, cart => cart.RemoveCode(code), ct);

    public Task RedeemAsync(string sessionId, int offerId, bool redeem, CancellationToken ct = default) =>
        ChangeAsync(sessionId, cart => cart.Redeem(offerId, redeem), ct);

    public Task<string> SignInAsync(string? sessionId, string userId, CancellationToken ct = default) => unitOfWork.RepeatOnConflictAsync(async () =>
    {
        var visitor = sessionId is null ? null : await carts.FindBySessionAsync(sessionId, ct);
        if (visitor?.UserId == userId) return visitor.SessionId;
        if (visitor?.UserId is not null) visitor = null;

        var saved = await carts.FindByUserAsync(userId, ct);
        if (saved is null)
        {
            // Never the visitor's own cart: whoever planted or remembers its id could open the customer's cart from then on.
            saved = new ShoppingCart(Guid.NewGuid().ToString());
            saved.SaveFor(userId);
            carts.Add(saved);
        }

        if (visitor is not null)
        {
            saved.Merge(visitor, clock.GetUtcNow().UtcDateTime);
            carts.Remove(visitor);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return saved.SessionId;
    }, ct);

    private Task ChangeAsync(string sessionId, Action<ShoppingCart> change, CancellationToken ct) => unitOfWork.RepeatOnConflictAsync(async () =>
    {
        if (await carts.FindBySessionAsync(sessionId, ct) is not { } cart) return false;
        change(cart);
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }, ct);
}

/// <summary>Turns a cart into an order.</summary>
public interface ICheckoutService
{
    /// <param name="userId">The account that orders. It gets the points and other benefits.</param>
    /// <returns>The id of the new order.</returns>
    /// <exception cref="DomainException">
    /// The cart is empty, the customer details are incomplete, or the price is not the expected one.
    /// </exception>
    Task<int> PlaceOrderAsync(string sessionId, OrderModel customer, string? userId = null, CancellationToken ct = default);
}

public sealed class CheckoutService(
    IShoppingCartRepository carts,
    IRepository<Product> products,
    IRepository<Order> orders,
    IOfferRepository offers,
    ICustomerRepository customers,
    CartPricing pricing,
    IUnitOfWork unitOfWork,
    IOrderNotifier notifier,
    IEmailOutbox outbox,
    TimeProvider clock) : ICheckoutService
{
    public async Task<int> PlaceOrderAsync(
        string sessionId, OrderModel customer, string? userId = null, CancellationToken ct = default)
    {
        // After a conflict the price is worked out and compared again, so nothing is ordered that the customer did not see.
        var order = await unitOfWork.RepeatOnConflictAsync(() => SaveOrderAsync(sessionId, customer, userId, ct), ct);
        await notifier.OrderPlacedAsync(new OrderPlaced(order.Id, $"{customer.FirstName} {customer.LastName}", order.Total));
        return order.Id;
    }

    private async Task<Order> SaveOrderAsync(string sessionId, OrderModel customer, string? userId, CancellationToken ct)
    {
        var cart = await carts.FindBySessionAsync(sessionId, ct) ?? throw new DomainException("Your cart is empty.");
        if (userId is not null && await customers.FindByUserAsync(userId, ct) is null)
        {
            customers.Add(new Customer(userId, customer.Email));
            await unitOfWork.SaveChangesAsync(ct);
        }

        var (quote, _, _, vouchers, account) = await pricing.PriceAsync(cart, userId, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var ids = cart.Items.Select(i => i.ProductId).Union(quote.Offers.Where(o => o.GiftProductId is not null).Select(o => o.GiftProductId!.Value));
        var credit = CreditFor(cart, account, quote);
        var usedOffers = quote.Offers.Select(o => o.OfferId).ToHashSet();
        var usedVouchers = vouchers.Where(v => usedOffers.Contains(v.OfferId)).DistinctBy(v => v.OfferId).ToList();
        var order = Order.Place(
            OrderMapper.ToCustomer(customer), cart, await products.FindManyAsync([.. ids], ct), now, quote, credit, account?.Id,
            usedVouchers.Select(v => v.Code));
        if (customer.ExpectedTotal is { } expected && expected != quote.Total)
            throw new DomainException("The price of your cart has changed. Check the new total before you order.");

        foreach (var voucher in usedVouchers) voucher.Use(now);
        foreach (var offer in await offers.FindManyAsync(usedOffers, ct))
        {
            if (offer.UseCount >= offer.MaxUses) throw new DomainException("An offer in your cart has just been used up.");
            offer.RecordUse();
        }

        account?.RecordOrder(quote, credit);
        if (quote.ReferralReward > 0 && await customers.FindAsync(account!.ReferredById!.Value, ct) is { } referrer)
            referrer.AddCredit(quote.ReferralReward);

        // Saved together, so a failure can neither lose the cart nor give away an offer without an order.
        orders.Add(order);
        cart.Clear();
        await unitOfWork.InTransactionAsync(async () =>
        {
            await unitOfWork.SaveChangesAsync(ct); // gives the order its number
            outbox.Add(OrderEmail.Confirmation(order));
            await unitOfWork.SaveChangesAsync(ct);
        }, ct);
        return order;
    }

    /// <summary>The part of the total that the customer's credit covers.</summary>
    internal static decimal CreditFor(ShoppingCart cart, Customer? customer, Quote quote) =>
        cart.UseCredit && customer is not null ? Math.Min(customer.Credit, quote.Total) : 0;
}

/// <summary>The owner's order screens. Deleting an order also undoes what it did to balances, vouchers and offers.</summary>
public sealed class OrderAdministration(
    IRepository<Order> orders, IOfferRepository offers, ICustomerRepository customers, IUnitOfWork unitOfWork,
    IEntityMapper<Order, OrderModel> mapper) : CrudService<Order, OrderModel>(orders, unitOfWork, mapper)
{
    protected override async Task BeforeRemoveAsync(Order order, CancellationToken ct)
    {
        foreach (var voucher in await offers.FindAllVouchersAsync(order.VoucherCodes, ct)) voucher.MakeUsable();
        var used = order.Offers.Select(o => o.OfferId).OfType<int>().ToHashSet();
        foreach (var offer in await offers.FindManyAsync(used, ct)) offer.TakeBackUse();

        if (order.CustomerId is not { } id || await customers.FindAsync(id, ct) is not { } customer) return;
        customer.TakeBackOrder(order);
        if (order.ReferralReward > 0 && customer.ReferredById is { } referrerId
            && await customers.FindAsync(referrerId, ct) is { } referrer)
            referrer.TakeBackCredit(order.ReferralReward);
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
        OrderTotal = e.Total, OrderPlaced = e.PlacedAt,
        Content = e.Lines.Count == 0 ? null : new OrderContentModel(
            [.. e.Lines.OrderBy(l => l.Id).Select(l => new CartLineModel(l.ProductId, l.Title, l.Price, l.Quantity))],
            [.. e.Offers.OrderBy(o => o.Id).Select(o => new CartOfferModel(o.Title, o.Effect, o.Amount))],
            e.DeliveryCost, e.Delivery, e.Payment, e.CreditUsed, e.AmountDue)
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
