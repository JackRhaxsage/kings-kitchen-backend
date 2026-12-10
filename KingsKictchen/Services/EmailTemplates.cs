using System.Net;
using KingsKitchen.Api.Models;

namespace KingsKitchen.Api.Services;

public static class EmailTemplates
{
    private static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

    public static (string Text, string Html) PasswordReset(string fullName, string resetUrl)
    {
        var name = string.IsNullOrWhiteSpace(fullName) ? "there" : fullName.Trim();

        var text =
            $"Hi {name},\n\n" +
            $"Use this link within 1 hour to choose a new password for your King's Kitchen account:\n" +
            $"{resetUrl}\n\n" +
            "If you didn't ask for this, you can safely ignore this email.";

        var bodyHtml =
            $"<p style=\"margin:0 0 16px;\">Hi {E(name)},</p>" +
            "<p style=\"margin:0 0 20px;\">We received a request to reset your King's Kitchen password. " +
            "Click the button below within <strong>1 hour</strong> to choose a new password:</p>" +
            $"<p style=\"margin:24px 0;\"><a href=\"{E(resetUrl)}\" " +
            "style=\"display:inline-block;background:#111827;color:#ffffff;text-decoration:none;" +
            "padding:12px 24px;font-family:monospace;font-size:12px;letter-spacing:0.12em;text-transform:uppercase;\">" +
            "Reset Password</a></p>" +
            $"<p style=\"margin:0 0 12px;font-size:12px;color:#6b7280;\">Or copy and paste this link into your browser:<br/>" +
            $"<a href=\"{E(resetUrl)}\" style=\"color:#2D4B73;word-break:break-all;\">{E(resetUrl)}</a></p>" +
            "<p style=\"margin:16px 0 0;font-size:12px;color:#6b7280;\">If you didn't request this, you can safely ignore this email.</p>";

        return (text, Wrap("Password Reset", bodyHtml));
    }

    public static (string Text, string Html) OrderUpdate(
        Order order,
        string headline,
        string message,
        string? note,
        string storefrontUrl)
    {
        var baseUrl = storefrontUrl.TrimEnd('/');
        var orderUrl = $"{baseUrl}/orders/{order.Id}";
        var name = string.IsNullOrWhiteSpace(order.CustomerName) ? "Customer" : order.CustomerName.Trim();
        var cleanNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();

        var fulfillmentLabel = order.FulfillmentType == FulfillmentTypes.Pickup
            ? $"Pickup — {order.PickupLocation ?? "Arranged point"}"
            : $"Accra Delivery — {order.DeliveryAddress ?? "On file"}";

        var text =
            $"Hi {name},\n\n" +
            $"Order #{order.OrderNumber}: {headline}\n" +
            $"{message}\n" +
            (cleanNote is not null ? $"\nNote from our team: {cleanNote}\n" : string.Empty) +
            $"\nOrder status: {FormatStatus(order.OrderStatus)}\n" +
            $"Payment status: {FormatStatus(order.PaymentStatus)}\n" +
            $"Delivery status: {FormatStatus(order.DeliveryStatus)}\n" +
            $"Fulfilment: {fulfillmentLabel}\n" +
            $"Total: GHS {order.Total:N2}\n\n" +
            $"View live tracking & messages: {orderUrl}\n\n" +
            "— King's Kitchen";

        var noteHtml = cleanNote is null
            ? string.Empty
            : $"<div style=\"margin:16px 0;padding:12px 14px;border-left:3px solid #2D4B73;background:#f8fafc;\">" +
              $"<div style=\"font-family:monospace;font-size:10px;letter-spacing:0.15em;text-transform:uppercase;color:#64748b;margin-bottom:4px;\">Note from our team</div>" +
              $"<div style=\"font-size:14px;color:#111827;\">{E(cleanNote)}</div>" +
              "</div>";

        var bodyHtml =
            $"<p style=\"margin:0 0 12px;\">Hi {E(name)},</p>" +
            $"<p style=\"margin:0 0 6px;font-family:monospace;font-size:11px;letter-spacing:0.15em;text-transform:uppercase;color:#2D4B73;\">Order #{E(order.OrderNumber)}</p>" +
            $"<h2 style=\"margin:0 0 12px;font-size:20px;font-weight:600;color:#111827;\">{E(headline)}</h2>" +
            $"<p style=\"margin:0 0 16px;color:#374151;\">{E(message)}</p>" +
            noteHtml +
            "<table style=\"width:100%;border-collapse:collapse;margin:20px 0;font-size:13px;border:1px solid #e5e7eb;\">" +
            Row("Order Status", FormatStatus(order.OrderStatus)) +
            Row("Payment", FormatStatus(order.PaymentStatus)) +
            Row("Delivery Stage", FormatStatus(order.DeliveryStatus)) +
            Row("Fulfilment", fulfillmentLabel) +
            Row("Order Total", $"GHS {order.Total:N2}") +
            "</table>" +
            $"<p style=\"margin:24px 0 0;\"><a href=\"{E(orderUrl)}\" " +
            "style=\"display:inline-block;background:#111827;color:#ffffff;text-decoration:none;" +
            "padding:12px 24px;font-family:monospace;font-size:12px;letter-spacing:0.12em;text-transform:uppercase;\">" +
            "View Order &amp; Tracking</a></p>";

        return (text, Wrap($"Order #{order.OrderNumber}", bodyHtml));
    }

    public static string FormatStatus(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "Pending";
        var parts = value.Split('_', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', parts.Select(p => char.ToUpperInvariant(p[0]) + p[1..]));
    }

    private static string Row(string label, string value) =>
        $"<tr><td style=\"padding:8px 12px;border-bottom:1px solid #e5e7eb;color:#6b7280;width:38%;\">{E(label)}</td>" +
        $"<td style=\"padding:8px 12px;border-bottom:1px solid #e5e7eb;color:#111827;font-weight:500;\">{E(value)}</td></tr>";

    private static string Wrap(string kicker, string contentHtml) =>
        "<!DOCTYPE html><html><body style=\"margin:0;padding:24px;background:#f4f4f5;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,sans-serif;color:#111827;line-height:1.55;\">" +
        "<div style=\"max-width:560px;margin:0 auto;background:#ffffff;border:1px solid #e5e7eb;\">" +
        "<div style=\"padding:20px 24px;border-bottom:1px solid #e5e7eb;display:flex;justify-content:space-between;align-items:center;\">" +
        "<span style=\"font-size:16px;font-weight:700;letter-spacing:0.1em;\">KING'S KITCHEN</span>" +
        $"<span style=\"font-family:monospace;font-size:10px;letter-spacing:0.15em;text-transform:uppercase;color:#6b7280;\">{E(kicker)}</span>" +
        "</div>" +
        $"<div style=\"padding:24px;\">{contentHtml}</div>" +
        "<div style=\"padding:16px 24px;border-top:1px solid #e5e7eb;font-size:11px;color:#6b7280;\">" +
        "King's Kitchen · Professional Kitchen Equipment — Accra, Ghana" +
        "</div></div></body></html>";
}
