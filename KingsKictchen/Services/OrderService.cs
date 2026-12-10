using KingsKitchen.Api.Data;
using KingsKitchen.Api.DTOs;
using KingsKitchen.Api.DTOs.Common;
using KingsKitchen.Api.DTOs.Orders;
using KingsKitchen.Api.Helpers;
using KingsKitchen.Api.Middleware;
using KingsKitchen.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace KingsKitchen.Api.Services;

public class OrderService(
    AppDbContext db,
    IConfiguration config,
    INotificationService notifier,
    IAuditService audit,
    IEmailSender email,
    ILogger<OrderService> log) : IOrderService
{
    private static readonly string[] Closed = [OrderStatuses.Cancelled, OrderStatuses.UnableToFulfill];

    private static AppException NotFound() => new("ORDER_NOT_FOUND", "We couldn't find that order.", 404);

    private IQueryable<Order> WithDetails() => db.Orders.Include(o => o.Items).Include(o => o.Tracking);

    private async Task<Order> LoadTrackedAsync(string id, string? userId, bool isAdmin)
    {
        var order = await WithDetails().FirstOrDefaultAsync(o => o.Id == id);
        if (order is null || (!isAdmin && order.CreatedById != userId)) throw NotFound();
        return order;
    }

    private static void Track(Order o, string stage, string? note, string? handledBy) =>
        o.Tracking.Add(new OrderTracking { OrderId = o.Id, Stage = stage, Note = note, HandledBy = handledBy });

    // ---------------- Create ----------------

    public async Task<OrderDto> CreateAsync(string userId, CreateOrderRequest r)
    {
        // Pickup location must be one of the configured points.
        string? pickup = null;
        if (r.FulfillmentType == FulfillmentTypes.Pickup)
        {
            var allowed = config.GetSection("Pickup:Locations").Get<string[]>() ?? Array.Empty<string>();
            var requested = r.PickupLocation!.Trim();
            pickup = allowed.Length == 0
                ? requested
                : allowed.FirstOrDefault(a => string.Equals(a, requested, StringComparison.OrdinalIgnoreCase))
                  ?? throw new AppException("INVALID_PICKUP_LOCATION", "Please choose one of the available pickup locations.");
        }

        var ids = r.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);

        // Price every line from the DATABASE and take the stock straight away.
        // Because stock is taken as we go, two lines for the same product can't both claim the last unit.
        var items = new List<OrderItem>();
        foreach (var line in r.Items)
        {
            if (!products.TryGetValue(line.ProductId, out var product) || !product.IsActive)
                throw new AppException("PRODUCT_UNAVAILABLE", "One of the items in your cart is no longer available.", 409);

            var priced = ProductPricing.Price(product, line.VariationSelections);

            if (line.Quantity > priced.Available)
                throw new AppException("PRODUCT_OUT_OF_STOCK",
                    priced.Available <= 0
                        ? $"{product.Name} is out of stock."
                        : $"Only {priced.Available} of {product.Name} left.", 409);

            ProductPricing.AdjustStock(product, priced.Options, -line.Quantity);

            items.Add(new OrderItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                Brand = product.Brand,
                Variation = priced.Display,
                SelectionsJson = priced.SelectionsJson,
                UnitPrice = priced.UnitPrice,           // frozen from here on
                Quantity = line.Quantity,
                ImageUrl = product.Images.FirstOrDefault(),
            });
        }

        var subtotal = items.Sum(i => i.UnitPrice * i.Quantity);
        var shipping = r.FulfillmentType == FulfillmentTypes.AccraDelivery
            ? config.GetValue("Fees:AccraDeliveryFee", 40m) : 0m;
        var processing = Math.Round(subtotal * config.GetValue("Fees:ProcessingFeePercent", 0m) / 100m, 2);

        var sequence = 1024 + await db.Orders.CountAsync();

        var order = new Order
        {
            OrderNumber = $"MK-{sequence}",
            CreatedById = userId,
            CustomerName = r.Customer.FullName.Trim(),
            CustomerPhone = r.Customer.Phone.Trim(),
            CustomerEmail = r.Customer.Email.Trim().ToLowerInvariant(),
            FulfillmentType = r.FulfillmentType,
            DeliveryAddress = r.FulfillmentType == FulfillmentTypes.AccraDelivery ? r.DeliveryAddress!.Trim() : null,
            PickupLocation = pickup,
            OrderNote = string.IsNullOrWhiteSpace(r.OrderNote) ? null : r.OrderNote.Trim(),
            Subtotal = subtotal,
            ShippingFee = shipping,
            ProcessingFee = processing,
            Total = subtotal + shipping + processing,
            Items = items,
        };
        Track(order, "order_placed", "Order received. Waiting for payment.", null);

        db.Orders.Add(order);
        notifier.Notify(userId, $"Order {order.OrderNumber} placed",
            "We've received your order. Complete payment to confirm it.", "order_created", order.Id);
        notifier.Notify(null, $"New order {order.OrderNumber}",
            $"{order.CustomerName} placed an order for GHS {order.Total:N2}.", "order_created", order.Id);

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await db.SaveChangesAsync();
                break;
            }
            catch (DbUpdateConcurrencyException)
            {
                // Someone else bought or edited one of these products a moment ago.
                throw new AppException("STOCK_CHANGED",
                    "Stock for an item just changed. Please review your cart and try again.", 409);
            }
            catch (DbUpdateException ex) when (attempt < 5 && ex.GetBaseException().Message.Contains("OrderNumber"))
            {
                // Two customers got the same number at the same instant. Take the next one.
                order.OrderNumber = $"MK-{++sequence}";
            }
        }

        audit.Event("order.created", "Order", order.Id,
    $"{order.OrderNumber} placed: GHS {order.Total:N2}, {order.Items.Count} line(s), {order.FulfillmentType}");
        return order.ToDto();
    }

    // ---------------- Read ----------------

    public async Task<PagedResult<OrderDto>> ListAsync(string userId, bool isAdmin, OrderListParams f)
    {
        var query = WithDetails().AsNoTracking().AsQueryable();

        if (!isAdmin) query = query.Where(o => o.CreatedById == userId);      // customers only ever see their own

        if (!string.IsNullOrWhiteSpace(f.OrderStatus)) query = query.Where(o => o.OrderStatus == f.OrderStatus);
        if (!string.IsNullOrWhiteSpace(f.PaymentStatus)) query = query.Where(o => o.PaymentStatus == f.PaymentStatus);
        if (!string.IsNullOrWhiteSpace(f.DeliveryStatus)) query = query.Where(o => o.DeliveryStatus == f.DeliveryStatus);

        if (!string.IsNullOrWhiteSpace(f.Q))
        {
            var q = f.Q.Trim();
            query = query.Where(o => o.OrderNumber.Contains(q) || o.CustomerName.Contains(q) || o.CustomerEmail.Contains(q));
        }

        var ordered = query.OrderByDescending(o => o.CreatedDate).ThenBy(o => o.Id);
        var total = await ordered.CountAsync();
        var page = await ordered.Skip((f.Page - 1) * f.PageSize).Take(f.PageSize).ToListAsync();

        return new PagedResult<OrderDto>
        {
            Items = page.Select(o => o.ToDto()).ToList(),
            Page = f.Page,
            PageSize = f.PageSize,
            TotalItems = total,
        };
    }

    public async Task<OrderDto> GetAsync(string id, string userId, bool isAdmin)
    {
        var order = await WithDetails().AsNoTracking().FirstOrDefaultAsync(o => o.Id == id);
        // Someone else's order looks exactly like a missing one.
        if (order is null || (!isAdmin && order.CreatedById != userId)) throw NotFound();
        return order.ToDto();
    }

    // ---------------- Cancel (customer or admin, before any payment) ----------------

    public async Task<OrderDto> CancelAsync(string id, string userId, bool isAdmin)
    {
        var order = await LoadTrackedAsync(id, userId, isAdmin);

        var stillUnpaid = order.OrderStatus == OrderStatuses.PendingPayment
            && order.PaymentStatus is PaymentStatuses.Pending or PaymentStatuses.Failed or PaymentStatuses.Expired;
        if (!stillUnpaid)
            throw new AppException("ORDER_NOT_CANCELLABLE",
                "This order can no longer be cancelled here. Please contact support.", 409);

        order.OrderStatus = OrderStatuses.Cancelled;
        Track(order, "order_cancelled", "Cancelled by the customer.", null);
        await ReleaseStockAsync(order);

        notifier.Notify(order.CreatedById, $"Order {order.OrderNumber} cancelled",
            "Your order was cancelled and nothing was charged.", "order_cancelled", order.Id);

        await SaveAsync();
        await TrySendOrderEmailAsync(
            order,
            $"Order #{order.OrderNumber} cancelled",
            "Order Cancelled",
            "Your order was cancelled and nothing was charged.");
        audit.Event("order.cancelled", "Order", order.Id,
    $"{order.OrderNumber} cancelled by {(isAdmin ? "an admin" : "the customer")}");
        return order.ToDto();
    }

    // ---------------- Admin status updates ----------------

    public async Task<OrderDto> AdminUpdateAsync(string id, UpdateOrderRequest r, string adminName)
    {
        var order = await LoadTrackedAsync(id, null, isAdmin: true);

        var before = new { order.OrderStatus, order.PaymentStatus, order.DeliveryStatus };
        string? emailSubject = null;
        string? emailHeadline = null;
        string? emailMessage = null;

        // 1) Payment (admins can record a manual or offline payment).
        if (r.PaymentStatus is { } pay && pay != order.PaymentStatus)
        {
            order.PaymentStatus = pay;
            Track(order, pay == PaymentStatuses.Paid ? "payment_confirmed" : $"payment_{pay}", r.Note, adminName);

            if (pay == PaymentStatuses.Paid && order.OrderStatus == OrderStatuses.PendingPayment)
                order.OrderStatus = OrderStatuses.Confirmed;

            var payMsg = PaymentMessage(pay);
            notifier.Notify(order.CreatedById, $"Payment update for {order.OrderNumber}", payMsg,
                $"payment_{pay}", order.Id);
            emailSubject = $"Order #{order.OrderNumber} — Payment {EmailTemplates.FormatStatus(pay)}";
            emailHeadline = $"Payment {EmailTemplates.FormatStatus(pay)}";
            emailMessage = payMsg;
        }

        // 2) Order status.
        if (r.OrderStatus is { } os && os != order.OrderStatus)
        {
            if (Closed.Contains(order.OrderStatus))
                throw new AppException("ORDER_CLOSED", "This order is closed and can't be reopened.", 409);

            order.OrderStatus = os;
            Track(order, $"order_{os}", r.Note, adminName);

            if (Closed.Contains(os)) await ReleaseStockAsync(order);

            var statusLabel = EmailTemplates.FormatStatus(os);
            var statusMsg = $"Your order is now {os.Replace('_', ' ')}.";
            notifier.Notify(order.CreatedById, $"Order {order.OrderNumber} update",
                statusMsg, $"order_{os}", order.Id);
            emailSubject = $"Order #{order.OrderNumber} — {statusLabel}";
            emailHeadline = $"Order {statusLabel}";
            emailMessage = statusMsg;
        }

        // 3) Delivery: only the next step of the flow for this order's fulfillment type.
        if (r.DeliveryStatus is { } ds && ds != order.DeliveryStatus)
        {
            if (Closed.Contains(order.OrderStatus))
                throw new AppException("ORDER_CLOSED", "This order is closed.", 409);

            if (order.PaymentStatus != PaymentStatuses.Paid)
                throw new AppException("PAYMENT_NOT_CONFIRMED", "Delivery can only start once payment is confirmed.", 409);

            var flow = DeliveryStatuses.FlowFor(order.FulfillmentType);
            var flowName = order.FulfillmentType == FulfillmentTypes.Pickup ? "pickup" : "Accra delivery";
            var newIndex = Array.IndexOf(flow, ds);
            var currentIndex = Array.IndexOf(flow, order.DeliveryStatus);

            if (newIndex < 0)
                throw new AppException("INVALID_DELIVERY_STATUS", $"'{ds}' isn't part of the {flowName} flow.");
            if (currentIndex >= flow.Length - 1)
                throw new AppException("INVALID_DELIVERY_TRANSITION", "Delivery is already complete for this order.", 409);
            if (newIndex != currentIndex + 1)
                throw new AppException("INVALID_DELIVERY_TRANSITION",
                    $"The next step for this order is '{flow[currentIndex + 1]}'.", 409);

            order.DeliveryStatus = ds;
            Track(order, ds, r.Note, adminName);

            if (ds == flow[1] && order.OrderStatus == OrderStatuses.Confirmed) order.OrderStatus = OrderStatuses.Processing;
            if (ds == flow[^1]) order.OrderStatus = OrderStatuses.Completed;

            var stageLabel = EmailTemplates.FormatStatus(ds);
            var stageMsg = DeliveryMessage(ds);
            notifier.Notify(order.CreatedById, $"Order {order.OrderNumber}: {ds.Replace('_', ' ')}",
                stageMsg, $"delivery_{ds}", order.Id);
            emailSubject = $"Order #{order.OrderNumber} — {stageLabel}";
            emailHeadline = stageLabel;
            emailMessage = stageMsg;
        }

        await SaveAsync();
        if (emailSubject is not null)
            await TrySendOrderEmailAsync(order, emailSubject, emailHeadline!, emailMessage!, r.Note);
        audit.Event("order.status_changed", "Order", order.Id, $"{order.OrderNumber} updated by {adminName}",
    details: new { before, after = new { order.OrderStatus, order.PaymentStatus, order.DeliveryStatus }, note = r.Note });
        return order.ToDto();
    }

    // ---------------- Expire unpaid orders (called by a background timer) ----------------

    public async Task<int> ExpireUnpaidAsync(TimeSpan olderThan)
    {
        var cutoff = DateTime.UtcNow - olderThan;
        var ids = await db.Orders
            .Where(o => o.OrderStatus == OrderStatuses.PendingPayment
                     && o.PaymentStatus != PaymentStatuses.Paid
                     && o.CreatedDate < cutoff)
            .Select(o => o.Id)
            .Take(50)
            .ToListAsync();

        var expired = 0;
        foreach (var id in ids)
        {
            db.ChangeTracker.Clear();
            var order = await WithDetails().FirstOrDefaultAsync(o => o.Id == id);
            if (order is null || order.OrderStatus != OrderStatuses.PendingPayment
                || order.PaymentStatus == PaymentStatuses.Paid) continue;

            order.OrderStatus = OrderStatuses.Cancelled;
            order.PaymentStatus = PaymentStatuses.Expired;
            Track(order, "order_expired", "Cancelled automatically because payment wasn't completed in time.", null);
            await ReleaseStockAsync(order);

            notifier.Notify(order.CreatedById, $"Order {order.OrderNumber} expired",
                "We didn't receive payment in time, so the order was cancelled. You can place it again any time.",
                "order_expired", order.Id);

            try
            {
                await db.SaveChangesAsync();
                expired++;
                audit.Event("order.expired", "Order", order.Id, $"{order.OrderNumber} expired because it was never paid");
                await TrySendOrderEmailAsync(
                    order,
                    $"Order #{order.OrderNumber} expired",
                    "Order Expired",
                    "We didn't receive payment in time, so your order was cancelled. You can place it again any time.");
            }
            catch (DbUpdateConcurrencyException)
            {
                // The customer paid at the last second. Leave the order alone.
            }
        }
        return expired;
    }

    // ---------------- Helpers ----------------

    /// <summary>Gives the stock of a cancelled order back to the shelf.</summary>
    private async Task ReleaseStockAsync(Order order)
    {
        var ids = order.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);

        foreach (var item in order.Items)
        {
            if (!products.TryGetValue(item.ProductId, out var product)) continue;
            var options = ProductPricing.FindOptions(product, item.SelectionsJson);
            if (options is null) continue;                       // the product's options were edited since; leave stock alone
            ProductPricing.AdjustStock(product, options, item.Quantity);
        }
    }

    private async Task TrySendOrderEmailAsync(Order order, string subject, string headline, string message, string? note = null)
    {
        if (string.IsNullOrWhiteSpace(order.CustomerEmail)) return;
        try
        {
            var storefront = config["Storefront:Url"] ?? "http://localhost:5173";
            var (text, html) = EmailTemplates.OrderUpdate(order, headline, message, note, storefront);
            await email.SendAsync(order.CustomerEmail, subject, text, html, order.CustomerName);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Failed to send order email for {OrderNumber} to {Email}", order.OrderNumber, order.CustomerEmail);
        }
    }

    private async Task SaveAsync()
    {
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        {
            throw new AppException("CONFLICT", "That was just changed by someone else. Please reload and try again.", 409);
        }
    }

    private static string PaymentMessage(string status) => status switch
    {
        PaymentStatuses.Paid => "We've received your payment. Thank you!",
        PaymentStatuses.Failed => "Your payment didn't go through. You can try again.",
        PaymentStatuses.Refunded => "Your payment has been refunded.",
        PaymentStatuses.Expired => "Your payment window expired. You can try again.",
        _ => $"Your payment is now {status}.",
    };

    private static string DeliveryMessage(string status) => status switch
    {
        DeliveryStatuses.Arranging => "We're arranging your delivery.",
        DeliveryStatuses.Confirmed => "Your delivery has been confirmed.",
        DeliveryStatuses.Dispatched => "Your order has been dispatched.",
        DeliveryStatuses.OutForDelivery => "Your order is out for delivery.",
        DeliveryStatuses.ReadyForPickup => "Your order is ready for pickup.",
        DeliveryStatuses.Delivered => "Your order was delivered. Enjoy!",
        DeliveryStatuses.PickedUp => "Thanks for picking up your order.",
        _ => $"Delivery status: {status}.",
    };
}