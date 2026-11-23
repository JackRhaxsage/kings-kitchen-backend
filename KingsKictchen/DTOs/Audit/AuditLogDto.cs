using System.Text.Json;

namespace KingsKitchen.Api.DTOs.Audit;

public record AuditLogDto(
    string Id,
    DateTime Timestamp,
    string Category,
    string Action,
    string? ActorId,
    string? ActorEmail,
    string? ActorRole,
    string? EntityType,
    string? EntityId,
    string? Summary,
    JsonElement? Details,
    int? StatusCode,
    bool Success,
    string? IpAddress,
    string? UserAgent,
    string? TraceId);

/// <summary>GET /api/audit-logs?q=&amp;action=order.&amp;actor=&amp;entityType=&amp;entityId=&amp;category=&amp;success=&amp;from=&amp;to=&amp;page=&amp;pageSize=</summary>
public class AuditLogParams
{
    public string? Q { get; set; }                     // searches the summary, action and actor email
    public string? Action { get; set; }                // matches the start: "order." finds all order actions
    public string? Actor { get; set; }                 // user id, or part of an email
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public string? Category { get; set; }              // request | event
    public bool? Success { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }

    private int _page = 1;
    private int _pageSize = 50;
    public int Page { get => _page; set => _page = Math.Max(1, value); }
    public int PageSize { get => _pageSize; set => _pageSize = Math.Clamp(value, 1, 200); }
}