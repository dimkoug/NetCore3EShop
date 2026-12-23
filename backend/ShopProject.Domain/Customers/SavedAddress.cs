using ShopProject.Domain.Common;
using ShopProject.Domain.Ordering;

namespace ShopProject.Domain.Customers;

/// <summary>Where a customer had an order sent and may want the next one. A copy: old orders keep their own.</summary>
public class SavedAddress : Entity
{
    /// <summary>How many a customer can have. The oldest makes room for a new one.</summary>
    public const int Most = 10;

    private SavedAddress() { }

    public SavedAddress(int customerId, CustomerDetails details)
    {
        CustomerId = Guard.Reference(customerId, "Customer");
        Details = details.Validated();
    }

    public int CustomerId { get; private set; }
    public CustomerDetails Details { get; private set; } = null!;
}
