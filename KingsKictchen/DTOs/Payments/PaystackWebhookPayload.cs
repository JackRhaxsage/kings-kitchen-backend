using System.Text.Json.Serialization;

namespace KingsKitchen.Api.DTOs.Payments;

/// <summary>
/// What Paystack POSTs to /api/payments/webhook. The controller must verify the x-paystack-signature header
/// against the RAW request body first, and only then parse it into this type.
/// </summary>
public class PaystackWebhookPayload
{
    [JsonPropertyName("event")] public string Event { get; set; } = string.Empty;   // e.g. "charge.success"
    [JsonPropertyName("data")] public PaystackWebhookData? Data { get; set; }
}

public class PaystackWebhookData
{
    [JsonPropertyName("id")] public long Id { get; set; }
    [JsonPropertyName("reference")] public string Reference { get; set; } = string.Empty;
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public long Amount { get; set; }                    // in pesewas (GHS x 100)
    [JsonPropertyName("currency")] public string Currency { get; set; } = string.Empty;
    [JsonPropertyName("paid_at")] public string? PaidAt { get; set; }
}