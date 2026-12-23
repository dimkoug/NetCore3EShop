using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using ShopProject.Application.Abstractions;
using ShopProject.Domain.Content;

namespace ShopProject.Infrastructure.Persistence.Repositories;

internal sealed class PublicContent(ApplicationDbContext context) : IPublicContent
{
    private IQueryable<BlogPost> Posts => Visible<BlogPost>();
    private IQueryable<Event> Events => Visible<Event>();
    private IQueryable<PressRelease> PressReleases => Visible<PressRelease>();

    // By id and not by date: new ones get higher ids, and the primary key keeps the first pages fast.
    public Task<(List<ContentItem> Items, int TotalCount)> PagePostsAsync(
        IReadOnlyCollection<int>? categoryIds, int page, int pageSize, int textLength, CancellationToken ct = default)
    {
        var posts = categoryIds is null ? Posts : Posts.Where(p => p.Categories.Any(c => categoryIds.Contains(c.Id)));
        return ListQueries.PageWithTotalAsync(
            posts.Select(p => p.Id), posts.OrderByDescending(p => p.Id).Select(Post(textLength)), page, pageSize, ct);
    }

    public Task<ContentItem?> FindPostAsync(int id, CancellationToken ct = default) =>
        Posts.Where(p => p.Id == id).Select(Post(int.MaxValue)).FirstOrDefaultAsync(ct);

    // No index can serve this order. Owners write events by hand, so there are never very many.
    public Task<(List<EventItem> Items, int TotalCount)> PageEventsAsync(
        DateTime now, int page, int pageSize, int textLength, CancellationToken ct = default) =>
        ListQueries.PageWithTotalAsync(Events.Select(e => e.Id), Events
            .OrderBy(e => e.EndDate < now)
            .ThenBy(e => e.EndDate < now ? (DateTime?)null : e.StartDate)
            .ThenByDescending(e => e.StartDate).ThenByDescending(e => e.Id)
            .Select(Event(textLength)), page, pageSize, ct);

    public Task<EventItem?> FindEventAsync(int id, CancellationToken ct = default) =>
        Events.Where(e => e.Id == id).Select(Event(int.MaxValue)).FirstOrDefaultAsync(ct);

    public Task<(List<ContentItem> Items, int TotalCount)> PagePressReleasesAsync(
        int page, int pageSize, int textLength, CancellationToken ct = default) =>
        ListQueries.PageWithTotalAsync(PressReleases.Select(p => p.Id),
            PressReleases.OrderByDescending(p => p.Id).Select(PressRelease(textLength)), page, pageSize, ct);

    public Task<ContentItem?> FindPressReleaseAsync(int id, CancellationToken ct = default) =>
        PressReleases.Where(p => p.Id == id).Select(PressRelease(int.MaxValue)).FirstOrDefaultAsync(ct);

    public Task<List<Banner>> ListBannersAsync(LocationType location, CancellationToken ct = default) =>
        Visible<Banner>().Where(b => b.Location == location).OrderBy(b => b.Order).ThenBy(b => b.Id).ToListAsync(ct);

    private IQueryable<T> Visible<T>() where T : Domain.Common.ContentEntity =>
        context.Set<T>().AsNoTracking().Where(e => e.Published && !e.Deleted);

    // Pictures chosen in a form are saved without being published on their own, so only deleted ones are left out.
    private static Expression<Func<BlogPost, ContentItem>> Post(int textLength) => p => new ContentItem(
        p.Id, p.Title, p.Description.Substring(0, textLength),
        p.Media.Where(m => !m.Deleted).OrderBy(m => m.Id).Select(m => m.MediaPath).ToList(), p.CreatedAt);

    private static Expression<Func<Event, EventItem>> Event(int textLength) => e => new EventItem(
        e.Id, e.Title, e.Description.Substring(0, textLength),
        e.Media.Where(m => !m.Deleted).OrderBy(m => m.Id).Select(m => m.MediaPath).ToList(), e.StartDate, e.EndDate,
        e.EventLocation!.Published && !e.EventLocation.Deleted ? e.EventLocation.Title : null);

    private static Expression<Func<PressRelease, ContentItem>> PressRelease(int textLength) => p => new ContentItem(
        p.Id, p.Title, p.Description.Substring(0, textLength),
        p.MediaPath == null ? new List<string>() : new List<string> { p.MediaPath }, p.CreatedAt);
}
