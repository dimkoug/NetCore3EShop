using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Formatters;
using ShopProject.Application;
using ShopProject.Application.Common;
using ShopProject.Infrastructure;
using ShopProject.Infrastructure.Email;
using ShopProject.Infrastructure.Persistence;
using ShopProject.Infrastructure.Sessions;
using IPNetwork = System.Net.IPNetwork;

namespace ShopProject.Api;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var services = builder.Services;

        services.AddApplication(builder.Configuration.GetSection("Shop").Get<ShopSettings>());
        services.AddInfrastructure(builder.Configuration.GetConnectionString("DefaultContext"));

        services.AddEmail(builder.Configuration.GetSection("Email").Get<EmailSettings>());

        services.AddLocalFileStorage(Path.Combine(builder.Environment.ContentRootPath, "wwwroot", "uploaded_files"));

        services.AddControllers(options =>
        {
            options.ReturnHttpNotAcceptable = true;
            // Models state what is required with [Required], as in the MVC shop; only null lists are refused too.
            options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
            options.ModelMetadataDetailsProviders.Add(new Controllers.Manage.RequiredLists());
            options.OutputFormatters.Add(new XmlDataContractSerializerOutputFormatter());
        }).AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        // Same accounts as the shop, but signed in with a bearer token instead of a cookie.
        services.AddIdentityCore<IdentityUser>(IdentityRules.Apply)
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddUserManager<ShopUserManager>()
            .AddSignInManager<ApiSignInManager>()
            .AddDefaultTokenProviders();
        services.AddAuthentication(IdentityConstants.BearerScheme).AddBearerToken(IdentityConstants.BearerScheme);
        services.AddAuthorization();
        services.AddScoped<EndedSessions>();

        // The visitor's own address, for RequestLimits, and whether they use HTTPS, for the cookies. Every proxy adds the address it sees at the end. Only internal proxies
        // are believed, so what a visitor sends along is never used.
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = null;
            foreach (var network in new[] { "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "fc00::/7" })
                options.KnownIPNetworks.Add(IPNetwork.Parse(network));
        });

        services.AddProblemDetails();
        services.AddExceptionHandler<DomainExceptionHandler>();

        var app = builder.Build();
        app.UseForwardedHeaders();
        app.UseExceptionHandler();
        app.UseHttpsRedirection();
        app.UseAuthentication();
        app.Use(async (context, next) =>
        {
            // Treated like no token at all. Only requests that carry a token cause this query.
            if (context.User.FindFirstValue(EndedSessions.Claim) is { } session
                && await context.RequestServices.GetRequiredService<EndedSessions>().ContainsAsync(session))
                context.User = new ClaimsPrincipal(new ClaimsIdentity());
            await next(context);
        });
        app.UseAuthorization();
        app.MapControllers();
        app.Run();
    }
}
