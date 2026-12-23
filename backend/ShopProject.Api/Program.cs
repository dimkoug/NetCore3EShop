using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Formatters;
using ShopProject.Api.Notifications;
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
    private const string OrdersHubPath = "/api/hubs/orders";

    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var services = builder.Services;

        services.AddApplication(builder.Configuration.GetSection("Shop").Get<ShopSettings>());
        services.AddInfrastructure(builder.Configuration.GetConnectionString("DefaultContext"));

        services.AddOrderFeed(builder.Configuration.GetConnectionString("Notifications"));
        var email = builder.Configuration.GetSection("Email").Get<EmailSettings>();
        services.AddEmail(email).AddEmailDelivery(email);

        services.AddLocalFileStorage(Path.Combine(builder.Environment.ContentRootPath, "wwwroot", "uploaded_files"));

        services.AddControllers(options =>
        {
            options.ReturnHttpNotAcceptable = true;
            // Models state what is required with [Required]; only null lists are refused too.
            options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
            options.ModelMetadataDetailsProviders.Add(new RequiredLists());
            options.OutputFormatters.Add(new XmlDataContractSerializerOutputFormatter());
        }).AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        services.AddIdentityCore<IdentityUser>(IdentityRules.Apply)
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddUserManager<ShopUserManager>()
            .AddSignInManager<ApiSignInManager>()
            .AddDefaultTokenProviders();
        services.AddAuthentication(IdentityConstants.BearerScheme).AddBearerToken(IdentityConstants.BearerScheme, options =>
            // A browser cannot send headers with a WebSocket, so there the token is part of the address. Only the hub takes
            // it from there: addresses end up in logs and histories.
            options.Events.OnMessageReceived = context =>
            {
                if (context.Request.Path.StartsWithSegments(OrdersHubPath)) context.Token = context.Request.Query["access_token"];
                return Task.CompletedTask;
            });
        services.AddAuthorization(options => options.AddPolicy(TwoStepRequirement.Policy, p => p.AddRequirements(new TwoStepRequirement())));
        services.AddScoped<IAuthorizationHandler, TwoStepHandler>();
        services.AddScoped<EndedSessions>();
        services.AddScoped<OldCarts>();
        services.AddScoped<Reminders>();

        // The visitor's own address, for RequestLimits. Every proxy adds the address it sees at the end. Only internal proxies
        // are believed, so what a visitor sends along is never used.
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = null;
            foreach (var network in new[] { "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "fc00::/7" })
                options.KnownIPNetworks.Add(IPNetwork.Parse(network));
        });

        services.AddSignalR();
        services.AddHostedService<OrderBroadcaster>();
        services.AddHostedService<EmailWorker>();
        services.AddHostedService<OldCartWorker>();
        services.AddHostedService<ReminderWorker>();

        services.AddProblemDetails();
        services.AddExceptionHandler<DomainExceptionHandler>();

        var app = builder.Build();
        app.UseForwardedHeaders();
        app.UseExceptionHandler();
        app.UseHttpsRedirection();
        app.UsePublicFiles();
        app.UseAuthentication();
        app.Use(async (context, next) =>
        {
            // Treated like no token at all. Only requests that carry a token cause this query.
            if (context.User.Identity is { IsAuthenticated: true }
                && !await context.RequestServices.GetRequiredService<ApiSignInManager>().IsCurrentAsync(context.User))
                context.User = new ClaimsPrincipal(new ClaimsIdentity());
            await next(context);
        });
        app.UseAuthorization();
        app.MapControllers();
        // Ends with the access token it was opened with, so that an ended sign-in does not listen for ever.
        app.MapHub<OrdersHub>(OrdersHubPath, options => options.CloseOnAuthenticationExpiration = true);
        app.Run();
    }
}
