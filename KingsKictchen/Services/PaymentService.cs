using System.Text.Json;
using KingsKitchen.Api.Data;
using KingsKitchen.Api.DTOs;
using KingsKitchen.Api.DTOs.Payments;
using KingsKitchen.Api.Middleware;
using KingsKitchen.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace KingsKitchen.Api.Services;

public class PaymentService(
    AppDbContext db,
    IPaystackService paystack,
    INotificationService notifier,
    IConfiguration config,
    ILogger<PaymentService> log,
    IAuditService audit,
    IEmailSender email) : IPaymentService
{
    private const string CurrencyCode = "GHS";

    private static AppException NotFound() => new("ORDER_NOT_FOUND", "We couldn't find that order.", 404);

    private static long ToPesewas(decimal amount) => (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);

    private static void Track(Order o, string stage, string? note) =>
        o.Tracking.Add(new OrderTracking { OrderId = o.Id, Stage = stage, Note = note });

    // ---------------- 1. Start a payment ----------------

    public async Task<InitializePaymentResponse> InitializeAsync(string userId, InitializePaymentRequest r)
    {
        // Someone else's order looks exactly like a missing one.
        var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == r.OrderId && o.CreatedById == userId)
            ?? throw NotFound();

        if (order.PaymentStatus == PaymentStatuses.Paid)
            throw new AppException("ORDER_ALREADY_PAID", "This order has already been paid.", 409);
        if (order.OrderStatus != OrderStatuses.PendingPayment)
            throw new AppException("ORDER_NOT_PAYABLE", "This order can no longer be paid. Please place a new order.", 409);

        ValidateCallbackUrl(r.CallbackUrl);

        // A fresh reference for every attempt: Paystack refuses to reuse one. It starts with the order number,
        // so a payment can always be traced back to its order, even if the customer retried.
        var reference = $"{order.OrderNumber}-{Guid.NewGuid().ToString("N")[..10]}";

        var (url, confirmedReference) = await paystack.InitializeAsync(
            order.CustomerEmail,
            ToPesewas(order.Total),                       // the amount always comes from the database, never the client
            reference,
            r.CallbackUrl,
            new { orderId = order.Id, orderNumber = order.OrderNumber });

        order.PaystackReference = confirmedReference;
        order.PaymentStatus = PaymentStatuses.Processing;
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new AppException("CONFLICT", "This order was just updated. Please check its status and try again.", 409);
        }

        audit.Event("payment.initialized", "Order", order.Id,
    $"Payment started for {order.OrderNumber}: GHS {order.Total:N2}", details: new { reference = confirmedReference });
        return new InitializePaymentResponse(url, confirmedReference);
    }

    /// <summary>The customer is sent back to the storefront, so only our own sites are accepted as the return address.</summary>
    private void ValidateCallbackUrl(string callbackUrl)
    {
        if (!Uri.TryCreate(callbackUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && !uri.IsLoopback))
            throw new AppException("INVALID_CALLBACK_URL", "The return address isn't valid.");

        var allowed = (config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>())
            .Append(config["Storefront:Url"] ?? string.Empty);

        var ok = allowed.Any(a => Uri.TryCreate(a, UriKind.Absolute, out var origin)
            && origin.Scheme == uri.Scheme && origin.Host == uri.Host && origin.Port == uri.Port);

        if (!ok) throw new AppException("INVALID_CALLBACK_URL", "The return address isn't allowed.");
    }

    // ---------------- 2. Verify (the customer came back from Paystack) ----------------

    public async Task<VerifyPaymentResponse> VerifyAsync(string reference, string userId, bool isAdmin)
    {
        var order = await FindOrderByReferenceAsync(reference) ?? throw NotFound();
        if (!isAdmin && order.CreatedById != userId) throw NotFound();
        var orderId = order.Id;

        // Never trust the browser's word that it paid: ask Paystack directly.
        var result = await paystack.VerifyAsync(reference)
            ?? throw new AppException("PAYMENT_NOT_FOUND", "We couldn't find that payment.", 404);

        switch (result.Status)
        {
            case "success":
                await ApplySuccessAsync(orderId, reference, result.Amount, result.Currency);
                break;
            case "failed":
                await ApplyFailureAsync(orderId, reference);
                break;
                // "abandoned", "ongoing", "pending": still in progress, nothing to change.
        }

        var fresh = await db.Orders.AsNoTracking()
            .Include(o => o.Items).Include(o => o.Tracking)
            .FirstAsync(o => o.Id == orderId);

        return new VerifyPaymentResponse(fresh.PaymentStatus == PaymentStatuses.Paid, fresh.PaymentStatus, fresh.ToDto());
    }

    // ---------------- 3. Webhook (Paystack tells us directly) ----------------

    public async Task HandleWebhookAsync(byte[] rawBody, string? signature)
    {
        if (!paystack.IsValidSignature(rawBody, signature))
        {
            log.LogWarning("Rejected a Paystack webhook with a bad or missing signature");
            audit.Event("payment.webhook_rejected", summary: "A Paystack webhook arrived with a bad or missing signature", success: false);
            throw new AppException("INVALID_SIGNATURE", "Invalid signature.", 401);

        }

        PaystackWebhookPayload? payload;
        try { payload = JsonSerializer.Deserialize<PaystackWebhookPayload>(rawBody); }
        catch (JsonException) { throw new AppException("INVALID_PAYLOAD", "Unreadable payload.", 400); }

        if (payload?.Data is null || string.IsNullOrWhiteSpace(payload.Data.Reference)) return;

        if (payload.Event != "charge.success")
        {
            log.LogInformation("Ignoring Paystack event {Event}", payload.Event);
            return;                                     // answer 200 so Paystack doesn't keep retrying events we don't use
        }

        var order = await FindOrderByReferenceAsync(payload.Data.Reference);
        if (order is null)
        {
            log.LogWarning("Paystack reported a payment for an unknown reference {Reference}", payload.Data.Reference);
            return;
        }

        await ApplySuccessAsync(order.Id, payload.Data.Reference, payload.Data.Amount, payload.Data.Currency);
    }

    // ---------------- Shared: marking paid / failed ----------------

    /// <summary>The latest reference is stored on the order; older ones are traced through the order-number prefix.</summary>
    private async Task<Order?> FindOrderByReferenceAsync(string reference)
    {
        var order = await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.PaystackReference == reference);
        if (order is not null) return order;

        var cut = reference.LastIndexOf('-');
        if (cut <= 0) return null;
        var number = reference[..cut];
        return await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.OrderNumber == number);
    }

    private async Task ApplySuccessAsync(string orderId, string reference, long amountInPesewas, string currency)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            db.ChangeTracker.Clear();
            var order = await db.Orders.Include(o => o.Items).Include(o => o.Tracking)
                .FirstAsync(o => o.Id == orderId);

            if (order.PaymentStatus == PaymentStatuses.Paid) return;        // already done: the webhook and verify can both arrive

            // The amount must match to the pesewa. A mismatch is held for a human instead of being trusted.
            if (amountInPesewas != ToPesewas(order.Total)
                || !string.Equals(currency, CurrencyCode, StringComparison.OrdinalIgnoreCase))
            {
                log.LogWarning("Payment mismatch on {Order}: Paystack says {Amount} {Currency}, expected {Expected}",
                    order.OrderNumber, amountInPesewas, currency, ToPesewas(order.Total));

                if (!order.Tracking.Any(t => t.Stage == "payment_mismatch"))
                {
                    Track(order, "payment_mismatch",
                        $"Paystack reported {amountInPesewas / 100m:N2} {currency} but the order total is {order.Total:N2}. Not confirmed; needs review.");
                    notifier.Notify(null, $"Payment mismatch on {order.OrderNumber}",
                        "The amount Paystack received doesn't match the order total. Please review it.", "payment_mismatch", order.Id);
                    audit.Event("payment.mismatch", "Order", order.Id,
    $"Payment amount didn't match {order.OrderNumber}; held for review", success: false,
    details: new { reportedPesewas = amountInPesewas, currency, expectedPesewas = ToPesewas(order.Total) });
                    await db.SaveChangesAsync();
                }
                return;
            }

            order.PaymentStatus = PaymentStatuses.Paid;
            order.PaystackReference = reference;

            if (order.OrderStatus is OrderStatuses.Cancelled or OrderStatuses.UnableToFulfill)
            {
                // Rare: they paid just after the order expired or was cancelled.
                Track(order, "payment_after_cancellation",
                    "Payment arrived after the order was closed. Refund it or reinstate the order.");
                notifier.Notify(order.CreatedById, $"Payment received for {order.OrderNumber}",
                    "Your order had already been cancelled, so we'll contact you to refund or restore it.",
                    "payment_confirmed", order.Id);
                notifier.Notify(null, $"Late payment on {order.OrderNumber}",
                    "A payment arrived for a cancelled order. It needs a refund or reinstating.", "payment_late", order.Id);
            }
            else
            {
                if (order.OrderStatus == OrderStatuses.PendingPayment) order.OrderStatus = OrderStatuses.Confirmed;
                Track(order, "payment_confirmed", "Payment received via Paystack.");
                notifier.Notify(order.CreatedById, $"Payment received for {order.OrderNumber}",
                    "Thank you! We've received your payment and are getting your order ready.", "payment_confirmed", order.Id);
                notifier.Notify(null, $"Order {order.OrderNumber} paid",
                    $"GHS {order.Total:N2} received.", "payment_confirmed", order.Id);
            }

            try
            {
                await db.SaveChangesAsync();
                var wasClosed = order.OrderStatus is OrderStatuses.Cancelled or OrderStatuses.UnableToFulfill;
                audit.Event("payment.confirmed", "Order", order.Id, $"{order.OrderNumber} paid: GHS {order.Total:N2}",
    details: new { reference, orderWasClosed = wasClosed });

                if (!string.IsNullOrWhiteSpace(order.CustomerEmail))
                {
                    try
                    {
                        var storefront = config["Storefront:Url"] ?? "http://localhost:5173";
                        var subject = $"Order #{order.OrderNumber} — Payment Confirmed";
                        var headline = wasClosed ? "Late Payment Received" : "Payment Confirmed";
                        var msg = wasClosed
                            ? "Your payment arrived after this order was closed. Our team will contact you to refund or restore it."
                            : "Thank you! We've received your payment and are preparing your order.";
                        var (text, html) = EmailTemplates.OrderUpdate(order, headline, msg, null, storefront);
                        await email.SendAsync(order.CustomerEmail, subject, text, html, order.CustomerName);
                    }
                    catch (Exception ex)
                    {
                        log.LogWarning(ex, "Failed to send payment confirmation email for {OrderNumber}", order.OrderNumber);
                    }
                }
                return;
            }
            catch (DbUpdateConcurrencyException)
            {
                // The other path (webhook or verify) got there first. Loop: next time we'll see it's already paid.
            }
        }
    }

    private async Task ApplyFailureAsync(string orderId, string reference)
    {
        db.ChangeTracker.Clear();
        var order = await db.Orders.Include(o => o.Tracking).FirstAsync(o => o.Id == orderId);

        // Only the latest attempt counts. An old failed attempt must not undo a newer one in progress.
        if (order.PaystackReference != reference) return;
        if (order.PaymentStatus is PaymentStatuses.Paid or PaymentStatuses.Failed) return;

        order.PaymentStatus = PaymentStatuses.Failed;
        Track(order, "payment_failed", "The payment didn't go through.");
        notifier.Notify(order.CreatedById, $"Payment failed for {order.OrderNumber}",
            "Your payment didn't go through. You can try again from your orders page.", "payment_failed", order.Id);

        try
        {
            await db.SaveChangesAsync();
            audit.Event("payment.failed", "Order", order.Id, $"Payment failed for {order.OrderNumber}", success: false);
        }
        catch (DbUpdateConcurrencyException) { /* it was paid or changed meanwhile: nothing to do */ }
    }
}