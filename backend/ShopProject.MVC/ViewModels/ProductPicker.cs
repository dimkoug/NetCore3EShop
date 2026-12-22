namespace ShopProject.MVC.ViewModels;

/// <summary>A form field for products. They are looked up by title, as there can be too many for a select box.</summary>
/// <param name="Name">The property of the form's model.</param>
/// <param name="Titles">The titles of the chosen products.</param>
public sealed record ProductPicker(string Name, IEnumerable<int> Chosen, IReadOnlyDictionary<int, string> Titles, bool Multiple);
