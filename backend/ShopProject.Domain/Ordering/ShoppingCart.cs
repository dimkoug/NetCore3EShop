using ShopProject.Domain.Common;
using ShopProject.Domain.Promotions;

namespace ShopProject.Domain.Ordering;

/// <summary>
/// What one visitor intends to buy, and how. Holds no prices: those are worked out when the cart is shown or ordered.
/// </summary>
public class ShoppingCart : Entity
{
    private const int MaxCodes = 10;
    private const int MaxAtOnce = 10;
    private readonly List<CartItem> _items = [];

    private ShoppingCart() { }

    public ShoppingCart(string sessionId) => SessionId = Guard.Required(sessionId, "Session");

    /// <summary>The random id by which a browser finds its cart; visitors need no account to fill one.</summary>
    public string SessionId { get; private set; } = "";

    /// <summary>The account whose saved cart this is. Null for a visitor's cart.</summary>
    public string? UserId { get; private set; }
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

    /// <summary>UTC. When the customer was last emailed about this cart.</summary>
    public DateTime? RemindedAt { get; private set; }

    /// <summary>A product that is already in the cart gets a higher quantity instead of a second line.</summary>
    public void Add(int productId, int quantity = 1)
    {
        if (quantity is < 1 or > MaxAtOnce) throw new DomainException($"You can add 1 to {MaxAtOnce} of a product at once.");
        var item = _items.Find(i => i.ProductId == productId);
        if (item is null) _items.Add(new CartItem(productId, quantity));
        else item.Increase(quantity);
    }

    /// <summary>Takes some away, and the line with them when none are left.</summary>
    public void Remove(int productId, int quantity = 1)
    {
        if (quantity < 1) throw new DomainException("Remove at least one.");
        var item = _items.Find(i => i.ProductId == productId);
        if (item is null) return;
        if (item.Quantity > quantity) item.Decrease(quantity);
        else _items.Remove(item);
        if (IsEmpty) ForgetPause();
    }

    /// <summary>Makes this the saved cart of an account.</summary>
    public void SaveFor(string userId) => UserId = Guard.Required(userId, "User");

    /// <summary>Adds what is in another cart, which was filled more recently: its choices win.</summary>
    public void Merge(ShoppingCart newer, DateTime now)
    {
        if (newer.IsEmpty) return;
        foreach (var added in newer._items)
        {
            var item = _items.Find(i => i.ProductId == added.ProductId);
            if (item is null) _items.Add(new CartItem(added.ProductId, added.Quantity));
            else item.Increase(added.Quantity);
        }

        Codes = [.. newer.Codes.Union(Codes).Take(MaxCodes)];
        RedeemedOfferIds = [.. RedeemedOfferIds.Union(newer.RedeemedOfferIds)];
        (Delivery, Payment, UseCredit) = (newer.Delivery, newer.Payment, UseCredit || newer.UseCredit);
        var pause = newer.PauseUntil(now);
        Touch(now);
        if (pause > LongestPause) LongestPause = pause;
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
        if (Codes.Count >= MaxCodes) throw new DomainException($"A cart can hold {MaxCodes} codes. Remove one first.");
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

    internal CartItem(int productId, int quantity)
    {
        ProductId = Guard.Reference(productId, "Product");
        Quantity = quantity;
    }

    public int ProductId { get; private set; }
    public int Quantity { get; private set; }

    internal void Increase(int by) => Quantity += by;
    internal void Decrease(int by) => Quantity -= by;
}
