using KingsKitchen.Api.Data;
using KingsKitchen.Api.Models;

namespace KingsKitchen.Api.Services;

public interface INotificationService
{
    /// <summary>Queues a notification. Pass a null userId to notify admins. The caller saves.</summary>
    void Notify(string? userId, string title, string? body, string type, string? referenceId);
}

public class NotificationService(AppDbContext db) : INotificationService
{
    public void Notify(string? userId, string title, string? body, string type, string? referenceId) =>
        db.Notifications.Add(new Notification
        {
            UserId = userId,
            Title = title,
            Body = body,
            Type = type,
            ReferenceId = referenceId,
        });
}