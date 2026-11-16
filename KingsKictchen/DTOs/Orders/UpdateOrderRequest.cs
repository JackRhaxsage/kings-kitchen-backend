using System.ComponentModel.DataAnnotations;
using KingsKitchen.Api.Models;

namespace KingsKitchen.Api.DTOs.Orders;

/// <summary>Admin only (PUT /api/orders/{id}). Send any of the three statuses; unsent ones are left alone.</summary>
public class UpdateOrderRequest : IValidatableObject
{
    public string? OrderStatus { get; set; }
    public string? PaymentStatus { get; set; }
    public string? DeliveryStatus { get; set; }

    [StringLength(1000)]
    public string? Note { get; set; }                       // shown in the tracking timeline

    private static readonly string[] OrderValues =
    {
        OrderStatuses.PendingPayment, OrderStatuses.Confirmed, OrderStatuses.Processing,
        OrderStatuses.Completed, OrderStatuses.Cancelled, OrderStatuses.UnableToFulfill,
    };

    private static readonly string[] PaymentValues =
    {
        PaymentStatuses.Pending, PaymentStatuses.Processing, PaymentStatuses.Paid,
        PaymentStatuses.Failed, PaymentStatuses.Expired, PaymentStatuses.Refunded,
    };

    private static readonly string[] DeliveryValues =
    {
        DeliveryStatuses.NotStarted, DeliveryStatuses.Arranging, DeliveryStatuses.Confirmed,
        DeliveryStatuses.Dispatched, DeliveryStatuses.OutForDelivery, DeliveryStatuses.ReadyForPickup,
        DeliveryStatuses.PickedUp, DeliveryStatuses.Delivered,
    };

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OrderStatus is null && PaymentStatus is null && DeliveryStatus is null)
            yield return new ValidationResult("Send at least one status to change.");

        if (OrderStatus is not null && !OrderValues.Contains(OrderStatus))
            yield return new ValidationResult("Unknown order status.", new[] { nameof(OrderStatus) });

        if (PaymentStatus is not null && !PaymentValues.Contains(PaymentStatus))
            yield return new ValidationResult("Unknown payment status.", new[] { nameof(PaymentStatus) });

        if (DeliveryStatus is not null && !DeliveryValues.Contains(DeliveryStatus))
            yield return new ValidationResult("Unknown delivery status.", new[] { nameof(DeliveryStatus) });
    }
}