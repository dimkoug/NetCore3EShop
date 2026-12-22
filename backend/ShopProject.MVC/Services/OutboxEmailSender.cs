using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ShopProject.Application.Abstractions;
using ShopProject.Infrastructure.Email;

namespace ShopProject.MVC.Services;

/// <summary>The account pages of ASP.NET Identity send through the same outbox as everything else.</summary>
public sealed class OutboxEmailSender(IEmailOutbox outbox, IUnitOfWork unitOfWork) : IEmailSender
{
    public Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        outbox.Add(new EmailMessage(email, subject, htmlMessage));
        return unitOfWork.SaveChangesAsync();
    }
}

public static class EmailExtensions
{
    public static Task SendAsync(this IEmailSender sender, EmailMessage message) =>
        sender.SendEmailAsync(message.To, message.Subject, message.Html);

    /// <summary>A link to an account page, with the address from the settings.</summary>
    public static string EmailLink(this PageModel page, string name, object values) =>
        page.HttpContext.RequestServices.GetRequiredService<EmailSettings>().Link(page.Url.Page(name, values));
}
