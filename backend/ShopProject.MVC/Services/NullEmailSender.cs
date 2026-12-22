using Microsoft.AspNetCore.Identity.UI.Services;

namespace ShopProject.MVC.Services;

/// <summary>Placeholder until a mail provider is configured: messages are discarded.</summary>
public class NullEmailSender : IEmailSender
{
    public Task SendEmailAsync(string email, string subject, string htmlMessage) => Task.CompletedTask;
}
