using System.Text.RegularExpressions;

namespace ShopProject.IntegrationTests;

/// <summary>Should somebody manage to put a script into a page, the browser must refuse to run it.</summary>
public partial class ContentPolicyTests(ShopFixture shop)
{
    [Theory]
    [InlineData("/")]
    [InlineData("/Identity/Account/Login")]
    [InlineData("/css/site.css")]
    [InlineData("/no-such-page")]
    public async Task Every_answer_only_allows_scripts_from_the_shop_itself(string url)
    {
        var response = await shop.Browser().GetAsync(url);

        var policy = Assert.Single(response.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("default-src 'self'", policy);
        Assert.Contains("frame-ancestors 'none'", policy);
        Assert.DoesNotContain("unsafe", policy);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
    }

    /// <summary>The browser would silently ignore them.</summary>
    [Theory]
    [InlineData("/")]
    [InlineData("/Products/Details/1")]
    [InlineData("/ShoppingCart")]
    [InlineData("/Checkout/Address")]
    [InlineData("/Checkout/Delivery")]
    [InlineData("/Identity/Account/Register")]
    [InlineData("/Identity/Account/Manage/Email")]
    [InlineData("/Identity/Account/Manage/TwoFactorAuthentication")]
    [InlineData("/Identity/Account/Manage/EnableAuthenticator")]
    [InlineData("/Benefits")]
    [InlineData("/Cms")]
    [InlineData("/Orders")]
    [InlineData("/Offers/Create")]
    [InlineData("/Products/Create")]
    [InlineData("/Products/Edit/1")]
    [InlineData("/ShopCategories")]
    [InlineData("/Products/AddProductAttribute?productId=1")]
    [InlineData("/BlogPosts/Create")]
    [InlineData("/Events/Create")]
    public async Task Pages_have_no_scripts_or_styles_of_their_own(string url)
    {
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Owner);
        await browser.GetAsync("/ShoppingCart/AddToShoppingCart?productId=1");

        var html = await browser.GetStringAsync(url);

        // ASP.NET puts this into an empty list of errors, which site.css hides anyway.
        html = html.Replace("""<li style="display:none"></li>""", "");
        Assert.Empty(Inline().Matches(html).Select(m => m.Value));
    }

    [GeneratedRegex("""<script(?![^>]*\ssrc=)[^>]*>|<style|<[^>]+\s(?:on[a-z]+|style)="[^"]*"|javascript:""")]
    private static partial Regex Inline();
}
