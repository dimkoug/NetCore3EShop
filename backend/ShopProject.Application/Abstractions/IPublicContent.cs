using ShopProject.Domain.Content;

namespace ShopProject.Application.Abstractions;

/// <summary>Content as visitors may see it: published, not deleted, and only what a page shows.</summary>
public interface IPublicContent
{
    /// <summary>The newest first, with only the beginning of each text.</summary>
    /// <param name="categoryIds">Posts of at least one of these, or null for all.</param>
    Task<(List<ContentItem> Items, int TotalCount)> PagePostsAsync(
        IReadOnlyCollection<int>? categoryIds, int page, int pageSize, int textLength, CancellationToken ct = default);

    Task<ContentItem?> FindPostAsync(int id, CancellationToken ct = default);

    /// <summary>Those that are not over, the next one first; then the others, the latest first.</summary>
    /// <param name="now">In the time zone of the shop.</param>
    Task<(List<EventItem> Items, int TotalCount)> PageEventsAsync(
        DateTime now, int page, int pageSize, int textLength, CancellationToken ct = default);

    Task<EventItem?> FindEventAsync(int id, CancellationToken ct = default);

    /// <summary>The newest first, with only the beginning of each text.</summary>
    Task<(List<ContentItem> Items, int TotalCount)> PagePressReleasesAsync(
        int page, int pageSize, int textLength, CancellationToken ct = default);

    Task<ContentItem?> FindPressReleaseAsync(int id, CancellationToken ct = default);

    /// <summary>In the order the owner chose.</summary>
    Task<List<Banner>> ListBannersAsync(LocationType location, CancellationToken ct = default);
}

/// <param name="Files">Paths of all files that belong to it, which need not be pictures.</param>
/// <param name="CreatedAt">UTC.</param>
public sealed record ContentItem(int Id, string Title, string Text, List<string> Files, DateTime CreatedAt);

/// <param name="Start">As typed by the owner, like <paramref name="End"/>.</param>
/// <param name="Location">Null if the location is hidden.</param>
public sealed record EventItem(int Id, string Title, string Text, List<string> Files, DateTime Start, DateTime End, string? Location);
