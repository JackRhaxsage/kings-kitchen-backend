using System.Text.Json.Serialization;

namespace KingsKitchen.Api.DTOs.Payments;

public class PaystackInitializeResponse
{
    [JsonPropertyName("status")] public bool Status { get; set; }
    [JsonPropertyName("message")] public string? Message { get; set; }
    [JsonPropertyName("data")] public PaystackInitializeData? Data { get; set; }
}

public class PaystackInitializeData
{
    [JsonPropertyName("authorization_url")] public string AuthorizationUrl { get; set; } = string.Empty;
    [JsonPropertyName("access_code")] public string? AccessCode { get; set; }
    [JsonPropertyName("reference")] public string Reference { get; set; } = string.Empty;
}

public class PaystackVerifyResponse
{
    [JsonPropertyName("status")] public bool Status { get; set; }
    [JsonPropertyName("message")] public string? Message { get; set; }
    [JsonPropertyName("data")] public PaystackVerifyData? Data { get; set; }
}

public class PaystackVerifyData
{
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;   // "success" | "failed" | "abandoned" ...
    [JsonPropertyName("reference")] public string Reference { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public long Amount { get; set; }                       // pesewas
    [JsonPropertyName("currency")] public string Currency { get; set; } = string.Empty;
}