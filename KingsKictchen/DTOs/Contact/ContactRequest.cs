using System.ComponentModel.DataAnnotations;

namespace KingsKitchen.Api.DTOs.Contact;

public class ContactRequest
{
    [Required, StringLength(150, MinimumLength = 2)] public string FullName { get; set; } = string.Empty;
    [Required, EmailAddress, StringLength(254)] public string Email { get; set; } = string.Empty;
    [StringLength(30)] public string? Phone { get; set; }

    // General enquiry / Order support / Delivery & pickup / Warranty claim / Business & wholesale
    [Required, StringLength(100)] public string Subject { get; set; } = string.Empty;

    [Required, StringLength(4000, MinimumLength = 5)] public string Message { get; set; } = string.Empty;
}