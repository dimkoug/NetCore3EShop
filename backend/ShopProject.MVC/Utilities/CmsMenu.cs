namespace ShopProject.MVC.Utilities;

/// <param name="CanAdd">False if the shop adds these itself.</param>
public sealed record CmsMenuItem(string Controller, string Title, string Singular, bool CanAdd = true);

public sealed record CmsMenuGroup(string Title, CmsMenuItem[] Items);

/// <summary>The sections of the admin area, for its menu and start page.</summary>
public static class CmsMenu
{
    public static readonly CmsMenuGroup[] Groups =
    [
        new("Sales",
        [
            new("Orders", "Orders", "order"),
            new("Offers", "Offers", "offer"),
            new("Customers", "Customers", "customer", CanAdd: false)
        ]),
        new("Catalogue",
        [
            new("Products", "Products", "product"),
            new("ShopCategories", "Shop categories", "shop category"),
            new("Brands", "Brands", "brand"),
            new("Features", "Product features", "product feature"),
            new("FeatureAttributes", "Feature values", "feature value"),
            new("Tags", "Tags", "tag")
        ]),
        new("Content",
        [
            new("BlogPosts", "Blog posts", "blog post"),
            new("BlogCategories", "Blog categories", "blog category"),
            new("Events", "Events", "event"),
            new("EventLocations", "Event locations", "event location"),
            new("Appointments", "Appointments", "appointment"),
            new("PressReleases", "Press releases", "press release"),
            new("Banners", "Banners", "banner"),
            new("Media", "Media", "media file")
        ])
    ];

    public static CmsMenuItem Find(string controller) => Groups.SelectMany(g => g.Items)
        .FirstOrDefault(i => i.Controller.Equals(controller, StringComparison.OrdinalIgnoreCase));
}
