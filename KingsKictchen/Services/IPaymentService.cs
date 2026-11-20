using KingsKitchen.Api.DTOs.Payments;

namespace KingsKitchen.Api.Services;

public interface IPaymentService
{
    Task<InitializePaymentResponse> InitializeAsync(string userId, InitializePaymentRequest request);
    Task<VerifyPaymentResponse> VerifyAsync(string reference, string userId, bool isAdmin);
    Task HandleWebhookAsync(byte[] rawBody, string? signature);
}