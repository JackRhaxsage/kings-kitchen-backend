using KingsKitchen.Api.DTOs.Cart;

namespace KingsKitchen.Api.Services;

public interface ICartService
{
    Task<CartDto> GetAsync(string userId);
    Task<CartDto> ReplaceAsync(string userId, ReplaceCartRequest request);
    Task ClearAsync(string userId);
}