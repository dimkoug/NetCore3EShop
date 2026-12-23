using System.Security.Claims;
using ShopProject.Application.Ordering;
using ShopProject.Domain.Common;

namespace ShopProject.MVC.Services;

/// <summary>
/// Ties a shopping cart to the visitor's browser. The cookie holds only the random id of the cart, so that the cart
/// outlives a restart of the shop.
/// </summary>
public class CartSession(IHttpContextAccessor httpContextAccessor, IServiceScopeFactory scopes, ILogger<CartSession> logger)
{
    public const string CookieName = "cart";
    private string _id;

    private HttpContext Context => httpContextAccessor.HttpContext!;

    /// <summary>The signed-in account, if any.</summary>
    public string UserId => Context.User.FindFirstValue(ClaimTypes.NameIdentifier);

    /// <summary>The id of the cart; a new one for a new visitor. Every use keeps the cookie for another 30 days.</summary>
    public string Id
    {
        get
        {
            if (_id is null) Use(Known() ?? Guid.NewGuid().ToString());
            return _id;
        }
    }

    /// <summary>Adds the visitor's cart to the one saved with the account, and continues with that.</summary>
    public async Task SignInAsync(string userId)
    {
        try
        {
            // A scope of its own: after a conflict everything is read again, but the account being signed in must stay loaded.
            await using var scope = scopes.CreateAsyncScope();
            Use(await scope.ServiceProvider.GetRequiredService<IShoppingCartService>().SignInAsync(Known(), userId));
        }
        catch (DomainException e)
        {
            logger.LogWarning(e, "The cart of a visitor could not be added to the saved one");
        }
    }

    /// <summary>The cart stays with the account; the next visitor of this browser starts with a new one.</summary>
    public void SignOut() => Context.Response.Cookies.Delete(CookieName);

    private string Known() => Guid.TryParse(Context.Request.Cookies[CookieName], out var id) ? id.ToString() : null;

    /// <summary>Continues with this cart, for example after a change that went to the saved one.</summary>
    public void Use(string id)
    {
        if (id == _id) return;
        _id = id;
        Context.Response.Cookies.Append(CookieName, id, new CookieOptions
        {
            HttpOnly = true, Secure = Context.Request.IsHttps, SameSite = SameSiteMode.Lax, IsEssential = true,
            MaxAge = TimeSpan.FromDays(30), Expires = DateTimeOffset.UtcNow.AddDays(30)
        });
    }
}
