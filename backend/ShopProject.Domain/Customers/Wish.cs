using ShopProject.Domain.Common;

namespace ShopProject.Domain.Customers;

/// <summary>A product that a customer keeps for later.</summary>
public class Wish : Entity
{
    /// <summary>How many a customer can have, so that the list needs no pages.</summary>
    public const int Most = 100;

    private Wish() { }

    public Wish(Customer customer, int productId)
    {
        Customer = customer;
        ProductId = Guard.Reference(productId, "Product");
    }

    public int CustomerId { get; private set; }
    public Customer Customer { get; private set; } = null!;
    public int ProductId { get; private set; }
}
