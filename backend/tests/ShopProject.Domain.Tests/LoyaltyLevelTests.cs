using ShopProject.Domain.Common;
using ShopProject.Domain.Customers;

namespace ShopProject.Domain.Tests;

public class LoyaltyLevelTests
{
    [Fact]
    public void A_level_is_a_group_that_is_earned()
    {
        var level = new LoyaltyLevel(" Gold ", 500);
        Assert.Equal(("Gold", 500m), (level.Title, level.MinSpend));
    }

    [Theory]
    [InlineData("", 500)]
    [InlineData("Gold, Silver", 500)] // the owner separates groups by commas
    [InlineData("Gold", 0)]
    [InlineData("Gold", -1)]
    public void A_level_that_makes_no_sense_is_refused(string title, int minSpend) =>
        Assert.Throws<DomainException>(() => new LoyaltyLevel(title, minSpend));
}
