namespace KingsKitchen.Api.Models;

public class Notification
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>The customer it is for. Null means it is for admins (per the plan).</summary>
    public string? UserId { get; set; }
    public User? User { get; set; }

    public string Title { get; set; } = string.Empty;
    public string? Body { get; set; }
    public string Type { get; set; } = "general";              // order_created, payment_confirmed, ...
    public string? ReferenceId { get; set; }                   // e.g. the order id
    public bool IsRead { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}