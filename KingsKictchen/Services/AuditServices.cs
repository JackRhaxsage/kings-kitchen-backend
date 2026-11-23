using System.Security.Claims;
using System.Text.Json;
using System.Threading.Channels;
using KingsKitchen.Api.Data;
using KingsKitchen.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace KingsKitchen.Api.Services;

public interface IAuditService
{
    /// <summary>
    /// Records a business event. Who did it, from which address and with which browser is filled in
    /// automatically from the current request. Pass an actor only when nobody is signed in yet (login, register).
    /// Outside a request (background timers) the actor is "system". This never throws and never blocks.
    /// </summary>
    void Event(string action, string? entityType = null, string? entityId = null, string? summary = null,
        object? details = null, bool success = true, User? actor = null);

    /// <summary>Queues a prepared entry (used by AuditMiddleware).</summary>
    void Write(AuditLog entry);
}


public class AuditService(IHttpContextAccessor accessor, ILogger<AuditService> log) : IAuditService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly Channel<AuditLog> _channel = Channel.CreateBounded<AuditLog>(
        new BoundedChannelOptions(5000) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    public ChannelReader<AuditLog> Reader => _channel.Reader;

    public void Event(string action, string? entityType = null, string? entityId = null, string? summary = null,
        object? details = null, bool success = true, User? actor = null)
    {
        try
        {
            var entry = new AuditLog
            {
                Category = "event",
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                Summary = summary,
                Details = Serialize(details),
                Success = success,
            };
            Write(entry, actor);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Could not queue audit event {Action}", action);
        }
    }

    public void Write(AuditLog entry) => Write(entry, null);

    private void Write(AuditLog entry, User? actor)
    {
        try
        {
            Fill(entry, actor);
            if (!_channel.Writer.TryWrite(entry))
                log.LogWarning("Audit queue is full; dropped {Action}", entry.Action);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Could not queue audit entry {Action}", entry.Action);
        }
    }

    private void Fill(AuditLog entry, User? actor)
    {
        var http = accessor.HttpContext;

        if (actor is not null)
        {
            entry.ActorId = actor.Id;
            entry.ActorEmail = actor.Email;
            entry.ActorRole = actor.Role;
        }
        else if (http?.User.Identity?.IsAuthenticated == true)
        {
            entry.ActorId = http.User.FindFirstValue("sub");
            entry.ActorEmail = http.User.FindFirstValue("email");
            entry.ActorRole = http.User.FindFirstValue("role");
        }
        else
        {
            entry.ActorRole = http is null ? "system" : "anonymous";
        }

        if (http is not null)
        {
            entry.IpAddress = http.Connection.RemoteIpAddress?.ToString();
            entry.UserAgent = Cut(http.Request.Headers.UserAgent.ToString(), 300);
            entry.TraceId = http.TraceIdentifier;
        }

        entry.Summary = Cut(entry.Summary, 500);
    }

    private static string? Serialize(object? details)
    {
        if (details is null) return null;
        var text = JsonSerializer.Serialize(details, Json);
        return text.Length <= 4000 ? text : "{\"truncated\":true}";
    }

    private static string? Cut(string? value, int max) =>
        string.IsNullOrEmpty(value) || value.Length <= max ? value : value[..max];
}

/// <summary>Saves queued audit entries to the database in small batches, off the request path.</summary>
public class AuditWriterService(AuditService audit, IServiceScopeFactory scopes, ILogger<AuditWriterService> log)
    : BackgroundService
{
    private const int BatchSize = 100;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var reader = audit.Reader;
        var batch = new List<AuditLog>(BatchSize);

        try
        {
            while (await reader.WaitToReadAsync(stoppingToken))
            {
                await Task.Delay(300, stoppingToken);              // let a few more arrive so they save together
                Drain(reader, batch);
                await SaveAsync(batch);
            }
        }
        catch (OperationCanceledException) { /* the app is stopping */ }

        do                                                         // save whatever is still waiting
        {
            Drain(reader, batch);
            await SaveAsync(batch);
        } while (batch.Count == BatchSize);
    }

    private static void Drain(ChannelReader<AuditLog> reader, List<AuditLog> batch)
    {
        batch.Clear();
        while (batch.Count < BatchSize && reader.TryRead(out var item)) batch.Add(item);
    }

    private async Task SaveAsync(List<AuditLog> batch)
    {
        if (batch.Count == 0) return;
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.AuditLogs.AddRange(batch);
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            // The database is unavailable. The entries go to the log file instead, so nothing is lost.
            log.LogError(ex, "Could not save {Count} audit entries; writing them to the log file instead", batch.Count);
            foreach (var entry in batch) log.LogWarning("AUDIT-FALLBACK {@Entry}", entry);
        }
    }
}

/// <summary>Deletes audit rows older than Audit:RetentionDays (default 365). Set it to 0 to keep everything.</summary>
public class AuditCleanupService(IServiceScopeFactory scopes, IConfiguration config, ILogger<AuditCleanupService> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var days = config.GetValue("Audit:RetentionDays", 365);
        if (days <= 0) return;

        try { await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var cutoff = DateTime.UtcNow.AddDays(-days);
                var removed = await db.AuditLogs.Where(a => a.Timestamp < cutoff).ExecuteDeleteAsync(stoppingToken);
                if (removed > 0) log.LogInformation("Audit cleanup removed {Count} entries older than {Days} days", removed, days);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Audit cleanup failed; will try again tomorrow");
            }

            try { await Task.Delay(TimeSpan.FromHours(24), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}