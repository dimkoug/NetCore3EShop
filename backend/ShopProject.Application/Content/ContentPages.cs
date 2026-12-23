using ShopProject.Application.Abstractions;
using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Domain.Content;
using ShopProject.Domain.Promotions;

namespace ShopProject.Application.Content;

/// <summary>The public pages for blog, events, press releases and offers, and the banners.</summary>
public interface IContentPages
{
    /// <summary>Null if visitors cannot see such a category.</summary>
    /// <param name="categoryId">Includes the categories below it.</param>
    Task<PagedResult<ContentSummary>?> ListPostsAsync(int? categoryId, int page, CancellationToken ct = default);
    Task<ContentDetails?> FindPostAsync(int id, CancellationToken ct = default);

    /// <summary>Each directly before those below it.</summary>
    Task<List<BlogCategoryLink>> ListBlogCategoriesAsync(CancellationToken ct = default);

    Task<PagedResult<EventSummary>> ListEventsAsync(int page, CancellationToken ct = default);
    Task<EventPage?> FindEventAsync(int id, CancellationToken ct = default);
    Task<PagedResult<ContentSummary>> ListPressReleasesAsync(int page, CancellationToken ct = default);
    Task<ContentDetails?> FindPressReleaseAsync(int id, CancellationToken ct = default);

    /// <summary>The offers that every visitor can use at this moment.</summary>
    Task<List<PublicOffer>> ListOffersAsync(CancellationToken ct = default);
    Task<List<PublicBanner>> ListBannersAsync(LocationType location, CancellationToken ct = default);
}

public sealed class ContentPages(
    IPublicContent content, IRepository<BlogCategory> categories, IOfferRepository offers, ShopSettings settings, TimeProvider clock)
    : IContentPages
{
    private const int PageSize = 12;
    private const int ExcerptLength = 240;

    public async Task<PagedResult<ContentSummary>?> ListPostsAsync(int? categoryId, int page, CancellationToken ct = default)
    {
        List<int>? wanted = null;
        if (categoryId is { } id)
        {
            var visible = await VisibleCategoriesAsync(ct);
            if (visible.All(c => c.Id != id)) return null;
            wanted = [id];
            // Every category comes after the one above it, so one pass finds all below.
            foreach (var category in visible)
                if (category.ParentId is { } parent && wanted.Contains(parent)) wanted.Add(category.Id);
        }

        page = Math.Max(page, 1);
        var (items, total) = await content.PagePostsAsync(wanted, page, PageSize, ExcerptLength + 1, ct);
        return new([.. items.Select(Summary)], total, page, PageSize);
    }

    public async Task<ContentDetails?> FindPostAsync(int id, CancellationToken ct = default) =>
        await content.FindPostAsync(id, ct) is { } post ? Details(post) : null;

    public async Task<List<BlogCategoryLink>> ListBlogCategoriesAsync(CancellationToken ct = default) =>
        [.. (await VisibleCategoriesAsync(ct)).Select(c => new BlogCategoryLink(c.Id, c.Title))];

    public async Task<PagedResult<EventSummary>> ListEventsAsync(int page, CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        var now = settings.LocalNow(clock);
        var (items, total) = await content.PageEventsAsync(now, page, PageSize, ExcerptLength + 1, ct);
        return new([.. items.Select(e => new EventSummary(
            e.Id, e.Title, Excerpt(e.Text), e.Files.FirstOrDefault(PictureField.IsPicture), e.Start, e.End, e.Location, e.End < now))],
            total, page, PageSize);
    }

    public async Task<EventPage?> FindEventAsync(int id, CancellationToken ct = default) =>
        await content.FindEventAsync(id, ct) is not { } e ? null
            : new EventPage(e.Id, e.Title, e.Text, [.. e.Files.Where(PictureField.IsPicture)], e.Start, e.End, e.Location,
                e.End < settings.LocalNow(clock));

    public async Task<PagedResult<ContentSummary>> ListPressReleasesAsync(int page, CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        var (items, total) = await content.PagePressReleasesAsync(page, PageSize, ExcerptLength + 1, ct);
        return new([.. items.Select(Summary)], total, page, PageSize);
    }

    public async Task<ContentDetails?> FindPressReleaseAsync(int id, CancellationToken ct = default) =>
        await content.FindPressReleaseAsync(id, ct) is { } release ? Details(release) : null;

    // An offer that needs a code or a voucher is left out: whoever may use it was told about it.
    public async Task<List<PublicOffer>> ListOffersAsync(CancellationToken ct = default) =>
        [.. (await offers.ListActiveAsync(settings.LocalNow(clock), ct))
            .Where(o => o.Rule is
            {
                Audience: OfferAudience.Everyone,
                Activation: OfferActivation.Automatic or OfferActivation.Points or OfferActivation.PaymentMethod
            })
            .Select(o => new PublicOffer(o.Id, o.Title, o.Description, o.EndDate))];

    public async Task<List<PublicBanner>> ListBannersAsync(LocationType location, CancellationToken ct = default) =>
        [.. (await content.ListBannersAsync(location, ct))
            .Select(b => new PublicBanner(b.Id, string.IsNullOrWhiteSpace(b.Code) ? null : b.Code, SafeAddress(b.Url),
                PictureField.IsPicture(b.ImagePath) ? b.ImagePath : null))
            .Where(b => b.Text is not null || b.Picture is not null)];

    /// <summary>In the order of the tree. Below a hidden category everything is hidden.</summary>
    private async Task<List<BlogCategory>> VisibleCategoriesAsync(CancellationToken ct)
    {
        var below = (await categories.ListPlainAsync(ct)).Where(c => c.Published && !c.Deleted)
            .OrderBy(c => c.Order).ThenBy(c => c.Id).ToLookup(c => c.ParentId);
        return [.. Below(null)];

        IEnumerable<BlogCategory> Below(int? id) => below[id].SelectMany(c => Below(c.Id).Prepend(c));
    }

    private ContentSummary Summary(ContentItem item) =>
        new(item.Id, item.Title, Excerpt(item.Text), item.Files.FirstOrDefault(PictureField.IsPicture), Day(item));

    private ContentDetails Details(ContentItem item) =>
        new(item.Id, item.Title, item.Text, [.. item.Files.Where(PictureField.IsPicture)], Day(item));

    private DateOnly Day(ContentItem item) => DateOnly.FromDateTime(settings.ToLocal(item.CreatedAt));

    /// <summary>Whole words if possible, and never half a character.</summary>
    private static string Excerpt(string text)
    {
        if (text.Length <= ExcerptLength) return text;
        var end = text.LastIndexOf(' ', ExcerptLength - 1);
        if (end < ExcerptLength / 2) end = char.IsHighSurrogate(text[ExcerptLength - 1]) ? ExcerptLength - 1 : ExcerptLength;
        return text[..end].TrimEnd() + "…";
    }

    /// <summary>A page of the shop or another site. Anything else could run a script.</summary>
    private static string? SafeAddress(string? address)
    {
        address = address?.Trim();
        // Browsers leave out tabs and line breaks, so "/<tab>/example.com" would lead to another site.
        if (address is null || address.Any(char.IsControl)) return null;
        if (address is ['/', ..]) return address.Length > 1 && address[1] is '/' or '\\' ? null : address;
        return Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? address : null;
    }
}
