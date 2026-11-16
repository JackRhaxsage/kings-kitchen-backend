using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace KingsKitchen.Api.DTOs.Auth;

/// <summary>PUT /api/auth/me. Anything left out (null) is not changed.</summary>
public class UpdateProfileRequest
{
    [StringLength(150, MinimumLength = 2)]
    public string? FullName { get; set; }

    [StringLength(30)]
    public string? Phone { get; set; }

    /// <summary>A JSON array of addresses, stored exactly as the frontend sends it.</summary>
    public JsonElement? SavedAddresses { get; set; }
}