using ShopProject.Application.Common;

namespace ShopProject.MVC.ViewModels;

/// <summary>The links below a list to its other pages.</summary>
/// <param name="Filters">Query values that every link keeps, such as the search text.</param>
public sealed record Pager(int Page, int TotalPages, IDictionary<string, string> Filters)
{
    /// <summary>Rows per page in the management lists.</summary>
    public const int OwnerRows = 50;

    public static Pager For<T>(PagedResult<T> list, IDictionary<string, string> filters = null) =>
        new(list.Page, list.TotalPages, filters ?? new Dictionary<string, string>());

    /// <summary>The first and last page and those around the current one: a long list can have thousands.</summary>
    public IEnumerable<int> Numbers => new[] { 1, Page - 2, Page - 1, Page, Page + 1, Page + 2, TotalPages }
        .Where(n => n >= 1 && n <= TotalPages).Distinct().Order();

    /// <summary>Query values for the chosen feature values.</summary>
    public static Dictionary<string, string> SelectedItems(IEnumerable<string> titles) =>
        titles.Select((title, i) => (Key: $"SelectedItems[{i}]", title)).ToDictionary(p => p.Key, p => p.title);
}
