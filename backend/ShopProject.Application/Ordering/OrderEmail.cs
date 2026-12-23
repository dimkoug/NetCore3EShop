using System.Globalization;
using System.Net;
using System.Text;
using ShopProject.Application.Abstractions;
using ShopProject.Application.Promotions;
using ShopProject.Domain.Ordering;
using ShopProject.Domain.Promotions;

namespace ShopProject.Application.Ordering;

/// <summary>What the customer gets after ordering.</summary>
public static class OrderEmail
{
    // The shop has one currency, and the API has no culture of its own.
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("en-IE");

    public static EmailMessage Confirmation(Order order)
    {
        var rows = new StringBuilder();
        foreach (var line in order.Lines) Row($"{line.Quantity} × {line.Title}", line.Price == 0 ? "Free" : Money(line.Subtotal));
        foreach (var offer in order.Offers.Where(o => o.Effect == OfferEffect.Price)) Row(offer.Title, "−" + Money(offer.Amount));
        Row($"Delivery ({OfferText.Deliveries[order.Delivery]})", order.DeliveryCost == 0 ? "Free" : Money(order.DeliveryCost));
        Row("Total", Money(order.Total));
        if (order.CreditUsed > 0)
        {
            Row("Paid with credit", "−" + Money(order.CreditUsed));
            Row("To pay", Money(order.AmountDue));
        }

        var to = order.Customer;
        var address = new[] { $"{to.FirstName} {to.LastName}", to.AddressLine1, to.AddressLine2, $"{to.ZipCode} {to.City}", to.State, to.Country }
            .Where(l => !string.IsNullOrWhiteSpace(l)).Select(Encode);
        return new EmailMessage(to.Email, $"Your order {order.Id}", $"""
            <p>Hello {Encode(to.FirstName)},</p>
            <p>Thank you for your order. Your order number is {order.Id}.</p>
            <table cellpadding="4">{rows}</table>
            <p>Payment: {Encode(OfferText.Payments[order.Payment])}</p>
            <p>We deliver to:<br>{string.Join("<br>", address)}</p>
            """);

        void Row(string text, string amount) =>
            rows.Append($"<tr><td>{Encode(text)}</td><td align=\"right\">{Encode(amount)}</td></tr>");
    }

    /// <summary>What the customer should know after a step of the owner. Null if it is no news to them.</summary>
    public static EmailMessage? After(OrderStep step, Order order)
    {
        var id = order.Id;
        (string Subject, string Text)? news = step switch
        {
            OrderStep.Send => ($"Your order {id} is on its way", "We have sent your order."),
            OrderStep.Cancel => ($"Your order {id} is cancelled",
                "Your order is cancelled and will not be sent. If you have already paid for it, we pay the money back."),
            OrderStep.AcceptReturn => ($"Your return of order {id} is accepted",
                "We accept your return and pay the money back. Points and credit of the order are settled in your account."),
            OrderStep.RefuseReturn => ($"We cannot take back your order {id}",
                "We cannot accept the return of your order. Answer this email if you have questions."),
            _ => null
        };
        return news is not { } n ? null : new EmailMessage(order.Customer.Email, n.Subject, $"""
            <p>Hello {Encode(order.Customer.FirstName)},</p>
            <p>{Encode(n.Text)}</p>
            <p>Your order number is {id}.</p>
            """);
    }

    private static string Money(decimal amount) => amount.ToString("C", Culture);

    /// <summary>Only what HTML needs: WebUtility would also turn € into a number.</summary>
    internal static string Encode(string? text) =>
        (text ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
}
