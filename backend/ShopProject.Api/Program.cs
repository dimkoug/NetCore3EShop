using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Formatters;
using ShopProject.Application;
using ShopProject.Application.Common;
using ShopProject.Infrastructure;
using ShopProject.Infrastructure.Email;
using ShopProject.Infrastructure.Persistence;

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

        services.AddControllers(options =>
        {
            options.ReturnHttpNotAcceptable = true;
            options.OutputFormatters.Add(new XmlDataContractSerializerOutputFormatter());
        }).AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        // Same accounts as the shop, but signed in with a bearer token instead of a cookie.
        services.AddIdentityCore<IdentityUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders();
        services.AddAuthentication(IdentityConstants.BearerScheme).AddBearerToken(IdentityConstants.BearerScheme);
        services.AddAuthorization();

        services.AddProblemDetails();
        services.AddExceptionHandler<DomainExceptionHandler>();

        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseHttpsRedirection();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        app.Run();
    }
}
