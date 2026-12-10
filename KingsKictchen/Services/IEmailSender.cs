using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KingsKitchen.Api.Services;

public interface IEmailSender
{
    Task SendAsync(string to, string subject, string textBody, string? htmlBody = null, string? toName = null);
}

/// <summary>
/// Development / fallback sender: writes the email to the console/log instead of sending it.
/// </summary>
public class LogEmailSender(ILogger<LogEmailSender> log) : IEmailSender
{
    public Task SendAsync(string to, string subject, string textBody, string? htmlBody = null, string? toName = null)
    {
        log.LogWarning("[DEV EMAIL] To: {To} | Subject: {Subject}\n{Body}", to, subject, textBody);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Sends transactional emails over HTTPS using Brevo's REST API (https://api.brevo.com/v3/smtp/email).
/// Works on Railway Free/Trial without needing a custom domain or open SMTP ports.
/// </summary>
public class BrevoEmailSender(HttpClient http, IConfiguration config, ILogger<BrevoEmailSender> log) : IEmailSender
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task SendAsync(string to, string subject, string textBody, string? htmlBody = null, string? toName = null)
    {
        var apiKey = config["Email:ApiKey"]?.Trim();
        var fromEmail = config["Email:FromAddress"]?.Trim();
        var fromName = string.IsNullOrWhiteSpace(config["Email:FromName"])
            ? "King's Kitchen"
            : config["Email:FromName"]!.Trim();

        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(fromEmail))
        {
            log.LogWarning("Brevo email skipped (Email:ApiKey or Email:FromAddress not set). To: {To} | Subject: {Subject}", to, subject);
            return;
        }

        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
        req.Headers.Add("api-key", apiKey);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var recipientName = string.IsNullOrWhiteSpace(toName) ? null : toName.Trim();
        req.Content = JsonContent.Create(new
        {
            sender = new { name = fromName, email = fromEmail },
            to = new[] { new { email = to.Trim(), name = recipientName } },
            subject,
            textContent = textBody,
            htmlContent = htmlBody,
        }, options: JsonOptions);

        var res = await http.SendAsync(req);
        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();
            log.LogError("Brevo email failed ({Status}) to {To}: {Body}", (int)res.StatusCode, to, body);
            throw new HttpRequestException($"Brevo returned {(int)res.StatusCode}");
        }

        log.LogInformation("Email sent via Brevo to {To}: {Subject}", to, subject);
    }
}

/// <summary>
/// Sends transactional emails over HTTPS using Resend's REST API (https://api.resend.com/emails).
/// Ready when you verify a custom domain and switch Email:Provider to "Resend".
/// </summary>
public class ResendEmailSender(HttpClient http, IConfiguration config, ILogger<ResendEmailSender> log) : IEmailSender
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task SendAsync(string to, string subject, string textBody, string? htmlBody = null, string? toName = null)
    {
        var apiKey = config["Email:ApiKey"]?.Trim();
        var fromEmail = config["Email:FromAddress"]?.Trim();
        var fromName = string.IsNullOrWhiteSpace(config["Email:FromName"])
            ? "King's Kitchen"
            : config["Email:FromName"]!.Trim();

        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(fromEmail))
        {
            log.LogWarning("Resend email skipped (Email:ApiKey or Email:FromAddress not set). To: {To} | Subject: {Subject}", to, subject);
            return;
        }

        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        req.Content = JsonContent.Create(new
        {
            from = $"{fromName} <{fromEmail}>",
            to = new[] { to.Trim() },
            subject,
            text = textBody,
            html = htmlBody,
        }, options: JsonOptions);

        var res = await http.SendAsync(req);
        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync();
            log.LogError("Resend email failed ({Status}) to {To}: {Body}", (int)res.StatusCode, to, body);
            throw new HttpRequestException($"Resend returned {(int)res.StatusCode}");
        }

        log.LogInformation("Email sent via Resend to {To}: {Subject}", to, subject);
    }
}
