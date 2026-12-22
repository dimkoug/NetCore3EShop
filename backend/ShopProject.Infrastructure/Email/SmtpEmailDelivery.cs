using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MimeKit;
using ShopProject.Application.Abstractions;
using ShopProject.Domain.Messaging;
using ShopProject.Infrastructure.Persistence;

namespace ShopProject.Infrastructure.Email;

internal sealed class SmtpEmailDelivery(
    ApplicationDbContext context, EmailSettings settings, TimeProvider clock, ILogger<SmtpEmailDelivery> logger) : IEmailDelivery
{
    public async Task SendDueAsync(CancellationToken ct)
    {
        while (await SendNextAsync(ct)) { }
    }

    /// <returns>Whether to go on: after a failure the mail server gets a pause.</returns>
    private async Task<bool> SendNextAsync(CancellationToken ct)
    {
        // The row stays locked while it is sent, so that several copies of the shop do not send it twice.
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var email = (await context.OutgoingEmails.FromSql($"""
            SELECT * FROM "OutgoingEmails" WHERE "NextAttemptAt" <= {now}
            ORDER BY "NextAttemptAt" LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct)).SingleOrDefault();
        if (email is null) return false;

        var sent = false;
        try
        {
            await SendAsync(email, ct);
            sent = true;
            context.Remove(email);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            if (email.RecordFailure(now))
            {
                logger.LogWarning(e, "Email {EmailId} could not be sent; next attempt at {NextAttempt:u}", email.Id, email.NextAttemptAt);
            }
            else
            {
                logger.LogError(e, "Email {EmailId} ({Subject}) could not be sent and is given up", email.Id, email.Subject);
                context.Remove(email);
            }
        }

        await context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return sent;
    }

    private async Task SendAsync(OutgoingEmail email, CancellationToken ct)
    {
        var message = new MimeMessage { Subject = email.Subject, Body = new TextPart("html") { Text = email.Html } };
        message.From.Add(MailboxAddress.Parse(settings.From));
        message.To.Add(MailboxAddress.Parse(email.To));

        using var smtp = new SmtpClient { Timeout = 30_000 };
        await smtp.ConnectAsync(settings.Host, settings.Port, settings.Security switch
        {
            EmailSecurity.Tls => SecureSocketOptions.SslOnConnect,
            EmailSecurity.None => SecureSocketOptions.None,
            _ => SecureSocketOptions.StartTls
        }, ct);
        if (settings.User.Length > 0) await smtp.AuthenticateAsync(settings.User, settings.Password, ct);
        await smtp.SendAsync(new SendRequest(message), ct);
        await smtp.DisconnectAsync(true, ct);
    }
}
