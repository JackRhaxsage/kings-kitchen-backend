using System.Text.Json;

namespace KingsKitchen.Api.DTOs.Auth;

/// <summary>The signed-in user. PasswordHash is deliberately not here.</summary>
public record UserDto(
    string Id,
    string Email,
    string FullName,
    string? Phone,
    string Role,
    JsonElement SavedAddresses);

/// <summary>Returned by register, login, refresh and change-password.</summary>
public record AuthResponse(
    string AccessToken,
    string RefreshToken,
    int ExpiresIn,              // seconds until the access token expires
    UserDto User);