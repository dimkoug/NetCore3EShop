using ShopProject.Domain.Common;
using ShopProject.Domain.Content;

namespace ShopProject.Domain.Catalog;

public sealed record ProductDetails(
    string Title,
    string? Description,
    int BrandId,
    decimal Price,
    int? ParentId,
    int Order,
    bool Published,
    bool Deleted,
    bool Featured);

public class Product : Entity
{
    private readonly List<ShopCategory> _categories = [];
    private readonly List<Tag> _tags = [];
    private readonly List<Media> _media = [];
    private readonly List<FeatureAttribute> _attributes = [];
    private readonly List<Product> _children = [];

    private Product() { }

    public Product(ProductDetails details) => Update(details);

    public string Title { get; private set; } = "";
    public string? Description { get; private set; }
    public string? Hero { get; private set; }
    public decimal Price { get; private set; }
    public int Order { get; private set; }
    public bool Published { get; private set; }
    public bool Deleted { get; private set; }
    public bool Featured { get; private set; }

    public int BrandId { get; private set; }
    public Brand? Brand { get; private set; }

    public int? ParentId { get; private set; }
    public Product? Parent { get; private set; }

    public IReadOnlyCollection<Product> Children => _children;
    public IReadOnlyCollection<ShopCategory> Categories => _categories;
    public IReadOnlyCollection<Tag> Tags => _tags;
    public IReadOnlyCollection<Media> Media => _media;
    public IReadOnlyCollection<FeatureAttribute> Attributes => _attributes;

    public void Update(ProductDetails details)
    {
        // Validate everything first so a rejected update leaves no partial change behind.
        var title = Guard.Required(details.Title, "Title");
        var brandId = Guard.Reference(details.BrandId, "Brand");
        var price = Guard.Money(details.Price, "Price");
        if (details.ParentId is { } parentId && parentId == Id)
            throw new DomainException("A product cannot be its own parent.");

        Title = title;
        Description = details.Description;
        BrandId = brandId;
        Price = price;
        ParentId = details.ParentId;
        Order = details.Order;
        Published = details.Published;
        Deleted = details.Deleted;
        Featured = details.Featured;
    }

    public void SetHero(string path) => Hero = Guard.Required(path, "Hero");

    public void ReplaceCategories(IReadOnlyCollection<ShopCategory> categories)
    {
        if (categories.Count == 0) throw new DomainException("Select at least one category.");
        _categories.Clear();
        _categories.AddRange(categories);
    }

    public void ReplaceTags(IEnumerable<Tag> tags)
    {
        _tags.Clear();
        _tags.AddRange(tags);
    }

    public void AddMedia(Media media) => _media.Add(media);

    public void AddAttribute(FeatureAttribute attribute)
    {
        if (_attributes.All(a => a.Id != attribute.Id)) _attributes.Add(attribute);
    }

    public void RemoveAttribute(int featureAttributeId) => _attributes.RemoveAll(a => a.Id == featureAttributeId);
}
