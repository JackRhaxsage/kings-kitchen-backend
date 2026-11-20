using KingsKitchen.Api.DTOs.Common;
using KingsKitchen.Api.DTOs.Orders;

namespace KingsKitchen.Api.Services;

public interface IOrderService
{
    Task<OrderDto> CreateAsync(string userId, CreateOrderRequest request);
    Task<PagedResult<OrderDto>> ListAsync(string userId, bool isAdmin, OrderListParams filter);
    Task<OrderDto> GetAsync(string id, string userId, bool isAdmin);
    Task<OrderDto> CancelAsync(string id, string userId, bool isAdmin);
    Task<OrderDto> AdminUpdateAsync(string id, UpdateOrderRequest request, string adminName);
    Task<int> ExpireUnpaidAsync(TimeSpan olderThan);
}