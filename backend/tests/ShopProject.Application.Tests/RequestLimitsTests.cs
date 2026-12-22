using System.Net;
using ShopProject.Application.Common;

namespace ShopProject.Application.Tests;

public class RequestLimitsTests
{
    private static readonly IPAddress Visitor = IPAddress.Parse("203.0.113.7");
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));
    private readonly RequestLimits _limits;

    public RequestLimitsTests() => _limits = new RequestLimits(
        new ShopSettings { AccountEmailsPerHour = 2, GuestOrdersPerHour = 3, RequestsPerVisitorPerHour = 5 }, _clock);

    [Fact]
    public void One_address_gets_only_so_many_account_emails_an_hour()
    {
        Assert.True(_limits.AllowAccountEmail("ada@example.com", null));
        Assert.True(_limits.AllowAccountEmail(" ADA@example.com", null));
        Assert.False(_limits.AllowAccountEmail("ada@example.com", null));
        Assert.True(_limits.AllowAccountEmail("bob@example.com", null));

        _clock.Now = _clock.Now.AddHours(1);
        Assert.True(_limits.AllowAccountEmail("ada@example.com", null));
    }

    [Fact]
    public void Guest_orders_are_counted_apart_from_account_emails()
    {
        for (var i = 0; i < 3; i++) _limits.CheckGuestOrder("ada@example.com", null);

        Assert.Throws<TooManyRequestsException>(() => _limits.CheckGuestOrder("ada@example.com", null));
        Assert.True(_limits.AllowAccountEmail("ada@example.com", null));
    }

    [Fact]
    public void One_visitor_cannot_get_around_it_with_many_addresses()
    {
        for (var i = 0; i < 5; i++) Assert.True(_limits.AllowAccountEmail($"{i}@example.com", Visitor));

        Assert.False(_limits.AllowAccountEmail("next@example.com", Visitor));
        Assert.False(_limits.AllowAccountEmail("next@example.com", Visitor.MapToIPv6()));
        Assert.True(_limits.AllowAccountEmail("next@example.com", IPAddress.Parse("203.0.113.8")));
    }

    [Fact]
    public void Registrations_are_limited_per_visitor()
    {
        for (var i = 0; i < 5; i++) _limits.CheckRegistration(Visitor);

        Assert.Throws<TooManyRequestsException>(() => _limits.CheckRegistration(Visitor));
    }

    /// <summary>One connection has all addresses that share the first half.</summary>
    [Fact]
    public void An_IPv6_network_counts_as_one_visitor()
    {
        for (var i = 1; i <= 5; i++) _limits.CheckRegistration(IPAddress.Parse($"2001:db8:1:2::{i}"));

        Assert.Throws<TooManyRequestsException>(() => _limits.CheckRegistration(IPAddress.Parse("2001:db8:1:2:ffff::1")));
        _limits.CheckRegistration(IPAddress.Parse("2001:db8:1:3::1"));
    }

    /// <summary>Behind a proxy that does not pass the visitor on, everyone has the address of that proxy.</summary>
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("10.1.2.3")]
    [InlineData("172.18.0.1")]
    [InlineData("::ffff:172.18.0.1")]
    [InlineData("192.168.1.5")]
    [InlineData("fd00::1")]
    public void Internal_addresses_are_not_limited(string address)
    {
        for (var i = 0; i < 20; i++) _limits.CheckRegistration(IPAddress.Parse(address));
    }
}
