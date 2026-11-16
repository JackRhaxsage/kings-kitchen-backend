using System.ComponentModel.DataAnnotations;

namespace KingsKitchen.Api.DTOs.Auth;

public class RegisterRequest
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = string.Empty;

    // BCrypt only reads the first 72 bytes, so longer passwords are rejected instead of silently cut.
    [Required, MinLength(8), MaxLength(72)]
    public string Password { get; set; } = string.Empty;

    [Required, StringLength(150, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [StringLength(30)]
    public string? Phone { get; set; }
}