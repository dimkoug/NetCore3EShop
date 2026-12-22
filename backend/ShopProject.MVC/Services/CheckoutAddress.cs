using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using ShopProject.Application.Models;

namespace ShopProject.MVC.Services;

/// <summary>
/// Remembers the address between the steps of the checkout, encrypted in a cookie that ends with the browser session.
/// </summary>
public class CheckoutAddress(IHttpContextAccessor httpContextAccessor, CartSession session, IDataProtectionProvider protection)
{
    public const string CookieName = "checkout";

    /// <summary>Browsers drop a cookie of more than 4096 bytes without a word.</summary>
    private const int MaxLength = 3800;
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private HttpContext Context => httpContextAccessor.HttpContext!;

    /// <summary>Only readable for the same account, so that signing out or in never shows the address of somebody else.</summary>
    private IDataProtector Protector => protection.CreateProtector("CheckoutAddress", session.UserId ?? "guest");

    /// <returns>False if the address is too long.</returns>
    public bool TrySave(OrderModel address)
    {
        var value = Protector.Protect(JsonSerializer.Serialize(address, Json));
        if (value.Length > MaxLength) return false;
        Context.Response.Cookies.Append(CookieName, value, new CookieOptions
        {
            HttpOnly = true, Secure = Context.Request.IsHttps, SameSite = SameSiteMode.Lax, IsEssential = true
        });
        return true;
    }

    /// <summary>Null if there is none, or if it cannot be read.</summary>
    public OrderModel Find()
    {
        if (Context.Request.Cookies[CookieName] is not { Length: > 0 } value) return null;
        try
        {
            return JsonSerializer.Deserialize<OrderModel>(Protector.Unprotect(value));
        }
        catch (Exception e) when (e is CryptographicException or JsonException)
        {
            return null;
        }
    }

    public void Forget() => Context.Response.Cookies.Delete(CookieName);
}
