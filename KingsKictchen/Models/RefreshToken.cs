namespace KingsKitchen.Api.Models;

/// <summary>Only a SHA-256 hash of the token is stored, never the token itself.</summary>
public class RefreshToken
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string UserId { get; set; } = string.Empty;
    public User? User { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public string FamilyId { get; set; } = string.Empty;       // rotation chain, to catch token reuse
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}

public class PasswordResetToken
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string UserId { get; set; } = string.Empty;
    public User? User { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
}