using ShopProject.Domain.Ordering;

namespace ShopProject.Application.Common;

/// <summary>What differs per shop. Read from the configuration section "Shop".</summary>
public sealed record ShopSettings
{
    public decimal StandardDelivery { get; init; } = 4.90m;
    public decimal ExpressDelivery { get; init; } = 9.90m;

    /// <summary>In which the start and end of offers are meant.</summary>
    public string TimeZone { get; init; } = "Europe/Athens";

    public decimal DeliveryCost(DeliveryMethod method) =>
        method == DeliveryMethod.Express ? ExpressDelivery : StandardDelivery;

    public DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.FindSystemTimeZoneById(TimeZone));

    public DateTime LocalNow(TimeProvider clock) => ToLocal(clock.GetUtcNow().UtcDateTime);

    public DateOnly Today(TimeProvider clock) => DateOnly.FromDateTime(LocalNow(clock));
}
