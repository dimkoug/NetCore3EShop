using ShopProject.Domain.Ordering;

namespace ShopProject.Application.Common;

/// <summary>What differs per shop. Read from the configuration section "Shop".</summary>
public sealed record ShopSettings
{
    public decimal StandardDelivery { get; init; } = 4.90m;
    public decimal ExpressDelivery { get; init; } = 9.90m;

    /// <summary>In which the start and end of offers are meant.</summary>
    public string TimeZone { get; init; } = "Europe/Athens";

    /// <summary>Whether the management area stays closed to owners until they have turned on two-step sign-in.</summary>
    public bool OwnersNeedTwoStep { get; init; } = true;

    /// <summary>Password resets and address confirmations for one email address.</summary>
    public int AccountEmailsPerHour { get; init; } = 3;

    /// <summary>Orders without an account for one email address.</summary>
    public int GuestOrdersPerHour { get; init; } = 10;

    /// <summary>Of each kind of request that is limited, for one internet connection, which many people may share.</summary>
    public int RequestsPerVisitorPerHour { get; init; } = 60;

    public decimal DeliveryCost(DeliveryMethod method) =>
        method == DeliveryMethod.Express ? ExpressDelivery : StandardDelivery;

    public DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.FindSystemTimeZoneById(TimeZone));

    public DateTime LocalNow(TimeProvider clock) => ToLocal(clock.GetUtcNow().UtcDateTime);

    public DateOnly Today(TimeProvider clock) => DateOnly.FromDateTime(LocalNow(clock));
}
