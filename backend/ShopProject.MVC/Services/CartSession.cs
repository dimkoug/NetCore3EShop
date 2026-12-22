namespace ShopProject.MVC.Services;

/// <summary>Ties a shopping cart to the visitor's browser session.</summary>
public class CartSession(IHttpContextAccessor httpContextAccessor)
{
    private const string Key = "CartId";

    public string Id
    {
        get
        {
            var session = httpContextAccessor.HttpContext!.Session;
            if (session.GetString(Key) is { } existing) return existing;
            var id = Guid.NewGuid().ToString();
            session.SetString(Key, id);
            return id;
        }
    }
}
