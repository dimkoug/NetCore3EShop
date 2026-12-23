using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using ShopProject.Application.Common;

namespace ShopProject.Application.Models;

public class ProductModel : IModel
{
    public int Id { get; set; }
    [Required] public string Title { get; set; } = "";
    public string? Description { get; set; }
    [DisplayName("Parent")] public int? ParentId { get; set; }
    [DisplayName("Parent")] public string? ParentTitle { get; set; }
    public int? VariantOfId { get; set; }

    /// <summary>Whether the public can choose between it and others.</summary>
    public bool HasVariants { get; set; }
    [DisplayName("Brand"), Range(1, int.MaxValue, ErrorMessage = "Select a brand.")] public int BrandId { get; set; }
    public string? BrandTitle { get; set; }
    public string? Hero { get; set; }
    [Range(0, 9999999999)] public decimal Price { get; set; }

    /// <summary>What it costs with the offers that everyone gets. Null if that is the normal price.</summary>
    [ScaffoldColumn(false)] public decimal? OfferPrice { get; set; }
    public int Order { get; set; }

    /// <summary>Null if it is not counted. Has an address of its own to change it, so what a form sends here is ignored.</summary>
    public int? Stock { get; set; }
    public bool Published { get; set; }
    public bool Deleted { get; set; }
    public bool Featured { get; set; }
    [DisplayName("Categories")] public List<int> SelectedCategories { get; set; } = [];
    [DisplayName("Tags")] public List<int> SelectedTags { get; set; } = [];

    /// <summary>File names of newly uploaded pictures, added to the existing ones.</summary>
    public List<string> NewMedia { get; set; } = [];
    public List<MediaModel> Media { get; set; } = [];
    public List<ProductAttributeModel> Attributes { get; set; } = [];
    public List<ProductModel> Children { get; set; } = [];
}

public class ProductAttributeModel
{
    public int ProductId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Select an attribute.")] public int FeatureAttributeId { get; set; }
    [DisplayName("Product")] public string? ProductTitle { get; set; }
    [DisplayName("Feature")] public string? FeatureTitle { get; set; }
    [DisplayName("Attribute")] public string? Title { get; set; }
}

public class BrandModel : IModel
{
    public int Id { get; set; }
    [Required] public string Title { get; set; } = "";
    public bool Published { get; set; }
    public bool Deleted { get; set; }
}

public class ShopCategoryModel : IModel
{
    public int Id { get; set; }
    [Required] public string Title { get; set; } = "";
    [DisplayName("Parent")] public int? ParentId { get; set; }
    [DisplayName("Parent")] public string? ParentTitle { get; set; }
    public string? Hero { get; set; }
    public int Order { get; set; }
    public bool Published { get; set; }
    public bool Deleted { get; set; }
    public List<FeatureModel> Features { get; set; } = [];
}

public class FeatureModel : IModel
{
    public int Id { get; set; }
    [Required] public string Title { get; set; } = "";
    public bool Published { get; set; }
    public bool Deleted { get; set; }
    [DisplayName("Categories"), MinLength(1, ErrorMessage = "Select at least one category.")]
    public List<int> SelectedCategories { get; set; } = [];
    public List<FeatureAttributeModel> Attributes { get; set; } = [];
}

public class FeatureAttributeModel : IModel
{
    public int Id { get; set; }
    [DisplayName("Feature"), Range(1, int.MaxValue, ErrorMessage = "Select a feature.")] public int FeatureId { get; set; }
    [DisplayName("Feature")] public string? FeatureTitle { get; set; }
    [Required] public string Title { get; set; } = "";
    public bool Published { get; set; }
    public bool Deleted { get; set; }
}

public sealed record CategoryMenuItem(int Id, string Title, IReadOnlyList<CategoryMenuItem> Children)
{
    /// <summary>This category, followed by all below it.</summary>
    public IEnumerable<CategoryMenuItem> WithAllBelow() => Children.SelectMany(c => c.WithAllBelow()).Prepend(this);
}

/// <param name="Offers">What everyone gets cheaper now, the largest saving in percent first.</param>
/// <param name="Featured">What the owner marked as featured, filled up with the first other products.</param>
public sealed record HomePageModel(
    IReadOnlyList<DepartmentModel> Departments, IReadOnlyList<ProductModel> Offers, IReadOnlyList<ProductModel> Featured);

/// <summary>A category of the top level with some of the lowest ones in it that have products to sell.</summary>
public sealed record DepartmentModel(int Id, string Title, IReadOnlyList<DepartmentCategoryModel> Categories);

public sealed record DepartmentCategoryModel(int Id, string Title, string? Picture);
