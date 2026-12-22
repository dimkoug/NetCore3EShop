using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ShopProject.Infrastructure.Persistence;

namespace ShopProject.IntegrationTests;

/// <summary>
/// Lets a test see, or step in, when an app checks a password or code or stores something about an account. Simultaneous
/// requests can so be tested without relying on luck.
/// </summary>
internal sealed class AccountHooks
{
    private int _passwords, _codes, _recoveryCodes;

    /// <summary>How many were really compared. Refused without looking does not count.</summary>
    public int Passwords => _passwords;
    public int Codes => _codes;
    public int RecoveryCodes => _recoveryCodes;

    /// <summary>Runs before the store does what the method with this name stands for.</summary>
    public Func<string, IdentityUser, ApplicationDbContext, Task> Storing { get; set; } = (_, _, _) => Task.CompletedTask;

    public void Forget() => _passwords = _codes = _recoveryCodes = 0;

    public WebApplicationFactory<T> Host<T>(WebApplicationFactory<T> app, Action<IServiceCollection>? more = null) where T : class =>
        app.WithWebHostBuilder(web => web.ConfigureTestServices(services =>
        {
            services.AddSingleton(this);
            services.AddScoped<IPasswordHasher<IdentityUser>, Hasher>();
            services.AddScoped<IUserStore<IdentityUser>, Store>();
            services.AddTransient<Authenticator>();
            services.Configure<IdentityOptions>(o =>
                o.Tokens.ProviderMap[o.Tokens.AuthenticatorTokenProvider] = new TokenProviderDescriptor(typeof(Authenticator)));
            more?.Invoke(services);
        }));

    public static HttpClient Client<T>(WebApplicationFactory<T> app) where T : class =>
        app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private sealed class Hasher(AccountHooks hooks) : PasswordHasher<IdentityUser>
    {
        public override PasswordVerificationResult VerifyHashedPassword(IdentityUser user, string hashedPassword, string providedPassword)
        {
            Interlocked.Increment(ref hooks._passwords);
            return base.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }

    private sealed class Authenticator(AccountHooks hooks) : AuthenticatorTokenProvider<IdentityUser>
    {
        public override Task<bool> ValidateAsync(string purpose, string token, UserManager<IdentityUser> manager, IdentityUser user)
        {
            Interlocked.Increment(ref hooks._codes);
            return base.ValidateAsync(purpose, token, manager, user);
        }
    }

    private sealed class Store(ApplicationDbContext context, AccountHooks hooks)
        : UserStore<IdentityUser, IdentityRole, ApplicationDbContext>(context)
    {
        public override async Task<bool> RedeemCodeAsync(IdentityUser user, string code, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref hooks._recoveryCodes);
            return await base.RedeemCodeAsync(user, code, cancellationToken);
        }

        public override async Task ReplaceCodesAsync(IdentityUser user, IEnumerable<string> recoveryCodes, CancellationToken cancellationToken)
        {
            await hooks.Storing(nameof(ReplaceCodesAsync), user, Context);
            await base.ReplaceCodesAsync(user, recoveryCodes, cancellationToken);
        }

        public override async Task SetTwoFactorEnabledAsync(IdentityUser user, bool enabled, CancellationToken cancellationToken = default)
        {
            await hooks.Storing(nameof(SetTwoFactorEnabledAsync), user, Context);
            await base.SetTwoFactorEnabledAsync(user, enabled, cancellationToken);
        }

        public override async Task SetAuthenticatorKeyAsync(IdentityUser user, string key, CancellationToken cancellationToken)
        {
            await hooks.Storing(nameof(SetAuthenticatorKeyAsync), user, Context);
            await base.SetAuthenticatorKeyAsync(user, key, cancellationToken);
        }
    }
}
