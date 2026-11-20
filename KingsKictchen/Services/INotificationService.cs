using KingsKitchen.Api.Data;
using KingsKitchen.Api.DTOs;
using KingsKitchen.Api.DTOs.Notifications;
using KingsKitchen.Api.Middleware;
using KingsKitchen.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace KingsKitchen.Api.Services;

public interface INotificationService
{
    /// <summary>Queues a notification. A null userId means "for admins". The caller saves.</summary>
    void Notify(string? userId, string title, string? body, string type, string? referenceId);

    Task<NotificationListDto> ListAsync(string userId, bool isAdmin, int limit, bool unreadOnly);

    /// <summary>Marks the given notifications read (or all of them when ids is empty). Returns the unread count left.</summary>
    Task<int> MarkReadAsync(string userId, bool isAdmin, List<string>? ids);

    Task DeleteAsync(string id, string userId, bool isAdmin);

    /// <summary>Admin announcement to one customer, or to every customer. Returns how many were sent.</summary>
    Task<int> CreateAsync(CreateNotificationRequest request);
}

public class NotificationService(AppDbContext db) : INotificationService
{
    private const int MaxRecipients = 10_000;

    public void Notify(string? userId, string title, string? body, string type, string? referenceId) =>
        db.Notifications.Add(new Notification
        {
            UserId = userId,
            Title = title,
            Body = body,
            Type = type,
            ReferenceId = referenceId,
        });

    /// <summary>
    /// What a person is allowed to see: their own notifications.
    /// Admins also see the shared admin ones (UserId null), such as "new order" alerts.
    /// </summary>
    private IQueryable<Notification> Visible(string userId, bool isAdmin) =>
        db.Notifications.Where(n => n.UserId == userId || (isAdmin && n.UserId == null));

    public async Task<NotificationListDto> ListAsync(string userId, bool isAdmin, int limit, bool unreadOnly)
    {
        var visible = Visible(userId, isAdmin);
        var unread = await visible.CountAsync(n => !n.IsRead);

        var query = visible.AsNoTracking();
        if (unreadOnly) query = query.Where(n => !n.IsRead);

        var items = await query
            .OrderByDescending(n => n.CreatedDate).ThenBy(n => n.Id)
            .Take(Math.Clamp(limit, 1, 50))
            .ToListAsync();

        return new NotificationListDto(items.Select(n => n.ToDto()).ToList(), unread);
    }

    public async Task<int> MarkReadAsync(string userId, bool isAdmin, List<string>? ids)
    {
        var query = Visible(userId, isAdmin).Where(n => !n.IsRead);

        if (ids is { Count: > 0 })
        {
            var wanted = ids.Take(200).ToList();
            query = query.Where(n => wanted.Contains(n.Id));
        }

        await query.ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));
        return await Visible(userId, isAdmin).CountAsync(n => !n.IsRead);
    }

    public async Task DeleteAsync(string id, string userId, bool isAdmin)
    {
        var deleted = await Visible(userId, isAdmin).Where(n => n.Id == id).ExecuteDeleteAsync();
        // Someone else's notification looks exactly like a missing one.
        if (deleted == 0)
            throw new AppException("NOTIFICATION_NOT_FOUND", "We couldn't find that notification.", 404);
    }

    public async Task<int> CreateAsync(CreateNotificationRequest r)
    {
        var title = r.Title.Trim();
        var body = string.IsNullOrWhiteSpace(r.Body) ? null : r.Body.Trim();

        List<string> recipients;
        if (!string.IsNullOrWhiteSpace(r.UserId))
        {
            var id = r.UserId.Trim();
            if (!await db.Users.AnyAsync(u => u.Id == id))
                throw new AppException("USER_NOT_FOUND", "That customer doesn't exist.", 404);
            recipients = new List<string> { id };
        }
        else
        {
            // The plan uses a null user id to mean "for admins", so an announcement to everyone
            // is sent as one notification per customer.
            recipients = await db.Users.AsNoTracking()
                .Where(u => u.Role == Roles.User)
                .OrderBy(u => u.CreatedDate).ThenBy(u => u.Id)
                .Select(u => u.Id)
                .Take(MaxRecipients)
                .ToListAsync();
        }

        foreach (var userId in recipients)
            Notify(userId, title, body, "announcement", null);

        await db.SaveChangesAsync();
        return recipients.Count;
    }
}