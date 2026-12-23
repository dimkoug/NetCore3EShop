using ShopProject.Domain.Common;
using ShopProject.Domain.Content;

namespace ShopProject.Domain.Catalog;

/// <summary>The editable fields of a product, passed as one value so that they are checked together.</summary>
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

/// <summary>
/// Something the shop sells. The setters are private: every change goes through a method that checks the rules, so a
/// product that breaks them cannot exist.
/// </summary>
public class Product : Entity
{
    private readonly List<ShopCategory> _categories = [];
    private readonly List<Tag> _tags = [];
    private readonly List<Media> _media = [];
    private readonly List<FeatureAttribute> _attributes = [];
    private readonly List<Product> _children = [];
    private readonly List<Product> _variants = [];

    // For EF Core, which fills the properties itself when it loads a product.
    private Product() { }

    public Product(ProductDetails details) => Update(details);

    public string Title { get; private set; } = "";
    public string? Description { get; private set; }

    /// <summary>
    /// The main picture: the name of an uploaded file, or a path starting with "/" for a picture that ships with the
    /// site.
    /// </summary>
    public string? Hero { get; private set; }
    public decimal Price { get; private set; }
    public int Order { get; private set; }
    public bool Published { get; private set; }

    /// <summary>Hides the product from the shop but keeps it for the owner.</summary>
    public bool Deleted { get; private set; }
    public bool Featured { get; private set; }

    /// <summary>How many can be sold. Null if they are not counted, and can always be ordered.</summary>
    public int? Stock { get; private set; }

    public int BrandId { get; private set; }
    public Brand? Brand { get; private set; }

    public int? ParentId { get; private set; }
    public Product? Parent { get; private set; }

    /// <summary>Products that name this one as their parent, shown as "Goes well with it".</summary>
    public IReadOnlyCollection<Product> Children => _children;

    /// <summary>The main product, if this is the same thing in another colour or size. Lists only show the main product.</summary>
    public int? VariantOfId { get; private set; }
    public Product? VariantOf { get; private set; }
    public IReadOnlyCollection<Product> Variants => _variants;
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

    /// <param name="main">Null to stand for itself again.</param>
    public void BecomeVariantOf(Product? main)
    {
        if (main == this) throw new DomainException("A product cannot be a variant of itself.");
        if (main is { VariantOfId: not null } or { VariantOf: not null })
            throw new DomainException($"\"{main.Title}\" is a variant itself. Choose its main product.");
        if (main is not null && _variants.Count > 0)
            throw new DomainException("This product has variants, so it cannot be a variant of another one.");
        VariantOf?._variants.Remove(this);
        VariantOf = main;
        VariantOfId = main?.Id;
        main?._variants.Add(this);
    }

    /// <param name="expected">What the owner saw, so that an order of that moment is not undone.</param>
    public void CorrectStock(int? stock, int? expected)
    {
        if (stock < 0) throw new DomainException("Stock cannot be negative.");
        if (Stock != expected) throw new DomainException("The stock has changed in the meantime. Look at it again.");
        Stock = stock;
    }

    /// <exception cref="DomainException">There are not that many.</exception>
    public void CheckStock(int quantity)
    {
        if (Stock is not { } left || left >= quantity) return;
        throw new DomainException(left switch
        {
            0 => $"\"{Title}\" is sold out.",
            1 => $"Only 1 of \"{Title}\" is left.",
            _ => $"Only {left} of \"{Title}\" are left."
        });
    }

    public void TakeFromStock(int quantity)
    {
        CheckStock(quantity);
        Stock -= quantity;
    }

    public void PutBackInStock(int quantity) => Stock += quantity;

    public void SetHero(string? path) => Hero = path;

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

    /// <summary>Adding a value the product already has does nothing.</summary>
    public void AddAttribute(FeatureAttribute attribute)
    {
        if (_attributes.All(a => a.Id != attribute.Id)) _attributes.Add(attribute);
    }

    public void RemoveAttribute(int featureAttributeId) => _attributes.RemoveAll(a => a.Id == featureAttributeId);
}
