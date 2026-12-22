using System.Net;
using ShopProject.Application.Abstractions;

namespace ShopProject.Application.Customers;

/// <summary>The emails about an account, the same for both shops.</summary>
public static class AccountEmails
{
    public static EmailMessage Confirm(string to, string link) => new(to, "Confirm your email address", $"""
        <p>Please confirm that this is your email address:</p>
        <p><a href="{WebUtility.HtmlEncode(link)}">Confirm my email address</a></p>
        <p>If you did not enter your address in our shop, you can ignore this message.</p>
        """);

    public static EmailMessage ResetPassword(string to, string link) => new(to, "Choose a new password", $"""
        <p>With this link you can choose a new password. It works for one day:</p>
        <p><a href="{WebUtility.HtmlEncode(link)}">Choose a new password</a></p>
        <p>If you did not ask for it, you can ignore this message. Your password stays the same.</p>
        """);
}
