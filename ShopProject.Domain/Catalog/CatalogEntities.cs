using ShopProject.Domain.Common;

namespace ShopProject.Domain.Catalog;

public class Brand : ContentEntity
{
    public string Title { get; set; } = "";
}

public class ShopCategory : ContentEntity
{
    public string Title { get; set; } = "";
    public string? Hero { get; set; }
    public int Order { get; set; }
    public int? ParentId { get; set; }
    public ShopCategory? Parent { get; set; }
    public List<Feature> Features { get; } = [];
}

/// <summary>A filterable characteristic, such as "Colour".</summary>
public class Feature : ContentEntity
{
    public string Title { get; set; } = "";
    public List<FeatureAttribute> Attributes { get; } = [];
    public List<ShopCategory> Categories { get; } = [];
}

/// <summary>One possible value of a <see cref="Feature"/>, such as "Red".</summary>
public class FeatureAttribute : ContentEntity
{
    public string Title { get; set; } = "";
    public int FeatureId { get; set; }
    public Feature? Feature { get; set; }
}
