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

    public static EmailMessage Welcome(string to, string link) => new(to, "Welcome to Asp Core E-shop", $"""
        <p>Thank you for registering. Please confirm that this is your email address:</p>
        <p><a href="{WebUtility.HtmlEncode(link)}">Confirm my email address</a></p>
        <p>The link works for one day. You can get a new one on the page "Sign-in and security" of your account.</p>
        <p>If you did not register in our shop, you can ignore this message.</p>
        """);

    /// <summary>Without a link on purpose: messages like this one are often imitated.</summary>
    public static EmailMessage PasswordChanged(string to) => new(to, "Your password was changed", """
        <p>The password of your account in our shop was just changed.</p>
        <p>If it was not you, choose a new one at once: open our shop and select "Forgot your password?" where you sign in.</p>
        """);

    /// <summary>To the old address. Does not name the new one, which may belong to somebody else.</summary>
    public static EmailMessage EmailChanged(string to) => new(to, "Your email address was changed", """
        <p>Your account in our shop now has another email address. We will send no more messages to this one.</p>
        <p>If it was not you, contact us at once, as you can no longer sign in with this address.</p>
        """);

    public static EmailMessage ResetPassword(string to, string link) => new(to, "Choose a new password", $"""
        <p>With this link you can choose a new password. It works for one day:</p>
        <p><a href="{WebUtility.HtmlEncode(link)}">Choose a new password</a></p>
        <p>If you did not ask for it, you can ignore this message. Your password stays the same.</p>
        """);
}
