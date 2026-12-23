using ShopProject.Domain.Customers;
using ShopProject.Domain.Promotions;

namespace ShopProject.Application.Abstractions;

public interface IOfferRepository : IRepository<Offer>
{
    /// <summary>The offers that can be used at this moment, for reading only.</summary>
    /// <param name="now">In the time zone of the shop.</param>
    Task<List<Offer>> ListActiveAsync(DateTime now, CancellationToken ct = default);

    /// <summary>The unused ones of these vouchers, ready to be used.</summary>
    Task<List<Voucher>> FindVouchersAsync(IReadOnlyCollection<string> codes, CancellationToken ct = default);

    /// <summary>These vouchers, used or not, ready to be changed.</summary>
    Task<List<Voucher>> FindAllVouchersAsync(IReadOnlyCollection<string> codes, CancellationToken ct = default);

    Task<List<Voucher>> ListVouchersAsync(int offerId, CancellationToken ct = default);

    void Add(Voucher voucher);
}

public interface ICustomerRepository : IRepository<Customer>
{
    /// <param name="userId">The id of the account.</param>
    Task<Customer?> FindByUserAsync(string userId, CancellationToken ct = default);

    /// <summary>Whether the customer has opened the link that was sent to the address of the account.</summary>
    Task<bool> IsEmailConfirmedAsync(string userId, CancellationToken ct = default);

    Task<Customer?> FindByReferralCodeAsync(string code, CancellationToken ct = default);

    /// <summary>The last one first, ready to be removed.</summary>
    Task<List<SavedAddress>> ListAddressesAsync(string userId, CancellationToken ct = default);
    void Add(SavedAddress address);
    void Remove(SavedAddress address);

    /// <summary>The last one first, ready to be removed.</summary>
    Task<List<Wish>> ListWishesAsync(string userId, CancellationToken ct = default);
    void Add(Wish wish);
    void Remove(Wish wish);

    /// <summary>The offers in the customer's earlier orders. The times are UTC.</summary>
    Task<List<OfferUse>> ListOfferUsesAsync(int customerId, CancellationToken ct = default);
}
