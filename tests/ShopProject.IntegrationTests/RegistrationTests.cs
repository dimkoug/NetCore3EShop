using System.Net;
using System.Text.RegularExpressions;

namespace ShopProject.IntegrationTests;

public partial class RegistrationTests(ShopFixture shop)
{
    /// <summary>The checklist on the page and the server must agree, or visitors are misled.</summary>
    [Theory]
    [InlineData("Ab1!x")]
    [InlineData("abc123!x")]
    [InlineData("ABC123!X")]
    [InlineData("Abcdef!x")]
    [InlineData("Abc12345")]
    public async Task Passwords_that_break_a_listed_rule_are_refused(string password)
    {
        Assert.Contains(await RulesAsync(), rule => !Regex.IsMatch(password, rule));
        Assert.EndsWith("/Register", await RegisterAsync(password));
    }

    [Fact]
    public async Task A_password_that_meets_every_listed_rule_is_accepted()
    {
        const string password = "Ab1!xy";
        Assert.All(await RulesAsync(), rule => Assert.Matches(rule, password));
        Assert.DoesNotContain("/Register", await RegisterAsync(password));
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
