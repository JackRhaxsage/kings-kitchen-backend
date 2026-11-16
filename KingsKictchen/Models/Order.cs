namespace KingsKitchen.Api.Models;

public class Order : IAuditable
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string OrderNumber { get; set; } = string.Empty;    // "MK-1024"

    public string CreatedById { get; set; } = string.Empty;
    public User? CreatedBy { get; set; }

    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;

    public string FulfillmentType { get; set; } = FulfillmentTypes.AccraDelivery;
    public string? DeliveryAddress { get; set; }
    public string? PickupLocation { get; set; }
    public string? OrderNote { get; set; }

    public decimal Subtotal { get; set; }
    public decimal ShippingFee { get; set; }
    public decimal ProcessingFee { get; set; }
    public decimal Total { get; set; }

    // Three independent statuses, never one generic field.
    public string OrderStatus { get; set; } = OrderStatuses.PendingPayment;
    public string PaymentStatus { get; set; } = PaymentStatuses.Pending;
    public string DeliveryStatus { get; set; } = DeliveryStatuses.NotStarted;

    public string? PaystackReference { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedDate { get; set; } = DateTime.UtcNow;

    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
    public ICollection<OrderTracking> Tracking { get; set; } = new List<OrderTracking>();
    public ICollection<OrderMessage> Messages { get; set; } = new List<OrderMessage>();
}