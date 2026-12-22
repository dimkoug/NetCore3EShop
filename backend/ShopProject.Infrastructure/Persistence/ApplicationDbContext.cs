using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Content;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;

namespace ShopProject.Infrastructure.Persistence;

/// <summary>
/// The database: the shop's own tables and those of ASP.NET Identity. All mapping is here, which keeps the domain free
/// of EF Core attributes.
/// </summary>
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<ShopCategory> ShopCategories => Set<ShopCategory>();
    public DbSet<Feature> Features => Set<Feature>();
    public DbSet<FeatureAttribute> FeatureAttributes => Set<FeatureAttribute>();
    public DbSet<ShoppingCart> ShoppingCarts => Set<ShoppingCart>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Offer> Offers => Set<Offer>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<Banner> Banners => Set<Banner>();
    public DbSet<BannerStatistic> BannerStatistics => Set<BannerStatistic>();
    public DbSet<BlogCategory> BlogCategories => Set<BlogCategory>();
    public DbSet<BlogPost> BlogPosts => Set<BlogPost>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<EventLocation> EventLocations => Set<EventLocation>();
    public DbSet<Media> Media => Set<Media>();
    public DbSet<PressRelease> PressReleases => Set<PressRelease>();
    public DbSet<Tag> Tags => Set<Tag>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration) =>
        configuration.Properties<decimal>().HavePrecision(18, 2);

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Restrict where a cascade would silently destroy products, orders or events.
        builder.Entity<Product>(product =>
        {
            product.HasOne(p => p.Brand).WithMany().HasForeignKey(p => p.BrandId).OnDelete(DeleteBehavior.Restrict);
            product.HasOne(p => p.Parent).WithMany(p => p.Children).HasForeignKey(p => p.ParentId)
                .OnDelete(DeleteBehavior.Restrict);
            product.HasMany(p => p.Categories).WithMany().UsingEntity("ProductShopCategories");
            product.HasMany(p => p.Tags).WithMany().UsingEntity("ProductTags");
            product.HasMany(p => p.Media).WithMany().UsingEntity("ProductMedia");
            product.HasMany(p => p.Attributes).WithMany().UsingEntity("ProductAttributes");
        });

        builder.Entity<ShopCategory>(category =>
        {
            category.HasOne(c => c.Parent).WithMany().HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.Restrict);
            category.HasMany(c => c.Features).WithMany(f => f.Categories).UsingEntity("ShopCategoryFeatures");
        });

        builder.Entity<ShoppingCart>(cart =>
        {
            cart.HasIndex(c => c.SessionId).IsUnique();
            cart.HasMany(c => c.Items).WithOne().HasForeignKey("ShoppingCartId").IsRequired();
        });
        builder.Entity<CartItem>(item =>
        {
            item.ToTable("ShoppingCartItems");
            item.HasIndex("ShoppingCartId", nameof(CartItem.ProductId)).IsUnique();
            item.HasOne<Product>().WithMany().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Order>(order =>
        {
            order.ComplexProperty(o => o.Customer);
            order.HasMany(o => o.Lines).WithOne().HasForeignKey("OrderId").IsRequired();
        });
        builder.Entity<OrderLine>(line =>
        {
            line.ToTable("OrderLines");
            line.HasOne<Product>().WithMany().HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Offer>(offer =>
        {
            WallClock(offer.Property(o => o.StartDate));
            WallClock(offer.Property(o => o.EndDate));
            offer.HasMany(o => o.Lines).WithOne().HasForeignKey("OfferId").IsRequired();
        });
        builder.Entity<OfferLine>(line =>
        {
            line.ToTable("OfferLines");
            line.HasIndex("OfferId", nameof(OfferLine.ProductId)).IsUnique();
            line.HasOne<Product>().WithMany().HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<BlogCategory>().HasOne(c => c.Parent).WithMany().HasForeignKey(c => c.ParentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<BlogPost>(post =>
        {
            post.HasMany(p => p.Categories).WithMany().UsingEntity("BlogPostCategories");
            post.HasMany(p => p.Tags).WithMany().UsingEntity("BlogPostTags");
            post.HasMany(p => p.Media).WithMany().UsingEntity("BlogPostMedia");
        });

        builder.Entity<Event>(@event =>
        {
            WallClock(@event.Property(e => e.StartDate));
            WallClock(@event.Property(e => e.EndDate));
            @event.HasOne(e => e.EventLocation).WithMany().HasForeignKey(e => e.EventLocationId)
                .OnDelete(DeleteBehavior.Restrict);
            @event.HasMany(e => e.Tags).WithMany().UsingEntity("EventTags");
            @event.HasMany(e => e.Media).WithMany().UsingEntity("EventMedia");
        });

        builder.Entity<Appointment>(appointment => WallClock(appointment.Property(a => a.StartDate)));
    }

    /// <summary>A date typed by a person ("10:00 at the venue"), stored as is instead of as a UTC instant.</summary>
    private static void WallClock(PropertyBuilder<DateTime> property) => property
        .HasColumnType("timestamp without time zone")
        .HasConversion(v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified), v => v);
}
