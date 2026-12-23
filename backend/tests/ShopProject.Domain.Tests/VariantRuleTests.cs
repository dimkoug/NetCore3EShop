using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;

namespace ShopProject.Domain.Tests;

public class VariantRuleTests
{
    private static Product New(string title) => new(new ProductDetails(title, null, 1, 10, null, 0, true, false, false));

    [Fact]
    public void A_product_can_be_a_variant_of_another_and_stop_being_one()
    {
        Product main = New("Tee"), red = New("Tee, red");
        red.BecomeVariantOf(main);
        Assert.Same(main, red.VariantOf);
        red.BecomeVariantOf(null);
        Assert.Null(red.VariantOf);
    }

    [Fact]
    public void There_is_one_main_product_and_nothing_below_a_variant()
    {
        Product main = New("Tee"), red = New("Tee, red"), other = New("Shirt");
        red.BecomeVariantOf(main);

        Assert.Throws<DomainException>(() => main.BecomeVariantOf(main));
        Assert.Throws<DomainException>(() => other.BecomeVariantOf(red));
        Assert.Throws<DomainException>(() => main.BecomeVariantOf(other));
    }
}
