using KingsKitchen.Api.DTOs.Messages;

namespace KingsKitchen.Api.Services;

public interface IOrderMessageService
{
    Task<List<OrderMessageDto>> ListAsync(string orderId, string userId, bool isAdmin);
    Task<OrderMessageDto> SendAsync(string orderId, string userId, string userName, bool isAdmin, string body);
}