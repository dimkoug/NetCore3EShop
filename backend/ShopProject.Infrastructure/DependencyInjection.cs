using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using ShopProject.Application.Abstractions;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Content;
using ShopProject.Domain.Customers;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;
using ShopProject.Infrastructure.Email;
using ShopProject.Infrastructure.Files;
using ShopProject.Infrastructure.Notifications;
using ShopProject.Infrastructure.Persistence;
using ShopProject.Infrastructure.Persistence.Repositories;

namespace ShopProject.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers the database and the repositories.</summary>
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
        services.AddScoped<IOrderNotifier, PostgresOrderNotifier>();

        // The default for simple entities; those below also load related data.
        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        services.AddScoped<IRepository<Product>, ProductRepository>();
        services.AddScoped<IProductSearch, ProductRepository>();
        services.AddScoped<IHomePageProducts, HomePageProducts>();
        services.AddScoped<IRepository<ShopCategory>, ShopCategoryRepository>();
        services.AddScoped<ICategoryTree, ShopCategoryRepository>();
        services.AddScoped<IRepository<Feature>, FeatureRepository>();
        services.AddScoped<IRepository<FeatureAttribute>, FeatureAttributeRepository>();
        services.AddScoped<IShoppingCartRepository, ShoppingCartRepository>();
        services.AddScoped<IRepository<Order>, OrderRepository>();
        services.AddScoped<IOrderHistory, OrderRepository>();
        services.AddScoped<IOfferRepository, OfferRepository>();
        services.AddScoped<IRepository<Offer>, OfferRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IReviewRepository, ReviewRepository>();
        services.AddScoped<IRepository<Review>, ReviewRepository>();
        services.AddScoped<ITextSearch<Review>, ReviewRepository>();
        services.AddScoped<ITextSearch<Order>, OrderRepository>();
        services.AddScoped<ITextSearch<Customer>, CustomerRepository>();
        services.AddScoped<IPublicContent, PublicContent>();
        services.AddScoped<IRepository<BlogCategory>, BlogCategoryRepository>();
        services.AddScoped<IRepository<BlogPost>, BlogPostRepository>();
        services.AddScoped<IRepository<Event>, EventRepository>();
        return services;
    }

    /// <summary>For every program that writes emails.</summary>
    public static IServiceCollection AddEmail(this IServiceCollection services, EmailSettings? settings)
    {
        settings ??= new EmailSettings();
        settings.Check();
        return services.AddSingleton(settings).AddScoped<IEmailOutbox, EmailOutbox>();
    }

    /// <summary>For the one program that also sends them. Needs <see cref="AddEmail"/>.</summary>
    public static IServiceCollection AddEmailDelivery(this IServiceCollection services, EmailSettings? settings)
    {
        settings?.CheckDelivery();
        return services.AddScoped<IEmailDelivery, SmtpEmailDelivery>();
    }

    /// <summary>For the program that shows new orders to the owners.</summary>
    /// <param name="connectionString">
    /// Straight to PostgreSQL: listening needs a connection of its own, which PgBouncer does not give in transaction mode.
    /// </param>
    public static IServiceCollection AddOrderFeed(this IServiceCollection services, string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Set the connection string 'Notifications', for example through ConnectionStrings__Notifications.");
        return services.AddSingleton<IOrderFeed>(new PostgresOrderFeed(connectionString));
    }

    /// <summary>Separate from AddInfrastructure because the migrator takes no uploads.</summary>
    public static IServiceCollection AddLocalFileStorage(this IServiceCollection services, string rootPath) =>
        services.AddSingleton<IFileStorage>(new LocalFileStorage(rootPath));
}
