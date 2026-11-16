using System.ComponentModel.DataAnnotations;

namespace KingsKitchen.Api.DTOs.Auth;

public class ResetPasswordRequest
{
    [Required]
    public string Token { get; set; } = string.Empty;       // the ?token= value from the emailed link

    [Required, MinLength(8), MaxLength(72)]
    public string NewPassword { get; set; } = string.Empty;
}