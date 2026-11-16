namespace KingsKitchen.Api.Models;

public class User : IAuditable
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Email { get; set; } = string.Empty;          // stored lower-case
    public string PasswordHash { get; set; } = string.Empty;   // BCrypt
    public string FullName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string Role { get; set; } = Roles.User;             // user | admin

    /// <summary>Raw JSON array of saved delivery addresses; the API passes it straight through.</summary>
    public string SavedAddresses { get; set; } = "[]";

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedDate { get; set; } = DateTime.UtcNow;

    public ICollection<Order> Orders { get; set; } = new List<Order>();
    public ICollection<CartItem> CartItems { get; set; } = new List<CartItem>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}