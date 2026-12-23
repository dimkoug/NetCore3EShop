using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Customers;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;

namespace ShopProject.Application.Promotions;

/// <summary>A cart with its price and what the price was based on.</summary>
/// <param name="Products">The products of the cart and the gifts, by id.</param>
/// <param name="Offers">All offers that are active now, whether this cart gets them or not.</param>
public sealed record PricedCart(
    Quote Quote, IReadOnlyDictionary<int, ProductScope> Products, IReadOnlyList<Offer> Offers,
    IReadOnlyList<Voucher> Vouchers, Customer? Customer);

/// <summary>Collects what <see cref="OfferEngine"/> needs. The only place where the shop works out prices.</summary>
public sealed class CartPricing(
    IProductSearch products, ICategoryTree categories, IOfferRepository offers,
    ICustomerRepository customers, ShopSettings settings, TimeProvider clock)
{
    /// <param name="userId">Null while the visitor is not signed in.</param>
    public async Task<PricedCart> PriceAsync(ShoppingCart cart, string? userId, CancellationToken ct = default)
    {
        var active = await offers.ListActiveAsync(settings.LocalNow(clock), ct);
        var vouchers = cart.Codes.Count == 0 ? [] : await offers.FindVouchersAsync(cart.Codes, ct);
        var customer = userId is null ? null : await customers.FindByUserAsync(userId, ct);

        var gifts = active.Where(o => o.Rule.Type == OfferType.Gift).SelectMany(o => o.Rule.Rewarded.Products);
        var scopes = (await products.ListScopesAsync([.. cart.Items.Select(i => i.ProductId).Union(gifts)], ct))
            .ToDictionary(p => p.Id);
        // A product may have been removed since it was put in the cart.
        var items = cart.Items.Where(i => scopes.ContainsKey(i.ProductId)).ToList();
        var priced = await WithParentCategoriesAsync(scopes.Values, active, ct);

        var quote = OfferEngine.Price(
            new PricingRequest([.. items.Select(i => new PricedItem(priced[i.ProductId], i.Quantity))], settings.LocalNow(clock))
            {
                Customer = customer is null ? null : await FactsAsync(customer, ct),
                Codes = cart.Codes,
                VoucherOfferIds = [.. vouchers.Select(v => v.OfferId)],
                RedeemedOfferIds = cart.RedeemedOfferIds,
                Payment = cart.Payment,
                Delivery = cart.Delivery,
                DeliveryCost = items.Count == 0 ? 0 : settings.DeliveryCost(cart.Delivery),
                CartPause = cart.PauseUntil(clock.GetUtcNow().UtcDateTime)
            }, active);

        // A gift that is no longer sold or has run out is left out instead of stopping the order.
        var taken = items.ToDictionary(i => i.ProductId, i => i.Quantity);
        quote = quote with { Offers = [.. quote.Offers.Where(o => o.GiftProductId is not { } id || IsThereOneMore(id))] };
        return new PricedCart(quote, scopes, active, vouchers, customer);

        // The same product can also be in the cart, or be the gift of another offer.
        bool IsThereOneMore(int id)
        {
            var needed = taken.GetValueOrDefault(id) + 1;
            if (!scopes.TryGetValue(id, out var gift) || gift.Stock < needed) return false;
            taken[id] = needed;
            return true;
        }
    }

    /// <summary>The offers that make a single piece cheaper for everyone, without conditions.</summary>
    public async Task<List<Offer>> ListOffersForEveryoneAsync(CancellationToken ct = default) =>
        [.. (await offers.ListActiveAsync(settings.LocalNow(clock), ct)).Where(o => o.Rule is
        {
            Type: OfferType.SpecialPrices or OfferType.ItemDiscount, Activation: OfferActivation.Automatic,
            Audience: OfferAudience.Everyone, MinSpend: 0, MinQuantity: <= 1, Tiers.Count: 0, UsesPerCustomer: null
        })];

    /// <summary>Fills in the offer price where a single piece is cheaper for everyone, without conditions.</summary>
    public async Task AddOfferPricesAsync(IReadOnlyCollection<ProductModel> models, CancellationToken ct = default)
    {
        if (models.Count > 0) await AddOfferPricesAsync(models, await ListOffersForEveryoneAsync(ct), ct);
    }

    /// <param name="simple">From <see cref="ListOffersForEveryoneAsync"/>.</param>
    public async Task AddOfferPricesAsync(
        IReadOnlyCollection<ProductModel> models, IReadOnlyCollection<Offer> simple, CancellationToken ct = default)
    {
        if (models.Count == 0 || simple.Count == 0) return;
        var now = settings.LocalNow(clock);
        var scopes = await products.ListScopesAsync([.. models.Select(m => m.Id).Distinct()], ct);
        var priced = await WithParentCategoriesAsync(scopes, simple, ct);
        foreach (var model in models)
        {
            if (!priced.TryGetValue(model.Id, out var product)) continue;
            var quote = OfferEngine.Price(new PricingRequest([new PricedItem(product, 1)], now), simple);
            if (quote.Discount > 0) model.OfferPrice = quote.Goods;
        }
    }

    private async Task<Dictionary<int, PricedProduct>> WithParentCategoriesAsync(
        IReadOnlyCollection<ProductScope> scopes, IReadOnlyCollection<Offer> active, CancellationToken ct)
    {
        var needed = active.Any(o => o.Rule.Required.Categories.Count + o.Rule.Rewarded.Categories.Count > 0);
        var above = needed ? await categories.ListAncestorsAsync([.. scopes.SelectMany(p => p.CategoryIds).Distinct()], ct) : null;
        return scopes.ToDictionary(p => p.Id, p => new PricedProduct(
            p.Id, p.Price, p.BrandId, (above is null ? p.CategoryIds : p.CategoryIds.SelectMany(id => above[id])).ToHashSet(), p.TagIds.ToHashSet()));
    }

    private async Task<CustomerFacts> FactsAsync(Customer customer, CancellationToken ct) => new(customer.Id)
    {
        OrderCount = customer.OrderCount, Birthday = customer.Birthday, Points = customer.Points,
        Groups = customer.GroupsWith(await customers.FindLevelAsync(customer.Id, clock.GetUtcNow().UtcDateTime, ct)),
        // Otherwise anyone could bring in friends that they made up.
        WasReferred = customer.ReferredById is not null && await customers.IsEmailConfirmedAsync(customer.UserId, ct),
        Uses = [.. (await customers.ListOfferUsesAsync(customer.Id, ct)).Select(u => u with { UsedAt = settings.ToLocal(u.UsedAt) })]
    };
}
