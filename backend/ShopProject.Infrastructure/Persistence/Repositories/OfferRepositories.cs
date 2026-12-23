using Microsoft.EntityFrameworkCore;
using ShopProject.Application.Abstractions;
using ShopProject.Domain.Customers;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;

namespace ShopProject.Infrastructure.Persistence.Repositories;

internal sealed class OfferRepository(ApplicationDbContext context) : Repository<Offer>(context), IOfferRepository
{
    protected override IQueryable<Offer> Aggregate => Context.Offers.Include(o => o.Lines);

    public Task<List<Offer>> ListActiveAsync(DateTime now, CancellationToken ct = default) => Aggregate.AsNoTracking()
        .Where(o => o.Published && !o.Deleted && o.StartDate <= now && now <= o.EndDate && !(o.UseCount >= o.MaxUses))
        .OrderBy(o => o.Id).ToListAsync(ct);

    public Task<List<Voucher>> FindVouchersAsync(IReadOnlyCollection<string> codes, CancellationToken ct = default) =>
        Context.Vouchers.Where(v => codes.Contains(v.Code) && v.UsedAt == null).OrderBy(v => v.Id).ToListAsync(ct);

    public Task<List<Voucher>> FindAllVouchersAsync(IReadOnlyCollection<string> codes, CancellationToken ct = default) =>
        Context.Vouchers.Where(v => codes.Contains(v.Code)).OrderBy(v => v.Id).ToListAsync(ct);

    public Task<List<Voucher>> ListVouchersAsync(int offerId, CancellationToken ct = default) =>
        Context.Vouchers.AsNoTracking().Where(v => v.OfferId == offerId).OrderBy(v => v.Id).ToListAsync(ct);

    public void Add(Voucher voucher) => Context.Add(voucher);
}

internal sealed class CustomerRepository(ApplicationDbContext context) : Repository<Customer>(context), ICustomerRepository, ITextSearch<Customer>
{
    /// <summary>By email.</summary>
    public Task<(List<Customer> Items, int TotalCount)> SearchAsync(string? text, int page, int pageSize, CancellationToken ct = default)
    {
        var query = Context.Customers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(text))
        {
            var pattern = ListQueries.Containing(text);
            query = query.Where(c => EF.Functions.ILike(c.Email, pattern, "\\"));
        }

        return ListQueries.PageWithTotalAsync(query, query.OrderByDescending(c => c.Id), page, pageSize, ct);
    }

    public Task<Customer?> FindByUserAsync(string userId, CancellationToken ct = default) =>
        Context.Customers.FirstOrDefaultAsync(c => c.UserId == userId, ct);

    public Task<string?> FindLevelAsync(int customerId, DateTime now, CancellationToken ct = default)
    {
        var spent = CountingOrders(now).Where(o => o.CustomerId == customerId);
        return Context.LoyaltyLevels.Where(l => l.MinSpend <= spent.Sum(o => o.Total - o.DeliveryCost))
            .OrderByDescending(l => l.MinSpend).Select(l => l.Title).FirstOrDefaultAsync(ct);
    }

    private IQueryable<Order> CountingOrders(DateTime now)
    {
        var since = LoyaltyLevel.CountsSince(now);
        return Context.Orders.Where(o => o.PlacedAt >= since && o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Returned);
    }

    public async Task<List<NewsReader>> ListNewsReadersAsync(int offerId, string? group, int count, DateTime now, CancellationToken ct = default)
    {
        var customers = Context.Customers.Where(c => c.WantsNews && !Context.Vouchers.Any(v => v.OfferId == offerId && v.CustomerId == c.Id));
        if (group is not null)
        {
            var levels = await Context.LoyaltyLevels.AsNoTracking().OrderBy(l => l.MinSpend).ToListAsync(ct);
            if (levels.FindIndex(l => l.Title.Equals(group, StringComparison.OrdinalIgnoreCase)) is >= 0 and var i)
            {
                // Added up once for all customers. Whoever has reached the next level belongs to that one instead.
                var (from, below) = (levels[i].MinSpend, i + 1 < levels.Count ? levels[i + 1].MinSpend : (decimal?)null);
                var earned = CountingOrders(now).GroupBy(o => o.CustomerId)
                    .Where(o => o.Sum(x => x.Total - x.DeliveryCost) >= from && (below == null || o.Sum(x => x.Total - x.DeliveryCost) < below))
                    .Select(o => o.Key);
                customers = customers.Where(c => c.Groups.Any(g => g.ToLower() == group.ToLower()) || earned.Contains(c.Id));
            }
            else customers = customers.Where(c => c.Groups.Any(g => g.ToLower() == group.ToLower()));
        }
        return await customers.Join(Context.Users.Where(u => u.EmailConfirmed), c => c.UserId, u => u.Id, (c, u) => new { c.Id, u.Email, c.NewsKey })
            .OrderBy(r => r.Id).Take(count).Select(r => new NewsReader(r.Id, r.Email!, r.NewsKey!)).ToListAsync(ct);
    }

    public Task<Customer?> FindByNewsKeyAsync(string key, CancellationToken ct = default) =>
        Context.Customers.FirstOrDefaultAsync(c => c.NewsKey == key, ct);

    public Task<bool> IsEmailConfirmedAsync(string userId, CancellationToken ct = default) =>
        Context.Users.AnyAsync(u => u.Id == userId && u.EmailConfirmed, ct);

    public Task<Customer?> FindByReferralCodeAsync(string code, CancellationToken ct = default) =>
        Context.Customers.FirstOrDefaultAsync(c => c.ReferralCode == code, ct);

    public Task<List<SavedAddress>> ListAddressesAsync(string userId, CancellationToken ct = default) => Context.SavedAddresses
        .Where(a => Context.Customers.Any(c => c.Id == a.CustomerId && c.UserId == userId)).OrderByDescending(a => a.Id).ToListAsync(ct);

    public void Add(SavedAddress address) => Context.Add(address);
    public void Remove(SavedAddress address) => Context.Remove(address);

    public Task<List<Wish>> ListWishesAsync(string userId, CancellationToken ct = default) =>
        Context.Wishes.Where(w => w.Customer.UserId == userId).OrderByDescending(w => w.Id).ToListAsync(ct);

    public void Add(Wish wish) => Context.Add(wish);
    public void Remove(Wish wish) => Context.Remove(wish);

    public Task<List<OfferUse>> ListOfferUsesAsync(int customerId, CancellationToken ct = default) => Context.Orders
        .Where(o => o.CustomerId == customerId && o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Returned)
        .SelectMany(o => o.Offers.Where(f => f.OfferId != null).Select(f => new { f.OfferId, o.Id, o.PlacedAt }))
        .Distinct() // an offer with several gifts was still used once
        .Select(u => new OfferUse(u.OfferId!.Value, u.PlacedAt))
        .ToListAsync(ct);
}
