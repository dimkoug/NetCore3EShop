using ShopProject.Application.Abstractions;
using ShopProject.Domain.Common;
using ShopProject.Domain.Promotions;

namespace ShopProject.Application.Promotions;

public sealed record VoucherModel(string Code, DateTime? UsedAt);

/// <summary>Makes single-use codes for an offer.</summary>
public interface IVoucherService
{
    Task<List<VoucherModel>> ListAsync(int offerId, CancellationToken ct = default);
    Task CreateAsync(int offerId, int count, CancellationToken ct = default);
}

public sealed class VoucherService(IOfferRepository offers, IUnitOfWork unitOfWork) : IVoucherService
{
    private const int MaxAtOnce = 500;

    public async Task<List<VoucherModel>> ListAsync(int offerId, CancellationToken ct = default) =>
        [.. (await offers.ListVouchersAsync(offerId, ct)).Select(v => new VoucherModel(v.Code, v.UsedAt))];

    public async Task CreateAsync(int offerId, int count, CancellationToken ct = default)
    {
        if (await offers.FindAsync(offerId, ct) is not { Rule.Activation: OfferActivation.Voucher })
            throw new DomainException("This offer is not activated with vouchers.");
        if (count is < 1 or > MaxAtOnce) throw new DomainException($"Enter a number from 1 to {MaxAtOnce}.");

        for (var i = 0; i < count; i++) offers.Add(new Voucher(offerId));
        await unitOfWork.SaveChangesAsync(ct);
    }
}
