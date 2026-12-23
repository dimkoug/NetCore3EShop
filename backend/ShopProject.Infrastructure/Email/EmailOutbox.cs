using ShopProject.Application.Abstractions;
using ShopProject.Domain.Messaging;
using ShopProject.Infrastructure.Persistence;

namespace ShopProject.Infrastructure.Email;

internal sealed class EmailOutbox(ApplicationDbContext context, EmailSettings settings, TimeProvider clock) : IEmailOutbox
{
    public bool IsOn => settings.Enabled;

    public string Link(string path) => settings.Link(path);

    public void Add(EmailMessage message)
    {
        // Without a mail server nothing would ever take them out again.
        if (settings.Enabled)
            context.Add(new OutgoingEmail(message.To, message.Subject, message.Html, clock.GetUtcNow().UtcDateTime));
    }
}
