using ShopProject.Domain.Common;

namespace ShopProject.Domain.Catalog;

/// <summary>Waiting comes first, as in the owner's list.</summary>
public enum ReviewStatus { Waiting, Approved, Refused }

/// <summary>What a buyer says about a product. The public sees it once the owner has approved it.</summary>
public class Review : Entity
{
    public const int LongestName = 50;
    public const int LongestText = 2000;

    private Review() { }

    public Review(int productId, int customerId, int stars, string? name, string? text, DateTime now)
    {
        ProductId = Guard.Reference(productId, "Product");
        CustomerId = Guard.Reference(customerId, "Customer");
        Change(stars, name, text, now);
    }

    public int ProductId { get; private set; }
    public Product? Product { get; private set; }
    public int CustomerId { get; private set; }
    public int Stars { get; private set; }

    /// <summary>Chosen for the public, so that nobody has to show their real name.</summary>
    public string Name { get; private set; } = null!;
    public string? Text { get; private set; }

    /// <summary>UTC. Not moved by the decision of the owner, unlike UpdatedAt.</summary>
    public DateTime WrittenAt { get; private set; }
    public ReviewStatus Status { get; private set; }

    /// <summary>Something else than what the owner decided about needs a new decision.</summary>
    public void Change(int stars, string? name, string? text, DateTime now)
    {
        if (stars is < 1 or > 5) throw new DomainException("Choose from 1 to 5 stars.");
        name = Guard.Required(name, "Name");
        text = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        if (name.Length > LongestName) throw new DomainException($"The name can have {LongestName} characters.");
        if (text?.Length > LongestText) throw new DomainException($"The review can have {LongestText} characters.");
        if ((stars, name, text) == (Stars, Name, Text)) return;

        (Stars, Name, Text, WrittenAt, Status) = (stars, name, text, now, ReviewStatus.Waiting);
    }

    public void Decide(ReviewStatus status) => Status = status;
}
