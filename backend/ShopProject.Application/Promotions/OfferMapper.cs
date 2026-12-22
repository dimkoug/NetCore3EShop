using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Domain.Promotions;

namespace ShopProject.Application.Promotions;

public sealed class OfferMapper : IEntityMapper<Offer, OfferModel>
{
    public OfferModel ToModel(Offer e) => new()
    {
        Id = e.Id, Title = e.Title, Description = e.Description, StartDate = e.StartDate, EndDate = e.EndDate,
        Published = e.Published, Deleted = e.Deleted
    };

    public Task<Offer> CreateAsync(OfferModel m, CancellationToken ct) => Task.FromResult(new Offer(Details(m)));

    public Task ApplyAsync(OfferModel m, Offer e, CancellationToken ct)
    {
        e.Update(Details(m));
        return Task.CompletedTask;
    }

    private static OfferDetails Details(OfferModel m) =>
        new(m.Title, m.Description, m.StartDate, m.EndDate, m.Published, m.Deleted);
}
