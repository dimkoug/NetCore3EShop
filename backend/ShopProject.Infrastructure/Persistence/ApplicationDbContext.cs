using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopProject.Domain.Catalog;
using ShopProject.Domain.Content;
using ShopProject.Domain.Customers;
using ShopProject.Domain.Messaging;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;
using ShopProject.Infrastructure.Sessions;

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
    public DbSet<Voucher> Vouchers => Set<Voucher>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<LoyaltyLevel> LoyaltyLevels => Set<LoyaltyLevel>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Wish> Wishes => Set<Wish>();
    public DbSet<SavedAddress> SavedAddresses => Set<SavedAddress>();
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
    public DbSet<OutgoingEmail> OutgoingEmails => Set<OutgoingEmail>();
    public DbSet<EndedSession> EndedSessions => Set<EndedSession>();
    public DbSet<CategoryPath> ShopCategoryClosure => Set<CategoryPath>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration) =>
        configuration.Properties<decimal>().HavePrecision(18, 2);

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Only ShopUserManager writes these two, straight in the database. Identity saves whole accounts, and would put back
        // the count from before the latest wrong guesses.
        builder.Entity<IdentityUser>(user =>
        {
            user.Property(u => u.AccessFailedCount).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
            user.Property(u => u.LockoutEnd).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
        });

        // Finds a text anywhere in a title or description without reading every product.
        builder.HasPostgresExtension("pg_trgm");

        // Restrict where a cascade would silently destroy products, orders or events.
        builder.Entity<Product>(product =>
        {
            product.HasOne(p => p.Brand).WithMany().HasForeignKey(p => p.BrandId).OnDelete(DeleteBehavior.Restrict);
            product.HasOne(p => p.Parent).WithMany(p => p.Children).HasForeignKey(p => p.ParentId)
                .OnDelete(DeleteBehavior.Restrict);
            product.HasOne(p => p.VariantOf).WithMany(p => p.Variants).HasForeignKey(p => p.VariantOfId).OnDelete(DeleteBehavior.Restrict);
            // Two orders at the same moment must not sell the same piece.
            product.Property(p => p.Stock).IsConcurrencyToken();
            product.ToTable(table => table.HasCheckConstraint("CK_Products_Stock", "\"Stock\" >= 0"));
            // The order of every list in the shop. With it the first pages are fast however many products there are.
            product.HasIndex(p => new { p.Order, p.Id }).HasFilter("\"Published\" AND NOT \"Deleted\"");
            // The same for the few that the owner marked, which would otherwise be looked for among all products.
            product.HasIndex(p => new { p.Order, p.Id }, "IX_Products_Featured").HasFilter("\"Featured\" AND \"Published\" AND NOT \"Deleted\"");
            // And for the products of one brand, or a small brand would be looked for among all products.
            product.HasIndex(p => new { p.BrandId, p.Order, p.Id }).HasFilter("\"Published\" AND NOT \"Deleted\"");
            // The list by price, in both directions, and the limits on it.
            product.HasIndex(p => new { p.Price, p.Id }).HasFilter("\"Published\" AND NOT \"Deleted\"");
            // Hidden products are not in the one for brands, but they too keep a brand from being deleted.
            product.HasIndex(p => p.BrandId);
            product.HasIndex(p => p.Title).HasMethod("gin").HasOperators("gin_trgm_ops");
            product.HasIndex(p => p.Description).HasMethod("gin").HasOperators("gin_trgm_ops");
            product.HasMany(p => p.Categories).WithMany().UsingEntity("ProductShopCategories");
            // The first products of a tag. Those of a category are found through the key, which starts with the category.
            product.HasMany(p => p.Tags).WithMany().UsingEntity("ProductTags", link => link.HasIndex("TagsId", "ProductId"));
            product.HasMany(p => p.Media).WithMany().UsingEntity("ProductMedia");
            product.HasMany(p => p.Attributes).WithMany().UsingEntity("ProductAttributes");
        });

        builder.Entity<ShopCategory>(category =>
        {
            category.HasOne(c => c.Parent).WithMany().HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.Restrict);
            category.HasMany(c => c.Features).WithMany(f => f.Categories).UsingEntity("ShopCategoryFeatures");
        });
        builder.Entity<CategoryPath>(path =>
        {
            path.ToTable("ShopCategoryClosure", table =>
            {
                table.HasCheckConstraint("CK_ShopCategoryClosure_Depth", "\"Depth\" >= 0");
                table.HasCheckConstraint("CK_ShopCategoryClosure_Self",
                    "(\"AncestorId\" = \"DescendantId\" AND \"Depth\" = 0) OR (\"AncestorId\" <> \"DescendantId\" AND \"Depth\" > 0)");
            });
            path.HasKey(p => new { p.AncestorId, p.DescendantId });
            path.HasOne<ShopCategory>().WithMany().HasForeignKey(p => p.AncestorId).OnDelete(DeleteBehavior.Cascade);
            path.HasOne<ShopCategory>().WithMany().HasForeignKey(p => p.DescendantId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ShoppingCart>(cart =>
        {
            cart.HasIndex(c => c.SessionId).IsUnique();
            cart.HasIndex(c => c.UserId).IsUnique();
            cart.HasIndex(c => c.LastChangedAt).HasFilter("\"UserId\" IS NOT NULL");
            cart.HasOne<IdentityUser>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
            cart.HasMany(c => c.Items).WithOne().HasForeignKey("ShoppingCartId").IsRequired();
            RowVersion(cart); // counts for the items too, see EfUnitOfWork
        });
        builder.Entity<CartItem>(item =>
        {
            item.ToTable("ShoppingCartItems");
            item.HasIndex("ShoppingCartId", nameof(CartItem.ProductId)).IsUnique();
            item.HasOne<Product>().WithMany().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Order>(order =>
        {
            // The search indexes on name and email are only in the migration OwnerLists: EF cannot describe an index on
            // an expression.
            order.ComplexProperty(o => o.Customer);
            order.HasMany(o => o.Lines).WithOne().HasForeignKey("OrderId").IsRequired();
            order.HasMany(o => o.Offers).WithOne().HasForeignKey("OrderId").IsRequired();
            order.HasOne<Customer>().WithMany().HasForeignKey(o => o.CustomerId).OnDelete(DeleteBehavior.SetNull);
            RowVersion(order); // the owner can send an order while the customer cancels it
        });
        builder.Entity<OrderOffer>(used =>
        {
            used.ToTable("OrderOffers");
            // The order keeps the title and amount when the offer is deleted.
            used.HasOne<Offer>().WithMany().HasForeignKey(o => o.OfferId).OnDelete(DeleteBehavior.SetNull);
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
            offer.HasIndex(o => o.Code).IsUnique();
            // One column: the parts of a rule only mean something together and are never searched for.
            offer.Property(o => o.Rule).HasColumnType("jsonb").HasConversion(
                rule => ToJson(rule), json => JsonSerializer.Deserialize<OfferRule>(json, JsonSerializerOptions.Default)!,
                new ValueComparer<OfferRule>((a, b) => ToJson(a) == ToJson(b), rule => ToJson(rule).GetHashCode(), rule => rule));
            RowVersion(offer);
        });
        builder.Entity<LoyaltyLevel>(level =>
        {
            level.HasIndex(l => l.Title).IsUnique();
            level.HasIndex(l => l.MinSpend).IsUnique(); // or nobody could say which of the two is higher
        });
        builder.Entity<Voucher>(voucher =>
        {
            voucher.HasIndex(v => v.Code).IsUnique();
            voucher.HasIndex(v => new { v.OfferId, v.CustomerId }).IsUnique(); // sending twice gives nobody a second one
            voucher.HasOne<Customer>().WithMany().HasForeignKey(v => v.CustomerId).OnDelete(DeleteBehavior.SetNull);
            voucher.HasOne<Offer>().WithMany().HasForeignKey(v => v.OfferId).OnDelete(DeleteBehavior.Cascade);
            RowVersion(voucher);
        });

        builder.Entity<Customer>(customer =>
        {
            customer.HasIndex(c => c.UserId).IsUnique();
            customer.HasIndex(c => c.ReferralCode).IsUnique();
            customer.HasIndex(c => c.NewsKey).IsUnique();
            customer.HasIndex(c => c.Email).HasMethod("gin").HasOperators("gin_trgm_ops");
            customer.HasOne<IdentityUser>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
            customer.HasOne<Customer>().WithMany().HasForeignKey(c => c.ReferredById).OnDelete(DeleteBehavior.SetNull);
            RowVersion(customer);
        });
        builder.Entity<Review>(review =>
        {
            review.ToTable(table => table.HasCheckConstraint("CK_Reviews_Stars", "\"Stars\" BETWEEN 1 AND 5"));
            review.Property(r => r.Name).HasMaxLength(Review.LongestName);
            review.Property(r => r.Text).HasMaxLength(Review.LongestText);
            review.HasOne(r => r.Product).WithMany().HasForeignKey(r => r.ProductId).OnDelete(DeleteBehavior.Cascade);
            review.HasOne<Customer>().WithMany().HasForeignKey(r => r.CustomerId).OnDelete(DeleteBehavior.Cascade);
            review.HasIndex(r => new { r.CustomerId, r.ProductId }).IsUnique();
            // The page of a product, its average included.
            review.HasIndex(r => new { r.ProductId, r.Id }).HasFilter("\"Status\" = 1").IncludeProperties(r => r.Stars);
            // The owner's list.
            review.HasIndex(r => new { r.Status, r.Id }).IsDescending(false, true);
            RowVersion(review); // the owner approves it while the customer changes it
        });
        builder.Entity<Wish>(wish =>
        {
            wish.HasOne(w => w.Customer).WithMany().HasForeignKey(w => w.CustomerId).OnDelete(DeleteBehavior.Cascade);
            wish.HasOne<Product>().WithMany().HasForeignKey(w => w.ProductId).OnDelete(DeleteBehavior.Cascade);
            wish.HasIndex(w => new { w.CustomerId, w.ProductId }).IsUnique();
        });
        builder.Entity<SavedAddress>(address =>
        {
            address.ComplexProperty(a => a.Details);
            address.HasOne<Customer>().WithMany().HasForeignKey(a => a.CustomerId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<OutgoingEmail>().HasIndex(e => e.NextAttemptAt);
        builder.Entity<EndedSession>().HasIndex(s => s.Until);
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

    /// <summary>
    /// Refuses a change based on outdated values, so that two orders at the same moment cannot both use the last voucher,
    /// point or cent of credit, and no change of a cart overwrites another. PostgreSQL keeps this version of every row itself.
    /// </summary>
    private static void RowVersion<T>(EntityTypeBuilder<T> entity) where T : class =>
        entity.Property<uint>("Version").IsRowVersion();

    private static string ToJson(OfferRule? rule) => JsonSerializer.Serialize(rule, JsonSerializerOptions.Default);

    /// <summary>A date typed by a person ("10:00 at the venue"), stored as is instead of as a UTC instant.</summary>
    private static void WallClock(PropertyBuilder<DateTime> property) => property
        .HasColumnType("timestamp without time zone")
        .HasConversion(v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified), v => v);
}
