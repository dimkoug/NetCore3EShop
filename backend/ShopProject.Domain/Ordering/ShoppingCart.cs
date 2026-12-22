using ShopProject.Domain.Common;
using ShopProject.Domain.Promotions;

namespace ShopProject.Domain.Ordering;

/// <summary>
/// What one visitor intends to buy, and how. Holds no prices: those are worked out when the cart is shown or ordered.
/// </summary>
public class ShoppingCart : Entity
{
    private readonly List<CartItem> _items = [];

    private ShoppingCart() { }

    public ShoppingCart(string sessionId) => SessionId = Guard.Required(sessionId, "Session");

    /// <summary>Identifies the browser session the cart belongs to; visitors need no account to fill a cart.</summary>
    public string SessionId { get; private set; } = "";
    public IReadOnlyCollection<CartItem> Items => _items;
    public bool IsEmpty => _items.Count == 0;

    /// <summary>Entered coupon codes and vouchers, in capitals.</summary>
    public List<string> Codes { get; private set; } = [];

    /// <summary>Offers the visitor wants to pay for with points.</summary>
    public List<int> RedeemedOfferIds { get; private set; } = [];
    public DeliveryMethod Delivery { get; private set; }
    public PaymentMethod Payment { get; private set; }

    /// <summary>Whether to pay with the customer's credit first.</summary>
    public bool UseCredit { get; private set; }

    /// <summary>UTC. When products were last added or removed.</summary>
    public DateTime? LastChangedAt { get; private set; }

    /// <summary>The longest time between two changes. Kept, so that coming back does not end the offer for it.</summary>
    public TimeSpan LongestPause { get; private set; }

    /// <summary>
    /// Adds one; a product that is already in the cart gets a higher quantity instead of a second line.
    /// </summary>
    public void Add(int productId)
    {
        var item = _items.Find(i => i.ProductId == productId);
        if (item is null) _items.Add(new CartItem(productId));
        else item.Increase();
    }

    /// <summary>Takes one away, and the line with it when none are left.</summary>
    public void RemoveOne(int productId)
    {
        var item = _items.Find(i => i.ProductId == productId);
        if (item is null) return;
        if (item.Quantity > 1) item.Decrease();
        else _items.Remove(item);
        if (IsEmpty) ForgetPause();
    }

    public void Choose(DeliveryMethod delivery, PaymentMethod payment, bool useCredit)
    {
        if (!Enum.IsDefined(delivery) || !Enum.IsDefined(payment)) throw new DomainException("Choose how to receive and pay the order.");
        (Delivery, Payment, UseCredit) = (delivery, payment, useCredit);
    }

    public void EnterCode(string code)
    {
        code = Offer.NormalizeCode(Guard.Required(code, "Code"));
        if (Codes.Contains(code)) return;
        if (Codes.Count == 10) throw new DomainException("A cart can hold 10 codes. Remove one first.");
        Codes = [.. Codes, code];
    }

    public void RemoveCode(string code) => Codes = [.. Codes.Where(c => c != Offer.NormalizeCode(code))];

    public void Redeem(int offerId, bool redeem) =>
        RedeemedOfferIds = [.. RedeemedOfferIds.Where(id => id != offerId), .. redeem ? [offerId] : Array.Empty<int>()];

    /// <summary>Notes that products were added or removed at this moment.</summary>
    public void Touch(DateTime now)
    {
        LongestPause = PauseUntil(now);
        LastChangedAt = now;
    }

    public TimeSpan PauseUntil(DateTime now)
    {
        var current = LastChangedAt is { } last ? now - last : TimeSpan.Zero;
        return current > LongestPause ? current : LongestPause;
    }

    /// <summary>Empties the cart after ordering. How the visitor likes to receive and pay is kept.</summary>
    public void Clear()
    {
        _items.Clear();
        Codes = [];
        RedeemedOfferIds = [];
        UseCredit = false;
        ForgetPause();
    }

    /// <summary>An empty cart was not abandoned, however long ago it was used.</summary>
    private void ForgetPause()
    {
        LastChangedAt = null;
        LongestPause = TimeSpan.Zero;
    }
}

/// <summary>One product in a cart. Only the cart itself can create or change it.</summary>
public class CartItem : Entity
{
    private CartItem() { }

    internal CartItem(int productId)
    {
        ProductId = Guard.Reference(productId, "Product");
        Quantity = 1;
    }

    public int ProductId { get; private set; }
    public int Quantity { get; private set; }

    internal void Increase() => Quantity++;
    internal void Decrease() => Quantity--;
}
