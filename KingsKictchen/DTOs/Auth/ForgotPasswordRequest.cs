using System.ComponentModel.DataAnnotations;

namespace KingsKitchen.Api.DTOs.Auth;

public class ForgotPasswordRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;
}