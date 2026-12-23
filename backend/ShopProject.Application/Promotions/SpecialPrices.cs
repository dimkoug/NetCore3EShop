using ShopProject.Application.Abstractions;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;
using ShopProject.Domain.Promotions;

namespace ShopProject.Application.Promotions;

/// <param name="Price">What it costs without the offer.</param>
public sealed record SpecialPriceModel(int ProductId, string Title, decimal Price, decimal OfferPrice);

/// <summary>The products of an offer that gives each a price of its own.</summary>
public interface ISpecialPrices
{
    /// <returns>Null if there is no such offer.</returns>
    Task<List<SpecialPriceModel>?> ListAsync(int offerId, CancellationToken ct = default);

    /// <returns>False if there is no such offer or product.</returns>
    Task<bool> SetAsync(int offerId, int productId, decimal price, CancellationToken ct = default);

    /// <returns>False if the offer has no price for this product.</returns>
    Task<bool> RemoveAsync(int offerId, int productId, CancellationToken ct = default);
}

public sealed class SpecialPrices(IRepository<Offer> offers, IRepository<Product> products, IUnitOfWork unitOfWork) : ISpecialPrices
{
    public async Task<List<SpecialPriceModel>?> ListAsync(int offerId, CancellationToken ct = default)
    {
        if (await offers.FindAsync(offerId, ct) is not { } offer) return null;
        var prices = offer.Lines.ToDictionary(l => l.ProductId, l => l.Price);
        return [.. (await products.FindManyAsync(prices.Keys, ct)).OrderBy(p => p.Title).ThenBy(p => p.Id)
            .Select(p => new SpecialPriceModel(p.Id, p.Title, p.Price, prices[p.Id]))];
    }

    public Task<bool> SetAsync(int offerId, int productId, decimal price, CancellationToken ct = default) =>
        unitOfWork.RepeatOnConflictAsync(async () =>
        {
            if (await offers.FindAsync(offerId, ct) is not { } offer) return false;
            if (offer.Rule.Type != OfferType.SpecialPrices) throw new DomainException("This offer has no special prices.");
            if ((await products.FindManyAsync([productId], ct)).SingleOrDefault() is not { } product) return false;
            if (price >= product.Price) throw new DomainException($"The special price has to be below the normal price of {product.Price:0.00}.");
            offer.SetPrice(productId, price);
            await unitOfWork.SaveChangesAsync(ct);
            return true;
        }, ct);

    public Task<bool> RemoveAsync(int offerId, int productId, CancellationToken ct = default) =>
        unitOfWork.RepeatOnConflictAsync(async () =>
        {
            if (await offers.FindAsync(offerId, ct) is not { } offer || !offer.RemovePrice(productId)) return false;
            await unitOfWork.SaveChangesAsync(ct);
            return true;
        }, ct);
}
