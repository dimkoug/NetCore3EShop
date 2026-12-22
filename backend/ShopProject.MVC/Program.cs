using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using ShopProject.Application;
using ShopProject.Application.Common;
using ShopProject.Infrastructure;
using ShopProject.Infrastructure.Email;
using ShopProject.Infrastructure.Persistence;
using ShopProject.MVC.Notifications;
using ShopProject.MVC.Services;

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

        services.AddIdentity<IdentityUser, IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();
        services.ConfigureApplicationCookie(options =>
        {
            options.LoginPath = "/Identity/Account/Login";
            options.LogoutPath = "/Identity/Account/Logout";
            options.AccessDeniedPath = "/Identity/Account/AccessDenied";
        });

        services.AddSession();
        services.AddHttpContextAccessor();
        services.AddScoped<CartSession>();
        services.AddScoped<IEmailSender, OutboxEmailSender>();

        services.AddSignalR();
        services.AddHostedService<OrderBroadcaster>();
        services.AddHostedService<EmailWorker>();

        var app = builder.Build();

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
        app.UseSession();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
        app.MapRazorPages();
        app.MapHub<OrdersHub>("/hubs/orders");

        app.Run();
    }
}
