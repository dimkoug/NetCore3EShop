using System.Net;
using System.Net.Sockets;
using ShopProject.Domain.Common;

namespace ShopProject.Application.Common;

/// <summary>Somebody asked for the same thing too often. The message is safe to show to the user.</summary>
public sealed class TooManyRequestsException(string message) : DomainException(message);

/// <summary>
/// Stops visitors from flooding a mailbox, or the shop, with requests that send emails. Counts in memory, so every running
/// app counts for itself and starts again after a restart.
/// </summary>
public sealed class RequestLimits(ShopSettings settings, TimeProvider clock)
{
    private static readonly TimeSpan Window = TimeSpan.FromHours(1);
    private readonly Dictionary<string, (DateTimeOffset Start, int Count)> _counts = [];
    private DateTimeOffset _lastCleanup;

    /// <summary>
    /// For password resets and address confirmations. Pages where anyone can enter an address must not show the answer,
    /// because it would tell whether the address has an account.
    /// </summary>
    public bool AllowAccountEmail(string email, IPAddress? visitor) =>
        Take("account-visitor", visitor) && Take("account", Normalize(email), settings.AccountEmailsPerHour);

    /// <exception cref="TooManyRequestsException"/>
    public void CheckGuestOrder(string email, IPAddress? visitor)
    {
        if (!Take("order-visitor", visitor) || !Take("order", Normalize(email), settings.GuestOrdersPerHour))
            throw new TooManyRequestsException("There were too many orders without an account. Try again in an hour, or sign in.");
    }

    /// <exception cref="TooManyRequestsException"/>
    public void CheckRegistration(IPAddress? visitor)
    {
        if (!Take("register", visitor))
            throw new TooManyRequestsException("There were too many new accounts from your connection. Try again in an hour.");
    }

    /// <summary>
    /// To be called before a password is checked, with <see cref="SignedIn"/> after it was right, so that only failures count.
    /// One account is protected by its lockout; this is against trying one password with many accounts.
    /// </summary>
    /// <exception cref="TooManyRequestsException"/>
    public void CheckSignIn(IPAddress? visitor)
    {
        if (!Take("sign-in", visitor))
            throw new TooManyRequestsException("There were too many failed sign-ins from your connection. Try again in an hour.");
    }

    public void SignedIn(IPAddress? visitor)
    {
        if (NetworkOf(visitor) is not { } network) return;
        var key = $"sign-in:{network}";
        lock (_counts)
            if (_counts.TryGetValue(key, out var entry) && entry.Count > 0) _counts[key] = (entry.Start, entry.Count - 1);
    }

    private bool Take(string kind, IPAddress? visitor) =>
        NetworkOf(visitor) is not { } network || Take(kind, network, settings.RequestsPerVisitorPerHour);

    private bool Take(string kind, string who, int limit)
    {
        var now = clock.GetUtcNow();
        var key = $"{kind}:{who}";
        lock (_counts)
        {
            if (now - _lastCleanup >= Window)
            {
                foreach (var (old, (start, _)) in _counts)
                    if (now - start >= Window) _counts.Remove(old);
                _lastCleanup = now;
            }

            if (!_counts.TryGetValue(key, out var entry) || now - entry.Start >= Window) entry = (now, 0);
            if (entry.Count >= limit) return false;
            _counts[key] = (entry.Start, entry.Count + 1);
            return true;
        }
    }

    private static string Normalize(string? email) => (email ?? "").Trim().ToUpperInvariant();

    /// <summary>
    /// What identifies a visitor: an IPv4 address or an IPv6 network, as one connection has a whole network of those.
    /// Null for internal addresses: behind a proxy that hides its visitors, everyone would share one.
    /// </summary>
    private static string? NetworkOf(IPAddress? address)
    {
        if (address is null) return null;
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        var bytes = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
            return IPAddress.IsLoopback(address) || address.IsIPv6UniqueLocal || address.IsIPv6LinkLocal
                ? null : Convert.ToHexString(bytes, 0, 8);
        var isInternal = bytes[0] is 10 or 127 || bytes[0] == 172 && bytes[1] is >= 16 and < 32 || bytes[0] == 192 && bytes[1] == 168;
        return isInternal ? null : address.ToString();
    }
}
