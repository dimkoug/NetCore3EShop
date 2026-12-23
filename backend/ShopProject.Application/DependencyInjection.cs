using Microsoft.Extensions.DependencyInjection;
using ShopProject.Application.Catalog;
using ShopProject.Application.Common;
using ShopProject.Application.Content;
using ShopProject.Application.Customers;
using ShopProject.Application.Models;
using ShopProject.Application.Ordering;
using ShopProject.Application.Promotions;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;
using ShopProject.Domain.Content;
using ShopProject.Domain.Customers;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;

namespace ShopProject.Application;

public static class DependencyInjection
{
    /// <summary>Registers the use cases. The interfaces they depend on come from AddInfrastructure.</summary>
    /// <param name="settings">The defaults apply if this is null.</param>
    public static IServiceCollection AddApplication(this IServiceCollection services, ShopSettings? settings)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(settings ?? new ShopSettings());
        services.AddSingleton<RequestLimits>();

        services.AddCrud<Product, ProductModel, ProductMapper>();
        services.AddCrud<Brand, BrandModel, BrandMapper>();
        services.AddCrud<ShopCategory, ShopCategoryModel, ShopCategoryMapper>();
        services.AddCrud<Feature, FeatureModel, FeatureMapper>();
        services.AddCrud<FeatureAttribute, FeatureAttributeModel, FeatureAttributeMapper>();
        services.AddCrud<Review, ReviewModel, ReviewMapper>();
        services.AddCrud<Order, OrderModel, OrderMapper>();
        services.AddScoped<ICrudService<OrderModel>, OrderAdministration>();
        services.AddCrud<Offer, OfferModel, OfferMapper>();
        services.AddCrud<Customer, CustomerModel, CustomerMapper>();
        services.AddCrud<LoyaltyLevel, LoyaltyLevelModel, LoyaltyLevelMapper>();
        services.AddCrud<Appointment, AppointmentModel, AppointmentMapper>();
        services.AddCrud<Banner, BannerModel, BannerMapper>();
        services.AddCrud<BlogCategory, BlogCategoryModel, BlogCategoryMapper>();
        services.AddCrud<BlogPost, BlogPostModel, BlogPostMapper>();
        services.AddCrud<Event, EventModel, EventMapper>();
        services.AddCrud<EventLocation, EventLocationModel, EventLocationMapper>();
        services.AddCrud<Media, MediaModel, MediaMapper>();
        services.AddCrud<PressRelease, PressReleaseModel, PressReleaseMapper>();
        services.AddCrud<Tag, TagModel, TagMapper>();

        services.AddScoped<IOwnerList<OrderModel>, OwnerList<Order, OrderModel>>();
        services.AddScoped<IOwnerList<CustomerModel>, OwnerList<Customer, CustomerModel>>();
        services.AddScoped<IOwnerList<ReviewModel>, OwnerList<Review, ReviewModel>>();
        services.AddScoped<IProductReviews, ProductReviews>();
        services.AddScoped<IProductCatalog, ProductCatalog>();
        services.AddScoped<IStockService, StockService>();
        services.AddScoped<IProductAttributeService, ProductAttributeService>();
        services.AddScoped<IHomePageService, HomePageService>();
        services.AddScoped<IContentPages, ContentPages>();
        services.AddScoped<ICategoryMenuService, CategoryMenuService>();
        services.AddScoped<ICategoryArranger, CategoryArranger>();
        services.AddScoped<IShoppingCartService, ShoppingCartService>();
        services.AddScoped<ICheckoutService, CheckoutService>();
        services.AddScoped<OrderUndo>();
        services.AddScoped<IMyOrders, OrderProgress>();
        services.AddScoped<IOrderProgress, OrderProgress>();
        services.AddScoped<CartPricing>();
        services.AddScoped<IVoucherService, VoucherService>();
        services.AddScoped<ISpecialPrices, SpecialPrices>();
        services.AddScoped<IWishList, WishList>();
        services.AddScoped<IAccountService, AccountService>();
        return services;
    }

    /// <summary>
    /// Everything one kind of item needs. The mapper is also registered by its own type, as some mappers use others.
    /// </summary>
    private static void AddCrud<TEntity, TModel, TMapper>(this IServiceCollection services)
        where TEntity : Entity
        where TModel : class, IModel
        where TMapper : class, IEntityMapper<TEntity, TModel>
    {
        services.AddScoped<TMapper>();
        services.AddScoped<IEntityMapper<TEntity, TModel>>(sp => sp.GetRequiredService<TMapper>());
        services.AddScoped<ICrudService<TModel>, CrudService<TEntity, TModel>>();
    }
}
