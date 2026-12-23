using Microsoft.EntityFrameworkCore;
using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Customers;
using ShopProject.Domain.Customers;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;
using ShopProject.Infrastructure.Persistence;

namespace ShopProject.Infrastructure.Email;

/// <summary>Emails about left carts and birthdays, for customers who want them and have confirmed their address.</summary>
/// <remarks>
/// Each email is claimed with one statement, in the transaction that writes it. So several copies of the API, or a restart
/// at the wrong moment, neither send it twice nor lose it.
/// </remarks>
public sealed class Reminders(
    ApplicationDbContext context, IEmailOutbox outbox, IOfferRepository offers, ShopSettings settings, TimeProvider clock)
{
    private const int BatchSize = 100;

    /// <summary>Before that the customer may still be shopping.</summary>
    private static readonly TimeSpan CartWait = TimeSpan.FromDays(1);

    /// <summary>After that nobody remembers the cart.</summary>
    private static readonly TimeSpan CartForgotten = TimeSpan.FromDays(7);

    /// <summary>Between two emails about the cart of one customer.</summary>
    private static readonly TimeSpan CartPause = TimeSpan.FromDays(7);

    /// <summary>Less than a year, as the hour differs, but more than any correction of a birthday by a few days.</summary>
    private static readonly TimeSpan BirthdayPause = TimeSpan.FromDays(300);

    public async Task SendAsync(CancellationToken ct = default)
    {
        if (!outbox.IsOn) return;
        var active = (await offers.ListActiveAsync(settings.LocalNow(clock), ct))
            .Where(o => o.Rule.Activation == OfferActivation.Automatic).ToList();
        await SendForCartsAsync([.. active.Where(o => o.Rule.Audience == OfferAudience.AbandonedCart)], ct);
        await SendForBirthdaysAsync([.. active.Where(o => o.Rule.Audience == OfferAudience.Birthday)], ct);
    }

    private async Task SendForCartsAsync(List<Offer> offersForLeftCarts, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var (before, after, pause) = (now - CartWait, now - CartForgotten, now - CartPause);
        var due = context.ShoppingCarts.Where(c =>
            c.UserId != null && c.LastChangedAt < before && c.LastChangedAt > after
            && (c.RemindedAt == null || (c.RemindedAt < c.LastChangedAt && c.RemindedAt < pause)) && c.Items.Any()
            && context.Customers.Any(r => r.UserId == c.UserId && r.WantsNews)
            && context.Users.Any(u => u.Id == c.UserId && u.EmailConfirmed));

        await ForEachAsync(due.OrderBy(c => c.LastChangedAt).Select(c => c.Id), async id =>
        {
            if (await due.Where(c => c.Id == id).ExecuteUpdateAsync(set => set.SetProperty(c => c.RemindedAt, now), ct) == 0) return;
            var cart = await context.ShoppingCarts.AsNoTracking().Include(c => c.Items).SingleAsync(c => c.Id == id, ct);
            var ids = cart.Items.Select(i => i.ProductId).ToList();
            var titles = await context.Products.Where(p => ids.Contains(p.Id) && p.Published && !p.Deleted).ToDictionaryAsync(p => p.Id, p => p.Title, ct);
            if (titles.Count == 0) return;
            var reader = await Readers(context.Customers.Where(c => c.UserId == cart.UserId)).SingleAsync(ct);
            outbox.Add(NewsEmails.LeftCart(
                reader, cart.Items.Where(i => titles.ContainsKey(i.ProductId)).Select(i => (i.Quantity, titles[i.ProductId])),
                [.. offersForLeftCarts.Where(o => cart.PauseUntil(now) >= TimeSpan.FromHours(o.Rule.IdleHours))], outbox));
        }, ct);
    }

    private async Task SendForBirthdaysAsync(List<Offer> birthdayOffers, CancellationToken ct)
    {
        if (birthdayOffers.Count == 0) return;
        var now = clock.GetUtcNow().UtcDateTime;
        var pause = now - BirthdayPause;
        // The whole week in which the offer counts, for when the shop was not running on the day itself.
        var today = settings.Today(clock);
        var days = Enumerable.Range(0, OfferEngine.BirthdayDays).Select(i => today.AddDays(-i)).ToList();
        var dates = days.Select(d => d.Month * 100 + d.Day).ToList();
        if (days.Exists(d => d is { Month: 2, Day: 28 } && !DateTime.IsLeapYear(d.Year))) dates.Add(229);
        var due = context.Customers.Where(c =>
            c.WantsNews && c.Birthday != null && dates.Contains(c.Birthday.Value.Month * 100 + c.Birthday.Value.Day)
            && (c.BirthdayEmailAt == null || c.BirthdayEmailAt < pause)
            && context.Users.Any(u => u.Id == c.UserId && u.EmailConfirmed));

        await ForEachAsync(due.OrderBy(c => c.Id).Select(c => c.Id), async id =>
        {
            if (await due.Where(c => c.Id == id).ExecuteUpdateAsync(set => set.SetProperty(c => c.BirthdayEmailAt, now), ct) == 0) return;
            outbox.Add(NewsEmails.Birthday(await Readers(context.Customers.Where(c => c.Id == id)).SingleAsync(ct), birthdayOffers, outbox));
        }, ct);
    }

    private IQueryable<NewsReader> Readers(IQueryable<Customer> customers) =>
        customers.Join(context.Users, c => c.UserId, u => u.Id, (c, u) => new NewsReader(c.Id, u.Email!, c.NewsKey!));

    /// <summary>In batches: whatever was claimed is no longer among the due ones.</summary>
    private async Task ForEachAsync(IQueryable<int> due, Func<int, Task> write, CancellationToken ct)
    {
        while (await due.Take(BatchSize).ToListAsync(ct) is { Count: > 0 } ids)
        {
            foreach (var id in ids)
            {
                await using var transaction = await context.Database.BeginTransactionAsync(ct);
                await write(id);
                await context.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }
            context.ChangeTracker.Clear();
        }
    }
}
