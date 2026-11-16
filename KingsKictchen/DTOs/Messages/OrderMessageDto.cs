using System.ComponentModel.DataAnnotations;

namespace KingsKitchen.Api.DTOs.Messages;

public record OrderMessageDto(
    string Id,
    string OrderId,
    string SenderId,
    string SenderName,
    string SenderRole,          // "user" or "admin"
    string Body,
    DateTime CreatedAt);

/// <summary>The sender name and role come from the token, never from this request.</summary>
public class SendMessageRequest
{
    [Required, StringLength(2000, MinimumLength = 1)]
    public string Body { get; set; } = string.Empty;
}