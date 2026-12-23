using ShopProject.Domain.Catalog;
using ShopProject.Domain.Customers;
using ShopProject.Domain.Content;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;
using ShopProject.Infrastructure.Persistence;

namespace ShopProject.Infrastructure.Seeding;

/// <summary>A small fictional shop. Saved in stages because later parts refer to earlier ones by id.</summary>
internal sealed class DemoData(ApplicationDbContext context, DateTime now)
{
    private readonly Dictionary<string, Brand> _brands = [];
    private readonly Dictionary<string, ShopCategory> _categories = [];
    private readonly Dictionary<string, FeatureAttribute> _attributes = [];
    private readonly Dictionary<string, Tag> _tags = [];
    private readonly Dictionary<string, Product> _products = [];

    public async Task AddAsync(CancellationToken ct)
    {
        AddCatalogueStructure();
        AddContent();
        await context.SaveChangesAsync(ct);

        AddProducts();
        await context.SaveChangesAsync(ct);

        AddRelatedProducts();
        AddOffers();
        AddOrders();
        await context.SaveChangesAsync(ct);
    }

    private void AddCatalogueStructure()
    {
        foreach (var title in new[] { "Aurora", "Northwind", "Helios", "Pelagos", "Kallisto" })
            context.Add(_brands[title] = new Brand { Title = title, Published = true });

        foreach (var title in new[] { "New", "Bestseller", "Eco", "Sale", "Workshop" })
            context.Add(_tags[title] = new Tag { Title = title, Published = true });

        // The shop menu shows three levels.
        Category("Electronics");
        Category("Phones & Tablets", "Electronics");
        Category("Smartphones", "Phones & Tablets");
        Category("Tablets", "Phones & Tablets");
        Category("Computers", "Electronics");
        Category("Laptops", "Computers");
        Category("Accessories", "Computers");
        Category("Fashion");
        Category("Clothing", "Fashion");
        Category("T-Shirts", "Clothing");
        Category("Shoes", "Clothing");
        Category("Home");
        Category("Kitchen", "Home");
        Category("Coffee", "Kitchen");

        Feature("Colour", ["Black", "White", "Blue", "Red"], ["Smartphones", "Tablets", "T-Shirts", "Shoes"]);
        Feature("Storage", ["128 GB", "256 GB", "512 GB", "1 TB"], ["Smartphones", "Tablets", "Laptops"]);
        Feature("Size", ["S", "M", "L", "XL"], ["T-Shirts"]);

        void Category(string title, string? parent = null) => context.Add(_categories[title] = new ShopCategory
        {
            Title = title,
            Parent = parent is null ? null : _categories[parent],
            Order = _categories.Count,
            Published = true
        });

        void Feature(string title, string[] values, string[] categories)
        {
            var feature = new Feature { Title = title, Published = true };
            foreach (var value in values)
                feature.Attributes.Add(_attributes[value] = new FeatureAttribute { Title = value, Published = true });
            feature.Categories.AddRange(categories.Select(c => _categories[c]));
            context.Add(feature);
        }
    }

    private void AddProducts()
    {
        Product("Aurora One", "Aurora", 699m, "Smartphones", "6.1\" phone with an all-day battery.", ["New", "Bestseller"], ["Black", "128 GB"], true);
        Product("Aurora One Pro", "Aurora", 999m, "Smartphones", "The larger Aurora One, with a telephoto camera.", ["New"], ["Blue", "256 GB"], true);
        Product("Helios Lite", "Helios", 249m, "Smartphones", "An affordable phone that covers the basics well.", ["Sale"], ["White", "128 GB"]);
        Product("Aurora Slate 11", "Aurora", 549m, "Tablets", "11\" tablet for reading, drawing and films.", [], ["White", "256 GB"]);
        Product("Helios Slate Mini", "Helios", 329m, "Tablets", "8\" tablet that fits a coat pocket.", ["Sale"], ["Black", "128 GB"]);
        Product("Northwind Book 14", "Northwind", 1199m, "Laptops", "14\" laptop, 1.2 kg, 16 GB of memory.", ["Bestseller"], ["512 GB"], true);
        Product("Northwind Book 16", "Northwind", 1699m, "Laptops", "16\" laptop for heavier work, 32 GB of memory.", ["New"], ["1 TB"]);
        Product("Helios Book Go", "Helios", 499m, "Laptops", "Light everyday laptop for study.", [], ["256 GB"]);
        Product("Northwind USB-C Hub", "Northwind", 49.90m, "Accessories", "HDMI, two USB-A ports and a card reader.", ["Bestseller"], []);
        Product("Northwind Travel Mouse", "Northwind", 34.50m, "Accessories", "Quiet wireless mouse.", [], []);
        Product("Aurora One Case", "Aurora", 19.99m, "Accessories", "Recycled-plastic case for Aurora One.", ["Eco"], []);
        Product("Pelagos Organic Tee", "Pelagos", 24m, "T-Shirts", "Organic cotton, regular fit.", ["Eco", "Bestseller"], ["White", "M"], true);
        Product("Pelagos Striped Tee", "Pelagos", 27m, "T-Shirts", "Navy stripes on organic cotton.", ["Eco"], ["Blue", "L"]);
        Product("Pelagos Logo Tee", "Pelagos", 22m, "T-Shirts", "Printed in Thessaloniki.", ["Sale"], ["Red", "S"]);
        Product("Pelagos Deck Shoe", "Pelagos", 89m, "Shoes", "Leather deck shoe with a grippy sole.", [], ["Blue"]);
        Product("Pelagos Runner", "Pelagos", 109m, "Shoes", "Cushioned road-running shoe.", ["New"], ["Black"]);
        Product("Kallisto Moka Pot", "Kallisto", 32m, "Coffee", "Six-cup aluminium moka pot.", ["Bestseller"], []);
        Product("Kallisto Burr Grinder", "Kallisto", 129m, "Coffee", "Conical burrs with 30 settings.", ["New"], [], true);
        Product("Kallisto Briki", "Kallisto", 18.50m, "Coffee", "Hammered copper briki for Greek coffee.", ["Eco"], []);

        void Product(string title, string brand, decimal price, string category, string description,
            string[] tags, string[] attributes, bool featured = false)
        {
            var product = new Product(new ProductDetails(
                title, description, _brands[brand].Id, price, null, _products.Count, true, false, featured));
            product.SetHero($"/images/demo/{title.ToLowerInvariant().Replace(' ', '-')}.svg");
            product.ReplaceCategories([_categories[category]]);
            product.ReplaceTags(tags.Select(t => _tags[t]));
            foreach (var attribute in attributes) product.AddAttribute(_attributes[attribute]);
            context.Add(_products[title] = product);
        }
    }

    private void AddRelatedProducts()
    {
        MakeRelated("Aurora One Case", "Aurora One");
        MakeRelated("Northwind USB-C Hub", "Northwind Book 14");
        MakeRelated("Northwind Travel Mouse", "Northwind Book 14");

        void MakeRelated(string title, string parent)
        {
            var p = _products[title];
            p.Update(new ProductDetails(p.Title, p.Description, p.BrandId, p.Price, _products[parent].Id, p.Order,
                p.Published, p.Deleted, p.Featured));
        }
    }

    private void AddOffers()
    {
        context.Add(new LoyaltyLevel("VIP", 10_000));
        var weeks = new Offer(new OfferDetails("Tech weeks", "Lower prices on selected electronics.",
            now.Date.AddDays(-7), now.Date.AddDays(21), true, false));
        weeks.SetPrice(_products["Helios Lite"].Id, 219m);
        weeks.SetPrice(_products["Helios Slate Mini"].Id, 289m);
        context.Add(weeks);

        var coffee = new Offer(new OfferDetails("Coffee month", "Everything for a better cup at home.",
            now.Date.AddMonths(1), now.Date.AddMonths(2), false, false));
        coffee.SetPrice(_products["Kallisto Moka Pot"].Id, 26m);
        context.Add(coffee);

        // The banner of the shop promises it.
        context.Add(new Offer(new OfferDetails("Free delivery over €50", "Standard delivery is free from €50.",
            now.Date.AddDays(-7), now.Date.AddYears(1), true, false,
            new OfferRule { Type = OfferType.Delivery, Value = 100, MinSpend = 50, Delivery = DeliveryMethod.Standard })));
        context.Add(new Offer(new OfferDetails("Welcome", "10% off your first order.",
            now.Date.AddDays(-7), now.Date.AddYears(1), true, false,
            new OfferRule { Type = OfferType.Basket, Value = 10, Audience = OfferAudience.FirstOrder, Activation = OfferActivation.CouponCode },
            "WELCOME10")));
    }

    private void AddOrders()
    {
        Order("Eleni", "Demou", "Athens", "10558", 12, "Aurora One", "Aurora One Case");
        Order("Nikos", "Paradeigmas", "Thessaloniki", "54624", 5, "Pelagos Organic Tee", "Pelagos Organic Tee", "Pelagos Runner");
        Order("Maria", "Testaki", "Patras", "26221", 1, "Kallisto Moka Pot", "Kallisto Burr Grinder");

        void Order(string firstName, string lastName, string city, string zip, int daysAgo, params string[] titles)
        {
            var cart = new ShoppingCart("demo");
            foreach (var title in titles) cart.Add(_products[title].Id);
            var customer = new CustomerDetails(firstName, lastName, "1 Example Street", null, zip, city,
                $"{firstName.ToLowerInvariant()}@example.com", null, "2100000000", "Greece");
            context.Add(Domain.Ordering.Order.Place(customer, cart, _products.Values, now.AddDays(-daysAgo)));
        }
    }

    private void AddContent()
    {
        var news = new BlogCategory { Title = "News", Published = true };
        var guides = new BlogCategory { Title = "Guides", Order = 1, Published = true };
        var coffee = new BlogCategory { Title = "Coffee guides", Order = 2, Parent = guides, Published = true };
        context.AddRange(news, guides, coffee);

        Post("We have moved to a new shop", "Same products, faster pages.", news, "New");
        Post("How to choose a laptop", "Weight, battery and memory, in that order for most people.", guides, "Bestseller");
        Post("Greek coffee in five minutes", "Cold water, fine grind, low heat and patience.", coffee, "Eco");

        var store = new EventLocation { Title = "Athens store", Published = true };
        var online = new EventLocation { Title = "Online", Published = true };
        Event("Coffee tasting", "Three origins, one evening.", store, 14, 2);
        Event("Set up your new phone", "Bring your old phone and questions.", online, 21, 1);

        context.Add(new PressRelease { Title = "Pelagos switches to organic cotton", Description = "All Pelagos T-shirts now use certified organic cotton.", Published = true });
        context.Add(new PressRelease { Title = "Athens store opens on Sundays", Description = "Opening hours are extended until the end of the season.", Published = true });

        context.Add(new Appointment { Title = "Laptop advice", Description = "30 minutes with a specialist.", StartDate = now.Date.AddDays(3).AddHours(10), Published = true });
        context.Add(new Appointment { Title = "Shoe fitting", Description = "Find the right running shoe.", StartDate = now.Date.AddDays(4).AddHours(17), Published = true });

        context.Add(new Banner { Location = LocationType.TOP, Url = "/", Code = "Free delivery for orders over €50", Published = true });
        context.Add(new Banner { Location = LocationType.RIGHT, Order = 1, Url = "/", Code = "Tech weeks are here", Published = true });

        void Post(string title, string description, BlogCategory category, string tag)
        {
            var post = new BlogPost { Title = title, Description = description, Published = true };
            post.Categories.Add(category);
            post.Tags.Add(_tags[tag]);
            context.Add(post);
        }

        void Event(string title, string description, EventLocation location, int inDays, int hours)
        {
            var start = now.Date.AddDays(inDays).AddHours(18);
            var item = new Event
            {
                Title = title, Description = description, EventLocation = location,
                StartDate = start, EndDate = start.AddHours(hours), Published = true
            };
            item.Tags.Add(_tags["Workshop"]);
            context.Add(item);
        }
    }
}
