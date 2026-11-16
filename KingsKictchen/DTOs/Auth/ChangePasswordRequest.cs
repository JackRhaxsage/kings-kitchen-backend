using System.ComponentModel.DataAnnotations;

namespace KingsKitchen.Api.DTOs.Auth;

public class ChangePasswordRequest
{
    [Required]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required, MinLength(8), MaxLength(72)]
    public string NewPassword { get; set; } = string.Empty;
}