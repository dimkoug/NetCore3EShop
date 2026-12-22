using ShopProject.Domain.Common;
using ShopProject.Domain.Promotions;

namespace ShopProject.Domain.Tests;

public class OfferTests
{
    private static readonly DateTime Start = new(2026, 1, 1);

    private static OfferDetails Details(DateTime? end = null) =>
        new("Winter sale", "Everything", Start, end ?? Start.AddDays(7), true, false);

    [Fact]
    public void Offer_cannot_end_before_it_starts() =>
        Assert.Throws<DomainException>(() => new Offer(Details(end: Start.AddDays(-1))));

    [Fact]
    public void Setting_a_price_twice_replaces_the_first()
    {
        var offer = new Offer(Details());

        offer.SetPrice(1, 10m);
        offer.SetPrice(1, 8m);

        Assert.Equal(8m, Assert.Single(offer.Lines).Price);
    }

    [Fact]
    public void Offer_price_cannot_be_negative() =>
        Assert.Throws<DomainException>(() => new Offer(Details()).SetPrice(1, -1m));
}
