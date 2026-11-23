namespace KingsKitchen.Api.Models;

/// <summary>One row per action. Written in the background so it can never slow down or break a request.</summary>
public class AuditLog
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>"request" = every write the API received (automatic). "event" = a meaningful business moment.</summary>
    public string Category { get; set; } = "event";

    public string Action { get; set; } = string.Empty;          // "orders.create", "auth.login_failed", "payment.confirmed"

    public string? ActorId { get; set; }
    public string? ActorEmail { get; set; }
    public string? ActorRole { get; set; }                      // user | admin | anonymous | system

    public string? EntityType { get; set; }                     // Order, Product, User ...
    public string? EntityId { get; set; }
    public string? Summary { get; set; }                        // a sentence a human can read
    public string? Details { get; set; }                        // JSON: before/after values, codes
    public int? StatusCode { get; set; }
    public bool Success { get; set; } = true;

    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public string? TraceId { get; set; }
}