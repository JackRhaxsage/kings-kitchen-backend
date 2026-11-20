namespace KingsKitchen.Api.DTOs.Contact;

/// <summary>One message in the support team's inbox.</summary>
public record ContactInquiryDto(
    string Id,
    string FullName,
    string Email,
    string? Phone,
    string Subject,
    string Message,
    DateTime CreatedAt);