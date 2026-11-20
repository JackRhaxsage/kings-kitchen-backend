using KingsKitchen.Api.DTOs.Notifications;
using KingsKitchen.Api.Helpers;
using KingsKitchen.Api.Models;
using KingsKitchen.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KingsKitchen.Api.Controllers;

[ApiController]
[Route("api/notifications")]
[Authorize]
public class NotificationsController(INotificationService notifications) : ControllerBase
{
    // The bell: latest notifications (default 20) and the unread count.
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int limit = 20, [FromQuery] bool unreadOnly = false) =>
        Ok(await notifications.ListAsync(User.UserId(), User.IsAdmin(), limit, unreadOnly));

    // Send { "ids": ["..."] } to mark some as read, or an empty body / no ids to mark everything read.
    [HttpPost("mark-read")]
    public async Task<IActionResult> MarkRead([FromBody] MarkReadRequest? request)
    {
        var unread = await notifications.MarkReadAsync(User.UserId(), User.IsAdmin(), request?.Ids);
        return Ok(new { unreadCount = unread });
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        await notifications.DeleteAsync(id, User.UserId(), User.IsAdmin());
        return Ok(new { message = "Notification deleted." });
    }

    // Admin announcement: to one customer (userId) or to every customer (leave userId out).
    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create([FromBody] CreateNotificationRequest request)
    {
        var sent = await notifications.CreateAsync(request);
        return StatusCode(StatusCodes.Status201Created, new { sent });
    }
}