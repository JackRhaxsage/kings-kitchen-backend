namespace KingsKitchen.Api.Models;

/// <summary>A snapshot of the product at purchase time. UnitPrice is frozen: later price changes never touch it.</summary>
public class OrderItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string OrderId { get; set; } = string.Empty;
    public Order? Order { get; set; }

    public string ProductId { get; set; } = string.Empty;
    public Product? Product { get; set; }

    public string ProductName { get; set; } = string.Empty;
    public string? Brand { get; set; }
    public string? Variation { get; set; }                     // "Capacity: 2.0 L"
    public string SelectionsJson { get; set; } = "[]";         // machine-readable picks, used to release stock
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public string? ImageUrl { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}