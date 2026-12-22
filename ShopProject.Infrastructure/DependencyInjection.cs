using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using ShopProject.Application.Abstractions;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Content;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;
using ShopProject.Infrastructure.Files;
using ShopProject.Infrastructure.Persistence;
using ShopProject.Infrastructure.Persistence.Repositories;

namespace ShopProject.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Set the connection string 'DefaultContext', for example through ConnectionStrings__DefaultContext.");

        services.AddSingleton<IInterceptor, AuditInterceptor>();
        services.AddDbContext<ApplicationDbContext>((sp, options) => options
            .UseNpgsql(connectionString)
            .AddInterceptors(sp.GetServices<IInterceptor>()));
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();

        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        services.AddScoped<IRepository<Product>, ProductRepository>();
        services.AddScoped<IProductSearch, ProductRepository>();
        services.AddScoped<IRepository<ShopCategory>, ShopCategoryRepository>();
        services.AddScoped<IRepository<Feature>, FeatureRepository>();
        services.AddScoped<IRepository<FeatureAttribute>, FeatureAttributeRepository>();
        services.AddScoped<IShoppingCartRepository, ShoppingCartRepository>();
        services.AddScoped<IRepository<Order>, OrderRepository>();
        services.AddScoped<IRepository<Offer>, OfferRepository>();
        services.AddScoped<IRepository<BlogCategory>, BlogCategoryRepository>();
        services.AddScoped<IRepository<BlogPost>, BlogPostRepository>();
        services.AddScoped<IRepository<Event>, EventRepository>();
        return services;
    }

    public static IServiceCollection AddLocalFileStorage(this IServiceCollection services, string rootPath) =>
        services.AddSingleton<IFileStorage>(new LocalFileStorage(rootPath));
}
