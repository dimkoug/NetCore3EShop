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
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                // A scope of its own: after a conflict the carts have to be read again.
                await using var scope = scopes.CreateAsyncScope();
                Use(await scope.ServiceProvider.GetRequiredService<IShoppingCartService>().SignInAsync(Known(), userId));
                return;
            }
            catch (DomainException) when (attempt < 3)
            {
                // Another request of this customer changed the cart at the same moment.
            }
            catch (DomainException e)
            {
                logger.LogWarning(e, "The cart of a visitor could not be added to the saved one");
                return;
            }
        }
    }

    /// <summary>The cart stays with the account; the next visitor of this browser starts with a new one.</summary>
    public void SignOut() => Context.Response.Cookies.Delete(CookieName);

    private string Known() => Guid.TryParse(Context.Request.Cookies[CookieName], out var id) ? id.ToString() : null;

    private void Use(string id)
    {
        _id = id;
        Context.Response.Cookies.Append(CookieName, id, new CookieOptions
        {
            HttpOnly = true, Secure = Context.Request.IsHttps, SameSite = SameSiteMode.Lax, IsEssential = true,
            MaxAge = TimeSpan.FromDays(30), Expires = DateTimeOffset.UtcNow.AddDays(30)
        });
    }
}
