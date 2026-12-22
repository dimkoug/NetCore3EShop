using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ShopProject.IntegrationTests;

/// <summary>Five wrong guesses lock an account, however quickly or simultaneously they arrive.</summary>
public class LockoutTests(ShopFixture shop)
{
    private const int Limit = 5;
    private const string Password = ShopFixture.Password;
    private const string Wrong = "Wr0ng-guess!";
    private const string WrongCode = "000000";
    private const string WrongRecoveryCode = "AAAAA-AAAAA";

    private readonly string _email = $"{Guid.NewGuid():N}@example.com";
    private readonly AccountHooks _hooks = new();

    [Fact]
    public Task Simultaneous_passwords_when_signing_in() =>
        AssertLimitedAsync(false, h => h.Passwords, (api, _) => LoginAsync(api, Wrong));

    [Fact]
    public Task Simultaneous_codes_when_signing_in() =>
        AssertLimitedAsync(true, h => h.Codes, (api, _) => LoginAsync(api, code: WrongCode));

    [Fact]
    public Task Simultaneous_recovery_codes_when_signing_in() =>
        AssertLimitedAsync(true, h => h.RecoveryCodes, (api, _) => LoginAsync(api, recoveryCode: WrongRecoveryCode));

    [Fact]
    public Task Simultaneous_passwords_with_a_stolen_token() =>
        AssertLimitedAsync(false, h => h.Passwords, (api, token) => SendAsync(api, HttpMethod.Delete, "", token, new { password = Wrong }));

    [Fact]
    public Task Simultaneous_codes_with_a_stolen_token() =>
        AssertLimitedAsync(false, h => h.Codes, (api, token) =>
            SendAsync(api, HttpMethod.Post, "/two-factor", token, new { code = WrongCode, password = Password }));

    [Fact]
    public async Task Simultaneous_passwords_in_the_mvc_shop()
    {
        await RegisterAsync(shop.ApiClient());
        await using var mvc = _hooks.Host(shop.Mvc);
        var browser = AccountHooks.Client(mvc);
        var form = new Dictionary<string, string>
        {
            ["Input.Email"] = _email, ["Input.Password"] = Wrong,
            ["__RequestVerificationToken"] = await browser.TokenAsync("/Identity/Account/Login")
        };

        await GuessAsync(h => h.Passwords, () => browser.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(form)));

        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(shop.ApiClient())).StatusCode);
    }

    [Fact]
    public async Task The_right_password_works_while_a_few_wrong_ones_arrive()
    {
        var api = shop.ApiClient();
        await RegisterAsync(api);

        for (var round = 0; round < 10; round++)
        {
            var guesses = Enumerable.Range(0, Limit - 2).Select(_ => LoginAsync(api, Wrong)).ToList();
            var rightful = LoginAsync(api);
            await Task.WhenAll(guesses);

            Assert.Equal(HttpStatusCode.OK, (await rightful).StatusCode);
            Assert.All(guesses, g => Assert.Equal(HttpStatusCode.Unauthorized, g.Result.StatusCode));
            Assert.Equal(HttpStatusCode.OK, (await LoginAsync(api)).StatusCode); // forgets the wrong ones of this round
            Assert.Equal((0, null), await StateAsync());
        }
    }

    [Fact]
    public async Task The_lockout_ends_after_five_minutes_and_counting_starts_again()
    {
        var api = shop.ApiClient();
        await RegisterAsync(api);
        for (var i = 0; i < Limit; i++) await LoginAsync(api, Wrong);
        var end = (await StateAsync()).End;
        Assert.InRange(end!.Value, DateTimeOffset.UtcNow.AddMinutes(4.5), DateTimeOffset.UtcNow.AddMinutes(5));
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(api)).StatusCode);
        Assert.Equal(end, (await StateAsync()).End); // trying in between does not prolong it

        await shop.QueryAsync(db => db.Users.Where(u => u.Email == _email)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.LockoutEnd, DateTimeOffset.UtcNow.AddSeconds(-1))));

        for (var i = 0; i < Limit - 1; i++) await LoginAsync(api, Wrong);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(api)).StatusCode);
    }

    [Fact]
    public async Task The_right_password_without_a_code_neither_counts_nor_resets()
    {
        var api = shop.ApiClient();
        await WithTwoFactorAsync(api);
        for (var i = 0; i < Limit - 1; i++) await LoginAsync(api, code: WrongCode);

        for (var i = 0; i < 3; i++)
        {
            Assert.Contains("code-required", await (await LoginAsync(api)).Content.ReadAsStringAsync());
            Assert.Equal((Limit - 1, null), await StateAsync());
        }

        await LoginAsync(api, code: WrongCode);
        Assert.NotNull((await StateAsync()).End);
    }

    /// <summary>Four at once, so that together with an earlier failure they reach the limit for a moment.</summary>
    [Fact]
    public async Task Simultaneous_right_passwords_without_a_code_leave_the_count_as_it_was()
    {
        var api = shop.ApiClient();
        await WithTwoFactorAsync(api);
        await LoginAsync(api, code: WrongCode);

        for (var round = 0; round < 5; round++)
        {
            var answers = await Task.WhenAll(Enumerable.Range(0, Limit - 1).Select(_ => LoginAsync(api)));

            foreach (var answer in answers) Assert.Contains("code-required", await answer.Content.ReadAsStringAsync());
            Assert.Equal((1, null), await StateAsync());
        }
    }

    /// <summary>Identity saves whole accounts, also what it read before the guesses.</summary>
    [Fact]
    public async Task Saving_an_account_that_was_read_earlier_does_not_undo_the_count()
    {
        var api = shop.ApiClient();
        await RegisterAsync(api);
        await using var scope = shop.Api.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = (await users.FindByEmailAsync(_email))!;
        await LoginAsync(api, Wrong);
        await LoginAsync(api, Wrong);

        Assert.True((await users.SetPhoneNumberAsync(user, "123")).Succeeded);

        Assert.Equal((2, null), await StateAsync());
    }

    /// <summary>Guesses in waves until the account is locked. Before that, exactly five may have been looked at.</summary>
    private async Task AssertLimitedAsync(
        bool twoFactor, Func<AccountHooks, int> looked, Func<HttpClient, string, Task<HttpResponseMessage>> guess)
    {
        await using var app = _hooks.Host(shop.Api);
        var api = AccountHooks.Client(app);
        var key = "";
        string token;
        if (twoFactor) (token, key) = await WithTwoFactorAsync(api);
        else
        {
            token = await RegisterAsync(api);
            await KeyAsync(api, token);
        }

        await GuessAsync(looked, () => guess(api, token));

        // The right ones are refused now, without a look at them.
        _hooks.Forget();
        var right = await LoginAsync(api, code: twoFactor ? ApiAccountTests.CodeFor(key) : null);
        Assert.Equal(HttpStatusCode.Unauthorized, right.StatusCode);
        Assert.Equal((0, 0), (_hooks.Passwords, _hooks.Codes));
    }

    private async Task GuessAsync(Func<AccountHooks, int> looked, Func<Task<HttpResponseMessage>> guess)
    {
        _hooks.Forget();
        for (var wave = 0; wave < 10 && (await StateAsync()).End is null; wave++)
        {
            await Task.WhenAll(Enumerable.Range(0, 30).Select(_ => guess()));
            Assert.InRange(looked(_hooks), 0, Limit);
        }
        Assert.NotNull((await StateAsync()).End);
        Assert.Equal(Limit, looked(_hooks));
    }

    private async Task<string> RegisterAsync(HttpClient api)
    {
        (await api.PostAsJsonAsync("/api/auth/register", new { email = _email, password = Password })).EnsureSuccessStatusCode();
        return await StringAsync(await LoginAsync(api), "accessToken");
    }

    private async Task<(string Token, string Key)> WithTwoFactorAsync(HttpClient api)
    {
        var token = await RegisterAsync(api);
        var key = await KeyAsync(api, token);
        var on = await SendAsync(api, HttpMethod.Post, "/two-factor", token, new { code = ApiAccountTests.CodeFor(key), password = Password });
        return (await StringAsync(on, "accessToken"), key);
    }

    private static async Task<string> KeyAsync(HttpClient api, string token) =>
        await StringAsync(await SendAsync(api, HttpMethod.Post, "/authenticator", token, new { password = Password }), "sharedKey");

    private static async Task<string> StringAsync(HttpResponseMessage response, string name)
    {
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty(name).GetString()!;
    }

    private Task<HttpResponseMessage> LoginAsync(HttpClient api, string password = Password, string? code = null, string? recoveryCode = null) =>
        api.PostAsJsonAsync("/api/auth/login", new { email = _email, password, code, recoveryCode });

    private static Task<HttpResponseMessage> SendAsync(HttpClient api, HttpMethod method, string path, string token, object body)
    {
        var request = new HttpRequestMessage(method, "/api/account/security" + path) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new("Bearer", token);
        return api.SendAsync(request);
    }

    private async Task<(int Count, DateTimeOffset? End)> StateAsync()
    {
        var user = await shop.QueryAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Email == _email));
        return (user.AccessFailedCount, user.LockoutEnd);
    }
}
