using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;

namespace ShopProject.IntegrationTests;

public partial class RegistrationTests(ShopFixture shop)
{
    /// <summary>The checklist on the page and the server must agree, or visitors are misled.</summary>
    [Theory]
    [InlineData("Ab1!x")]
    [InlineData("Ab1!xyzab")]
    [InlineData("abc123!xyz")]
    [InlineData("ABC123!XYZ")]
    [InlineData("Abcdef!xyz")]
    [InlineData("Abc1234567")]
    public async Task Passwords_that_break_a_listed_rule_are_refused(string password)
    {
        Assert.Contains(await RulesAsync(), rule => !Regex.IsMatch(password, rule));
        Assert.EndsWith("/Register", await RegisterAsync(password));
    }

    [Fact]
    public async Task A_password_that_meets_every_listed_rule_is_accepted()
    {
        const string password = "Ab1!xyzabc";
        Assert.All(await RulesAsync(), rule => Assert.Matches(rule, password));
        Assert.DoesNotContain("/Register", await RegisterAsync(password));
    }

    [Fact]
    public async Task Ten_characters_are_needed_everywhere_a_password_is_chosen()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var response = await shop.ApiClient().PostAsJsonAsync("/api/auth/register", new { email, password = "Ab1!xyzab" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("at least 10 characters", await response.Content.ReadAsStringAsync());
        var browser = await shop.SignedInBrowserAsync(ShopFixture.Client);
        var refused = await (await browser.SubmitAsync("/Identity/Account/Manage/ChangePassword", new()
        {
            ["Input.OldPassword"] = ShopFixture.Password, ["Input.NewPassword"] = "Ab1!xyzab", ["Input.ConfirmPassword"] = "Ab1!xyzab"
        })).Content.ReadAsStringAsync();
        Assert.Contains("at least 10", refused);
    }

    [Fact]
    public async Task Older_shorter_passwords_keep_working()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await shop.QueryAsync(async db =>
        {
            var user = new IdentityUser
            {
                UserName = email, NormalizedUserName = email.ToUpperInvariant(), Email = email, NormalizedEmail = email.ToUpperInvariant(),
                SecurityStamp = Guid.NewGuid().ToString(), LockoutEnabled = true
            };
            user.PasswordHash = new PasswordHasher<IdentityUser>().HashPassword(user, "Ab1!xy");
            db.Add(user);
            return await db.SaveChangesAsync();
        });

        var login = new { email, password = "Ab1!xy" };
        Assert.Equal(HttpStatusCode.OK, (await shop.ApiClient().PostAsJsonAsync("/api/auth/login", login)).StatusCode);
    }

    private async Task<List<string>> RulesAsync()
    {
        var html = await shop.Browser().GetStringAsync("/Identity/Account/Register");
        var rules = Rules().Matches(html).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).ToList();
        Assert.Equal(5, rules.Count);
        return rules;
    }

    private async Task<string> RegisterAsync(string password)
    {
        var response = await shop.Browser().SubmitAsync("/Identity/Account/Register", new()
        {
            ["Input.Email"] = $"{Guid.NewGuid():N}@example.com",
            ["Input.Password"] = password,
            ["Input.ConfirmPassword"] = password
        });
        return response.RequestMessage!.RequestUri!.AbsolutePath;
    }

    [GeneratedRegex("data-rule=\"([^\"]+)\"")] private static partial Regex Rules();
}
