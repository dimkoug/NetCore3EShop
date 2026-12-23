using ShopProject.Domain.Catalog;
using ShopProject.Domain.Common;

namespace ShopProject.Domain.Tests;

public class ReviewRuleTests
{
    private static readonly DateTime Day = new(2026, 12, 23, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(0), InlineData(6)]
    public void Stars_go_from_one_to_five(int stars) =>
        Assert.Throws<DomainException>(() => new Review(1, 1, stars, "Ada", null, Day));

    [Fact]
    public void A_name_is_needed_and_a_text_is_not()
    {
        Assert.Throws<DomainException>(() => new Review(1, 1, 5, " ", null, Day));
        Assert.Null(new Review(1, 1, 5, "Ada", "  ", Day).Text);
    }

    [Fact]
    public void A_change_needs_a_new_decision_but_saving_the_same_does_not()
    {
        var review = new Review(1, 1, 5, "Ada", "Good", Day);
        review.Decide(ReviewStatus.Approved);

        review.Change(5, " Ada ", "Good ", Day.AddDays(1));
        Assert.Equal((ReviewStatus.Approved, Day), (review.Status, review.WrittenAt));

        review.Change(1, "Ada", "Broke", Day.AddDays(1));
        Assert.Equal((ReviewStatus.Waiting, Day.AddDays(1)), (review.Status, review.WrittenAt));
    }
}
