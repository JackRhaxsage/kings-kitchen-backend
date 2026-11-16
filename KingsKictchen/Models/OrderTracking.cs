namespace KingsKitchen.Api.Models;

public class OrderTracking
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string OrderId { get; set; } = string.Empty;
    public Order? Order { get; set; }
    public string Stage { get; set; } = string.Empty;          // "payment_confirmed", "dispatched", ...
    public string? Note { get; set; }
    public string? HandledBy { get; set; }                     // admin who made the change
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}