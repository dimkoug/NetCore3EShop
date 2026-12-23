using ShopProject.Application.Abstractions;
using ShopProject.Application.Ordering;
using ShopProject.Domain.Promotions;

namespace ShopProject.Application.Customers;

/// <summary>Emails that nobody asked for with an order. Each has a link that ends them.</summary>
public static class NewsEmails
{
    public static EmailMessage LeftCart(
        NewsReader to, IEnumerable<(int Quantity, string Title)> lines, IReadOnlyCollection<Offer> offers, IEmailOutbox outbox) =>
        Message(to, "You left something in your cart", $"""
            <p>These products are still in your cart:</p>
            <ul>{string.Concat(lines.Select(l => $"<li>{l.Quantity} × {OrderEmail.Encode(l.Title)}</li>"))}</ul>
            {Offers("If you order now, you get:", offers)}
            <p><a href="{outbox.Link("/cart")}">Go to your cart</a></p>
            """, outbox);

    public static EmailMessage Birthday(NewsReader to, IReadOnlyCollection<Offer> offers, IEmailOutbox outbox) =>
        Message(to, "Happy birthday", $"""
            <p>We wish you a happy birthday.</p>
            {Offers($"In the {OfferEngine.BirthdayDays} days from your birthday you get:", offers)}
            <p><a href="{outbox.Link("/")}">Go to the shop</a></p>
            """, outbox);

    public static EmailMessage Voucher(NewsReader to, Offer offer, string code, IEmailOutbox outbox) =>
        Message(to, "A voucher for you", $"""
            <p>We have a voucher for you:</p>
            <p><b>{OrderEmail.Encode(offer.Title)}</b><br>{OrderEmail.Encode(offer.Description)}</p>
            <p>Your code is <b>{code}</b>. Enter it in your cart by {offer.EndDate:d MMMM yyyy}. It works for one order.</p>
            <p><a href="{outbox.Link("/")}">Go to the shop</a></p>
            """, outbox);

    private static string Offers(string before, IReadOnlyCollection<Offer> offers) => offers.Count == 0 ? "" :
        $"<p>{before}</p><ul>{string.Concat(offers.Select(o => $"<li><b>{OrderEmail.Encode(o.Title)}</b>: {OrderEmail.Encode(o.Description)}</li>"))}</ul>";

    private static EmailMessage Message(NewsReader to, string subject, string html, IEmailOutbox outbox) => new(to.Email, subject, $"""
        <p>Hello,</p>
        {html}
        <p><small>You get this email because you chose emails about offers.
        <a href="{outbox.Link($"/unsubscribe#key={to.Key}")}">Stop these emails</a></small></p>
        """);
}
