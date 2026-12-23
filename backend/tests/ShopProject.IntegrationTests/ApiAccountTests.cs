using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ShopProject.IntegrationTests;

/// <summary>What customers do with their account through the API: two-step sign-in, password, email, their data.</summary>
public class ApiAccountTests(ShopFixture shop)
{
    private const string Security = "/api/account/security";
    private const string Password = ShopFixture.Password;
    private const string NewPassword = "N3w-Passw0rd!";
    private const string Wrong = "Wr0ng-guess!";
    private const string WrongCode = "000000";
    private const string WrongPassword = "Incorrect password.";
    private const string Locked = "Too many wrong attempts";

    private readonly string _email = $"{Guid.NewGuid():N}@example.com";
    private HttpClient _api = shop.ApiClient();

    // Signing in

    [Fact]
    public async Task With_two_step_sign_in_the_password_alone_is_not_enough()
    {
        var (_, key, _) = await WithTwoFactorAsync();

        Assert.Equal((HttpStatusCode.Unauthorized, "code-required"), await ReasonAsync(await LoginAsync()));
        Assert.Equal((HttpStatusCode.Unauthorized, "code-required"), await ReasonAsync(await LoginAsync(code: " ")));
        Assert.Equal((HttpStatusCode.Unauthorized, "code-wrong"), await ReasonAsync(await LoginAsync(code: WrongCode)));

        // Apps show the code in two groups.
        var tokens = await JsonAsync(await LoginAsync(code: CodeFor(key).Insert(3, " ")));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(tokens));
    }

    [Fact]
    public async Task Without_the_password_nobody_learns_about_two_step_sign_in_or_the_account()
    {
        var (_, key, _) = await WithTwoFactorAsync();

        foreach (var response in new[]
                 {
                     await LoginAsync(password: Wrong), await LoginAsync(password: Wrong, code: CodeFor(key)),
                     await LoginAsync(email: $"nobody-{_email}")
                 })
            Assert.Equal((HttpStatusCode.Unauthorized, null), await ReasonAsync(response));
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Wrong_codes_lock_the_account_even_if_the_password_is_entered_in_between(bool recovery)
    {
        var (_, key, _) = await WithTwoFactorAsync();
        for (var i = 0; i < 4; i++) await GuessAsync();
        for (var i = 0; i < 6; i++) Assert.Equal("code-required", (await ReasonAsync(await LoginAsync())).Reason);
        await GuessAsync();

        Assert.Equal((HttpStatusCode.Unauthorized, null), await ReasonAsync(await LoginAsync(code: CodeFor(key))));

        async Task GuessAsync() => Assert.Equal("code-wrong", (await ReasonAsync(
            recovery ? await LoginAsync(recoveryCode: "AAAAA-AAAAA") : await LoginAsync(code: WrongCode))).Reason);
    }

    [Fact]
    public async Task Only_wrong_codes_count_as_failed_sign_ins_of_a_connection()
    {
        await WithTwoFactorAsync();
        await using var api = shop.Api.WithWebHostBuilder(web => web
            .UseSetting("Shop:RequestsPerVisitorPerHour", "2")
            .ConfigureTestServices(services => services.AddSingleton<IStartupFilter, RequestLimitTests.BehindProxy>()));
        var visitor = api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        visitor.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.40");

        for (var i = 0; i < 4; i++) Assert.Equal("code-required", (await ReasonAsync(await LoginAsync(client: visitor))).Reason);
        for (var i = 0; i < 2; i++)
            Assert.Equal("code-wrong", (await ReasonAsync(await LoginAsync(code: WrongCode, client: visitor))).Reason);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginAsync(client: visitor)).StatusCode);
    }

    [Fact]
    public async Task A_recovery_code_works_once()
    {
        var (tokens, _, codes) = await WithTwoFactorAsync();

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(recoveryCode: $" {codes[0]} ")).StatusCode);
        Assert.Equal("code-wrong", (await ReasonAsync(await LoginAsync(recoveryCode: codes[0]))).Reason);

        Assert.Equal(9, (await GetAsync(Security, tokens)).GetProperty("recoveryCodesLeft").GetInt32());
    }

    // The account

    [Fact]
    public async Task The_account_tells_its_email_and_roles()
    {
        var customer = await GetAsync("/api/account", await RegisterAsync());
        Assert.Equal(_email, customer.GetProperty("email").GetString());
        Assert.Equal(["Client"], Strings(customer.GetProperty("roles")));
        Assert.Equal(0, customer.GetProperty("points").GetInt32());

        var owner = await GetAsync("/api/account", await JsonAsync(await LoginAsync(email: ShopFixture.Owner)));
        Assert.Contains("Owner", Strings(owner.GetProperty("roles")));
    }

    [Theory, MemberData(nameof(Endpoints))]
    public async Task Every_endpoint_needs_a_sign_in(string method, string path) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(method, path, null, Body(path))).StatusCode);

    public static TheoryData<string, string> Endpoints => new()
    {
        { "GET", "" }, { "PUT", "/password" }, { "POST", "/email" }, { "POST", "/authenticator" }, { "POST", "/two-factor" },
        { "DELETE", "/two-factor" }, { "POST", "/recovery-codes" }, { "GET", "/personal-data" }, { "DELETE", "" }
    };

    // The password protects against a stolen token

    [Theory]
    [InlineData("PUT", "/password", false), InlineData("POST", "/email", false), InlineData("POST", "/two-factor", false)]
    [InlineData("POST", "/authenticator", false)]
    [InlineData("DELETE", "/two-factor", true), InlineData("POST", "/recovery-codes", true), InlineData("DELETE", "", false)]
    public async Task Changes_need_the_password_and_guessing_it_locks_the_account(string method, string path, bool twoFactor)
    {
        JsonElement tokens;
        string key;
        if (twoFactor) (tokens, key, _) = await WithTwoFactorAsync();
        else key = await KeyAsync(tokens = await RegisterAsync());
        var before = await UserAsync();

        for (var i = 0; i < 4; i++) await AssertRefusedAsync(WrongPassword, await SendAsync(method, path, tokens, Body(path, Wrong, CodeFor(key))));
        await AssertRefusedAsync(Locked, await SendAsync(method, path, tokens, Body(path, Wrong, CodeFor(key))));
        await AssertRefusedAsync(Locked, await SendAsync(method, path, tokens, Body(path, Password, CodeFor(key))));

        var after = await UserAsync();
        Assert.Equal((before.SecurityStamp, before.PasswordHash, before.TwoFactorEnabled), (after.SecurityStamp, after.PasswordHash, after.TwoFactorEnabled));
        Assert.False(await shop.QueryAsync(db => db.OutgoingEmails.AnyAsync(e => e.To == $"new-{_email}")));
    }

    /// <summary>Such an account can only come from a sign-in through another site.</summary>
    [Theory]
    [InlineData("PUT", "/password", false), InlineData("POST", "/email", false), InlineData("POST", "/authenticator", false)]
    [InlineData("POST", "/two-factor", false), InlineData("DELETE", "/two-factor", true), InlineData("POST", "/recovery-codes", true)]
    [InlineData("DELETE", "", false)]
    public async Task An_account_without_a_password_is_told_to_set_one(string method, string path, bool twoFactor)
    {
        JsonElement tokens;
        string key;
        if (twoFactor) (tokens, key, _) = await WithTwoFactorAsync();
        else key = await KeyAsync(tokens = await RegisterAsync());
        await shop.QueryAsync(db => db.Users.Where(u => u.Email == _email)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.PasswordHash, (string?)null)));

        await AssertRefusedAsync("has no password yet", await SendAsync(method, path, tokens, Body(path, code: CodeFor(key))));

        Assert.Equal(0, (await UserAsync()).AccessFailedCount);
    }

    // Two things at the same moment

    /// <summary>The account disappears after its token was found to be good.</summary>
    [Theory, MemberData(nameof(Endpoints))]
    public async Task An_account_that_was_just_deleted_is_no_longer_signed_in(string method, string path)
    {
        var tokens = await RegisterAsync();
        await using var api = shop.Api.WithWebHostBuilder(web => web.ConfigureTestServices(services =>
            services.Configure<MvcOptions>(o => o.Filters.Add(new BeforeAction(() =>
                shop.QueryAsync(db => db.Users.Where(u => u.Email == _email).ExecuteDeleteAsync()))))));
        _api = AccountHooks.Client(api);

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(method, path, tokens, Body(path))).StatusCode);
    }

    [Theory]
    [InlineData("POST", "/two-factor", false, "ReplaceCodesAsync"), InlineData("POST", "/two-factor", false, "SetTwoFactorEnabledAsync")]
    [InlineData("DELETE", "/two-factor", true, "SetTwoFactorEnabledAsync"), InlineData("DELETE", "/two-factor", true, "SetAuthenticatorKeyAsync")]
    [InlineData("POST", "/recovery-codes", true, "ReplaceCodesAsync")]
    public async Task When_a_step_fails_nothing_has_changed(string method, string path, bool twoFactor, string step)
    {
        JsonElement tokens;
        string key;
        if (twoFactor) (tokens, key, _) = await WithTwoFactorAsync();
        else key = await KeyAsync(tokens = await RegisterAsync());
        var before = (await GetAsync(Security, tokens)).GetRawText();
        // Makes Identity believe that somebody else has just saved the account.
        var hooks = new AccountHooks
        {
            Storing = async (name, user, db) =>
            {
                if (name == step) await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(set => set.SetProperty(u => u.ConcurrencyStamp, "other"));
            }
        };
        await using var api = hooks.Host(shop.Api);
        _api = AccountHooks.Client(api);

        await AssertRefusedAsync("Try again", await SendAsync(method, path, tokens, Body(path, code: CodeFor(key))));

        Assert.Equal(before, (await GetAsync(Security, tokens)).GetRawText());
    }

    [Fact]
    public async Task Asking_twice_at_once_for_the_first_key_gives_the_same_one()
    {
        var tokens = await RegisterAsync();
        var both = new TaskCompletionSource();
        var arrived = 0;
        var hooks = new AccountHooks
        {
            // Both have found no key and are about to store one.
            Storing = async (_, _, _) =>
            {
                if (Interlocked.Increment(ref arrived) == 2) both.SetResult();
                await both.Task.WaitAsync(TimeSpan.FromSeconds(20));
            }
        };
        await using var api = hooks.Host(shop.Api);
        _api = AccountHooks.Client(api);

        var keys = await Task.WhenAll(KeyAsync(tokens), KeyAsync(tokens));

        Assert.Equal(2, arrived);
        Assert.Equal(keys[0], keys[1]);
        Assert.Equal(keys[0], await KeyAsync(tokens));
    }

    // Password

    [Fact]
    public async Task A_new_password_ends_all_other_sign_ins_at_once()
    {
        var current = await RegisterAsync();
        var other = await JsonAsync(await LoginAsync());

        var renewed = await JsonAsync(await SendAsync("PUT", "/password", current, Body("/password")));

        await AssertOnlyRenewedWorksAsync(renewed, current, other);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync()).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(password: NewPassword)).StatusCode);
        Assert.Equal("Your password was changed", Assert.Single(await shop.EmailsAsync(_email)).Subject);
    }

    [Fact]
    public async Task A_weak_new_password_is_refused()
    {
        var tokens = await RegisterAsync();

        Assert.Equal(HttpStatusCode.BadRequest, await ChangeAsync("Ab1!xyzab")); // one character short
        Assert.Equal(HttpStatusCode.BadRequest, await ChangeAsync("only-small-letters"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(tokens));

        async Task<HttpStatusCode> ChangeAsync(string newPassword) =>
            (await SendAsync("PUT", "/password", tokens, new { currentPassword = Password, newPassword })).StatusCode;
    }

    // Two-step sign-in

    /// <summary>Whoever knew the old password may have seen it.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public async Task A_key_that_is_not_in_use_is_dropped_with_the_old_password(bool reset)
    {
        var tokens = await RegisterAsync();
        var key = await KeyAsync(tokens);

        if (reset)
        {
            await _api.PostAsJsonAsync("/api/auth/forgot-password", new { email = _email });
            var html = Assert.Single(await shop.EmailsAsync(_email)).Html;
            var code = Uri.UnescapeDataString(WebUtility.HtmlDecode(Regex.Match(html, "code=([^\"&]+)").Groups[1].Value));
            (await _api.PostAsJsonAsync("/api/auth/reset-password", new { email = _email, code, password = NewPassword })).EnsureSuccessStatusCode();
        }
        else await JsonAsync(await SendAsync("PUT", "/password", tokens, Body("/password")));

        tokens = await JsonAsync(await LoginAsync(password: NewPassword));
        Assert.NotEqual(key, await KeyAsync(tokens, NewPassword));
    }

    [Fact]
    public async Task A_key_that_is_in_use_stays_when_the_password_changes()
    {
        var (tokens, key, _) = await WithTwoFactorAsync();

        await JsonAsync(await SendAsync("PUT", "/password", tokens, Body("/password")));

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(password: NewPassword, code: CodeFor(key))).StatusCode);
    }

    [Fact]
    public async Task The_key_for_the_authenticator_stays_the_same_until_it_is_used()
    {
        var tokens = await RegisterAsync();

        var first = await JsonAsync(await SendAsync("POST", "/authenticator", tokens, Body("/authenticator")));
        var second = await JsonAsync(await SendAsync("POST", "/authenticator", tokens, Body("/authenticator")));

        var key = first.GetProperty("sharedKey").GetString()!;
        Assert.Matches("^([a-z2-7]{4} )+[a-z2-7]{1,4}$", key);
        Assert.Equal(key, second.GetProperty("sharedKey").GetString());
        Assert.Equal(
            $"otpauth://totp/Asp%20Core%20E-shop:{_email}?secret={key.Replace(" ", "").ToUpperInvariant()}&issuer=Asp%20Core%20E-shop&digits=6",
            first.GetProperty("uri").GetString());
        // A key that nobody uses yet changes nothing about signing in, so no sign-in ends.
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(tokens));
        Assert.False((await GetAsync(Security, tokens)).GetProperty("twoFactor").GetBoolean());
    }

    [Fact]
    public async Task Turning_two_step_sign_in_on_ends_all_other_sign_ins_and_gives_recovery_codes()
    {
        var current = await RegisterAsync();
        var other = await JsonAsync(await LoginAsync());
        var key = await KeyAsync(current);

        var renewed = await JsonAsync(await SendAsync("POST", "/two-factor", current, Body("/two-factor", code: CodeFor(key).Insert(3, "-"))));

        Assert.Equal(10, Strings(renewed.GetProperty("recoveryCodes")).Distinct().Count());
        await AssertOnlyRenewedWorksAsync(renewed, current, other);
        var state = await GetAsync(Security, renewed);
        Assert.True(state.GetProperty("twoFactor").GetBoolean());
        Assert.Equal(10, state.GetProperty("recoveryCodesLeft").GetInt32());
    }

    [Fact]
    public async Task Wrong_codes_while_turning_it_on_lock_the_account_although_the_password_is_right()
    {
        var tokens = await RegisterAsync();
        var key = await KeyAsync(tokens);

        for (var i = 0; i < 4; i++) await AssertRefusedAsync("code is not right", await TurnOnAsync(WrongCode));
        await AssertRefusedAsync(Locked, await TurnOnAsync(WrongCode));
        await AssertRefusedAsync(Locked, await TurnOnAsync(CodeFor(key)));

        Assert.False((await UserAsync()).TwoFactorEnabled);

        Task<HttpResponseMessage> TurnOnAsync(string code) => SendAsync("POST", "/two-factor", tokens, Body("/two-factor", code: code));
    }

    /// <summary>Otherwise a stolen token could lock the owner of the account out.</summary>
    [Fact]
    public async Task The_key_cannot_be_seen_or_replaced_while_two_step_sign_in_is_on()
    {
        var (tokens, key, _) = await WithTwoFactorAsync();

        await AssertRefusedAsync("already on", await SendAsync("POST", "/authenticator", tokens, Body("/authenticator")));
        await AssertRefusedAsync("already on", await SendAsync("POST", "/two-factor", tokens, Body("/two-factor", code: CodeFor(key))));

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(code: CodeFor(key))).StatusCode);
    }

    [Fact]
    public async Task Turning_two_step_sign_in_off_ends_all_other_sign_ins_and_the_old_key()
    {
        var (current, key, _) = await WithTwoFactorAsync();
        var other = await JsonAsync(await LoginAsync(code: CodeFor(key)));

        var renewed = await JsonAsync(await SendAsync("DELETE", "/two-factor", current, Body("/two-factor")));

        await AssertOnlyRenewedWorksAsync(renewed, current, other);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync()).StatusCode);
        Assert.NotEqual(key, await KeyAsync(renewed)); // perhaps the phone with it was lost
    }

    [Fact]
    public async Task New_recovery_codes_replace_the_old_ones()
    {
        var (tokens, _, old) = await WithTwoFactorAsync();

        var answer = await JsonAsync(await SendAsync("POST", "/recovery-codes", tokens, Body("/recovery-codes")));

        var codes = Strings(answer.GetProperty("recoveryCodes"));
        Assert.Equal(10, codes.Except(old).Count());
        Assert.Equal("code-wrong", (await ReasonAsync(await LoginAsync(recoveryCode: old[0]))).Reason);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(recoveryCode: codes[0])).StatusCode);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(tokens));
    }

    [Fact]
    public async Task Without_two_step_sign_in_there_is_nothing_to_turn_off_and_no_recovery_codes()
    {
        var tokens = await RegisterAsync();

        await AssertRefusedAsync("not on", await SendAsync("DELETE", "/two-factor", tokens, Body("/two-factor")));
        await AssertRefusedAsync("not on", await SendAsync("POST", "/recovery-codes", tokens, Body("/recovery-codes")));
    }

    // Email address

    [Fact]
    public async Task A_new_email_address_counts_once_its_owner_opens_the_link()
    {
        var tokens = await RegisterAsync();
        var wanted = $"{Guid.NewGuid():N}@example.com"; // the search for emails also finds longer addresses

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeEmailAsync(tokens, wanted)).StatusCode);
        var link = await LinkAsync(wanted);
        Assert.Equal((await UserAsync()).Id, link["userId"]);
        Assert.Equal(wanted, link["email"]);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync()).StatusCode);

        // The code is for this address only.
        Assert.Equal(HttpStatusCode.BadRequest, (await ConfirmAsync(new(link) { ["email"] = $"other-{wanted}" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(tokens));

        var confirmed = await ConfirmAsync(link);

        Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(tokens));
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(tokens)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync()).StatusCode);
        var account = await GetAsync("/api/account", await JsonAsync(await LoginAsync(email: wanted)));
        Assert.Equal(wanted, account.GetProperty("email").GetString());
        Assert.Equal("Your email address was changed", Assert.Single(await shop.EmailsAsync(_email)).Subject);
        Assert.Equal(HttpStatusCode.BadRequest, (await ConfirmAsync(link)).StatusCode); // works once
    }

    [Fact]
    public async Task An_unknown_account_and_a_wrong_code_get_the_same_answer()
    {
        await RegisterAsync();
        var id = (await UserAsync()).Id;

        foreach (var userId in new[] { id, "nobody" })
            await AssertRefusedAsync("Invalid token.", await ConfirmAsync(new() { ["userId"] = userId, ["email"] = $"new-{_email}", ["code"] = "x" }));
    }

    [Fact]
    public async Task An_address_cannot_be_taken_from_another_account()
    {
        await RegisterAsync();
        var attacker = $"{Guid.NewGuid():N}@example.com";
        var tokens = await RegisterAsync(attacker);
        await ChangeEmailAsync(tokens, _email);

        // The victim follows the link that the attacker had sent.
        await AssertRefusedAsync("already taken", await ConfirmAsync(await LinkAsync(_email)));

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(tokens));
        Assert.Equal(attacker, (await UserAsync(attacker)).UserName);
    }

    /// <summary>The user name is the address too. Both change or none.</summary>
    [Fact]
    public async Task An_address_that_is_the_user_name_of_another_account_changes_nothing()
    {
        var tokens = await RegisterAsync();
        var wanted = $"{Guid.NewGuid():N}@example.com";
        await RegisterAsync(wanted);
        await shop.QueryAsync(db => db.Users.Where(u => u.Email == wanted).ExecuteUpdateAsync(set => set
            .SetProperty(u => u.Email, "elsewhere-" + wanted).SetProperty(u => u.NormalizedEmail, ("elsewhere-" + wanted).ToUpperInvariant())));
        await ChangeEmailAsync(tokens, wanted);

        Assert.Equal(HttpStatusCode.BadRequest, (await ConfirmAsync(await LinkAsync(wanted))).StatusCode);

        Assert.Equal(_email, (await UserAsync()).UserName);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(tokens));
    }

    [Fact]
    public async Task Emails_to_a_new_address_are_limited_and_the_present_one_gets_none()
    {
        var tokens = await RegisterAsync();
        var flooded = $"{Guid.NewGuid():N}@example.com";

        await AssertRefusedAsync("already your email address", await ChangeEmailAsync(tokens, _email));
        for (var i = 0; i < 3; i++) Assert.Equal(HttpStatusCode.NoContent, (await ChangeEmailAsync(tokens, flooded)).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await ChangeEmailAsync(tokens, flooded)).StatusCode);
    }

    // Personal data and the end of the account

    [Fact]
    public async Task Personal_data_can_be_read_without_secrets()
    {
        var (tokens, key, codes) = await WithTwoFactorAsync();

        var data = await GetAsync($"{Security}/personal-data", tokens);

        Assert.Equal(_email, data.GetProperty("Email").GetString());
        Assert.Equal("True", data.GetProperty("TwoFactorEnabled").GetString());
        Assert.Equal(
            ["Email", "EmailConfirmed", "Id", "PhoneNumber", "PhoneNumberConfirmed", "TwoFactorEnabled", "UserName", "Wants emails about offers"],
            data.EnumerateObject().Select(p => p.Name).Order());
        var user = await UserAsync();
        foreach (var secret in new[] { key, codes[0], user.PasswordHash!, user.SecurityStamp! })
            Assert.DoesNotContain(secret, data.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_deleted_account_is_gone_with_its_benefits_cart_and_sign_ins()
    {
        var tokens = await RegisterAsync();
        await SendAsync(HttpMethod.Post, "/api/carts/mine", tokens, new { });
        var id = (await UserAsync()).Id;
        Assert.True(await shop.QueryAsync(db => db.ShoppingCarts.AnyAsync(c => c.UserId == id)));

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync("DELETE", "", tokens, Body(""))).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(tokens));
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(tokens)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync()).StatusCode);
        Assert.False(await shop.QueryAsync(db => db.Customers.AnyAsync(c => c.UserId == id)));
        Assert.False(await shop.QueryAsync(db => db.ShoppingCarts.AnyAsync(c => c.UserId == id)));
    }

    // Helpers

    /// <summary>The renewed tokens are complete, belong to the same sign-in, and are the only ones that still work.</summary>
    private async Task AssertOnlyRenewedWorksAsync(JsonElement renewed, JsonElement current, JsonElement other)
    {
        foreach (var ended in new[] { current, other })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(ended));
            Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(ended)).StatusCode);
        }

        foreach (var name in new[] { "tokenType", "expiresIn" })
            Assert.Equal(current.GetProperty(name).ToString(), renewed.GetProperty(name).ToString());
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(renewed));
        Assert.Equal(SessionOf(current), SessionOf(renewed));
        var next = await JsonAsync(await RefreshAsync(renewed));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(next));
        Assert.Equal(SessionOf(current), SessionOf(next));
    }

    private string SessionOf(JsonElement tokens) => shop.Api.Services.GetRequiredService<IOptionsMonitor<BearerTokenOptions>>()
        .Get(IdentityConstants.BearerScheme).BearerTokenProtector.Unprotect(tokens.GetProperty("accessToken").GetString())!
        .Principal.FindFirstValue("session")!;

    private async Task<JsonElement> RegisterAsync(string? email = null)
    {
        email ??= _email;
        (await _api.PostAsJsonAsync("/api/auth/register", new { email, password = Password })).EnsureSuccessStatusCode();
        return await JsonAsync(await LoginAsync(email: email));
    }

    private async Task<(JsonElement Tokens, string Key, List<string> RecoveryCodes)> WithTwoFactorAsync()
    {
        var tokens = await RegisterAsync();
        var key = await KeyAsync(tokens);
        var on = await JsonAsync(await SendAsync("POST", "/two-factor", tokens, Body("/two-factor", code: CodeFor(key))));
        return (on, key, Strings(on.GetProperty("recoveryCodes")));
    }

    private async Task<string> KeyAsync(JsonElement tokens, string password = Password) =>
        (await JsonAsync(await SendAsync("POST", "/authenticator", tokens, Body("/authenticator", password)))).GetProperty("sharedKey").GetString()!;

    /// <summary>What an authenticator app shows for this key now (RFC 6238).</summary>
    internal static string CodeFor(string sharedKey)
    {
        var bits = string.Concat(sharedKey.Replace(" ", "").ToUpperInvariant()
            .Select(c => Convert.ToString("ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".IndexOf(c), 2).PadLeft(5, '0')));
        var key = Enumerable.Range(0, bits.Length / 8).Select(i => Convert.ToByte(bits.Substring(i * 8, 8), 2)).ToArray();
        var step = BitConverter.GetBytes(IPAddress.HostToNetworkOrder(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30));
        var hash = HMACSHA1.HashData(key, step);
        var number = IPAddress.NetworkToHostOrder(BitConverter.ToInt32(hash, hash[^1] & 15)) & int.MaxValue;
        return (number % 1_000_000).ToString("D6");
    }

    private Task<HttpResponseMessage> LoginAsync(
        string? email = null, string password = Password, string? code = null, string? recoveryCode = null, HttpClient? client = null) =>
        (client ?? _api).PostAsJsonAsync("/api/auth/login", new { email = email ?? _email, password, code, recoveryCode });

    private Task<HttpResponseMessage> RefreshAsync(JsonElement tokens) =>
        _api.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = tokens.GetProperty("refreshToken").GetString() });

    private Task<HttpResponseMessage> ChangeEmailAsync(JsonElement tokens, string newEmail) =>
        SendAsync("POST", "/email", tokens, new { newEmail, password = Password });

    private Task<HttpResponseMessage> ConfirmAsync(Dictionary<string, string> link) => SendAsync("POST", "/email/confirm", null, link);

    /// <summary>The values in the link of the only email to this address.</summary>
    private async Task<Dictionary<string, string>> LinkAsync(string email)
    {
        var html = Assert.Single(await shop.EmailsAsync(email)).Html;
        var values = Regex.Match(html, "href=\"https://react.example/confirm-email#([^\"]+)\"");
        Assert.True(values.Success, html);
        return WebUtility.HtmlDecode(values.Groups[1].Value).Split('&').Select(p => p.Split('='))
            .ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));
    }

    /// <summary>A valid body for the endpoint, apart from the password or code if they are given.</summary>
    private object Body(string path, string password = Password, string code = WrongCode) => path switch
    {
        "/password" => new { currentPassword = password, newPassword = NewPassword },
        "/email" => new { newEmail = $"new-{_email}", password },
        _ => new { password, code }
    };

    private Task<HttpResponseMessage> SendAsync(string method, string path, JsonElement? tokens, object? body = null) =>
        SendAsync(new HttpMethod(method), Security + path, tokens, method == "GET" ? null : body);

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, JsonElement? tokens, object? body = null)
    {
        var request = new HttpRequestMessage(method, url) { Content = body is null ? null : JsonContent.Create(body) };
        if (tokens is { } t) request.Headers.Authorization = new("Bearer", t.GetProperty("accessToken").GetString());
        return _api.SendAsync(request);
    }

    private async Task<HttpStatusCode> StatusAsync(JsonElement tokens) =>
        (await SendAsync(HttpMethod.Get, "/api/account", tokens)).StatusCode;

    private async Task<JsonElement> GetAsync(string url, JsonElement tokens) => await JsonAsync(await SendAsync(HttpMethod.Get, url, tokens));

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<(HttpStatusCode Status, string? Reason)> ReasonAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (response.StatusCode, problem.TryGetProperty("reason", out var reason) ? reason.GetString() : null);
    }

    private static async Task AssertRefusedAsync(string text, HttpResponseMessage response)
    {
        var answer = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{(int)response.StatusCode}: {answer}");
        Assert.Contains(text, JsonDocument.Parse(answer).RootElement.GetProperty("detail").GetString());
    }

    private sealed class BeforeAction(Func<Task> work) : IAsyncActionFilter
    {
        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            await work();
            await next();
        }
    }

    private static List<string> Strings(JsonElement list) => [.. list.EnumerateArray().Select(e => e.GetString()!)];

    private Task<IdentityUser> UserAsync(string? email = null) =>
        shop.QueryAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Email == (email ?? _email)));
}
