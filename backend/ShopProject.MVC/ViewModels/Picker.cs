namespace ShopProject.MVC.ViewModels;

/// <summary>A form field for products or customers. They are looked up, as there can be too many for a select box.</summary>
/// <param name="Name">The property of the form's model.</param>
/// <param name="Titles">How the chosen ones are called.</param>
/// <param name="Controller">Its action Options answers the lookups.</param>
/// <param name="Noun">What is looked up, in the singular.</param>
/// <param name="SearchBy">What the owner types.</param>
public sealed record Picker(
    string Name, IEnumerable<int> Chosen, IReadOnlyDictionary<int, string> Titles, bool Multiple,
    string Controller = "Products", string Noun = "product", string SearchBy = "title")
{
    /// <summary>The most that one lookup answers with. picker.js knows this number too.</summary>
    public const int Results = 20;
}

/// <summary>The search box above a management list.</summary>
public sealed record ListSearch(string Text, string SearchBy, int Count, string Noun);
