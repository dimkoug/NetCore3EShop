namespace ShopProject.Application.Abstractions;

public sealed record EmailMessage(string To, string Subject, string Html);

/// <summary>
/// Emails are stored with the change they belong to and sent afterwards. So an order never waits for the mail server,
/// and no message is lost while that is down.
/// </summary>
public interface IEmailOutbox
{
    /// <summary>Stored by the next <see cref="IUnitOfWork.SaveChangesAsync"/>.</summary>
    void Add(EmailMessage message);
}

/// <summary>The other end of <see cref="IEmailOutbox"/>.</summary>
public interface IEmailDelivery
{
    /// <summary>Sends what is due. An email that cannot be sent is tried again later.</summary>
    Task SendDueAsync(CancellationToken ct);
}
