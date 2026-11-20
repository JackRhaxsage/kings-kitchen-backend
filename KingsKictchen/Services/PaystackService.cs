using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KingsKitchen.Api.DTOs.Payments;
using KingsKitchen.Api.Middleware;

namespace KingsKitchen.Api.Services;

public interface IPaystackService
{
    Task<(string AuthorizationUrl, string Reference)> InitializeAsync(
        string email, long amountInPesewas, string reference, string callbackUrl, object metadata);

    /// <summary>Returns null when Paystack has never heard of that reference.</summary>
    Task<PaystackVerifyData?> VerifyAsync(string reference);

    bool IsValidSignature(byte[] rawBody, string? signature);
}

public class PaystackService(HttpClient http, IConfiguration config, ILogger<PaystackService> log) : IPaystackService
{
    // Paystack wants the exact field names we send (callback_url), so no camelCase conversion here.
    private static readonly JsonSerializerOptions SendOptions = new() { PropertyNamingPolicy = null };

    private static AppException ProviderError() =>
        new("PAYMENT_PROVIDER_ERROR", "We couldn't reach the payment provider. Please try again.", 502);

    private void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(config["Paystack:SecretKey"]))
            throw new AppException("PAYMENTS_NOT_CONFIGURED", "Online payments aren't available right now.", 503);
    }

    public async Task<(string AuthorizationUrl, string Reference)> InitializeAsync(
        string email, long amountInPesewas, string reference, string callbackUrl, object metadata)
    {
        EnsureConfigured();

        var body = new
        {
            email,
            amount = amountInPesewas,           // Paystack counts in the smallest unit: pesewas
            currency = "GHS",
            reference,
            callback_url = callbackUrl,
            metadata,
        };

        HttpResponseMessage response;
        try
        {
            response = await http.PostAsJsonAsync("transaction/initialize", body, SendOptions);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            log.LogError(ex, "Could not reach Paystack (initialize)");
            throw ProviderError();
        }

        var text = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            log.LogError("Paystack initialize failed with {Status}: {Body}", (int)response.StatusCode, text);
            throw ProviderError();
        }

        var parsed = JsonSerializer.Deserialize<PaystackInitializeResponse>(text);
        if (parsed?.Status != true || parsed.Data is null || string.IsNullOrWhiteSpace(parsed.Data.AuthorizationUrl))
        {
            log.LogError("Paystack initialize returned an unexpected body: {Body}", text);
            throw ProviderError();
        }

        return (parsed.Data.AuthorizationUrl, parsed.Data.Reference);
    }

    public async Task<PaystackVerifyData?> VerifyAsync(string reference)
    {
        EnsureConfigured();

        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync($"transaction/verify/{Uri.EscapeDataString(reference)}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            log.LogError(ex, "Could not reach Paystack (verify)");
            throw ProviderError();
        }

        if (response.StatusCode == HttpStatusCode.NotFound) return null;

        var text = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            log.LogError("Paystack verify failed with {Status}: {Body}", (int)response.StatusCode, text);
            throw ProviderError();
        }

        return JsonSerializer.Deserialize<PaystackVerifyResponse>(text)?.Data;
    }

    /// <summary>
    /// Paystack signs every webhook: HMAC-SHA512 of the raw body, keyed with your secret key,
    /// sent in the x-paystack-signature header. Anything else is a forgery.
    /// </summary>
    public bool IsValidSignature(byte[] rawBody, string? signature)
    {
        var key = config["Paystack:SecretKey"];
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(signature)) return false;

        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(key));
        var expected = Convert.ToHexString(hmac.ComputeHash(rawBody)).ToLowerInvariant();
        var given = signature.Trim().ToLowerInvariant();

        return expected.Length == given.Length
            && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(given));
    }
}