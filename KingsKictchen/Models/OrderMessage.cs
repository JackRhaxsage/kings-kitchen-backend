namespace KingsKitchen.Api.Models;

public class OrderMessage
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string OrderId { get; set; } = string.Empty;
    public Order? Order { get; set; }

    public string SenderId { get; set; } = string.Empty;
    public User? Sender { get; set; }
    public string SenderName { get; set; } = string.Empty;
    public string SenderRole { get; set; } = Roles.User;       // taken from the token, never from the request

    public string Body { get; set; } = string.Empty;
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}