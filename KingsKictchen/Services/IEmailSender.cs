namespace KingsKitchen.Api.Services;

public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body);
}

/// <summary>
/// Development sender: writes the email to the console/log instead of sending it.
/// Swap it for a real provider (SMTP, SendGrid, Mailgun...) when you go live.
/// </summary>
public class LogEmailSender(ILogger<LogEmailSender> log) : IEmailSender
{
    public Task SendAsync(string to, string subject, string body)
    {
        log.LogWarning("[DEV EMAIL] To: {To} | Subject: {Subject}\n{Body}", to, subject, body);
        return Task.CompletedTask;
    }
}