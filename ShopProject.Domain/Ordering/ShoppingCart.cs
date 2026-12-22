using ShopProject.Domain.Common;

namespace ShopProject.Domain.Ordering;

public class ShoppingCart : Entity
{
    private readonly List<CartItem> _items = [];

    private ShoppingCart() { }

    public ShoppingCart(string sessionId) => SessionId = Guard.Required(sessionId, "Session");

    public string SessionId { get; private set; } = "";
    public IReadOnlyCollection<CartItem> Items => _items;
    public bool IsEmpty => _items.Count == 0;

    public void Add(int productId)
    {
        var item = _items.Find(i => i.ProductId == productId);
        if (item is null) _items.Add(new CartItem(productId));
        else item.Increase();
    }

    public void RemoveOne(int productId)
    {
        var item = _items.Find(i => i.ProductId == productId);
        if (item is null) return;
        if (item.Quantity > 1) item.Decrease();
        else _items.Remove(item);
    }

    public void Clear() => _items.Clear();
}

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
