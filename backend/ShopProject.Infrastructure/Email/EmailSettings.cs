namespace ShopProject.Infrastructure.Email;

public enum EmailSecurity { StartTls, Tls, None }

/// <summary>Read from the configuration section "Email". Without a host all messages are discarded.</summary>
public sealed record EmailSettings
{
    public string Host { get; init; } = "";
    public int Port { get; init; } = 587;
    public EmailSecurity Security { get; init; } = EmailSecurity.StartTls;
    public string User { get; init; } = "";
    public string Password { get; init; } = "";
    public string From { get; init; } = "";

    /// <summary>
    /// Where the links in emails lead. Never taken from the request: whoever forges its address would get the codes.
    /// </summary>
    public string SiteAddress { get; init; } = "";

    /// <summary>Between two looks for new messages.</summary>
    public TimeSpan Interval { get; init; } = TimeSpan.FromSeconds(5);

    public bool Enabled => Host.Length > 0;

    /// <param name="path">Starts with a slash.</param>
    public string Link(string path) => SiteAddress.TrimEnd('/') + path;

    internal void Check()
    {
        if (Enabled && !(Uri.TryCreate(SiteAddress, UriKind.Absolute, out var site) && site.Scheme is "http" or "https"))
            throw new InvalidOperationException("Set Email:SiteAddress to the address of the shop, for example https://shop.example.");
    }

    internal void CheckDelivery()
    {
        if (!Enabled) return;
        if (From.Length == 0) throw new InvalidOperationException("Set Email:From to the address that emails come from.");
        if (Security == EmailSecurity.None && Password.Length > 0)
            throw new InvalidOperationException("Set Email:Security to StartTls or Tls: the password would be sent unencrypted.");
    }
}
