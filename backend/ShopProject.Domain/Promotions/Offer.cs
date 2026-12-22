using ShopProject.Domain.Common;

namespace ShopProject.Domain.Promotions;

/// <summary>The editable fields of an offer.</summary>
public sealed record OfferDetails(
    string Title, string Description, DateTime StartDate, DateTime EndDate, bool Published, bool Deleted);

/// <summary>A period with special prices for some products. The cart does not apply these prices yet.</summary>
public class Offer : Entity
{
    private readonly List<OfferLine> _lines = [];

    private Offer() { }

    public Offer(OfferDetails details) => Update(details);

    public string Title { get; private set; } = "";
    public string Description { get; private set; } = "";
    public DateTime StartDate { get; private set; }
    public DateTime EndDate { get; private set; }
    public bool Published { get; private set; }
    public bool Deleted { get; private set; }
    public IReadOnlyCollection<OfferLine> Lines => _lines;

    public void Update(OfferDetails details)
    {
        var title = Guard.Required(details.Title, "Title");
        var description = Guard.Required(details.Description, "Description");
        if (details.EndDate < details.StartDate)
            throw new DomainException("An offer cannot end before it starts.");

        Title = title;
        Description = description;
        StartDate = details.StartDate;
        EndDate = details.EndDate;
        Published = details.Published;
        Deleted = details.Deleted;
    }

    /// <summary>Sets the special price of a product, replacing an earlier one.</summary>
    public void SetPrice(int productId, decimal price)
    {
        var amount = Guard.Money(price, "Offer price");
        var line = _lines.Find(l => l.ProductId == productId);
        if (line is null) _lines.Add(new OfferLine(productId, amount));
        else line.ChangePrice(amount);
    }
}

public class OfferLine : Entity
{
    private OfferLine() { }

    internal OfferLine(int productId, decimal price)
    {
        ProductId = Guard.Reference(productId, "Product");
        Price = price;
    }

    public int ProductId { get; private set; }
    public decimal Price { get; private set; }

    internal void ChangePrice(decimal price) => Price = price;
}
