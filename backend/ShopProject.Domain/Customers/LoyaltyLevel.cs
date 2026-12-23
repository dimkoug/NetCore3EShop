using ShopProject.Domain.Common;

namespace ShopProject.Domain.Customers;

/// <summary>A group, such as "Gold", that customers belong to while they spend enough. Only the highest one counts.</summary>
public class LoyaltyLevel : Entity
{
    private LoyaltyLevel() { }

    public LoyaltyLevel(string title, decimal minSpend) => Update(title, minSpend);

    /// <summary>The name of the group.</summary>
    public string Title { get; private set; } = "";

    /// <summary>What the products of the last year have to come to, after discounts and without delivery.</summary>
    public decimal MinSpend { get; private set; }

    public void Update(string title, decimal minSpend)
    {
        var name = Guard.Required(title, "Title").Trim();
        if (name.Contains(',')) throw new DomainException("The name of a level cannot contain a comma.");
        if (minSpend <= 0) throw new DomainException("Enter an amount above 0.");
        Title = name;
        MinSpend = Guard.Money(minSpend, "Amount");
    }

    /// <summary>Orders from before this moment no longer count.</summary>
    public static DateTime CountsSince(DateTime now) => now.AddYears(-1);
}
