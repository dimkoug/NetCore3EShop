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

/// <summary>
/// Filling, pricing and showing a cart. Signing in can move a cart while a change is on its way, or before it. A change that
/// comes with the account then goes to the account's saved cart; the id alone never opens that one. Every change
/// answers with the session id of the cart it was made in, for the browser to use from now on.
/// </summary>
public interface IShoppingCartService
{
    /// <param name="userId">The signed-in account, for offers that depend on the customer.</param>
    Task<CartModel> GetAsync(string sessionId, string? userId = null, CancellationToken ct = default);

    /// <summary>The number of products, without working out the price.</summary>
    Task<int> CountAsync(string sessionId, CancellationToken ct = default);

    /// <exception cref="DomainException">The product does not exist, or the public may not see it.</exception>
    Task<string> AddAsync(string sessionId, int productId, int quantity = 1, string? userId = null, CancellationToken ct = default);
    Task<string> RemoveAsync(string sessionId, int productId, int quantity = 1, string? userId = null, CancellationToken ct = default);

    Task<string> ChooseAsync(
        string sessionId, DeliveryMethod delivery, PaymentMethod payment, bool useCredit, string? userId = null, CancellationToken ct = default);

    /// <summary>Adds a coupon code or voucher.</summary>
    /// <exception cref="DomainException">No active offer has this code.</exception>
    Task<string> EnterCodeAsync(string sessionId, string code, string? userId = null, CancellationToken ct = default);
    Task<string> RemoveCodeAsync(string sessionId, string code, string? userId = null, CancellationToken ct = default);

    /// <summary>Chooses, or no longer chooses, an offer that costs points. They are taken when the order is placed.</summary>
    Task<string> RedeemAsync(string sessionId, int offerId, bool redeem, string? userId = null, CancellationToken ct = default);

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
            new CartLineModel(i.ProductId, scopes[i.ProductId].Title, scopes[i.ProductId].Price, i.Quantity)
                { Left = scopes[i.ProductId].Stock < i.Quantity ? scopes[i.ProductId].Stock : null })])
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

    public Task<string> AddAsync(string sessionId, int productId, int quantity = 1, string? userId = null, CancellationToken ct = default) =>
        ChangeAsync(sessionId, userId, async cart =>
        {
            if (await products.FindManyAsync([productId], ct) is not [{ Published: true, Deleted: false } product])
                throw new DomainException("This product no longer exists.");
            cart.Add(productId, quantity);
            product.CheckStock(cart.Items.Single(i => i.ProductId == productId).Quantity);
            cart.Touch(clock.GetUtcNow().UtcDateTime);
        }, ct, create: true);

    public Task<string> RemoveAsync(string sessionId, int productId, int quantity = 1, string? userId = null, CancellationToken ct = default) =>
        ChangeAsync(sessionId, userId, cart =>
        {
            cart.Remove(productId, quantity);
            if (!cart.IsEmpty) cart.Touch(clock.GetUtcNow().UtcDateTime);
        }, ct);

    public Task<string> ChooseAsync(
        string sessionId, DeliveryMethod delivery, PaymentMethod payment, bool useCredit, string? userId = null, CancellationToken ct = default) =>
        ChangeAsync(sessionId, userId, cart => cart.Choose(delivery, payment, useCredit), ct);

    public async Task<string> EnterCodeAsync(string sessionId, string code, string? userId = null, CancellationToken ct = default)
    {
        code = Offer.NormalizeCode(code ?? "");
        var known = (await offers.ListActiveAsync(settings.LocalNow(clock), ct)).Exists(o => o.Code == code)
            || (await offers.FindVouchersAsync([code], ct)).Count > 0;
        if (!known) throw new DomainException("This code is not valid.");
        return await ChangeAsync(sessionId, userId, cart => cart.EnterCode(code), ct);
    }

    public Task<string> RemoveCodeAsync(string sessionId, string code, string? userId = null, CancellationToken ct = default) =>
        ChangeAsync(sessionId, userId, cart => cart.RemoveCode(code), ct);

    public Task<string> RedeemAsync(string sessionId, int offerId, bool redeem, string? userId = null, CancellationToken ct = default) =>
        ChangeAsync(sessionId, userId, cart => cart.Redeem(offerId, redeem), ct);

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

    private Task<string> ChangeAsync(string sessionId, string? userId, Action<ShoppingCart> change, CancellationToken ct) =>
        ChangeAsync(sessionId, userId, cart =>
        {
            change(cart);
            return Task.CompletedTask;
        }, ct);

    /// <param name="create">Makes a new cart if there is none. Otherwise there is nothing to change.</param>
    private Task<string> ChangeAsync(
        string sessionId, string? userId, Func<ShoppingCart, Task> change, CancellationToken ct, bool create = false)
    {
        var found = false;
        return unitOfWork.RepeatOnConflictAsync(async () =>
        {
            var cart = await carts.FindBySessionAsync(sessionId, ct) ?? (userId is null ? null : await carts.FindByUserAsync(userId, ct));
            if (cart is null)
            {
                // It was there a moment ago. Only signing in removes a cart, and a success here would hide a lost change.
                if (found) throw new DomainException("Your cart was moved to your account when you signed in. Reload the page and try again.");
                if (!create) return sessionId;
                // Added only when the change was accepted.
                await change(cart = new ShoppingCart(sessionId));
                carts.Add(cart);
            }
            else
            {
                found = true;
                await change(cart);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return cart.SessionId;
        }, ct);
    }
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
        // The total alone does not show that credit or a gift is gone. So after a conflict the order must be the same as in the
        // first attempt, the last thing that the customer can have seen.
        (decimal AmountDue, IReadOnlyList<AppliedOffer> Offers)? first = null;
        var order = await unitOfWork.RepeatOnConflictAsync(() => SaveOrderAsync(sessionId, customer, userId, (amountDue, applied) =>
        {
            first ??= (amountDue, applied);
            return first.Value.AmountDue == amountDue && first.Value.Offers.SequenceEqual(applied);
        }, ct), ct);
        await notifier.OrderPlacedAsync(new OrderPlaced(order.Id, $"{customer.FirstName} {customer.LastName}", order.Total));
        return order.Id;
    }

    /// <param name="isAsBefore">Whether the amount due and the offers are those of the first attempt.</param>
    private async Task<Order> SaveOrderAsync(
        string sessionId, OrderModel customer, string? userId, Func<decimal, IReadOnlyList<AppliedOffer>, bool> isAsBefore, CancellationToken ct)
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
        if (!isAsBefore(order.AmountDue, quote.Offers)
            || customer.ExpectedTotal is { } total && total != quote.Total
            || customer.ExpectedAmountDue is { } amountDue && amountDue != order.AmountDue)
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

        if (customer.SaveAddress && account is not null) await KeepAddressAsync(new SavedAddress(account.Id, order.Customer), userId!, ct);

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

    private async Task KeepAddressAsync(SavedAddress address, string userId, CancellationToken ct)
    {
        var saved = await customers.ListAddressesAsync(userId, ct);
        var others = saved.Where(a => a.Details != address.Details).ToList();
        foreach (var gone in saved.Except(others.Take(SavedAddress.Most - 1))) customers.Remove(gone);
        customers.Add(address);
    }

    /// <summary>The part of the total that the customer's credit covers.</summary>
    internal static decimal CreditFor(ShoppingCart cart, Customer? customer, Quote quote) =>
        cart.UseCredit && customer is not null ? Math.Min(customer.Credit, quote.Total) : 0;
}

/// <summary>The owner's order screens. Deleting an order also undoes what it did.</summary>
public sealed class OrderAdministration(
    IRepository<Order> orders, OrderUndo undo, IUnitOfWork unitOfWork, IEntityMapper<Order, OrderModel> mapper)
    : CrudService<Order, OrderModel>(orders, unitOfWork, mapper)
{
    /// <summary>The goods of an order that was sent are not in the shop, so deleting it does not put them back.</summary>
    protected override Task BeforeRemoveAsync(Order order, CancellationToken ct) => undo.UndoAsync(order, order.Status == OrderStatus.Received, ct);
}

/// <summary>Gives back what an order used, and takes back what it earned: stock, balances, vouchers and uses of offers.</summary>
public sealed class OrderUndo(IRepository<Product> products, IOfferRepository offers, ICustomerRepository customers)
{
    /// <summary>To be called before the order gets its new status. Does nothing the second time.</summary>
    /// <param name="goodsAreBack">Whether the products can be sold again.</param>
    public async Task UndoAsync(Order order, bool goodsAreBack, CancellationToken ct)
    {
        if (order.IsUndone) return;
        if (goodsAreBack)
        {
            foreach (var product in await products.FindManyAsync([.. order.Lines.Select(l => l.ProductId).Distinct()], ct))
                product.PutBackInStock(order.Lines.Where(l => l.ProductId == product.Id).Sum(l => l.Quantity));
        }
        foreach (var voucher in await offers.FindAllVouchersAsync(order.VoucherCodes, ct)) voucher.MakeUsable();
        var used = order.Offers.Select(o => o.OfferId).OfType<int>().ToHashSet();
        foreach (var offer in await offers.FindManyAsync(used, ct)) offer.TakeBackUse();

        if (order.CustomerId is not { } id || await customers.FindAsync(id, ct) is not { } customer) return;
        customer.TakeBackOrder(order);
        if (order.ReferralReward > 0 && customer.ReferredById is { } referrerId
            && await customers.FindAsync(referrerId, ct) is { } referrer)
            referrer.TakeBackCredit(order.ReferralReward);
    }

    /// <summary>
    /// Whether everything that the order earned can be taken back. If not, a customer could spend the rewards of an order,
    /// cancel it and start again, also with the reward of a friend.
    /// </summary>
    public async Task<bool> IsWithoutLossAsync(Order order, CancellationToken ct)
    {
        if (order.CustomerId is not { } id || await customers.FindAsync(id, ct) is not { } customer) return true;
        if (!customer.StillHasRewardsOf(order)) return false;
        return order.ReferralReward == 0 || customer.ReferredById is not { } referrerId
            || await customers.FindAsync(referrerId, ct) is not { } referrer || referrer.Credit >= order.ReferralReward;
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
        Status = e.Status, ReturnReason = e.ReturnReason, Steps = e.Steps, Content = ToContent(e)
    };

    internal static OrderContentModel? ToContent(Order e) => e.Lines.Count == 0 ? null : new(
        [.. e.Lines.OrderBy(l => l.Id).Select(l => new CartLineModel(l.ProductId, l.Title, l.Price, l.Quantity))],
        [.. e.Offers.OrderBy(o => o.Id).Select(o => new CartOfferModel(o.Title, o.Effect, o.Amount))],
        e.DeliveryCost, e.Delivery, e.Payment, e.CreditUsed, e.AmountDue);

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
