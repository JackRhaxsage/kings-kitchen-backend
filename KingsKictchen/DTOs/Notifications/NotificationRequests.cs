using System.ComponentModel.DataAnnotations;

namespace KingsKitchen.Api.DTOs.Notifications;

/// <summary>The bell: the latest notifications plus how many are unread.</summary>
public record NotificationListDto(List<NotificationDto> Items, int UnreadCount);

/// <summary>Admin only. Leave UserId empty to send the announcement to every customer.</summary>
public class CreateNotificationRequest
{
    [StringLength(36)] public string? UserId { get; set; }
    [Required, StringLength(200, MinimumLength = 2)] public string Title { get; set; } = string.Empty;
    [StringLength(2000)] public string? Body { get; set; }
}