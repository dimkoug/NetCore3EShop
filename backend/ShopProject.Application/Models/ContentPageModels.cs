namespace ShopProject.Application.Models;

/// <param name="Excerpt">The beginning of the text. Not HTML.</param>
/// <param name="Date">In the time zone of the shop.</param>
public sealed record ContentSummary(int Id, string Title, string Excerpt, string? Picture, DateOnly Date);

public sealed record ContentDetails(int Id, string Title, string Text, IReadOnlyList<string> Pictures, DateOnly Date);

public sealed record EventSummary(
    int Id, string Title, string Excerpt, string? Picture, DateTime Start, DateTime End, string? Location, bool Over);

public sealed record EventPage(
    int Id, string Title, string Text, IReadOnlyList<string> Pictures, DateTime Start, DateTime End, string? Location, bool Over);

public sealed record BlogCategoryLink(int Id, string Title);

/// <summary>What anyone may know about an offer: no codes, groups or limits.</summary>
public sealed record PublicOffer(int Id, string Title, string Description, DateTime End);

/// <param name="Text">Null if the owner entered only a picture.</param>
/// <param name="Url">Null if it leads nowhere.</param>
public sealed record PublicBanner(int Id, string? Text, string? Url, string? Picture);
