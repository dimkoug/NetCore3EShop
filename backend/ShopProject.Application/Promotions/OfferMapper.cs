using ShopProject.Application.Common;
using ShopProject.Application.Models;
using ShopProject.Domain.Promotions;

namespace ShopProject.Application.Promotions;

/// <summary>The form is flat, the rule is not. Settings that the chosen options do not use are dropped on saving.</summary>
public sealed class OfferMapper : IEntityMapper<Offer, OfferModel>
{
    public OfferModel ToModel(Offer e) => new()
    {
        Id = e.Id, Title = e.Title, Description = e.Description, StartDate = e.StartDate, EndDate = e.EndDate,
        Published = e.Published, Deleted = e.Deleted, Code = e.Code, MaxUses = e.MaxUses, Summary = OfferText.Describe(e),

        Type = e.Rule.Type, Discount = e.Rule.Discount, Value = e.Rule.Value, Tiers = OfferText.Format(e.Rule.Tiers),
        BuyQuantity = e.Rule.BuyQuantity, GetQuantity = e.Rule.GetQuantity, OncePerOrder = e.Rule.OncePerOrder,
        RequiredProducts = [.. e.Rule.Required.Products], RequiredCategories = [.. e.Rule.Required.Categories],
        RequiredBrands = [.. e.Rule.Required.Brands], RequiredTags = [.. e.Rule.Required.Tags],
        RewardedProducts = [.. e.Rule.Rewarded.Products], RewardedCategories = [.. e.Rule.Rewarded.Categories],
        RewardedBrands = [.. e.Rule.Rewarded.Brands], RewardedTags = [.. e.Rule.Rewarded.Tags],
        MinQuantity = e.Rule.MinQuantity, MinSpend = e.Rule.MinSpend, Delivery = e.Rule.Delivery,
        Audience = e.Rule.Audience, Group = e.Rule.Group, IdleHours = e.Rule.IdleHours,
        Activation = e.Rule.Activation, CustomerIds = [.. e.Rule.CustomerIds], PointsCost = e.Rule.PointsCost,
        Payment = e.Rule.Payment, UsesPerCustomer = e.Rule.UsesPerCustomer
    };

    public Task<Offer> CreateAsync(OfferModel m, CancellationToken ct) => Task.FromResult(new Offer(Details(m)));

    public Task ApplyAsync(OfferModel m, Offer e, CancellationToken ct)
    {
        e.Update(Details(m));
        return Task.CompletedTask;
    }

    private static OfferDetails Details(OfferModel m) => new(
        m.Title, m.Description, m.StartDate, m.EndDate, m.Published, m.Deleted, Rule(m), m.Code, m.MaxUses);

    private static OfferRule Rule(OfferModel m)
    {
        var usesRequired = m.Type is OfferType.Bundle or OfferType.CrossSell or OfferType.Gift;
        var usesRewarded = m.Type is OfferType.ItemDiscount or OfferType.BuyXGetY or OfferType.CrossSell or OfferType.Gift or OfferType.MixAndMatch;
        return new OfferRule
        {
            Type = m.Type,
            Discount = m.Type switch
            {
                OfferType.MixAndMatch => DiscountKind.FixedPrice,
                OfferType.BuyXGetY => DiscountKind.Percentage,
                OfferType.Referral => DiscountKind.Amount,
                _ => m.Discount
            },
            Value = m.Value,
            Tiers = m.Type is OfferType.ItemDiscount or OfferType.Basket ? OfferText.ParseTiers(m.Tiers) : [],
            BuyQuantity = m.Type is OfferType.BuyXGetY or OfferType.MixAndMatch ? m.BuyQuantity : 0,
            GetQuantity = m.Type == OfferType.BuyXGetY ? m.GetQuantity : 0,
            OncePerOrder = m.OncePerOrder,
            Required = !usesRequired ? new OfferScope() : new OfferScope
            {
                Products = m.RequiredProducts, Categories = m.RequiredCategories, Brands = m.RequiredBrands, Tags = m.RequiredTags
            },
            Rewarded = !usesRewarded ? new OfferScope() : new OfferScope
            {
                Products = m.RewardedProducts, Categories = m.RewardedCategories, Brands = m.RewardedBrands, Tags = m.RewardedTags
            },
            MinQuantity = m.MinQuantity, MinSpend = m.MinSpend,
            Delivery = m.Type == OfferType.Delivery ? m.Delivery : null,
            Audience = m.Audience,
            Group = m.Audience == OfferAudience.CustomerGroup ? m.Group : null,
            IdleHours = m.Audience == OfferAudience.AbandonedCart ? m.IdleHours : 0,
            Activation = m.Activation,
            CustomerIds = m.Activation == OfferActivation.AssignedCustomer ? m.CustomerIds : [],
            PointsCost = m.Activation == OfferActivation.Points ? m.PointsCost : 0,
            Payment = m.Activation == OfferActivation.PaymentMethod ? m.Payment : null,
            UsesPerCustomer = m.UsesPerCustomer
        };
    }
}
