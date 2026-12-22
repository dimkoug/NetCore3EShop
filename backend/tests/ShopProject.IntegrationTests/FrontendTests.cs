using System.Text.RegularExpressions;

namespace ShopProject.IntegrationTests;

public partial class FrontendTests(ShopFixture shop)
{
    [Theory]
    [InlineData("/")]
    [InlineData("/Products/Details/1")]
    [InlineData("/ShoppingCart")]
    [InlineData("/Identity/Account/Login")]
    [InlineData("/Identity/Account/Register")]
    public async Task Everything_a_public_page_refers_to_exists(string url) =>
        await AssertAssetsExistAsync(shop.Browser(), url);

    [Theory]
    [InlineData("/Cms")]
    [InlineData("/Products")]
    [InlineData("/Products/Edit/1")]
    [InlineData("/Events/Create")]
    [InlineData("/Identity/Account/Manage/ChangePassword")]
    public async Task Everything_an_owner_page_refers_to_exists(string url) =>
        await AssertAssetsExistAsync(await shop.SignedInBrowserAsync(ShopFixture.Owner), url);

    [Fact]
    public async Task Products_are_shown_with_their_own_picture()
    {
        var html = await shop.Browser().GetStringAsync("/?q=Aurora+One+Pro");
        Assert.Contains("src=\"/images/demo/aurora-one-pro.svg\"", html);
    }

    [Fact]
    public async Task Account_settings_link_to_every_section()
    {
        var html = await (await shop.SignedInBrowserAsync(ShopFixture.Client)).GetStringAsync("/Identity/Account/Manage");
        foreach (var id in new[] { "profile", "email", "change-password", "two-factor", "personal-data" })
            Assert.Contains($"id=\"{id}\"", html);
    }

    [Fact]
    public async Task Pages_do_not_use_Bootstrap_4_attributes()
    {
        var owner = await shop.SignedInBrowserAsync(ShopFixture.Owner);
        foreach (var url in new[] { "/", "/Cms", "/Products/Edit/1" })
            Assert.DoesNotMatch(" data-(toggle|dismiss|target)=", await owner.GetStringAsync(url));
    }

    private static async Task AssertAssetsExistAsync(HttpClient browser, string url)
    {
        var html = await browser.GetStringAsync(url);
        var assets = Assets().Matches(html).Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.Contains(assets, a => a.Contains("bootstrap.min.css"));
        foreach (var asset in assets)
            Assert.True((await browser.GetAsync(asset)).IsSuccessStatusCode, $"{asset} is missing");
    }

    [GeneratedRegex("(?:src|href)=\"(/[^\"]+\\.(?:css|js|svg|png|ico)[^\"]*)\"")] private static partial Regex Assets();
}
