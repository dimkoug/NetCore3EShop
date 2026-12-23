using ShopProject.Domain.Common;

namespace ShopProject.Domain.Promotions;

/// <summary>A code that activates its offer for a single order.</summary>
public class Voucher : Entity
{
    private Voucher() { }

    /// <param name="customerId">To whom it is emailed, if to anyone.</param>
    public Voucher(int offerId, int? customerId = null)
    {
        CustomerId = customerId;
        OfferId = Guard.Reference(offerId, "Offer");
        Code = RandomCode.Create(12);
    }

    public int OfferId { get; private set; }
    public string Code { get; private set; } = "";

    /// <summary>Whoever got it by email. The code works for others too.</summary>
    public int? CustomerId { get; private set; }

    /// <summary>UTC. Null while the voucher can still be used.</summary>
    public DateTime? UsedAt { get; private set; }

    public void Use(DateTime now) =>
        UsedAt = UsedAt is null ? now : throw new DomainException("This voucher has already been used.");

    /// <summary>For when its order is deleted.</summary>
    public void MakeUsable() => UsedAt = null;
}
