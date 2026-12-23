using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using ShopProject.Application.Common;
using ShopProject.Domain.Customers;

namespace ShopProject.Application.Customers;

public class LoyaltyLevelModel : IModel
{
    public int Id { get; set; }
    [Required] public string Title { get; set; } = "";
    [DisplayName("Spent within a year")] public decimal MinSpend { get; set; }
}

public sealed class LoyaltyLevelMapper : IEntityMapper<LoyaltyLevel, LoyaltyLevelModel>
{
    public LoyaltyLevelModel ToModel(LoyaltyLevel e) => new() { Id = e.Id, Title = e.Title, MinSpend = e.MinSpend };

    public Task<LoyaltyLevel> CreateAsync(LoyaltyLevelModel m, CancellationToken ct) => Task.FromResult(new LoyaltyLevel(m.Title, m.MinSpend));

    public Task ApplyAsync(LoyaltyLevelModel m, LoyaltyLevel e, CancellationToken ct)
    {
        e.Update(m.Title, m.MinSpend);
        return Task.CompletedTask;
    }
}
