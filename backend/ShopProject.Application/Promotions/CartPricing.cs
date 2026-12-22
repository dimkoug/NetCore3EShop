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
    IProductSearch products, IRepository<ShopCategory> categories, IOfferRepository offers,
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

        // A gift that is no longer sold is left out instead of stopping the order.
        quote = quote with { Offers = [.. quote.Offers.Where(o => o.GiftProductId is not { } id || scopes.ContainsKey(id))] };
        return new PricedCart(quote, scopes, active, vouchers, customer);
    }

    /// <summary>Fills in the offer price where a single piece is cheaper for everyone, without conditions.</summary>
    public async Task AddOfferPricesAsync(IReadOnlyCollection<ProductModel> models, CancellationToken ct = default)
    {
        if (models.Count == 0) return;
        var now = settings.LocalNow(clock);
        var simple = (await offers.ListActiveAsync(now, ct)).Where(o => o.Rule is
        {
            Type: OfferType.SpecialPrices or OfferType.ItemDiscount, Activation: OfferActivation.Automatic,
            Audience: OfferAudience.Everyone, MinSpend: 0, MinQuantity: <= 1, Tiers.Count: 0, UsesPerCustomer: null
        }).ToList();
        if (simple.Count == 0) return;

        var scopes = await products.ListScopesAsync([.. models.Select(m => m.Id)], ct);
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
        var parents = needed ? (await categories.ListPlainAsync(ct)).ToDictionary(c => c.Id, c => c.ParentId) : [];
        return scopes.ToDictionary(p => p.Id, p =>
            new PricedProduct(p.Id, p.Price, p.BrandId, p.CategoryIds.SelectMany(WithParents).ToHashSet(), p.TagIds.ToHashSet()));

        IEnumerable<int> WithParents(int id)
        {
            // The set also ends a circle, should two categories ever be each other's parent.
            var seen = new HashSet<int>();
            for (int? current = id; current is { } c && seen.Add(c); current = parents.GetValueOrDefault(c)) yield return c;
        }
    }

    private async Task<CustomerFacts> FactsAsync(Customer customer, CancellationToken ct) => new(customer.Id)
    {
        OrderCount = customer.OrderCount, Groups = customer.Groups, Birthday = customer.Birthday, Points = customer.Points,
        WasReferred = customer.ReferredById is not null,
        Uses = [.. (await customers.ListOfferUsesAsync(customer.Id, ct)).Select(u => u with { UsedAt = settings.ToLocal(u.UsedAt) })]
    };
}
