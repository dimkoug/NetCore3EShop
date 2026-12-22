using ShopProject.Domain.Common;

namespace ShopProject.Domain.Messaging;

/// <summary>An email that still has to be sent. It is removed afterwards, because it holds personal details.</summary>
public class OutgoingEmail : Entity
{
    /// <summary>Together more than a day, so that a mail server can be down overnight without losing messages.</summary>
    private static readonly TimeSpan[] Waits =
    [
        TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30),
        TimeSpan.FromHours(2), TimeSpan.FromHours(6), TimeSpan.FromHours(18)
    ];

    private OutgoingEmail() { }

    public OutgoingEmail(string to, string subject, string html, DateTime now)
    {
        To = Guard.Required(to, "Email");
        Subject = subject;
        Html = html;
        NextAttemptAt = now;
    }

    public string To { get; private set; } = "";
    public string Subject { get; private set; } = "";
    public string Html { get; private set; } = "";

    /// <summary>How often sending has failed.</summary>
    public int Attempts { get; private set; }

    /// <summary>UTC.</summary>
    public DateTime NextAttemptAt { get; private set; }

    /// <returns>False when it is time to give up.</returns>
    public bool RecordFailure(DateTime now)
    {
        if (Attempts == Waits.Length) return false;
        NextAttemptAt = now + Waits[Attempts++];
        return true;
    }
}
