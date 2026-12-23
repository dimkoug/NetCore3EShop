using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Customers;
using ShopProject.Domain.Common;
using ShopProject.Domain.Promotions;

namespace ShopProject.Application.Promotions;

public sealed record VoucherModel(string Code, DateTime? UsedAt);

/// <summary>Makes single-use codes for an offer.</summary>
public interface IVoucherService
{
    Task<List<VoucherModel>> ListAsync(int offerId, CancellationToken ct = default);
    Task CreateAsync(int offerId, int count, CancellationToken ct = default);

    /// <summary>Emails a new code to every customer who wants such emails and has none for this offer yet.</summary>
    /// <param name="group">Only this group, or null for all.</param>
    /// <returns>How many got one. After a failure, calling again goes on with the rest.</returns>
    Task<int> EmailAsync(int offerId, string? group, CancellationToken ct = default);
}

public sealed class VoucherService(
    IOfferRepository offers, ICustomerRepository customers, IEmailOutbox outbox, IUnitOfWork unitOfWork, ShopSettings settings, TimeProvider clock) : IVoucherService
{
    private const int MaxAtOnce = 500;
    private const string OtherActivation = "This offer is not activated with vouchers.";

    public async Task<List<VoucherModel>> ListAsync(int offerId, CancellationToken ct = default) =>
        [.. (await offers.ListVouchersAsync(offerId, ct)).Select(v => new VoucherModel(v.Code, v.UsedAt))];

    public async Task CreateAsync(int offerId, int count, CancellationToken ct = default)
    {
        if (await offers.FindAsync(offerId, ct) is not { Rule.Activation: OfferActivation.Voucher })
            throw new DomainException(OtherActivation);
        if (count is < 1 or > MaxAtOnce) throw new DomainException($"Enter a number from 1 to {MaxAtOnce}.");

        for (var i = 0; i < count; i++) offers.Add(new Voucher(offerId));
        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<int> EmailAsync(int offerId, string? group, CancellationToken ct = default)
    {
        if (await offers.FindAsync(offerId, ct) is not { Rule.Activation: OfferActivation.Voucher } offer) throw new DomainException(OtherActivation);
        if (!offer.IsActive(settings.LocalNow(clock))) throw new DomainException("This offer is not running now. Check its dates and whether it is published.");
        if (!outbox.IsOn) throw new DomainException("The shop has no mail server, so it cannot send emails.");

        group = string.IsNullOrWhiteSpace(group) ? null : group.Trim();
        for (var total = 0; ;)
        {
            // The same request at the same moment meets the unique index, and then finds that nobody is left.
            var sent = await unitOfWork.RepeatOnConflictAsync(async () =>
            {
                var readers = await customers.ListNewsReadersAsync(offerId, group, MaxAtOnce, clock.GetUtcNow().UtcDateTime, ct);
                foreach (var reader in readers)
                {
                    var voucher = new Voucher(offerId, reader.CustomerId);
                    offers.Add(voucher);
                    outbox.Add(NewsEmails.Voucher(reader, offer, voucher.Code, outbox));
                }
                await unitOfWork.SaveChangesAsync(ct);
                return readers.Count;
            }, ct);
            total += sent;
            if (sent < MaxAtOnce) return total;
        }
    }
}
