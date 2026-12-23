using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;

namespace ShopProject.IntegrationTests;

/// <summary>The rules that the React shop lists beside the password (PasswordStrength.tsx) must be those of the server.</summary>
public class RegistrationTests(ShopFixture shop)
{
    [Theory]
    [InlineData("Ab1!xyzab", "at least 10 characters")]
    [InlineData("abc123!xyz", "uppercase")]
    [InlineData("ABC123!XYZ", "lowercase")]
    [InlineData("Abcdef!xyz", "digit")]
    [InlineData("Abc1234567", "non alphanumeric")]
    public async Task A_password_that_breaks_one_rule_is_refused_for_that_rule_only(string password, string reason)
    {
        var response = await RegisterAsync(password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        Assert.Contains(reason, text);
        Assert.Equal(2, text.Split("Passwords must").Length); // one reason
    }

    [Fact]
    public async Task A_password_that_meets_every_rule_is_accepted() =>
        Assert.Equal(HttpStatusCode.NoContent, (await RegisterAsync("Ab1!xyzabc")).StatusCode);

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

    private Task<HttpResponseMessage> RegisterAsync(string password) =>
        shop.ApiClient().PostAsJsonAsync("/api/auth/register", new { email = $"{Guid.NewGuid():N}@example.com", password });
}
