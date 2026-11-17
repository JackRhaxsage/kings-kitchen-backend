using KingsKitchen.Api.Data;
using KingsKitchen.Api.DTOs;
using KingsKitchen.Api.DTOs.Messages;
using KingsKitchen.Api.Middleware;
using KingsKitchen.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace KingsKitchen.Api.Services;

public class OrderMessageService(AppDbContext db, INotificationService notifier) : IOrderMessageService
{
    private const string SupportName = "King's Kitchen - Fulfilment Team";

    private async Task<Order> FindAccessibleOrderAsync(string orderId, string userId, bool isAdmin)
    {
        var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == orderId);
        if (order is null || (!isAdmin && order.CreatedById != userId))
            throw new AppException("ORDER_NOT_FOUND", "We couldn't find that order.", 404);
        return order;
    }

    public async Task<List<OrderMessageDto>> ListAsync(string orderId, string userId, bool isAdmin)
    {
        await FindAccessibleOrderAsync(orderId, userId, isAdmin);

        var messages = await db.OrderMessages.AsNoTracking()
            .Where(m => m.OrderId == orderId)
            .OrderBy(m => m.CreatedDate).ThenBy(m => m.Id)
            .ToListAsync();
        return messages.Select(m => m.ToDto()).ToList();
    }

    public async Task<OrderMessageDto> SendAsync(string orderId, string userId, string userName, bool isAdmin, string body)
    {
        var order = await FindAccessibleOrderAsync(orderId, userId, isAdmin);

        // The sender's name and role come from the signed token, never from the request.
        var message = new OrderMessage
        {
            OrderId = order.Id,
            SenderId = userId,
            SenderName = isAdmin ? SupportName : userName,
            SenderRole = isAdmin ? Roles.Admin : Roles.User,
            Body = body.Trim(),
        };
        db.OrderMessages.Add(message);

        // Tell the other side.
        if (isAdmin)
            notifier.Notify(order.CreatedById, $"New message on {order.OrderNumber}",
                "King's Kitchen replied to your order.", "order_message", order.Id);
        else
            notifier.Notify(null, $"New message on {order.OrderNumber}",
                $"{userName} sent a message.", "order_message", order.Id);

        await db.SaveChangesAsync();
        return message.ToDto();
    }
}