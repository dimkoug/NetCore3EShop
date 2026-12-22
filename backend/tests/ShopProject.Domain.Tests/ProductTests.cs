using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;

namespace ShopProject.Domain.Tests;

public class ProductTests
{
    private static ProductDetails Details(string title = "Phone", decimal price = 10m, int brandId = 1, int? parentId = null) =>
        new(title, null, brandId, price, parentId, 0, true, false, false);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Title_is_required(string title) =>
        Assert.Throws<DomainException>(() => new Product(Details(title: title)));

    [Fact]
    public void Price_cannot_be_negative() =>
        Assert.Throws<DomainException>(() => new Product(Details(price: -0.01m)));

    [Fact]
    public void Price_is_rounded_to_cents() =>
        Assert.Equal(10.13m, new Product(Details(price: 10.125m)).Price);

    [Fact]
    public void Brand_is_required() =>
        Assert.Throws<DomainException>(() => new Product(Details(brandId: 0)));

    [Fact]
    public void Failed_update_leaves_the_product_unchanged()
    {
        var product = new Product(Details());

        Assert.Throws<DomainException>(() => product.Update(Details(title: "Renamed", price: -1)));

        Assert.Equal("Phone", product.Title);
    }

    [Fact]
    public void Product_cannot_be_its_own_parent()
    {
        var product = new Product(Details()).WithId(5);

        Assert.Throws<DomainException>(() => product.Update(Details(parentId: 5)));
    }

    [Fact]
    public void Needs_at_least_one_category() =>
        Assert.Throws<DomainException>(() => new Product(Details()).ReplaceCategories([]));

    [Fact]
    public void Replacing_categories_drops_the_previous_ones()
    {
        var product = new Product(Details());
        product.ReplaceCategories([new ShopCategory { Title = "Old" }]);

        product.ReplaceCategories([new ShopCategory { Title = "New" }]);

        Assert.Equal("New", Assert.Single(product.Categories).Title);
    }

    [Fact]
    public void Adding_the_same_attribute_twice_keeps_one()
    {
        var product = new Product(Details());
        var red = new FeatureAttribute { Title = "Red" }.WithId(3);

        product.AddAttribute(red);
        product.AddAttribute(red);

        Assert.Single(product.Attributes);
    }

    [Fact]
    public void Attribute_can_be_removed()
    {
        var product = new Product(Details());
        product.AddAttribute(new FeatureAttribute { Title = "Red" }.WithId(3));

        product.RemoveAttribute(3);

        Assert.Empty(product.Attributes);
    }
}
