using Microsoft.Extensions.DependencyInjection;
using ShopProject.Application.Catalog;
using ShopProject.Application.Common;
using ShopProject.Application.Content;
using ShopProject.Application.Models;
using ShopProject.Application.Ordering;
using ShopProject.Application.Promotions;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;
using ShopProject.Domain.Content;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;

namespace ShopProject.Application;

public static class DependencyInjection
{
    /// <summary>Registers the use cases. The interfaces they depend on come from AddInfrastructure.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);

        services.AddCrud<Product, ProductModel, ProductMapper>();
        services.AddCrud<Brand, BrandModel, BrandMapper>();
        services.AddCrud<ShopCategory, ShopCategoryModel, ShopCategoryMapper>();
        services.AddCrud<Feature, FeatureModel, FeatureMapper>();
        services.AddCrud<FeatureAttribute, FeatureAttributeModel, FeatureAttributeMapper>();
        services.AddCrud<Order, OrderModel, OrderMapper>();
        services.AddCrud<Offer, OfferModel, OfferMapper>();
        services.AddCrud<Appointment, AppointmentModel, AppointmentMapper>();
        services.AddCrud<Banner, BannerModel, BannerMapper>();
        services.AddCrud<BlogCategory, BlogCategoryModel, BlogCategoryMapper>();
        services.AddCrud<BlogPost, BlogPostModel, BlogPostMapper>();
        services.AddCrud<Event, EventModel, EventMapper>();
        services.AddCrud<EventLocation, EventLocationModel, EventLocationMapper>();
        services.AddCrud<Media, MediaModel, MediaMapper>();
        services.AddCrud<PressRelease, PressReleaseModel, PressReleaseMapper>();
        services.AddCrud<Tag, TagModel, TagMapper>();

        services.AddScoped<IProductCatalog, ProductCatalog>();
        services.AddScoped<IProductAttributeService, ProductAttributeService>();
        services.AddScoped<ICategoryMenuService, CategoryMenuService>();
        services.AddScoped<IShoppingCartService, ShoppingCartService>();
        services.AddScoped<ICheckoutService, CheckoutService>();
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
