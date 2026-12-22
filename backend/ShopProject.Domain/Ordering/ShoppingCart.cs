using ShopProject.Domain.Common;

namespace ShopProject.Domain.Ordering;

/// <summary>
/// What one visitor intends to buy. Holds no prices: those are looked up when the cart is shown or ordered.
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
    }

    public void Clear() => _items.Clear();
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
