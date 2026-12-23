using ShopProject.Domain.Common;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;

namespace ShopProject.Domain.Customers;

/// <summary>What the shop remembers about an account for its offers: benefits, groups and order count.</summary>
public class Customer : Entity
{
    private Customer() { }

    public Customer(string userId, string email, int? referredById = null)
    {
        UserId = Guard.Required(userId, "Account");
        Email = Guard.Required(email, "Email");
        ReferredById = referredById;
        ReferralCode = RandomCode.Create(8);
    }

    /// <summary>The account of ASP.NET Identity.</summary>
    public string UserId { get; private set; } = "";
    public string Email { get; private set; } = "";

    /// <summary>For example "B2B". Given by the owner; a <see cref="LoyaltyLevel"/> comes on top, see <see cref="GroupsWith"/>.</summary>
    public List<string> Groups { get; private set; } = [];
    public DateOnly? Birthday { get; private set; }

    /// <summary>One for every full euro spent on products.</summary>
    public int Points { get; private set; }

    /// <summary>Money for later orders, from cashback and referrals.</summary>
    public decimal Credit { get; private set; }
    public int OrderCount { get; private set; }

    /// <summary>Friends enter this when they register.</summary>
    public string ReferralCode { get; private set; } = "";
    public int? ReferredById { get; private set; }

    /// <summary>Whether to send emails about offers, carts and birthdays. Only if the customer has said so.</summary>
    public bool WantsNews { get; private set; }

    /// <summary>In the link that ends these emails, which has to work without a sign-in.</summary>
    public string? NewsKey { get; private set; }

    /// <summary>UTC. When the last email for a birthday was written.</summary>
    public DateTime? BirthdayEmailAt { get; private set; }

    public void ChooseNews(bool wanted)
    {
        WantsNews = wanted;
        if (wanted) NewsKey ??= RandomCode.Create(20); // links in older emails keep working
    }

    /// <summary>After the account has got another address, so that both stay the same.</summary>
    public void ChangeEmail(string email) => Email = Guard.Required(email, "Email");

    /// <summary>For the customer: only once, otherwise every week could be a birthday.</summary>
    public void EnterBirthday(DateOnly birthday, DateOnly today)
    {
        if (Birthday is not null) throw new DomainException("Your birthday is already known. Contact us to correct it.");
        CorrectBirthday(birthday, today);
    }

    /// <summary>For the owner.</summary>
    public void CorrectBirthday(DateOnly? birthday, DateOnly today)
    {
        if (birthday > today || birthday < today.AddYears(-130)) throw new DomainException("This birthday is not possible.");
        Birthday = birthday;
    }

    public void SetGroups(IEnumerable<string> groups) =>
        Groups = [.. groups.Select(g => g.Trim()).Where(g => g.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <param name="level">What the customer has earned, if anything.</param>
    public IReadOnlyList<string> GroupsWith(string? level) =>
        level is null || Groups.Contains(level, StringComparer.OrdinalIgnoreCase) ? Groups : [.. Groups, level];

    /// <summary>For the owner. A change instead of a new balance, so that an order at the same moment is not undone.</summary>
    public void ChangeBalance(int points, decimal credit)
    {
        if (Points + points < 0) throw new DomainException("Points cannot be negative.");
        Credit = Guard.Money(Credit + credit, "Credit");
        Points += points;
    }

    public void AddCredit(decimal amount) => Credit += Guard.Money(amount, "Credit");

    /// <summary>Takes what an order used and adds what it earned.</summary>
    public void RecordOrder(Quote quote, decimal creditUsed)
    {
        if (quote.PointsSpent > Points || creditUsed > Credit)
            throw new DomainException("You do not have enough points or credit for this order.");
        OrderCount++;
        Points += PointsFor(quote.Goods) - quote.PointsSpent;
        Credit += quote.Cashback - creditUsed;
    }

    /// <summary>
    /// Undoes <see cref="RecordOrder"/>. Rewards that were already spent are the shop's loss: balances stop at zero.
    /// </summary>
    public void TakeBackOrder(Order order)
    {
        OrderCount = Math.Max(0, OrderCount - 1);
        Points = Math.Max(0, Points + order.PointsSpent - PointsFor(order.Goods));
        Credit = Math.Max(0, Credit + order.CreditUsed - order.Cashback);
    }

    /// <summary>Whether nothing is lost by <see cref="TakeBackOrder"/>, because the rewards are still there.</summary>
    public bool StillHasRewardsOf(Order order) =>
        Points + order.PointsSpent >= PointsFor(order.Goods) && Credit + order.CreditUsed >= order.Cashback;

    /// <summary>Undoes <see cref="AddCredit"/>, as far as the credit has not been spent.</summary>
    public void TakeBackCredit(decimal amount) => Credit = Math.Max(0, Credit - Guard.Money(amount, "Credit"));

    private static int PointsFor(decimal goods) => (int)goods;

    /// <summary>For accounts that ordered before the shop kept count.</summary>
    public void AddEarlierOrders(int count) => OrderCount += count;
}
