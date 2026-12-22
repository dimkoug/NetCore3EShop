using System.Security.Claims;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using ShopProject.Application;
using ShopProject.Application.Common;
using ShopProject.Infrastructure;
using ShopProject.Infrastructure.Email;
using ShopProject.Infrastructure.Persistence;
using ShopProject.MVC.Notifications;
using ShopProject.MVC.Services;
using IPNetwork = System.Net.IPNetwork;

namespace ShopProject.MVC;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var services = builder.Services;

        services.AddApplication(builder.Configuration.GetSection("Shop").Get<ShopSettings>());
        services.AddInfrastructure(builder.Configuration.GetConnectionString("DefaultContext"));
        services.AddOrderFeed(builder.Configuration.GetConnectionString("Notifications"));
        var email = builder.Configuration.GetSection("Email").Get<EmailSettings>();
        services.AddEmail(email).AddEmailDelivery(email);
        services.AddLocalFileStorage(Path.Combine(builder.Environment.WebRootPath, "uploaded_files"));

        // Models state what is required with [Required]; a non-nullable string alone must not add to that.
        services.AddControllersWithViews(o => o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);
        services.AddRazorPages(options =>
        {
            options.Conventions.AuthorizeAreaFolder("Identity", "/Account/Manage");
            options.Conventions.AuthorizeAreaPage("Identity", "/Account/Logout");
        });

        services.AddIdentity<IdentityUser, IdentityRole>(IdentityRules.Apply)
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddUserManager<ShopUserManager>()
            .AddDefaultTokenProviders();
        services.ConfigureApplicationCookie(options =>
        {
            options.LoginPath = "/Identity/Account/Login";
            options.LogoutPath = "/Identity/Account/Logout";
            options.AccessDeniedPath = "/Identity/Account/AccessDenied";
            // However a customer signs in: with a password, by registering or through another site.
            options.Events.OnSignedIn = context => context.HttpContext.RequestServices.GetRequiredService<CartSession>()
                .SignInAsync(context.Principal!.FindFirstValue(ClaimTypes.NameIdentifier));
            options.Events.OnSigningOut = context =>
            {
                context.HttpContext.RequestServices.GetRequiredService<CartSession>().SignOut();
                context.HttpContext.RequestServices.GetRequiredService<CheckoutAddress>().Forget();
                return Task.CompletedTask;
            };
        });

        // The visitor's own address, for RequestLimits, and whether they use HTTPS, for the cookies. Every proxy adds the address it sees at the end. Only internal proxies
        // are believed, so what a visitor sends along is never used.
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = null;
            foreach (var network in new[] { "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "fc00::/7" })
                options.KnownIPNetworks.Add(IPNetwork.Parse(network));
        });

        services.AddHttpContextAccessor();
        services.AddScoped<CartSession>();
        services.AddScoped<CheckoutAddress>();
        services.AddScoped<IEmailSender, OutboxEmailSender>();

        services.AddSignalR();
        services.AddHostedService<OrderBroadcaster>();
        services.AddHostedService<EmailWorker>();

        var app = builder.Build();
        app.UseForwardedHeaders();
        app.UseContentPolicy();

        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Error");
            app.UseHsts();
        }

        // Only for pages: a missing picture or script needs no HTML page.
        app.UseWhen(context => context.Request.Headers.Accept.ToString().Contains("text/html"),
            pages => pages.UseStatusCodePagesWithReExecute("/Error/{0}"));

        app.UseHttpsRedirection();

        // One culture for everyone: prices are in one currency and forms are parsed the way they are shown.
        var culture = app.Configuration["Culture"] ?? "en-IE";
        app.UseRequestLocalization(o => o.SetDefaultCulture(culture).AddSupportedCultures(culture).AddSupportedUICultures(culture));

        app.UseStaticFiles();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
        app.MapRazorPages();
        app.MapHub<OrdersHub>("/hubs/orders");

        app.Run();
    }
}
