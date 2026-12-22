using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ShopProject.Infrastructure;
using ShopProject.Infrastructure.Persistence;
using ShopProject.Infrastructure.Seeding;

// Applies migrations and seeds the database, then exits. Point it straight at PostgreSQL: migrations take
// session-level locks, which do not survive PgBouncer's transaction pooling.
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddInfrastructure(builder.Configuration.GetConnectionString("DefaultContext"));
builder.Services.AddIdentityCore<IdentityUser>(IdentityRules.Apply)
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();
builder.Services.AddScoped<DatabaseInitializer>();

using var host = builder.Build();
await using var scope = host.Services.CreateAsyncScope();
var options = builder.Configuration.GetSection("Seed").Get<SeedOptions>() ?? new SeedOptions();
await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().RunAsync(options);
