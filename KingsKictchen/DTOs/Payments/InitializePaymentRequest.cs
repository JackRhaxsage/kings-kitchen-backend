using System.ComponentModel.DataAnnotations;
using KingsKitchen.Api.DTOs.Orders;

namespace KingsKitchen.Api.DTOs.Payments;

public class InitializePaymentRequest
{
    [Required] public string OrderId { get; set; } = string.Empty;

    /// <summary>Where Paystack sends the customer afterwards, e.g. https://shop.com/payment-return.</summary>
    [Required, Url, StringLength(500)]
    public string CallbackUrl { get; set; } = string.Empty;
}

public record InitializePaymentResponse(string AuthorizationUrl, string Reference);

/// <summary>Result of GET /api/payments/verify/{reference}.</summary>
public record VerifyPaymentResponse(bool Verified, string PaymentStatus, OrderDto Order);