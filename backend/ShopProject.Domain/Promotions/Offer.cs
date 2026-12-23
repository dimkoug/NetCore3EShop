using ShopProject.Domain.Common;

namespace ShopProject.Domain.Promotions;

/// <summary>The editable fields of an offer. Without a rule it gives special prices, see <see cref="Offer.Lines"/>.</summary>
/// <param name="Code">What customers type to activate the offer.</param>
/// <param name="MaxUses">How many orders can use the offer in total.</param>
public sealed record OfferDetails(
    string Title, string Description, DateTime StartDate, DateTime EndDate, bool Published, bool Deleted,
    OfferRule? Rule = null, string? Code = null, int? MaxUses = null);

/// <summary>
/// An advantage for customers during some period. <see cref="Rule"/> says which, <see cref="OfferEngine"/> applies it.
/// </summary>
public class Offer : Entity
{
    /// <summary>Every cart is priced with all of them.</summary>
    public const int MaxPrices = 500;

    private readonly List<OfferLine> _lines = [];

    private Offer() { }

    public Offer(OfferDetails details) => Update(details);

    public string Title { get; private set; } = "";
    public string Description { get; private set; } = "";
    public DateTime StartDate { get; private set; }
    public DateTime EndDate { get; private set; }
    public bool Published { get; private set; }
    public bool Deleted { get; private set; }
    public OfferRule Rule { get; private set; } = new();

    /// <summary>In capitals. Only for offers that are activated with a coupon code.</summary>
    public string? Code { get; private set; }
    public int? MaxUses { get; private set; }

    /// <summary>Only counted while there is a limit, so that busy offers do not make orders wait for each other.</summary>
    public int UseCount { get; private set; }
    public IReadOnlyCollection<OfferLine> Lines => _lines;

    public void Update(OfferDetails details)
    {
        var title = Guard.Required(details.Title, "Title");
        var description = Guard.Required(details.Description, "Description");
        if (details.EndDate < details.StartDate)
            throw new DomainException("An offer cannot end before it starts.");

        var rule = (details.Rule ?? new OfferRule()).Validated();
        var code = rule.Activation == OfferActivation.CouponCode ? NormalizeCode(Guard.Required(details.Code, "Coupon code")) : null;
        if (details.MaxUses < 1) throw new DomainException("The number of uses has to be above 0.");

        Title = title;
        Description = description;
        StartDate = details.StartDate;
        EndDate = details.EndDate;
        Published = details.Published;
        Deleted = details.Deleted;
        Rule = rule;
        Code = code;
        MaxUses = details.MaxUses;
    }

    /// <param name="now">In the time zone of the shop, like the dates of the offer.</param>
    public bool IsActive(DateTime now) =>
        Published && !Deleted && StartDate <= now && now <= EndDate && !(UseCount >= MaxUses);

    public void RecordUse()
    {
        if (MaxUses is not null) UseCount++;
    }

    /// <summary>For when an order that used the offer is deleted.</summary>
    public void TakeBackUse()
    {
        if (UseCount > 0) UseCount--;
    }

    /// <summary>Codes are compared without regard to capitals and surrounding spaces.</summary>
    public static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();

    /// <summary>Sets the special price of a product, replacing an earlier one.</summary>
    public void SetPrice(int productId, decimal price)
    {
        var amount = Guard.Money(price, "Offer price");
        var line = _lines.Find(l => l.ProductId == productId);
        if (line is not null) line.ChangePrice(amount);
        else if (_lines.Count >= MaxPrices) throw new DomainException($"An offer can have {MaxPrices} special prices. Add another offer for more.");
        else _lines.Add(new OfferLine(productId, amount));
    }

    /// <returns>False if the product has none.</returns>
    public bool RemovePrice(int productId) => _lines.RemoveAll(l => l.ProductId == productId) > 0;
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
