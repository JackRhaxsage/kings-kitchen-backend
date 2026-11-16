namespace KingsKitchen.Api.DTOs.Notifications;

public record NotificationDto(
    string Id,
    string Title,
    string? Body,
    string Type,
    string? ReferenceId,
    bool IsRead,
    DateTime CreatedAt);

/// <summary>POST /api/notifications/mark-read. Leave Ids empty to mark everything read.</summary>
public class MarkReadRequest
{
    public List<string>? Ids { get; set; }
}