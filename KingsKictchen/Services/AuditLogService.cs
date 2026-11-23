using System.Text.Json;
using KingsKitchen.Api.Data;
using KingsKitchen.Api.DTOs.Audit;
using KingsKitchen.Api.DTOs.Common;
using KingsKitchen.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace KingsKitchen.Api.Services;

public interface IAuditLogService
{
    Task<PagedResult<AuditLogDto>> ListAsync(AuditLogParams filter);
}

public class AuditLogService(AppDbContext db) : IAuditLogService
{
    // Dates in the query string are treated as UTC unless they say otherwise.
    private static DateTime AsUtc(DateTime d) =>
        d.Kind == DateTimeKind.Local ? d.ToUniversalTime() : DateTime.SpecifyKind(d, DateTimeKind.Utc);

    private static JsonElement? ParseDetails(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        try { return JsonSerializer.Deserialize<JsonElement>(raw); }
        catch (JsonException) { return null; }
    }

    public async Task<PagedResult<AuditLogDto>> ListAsync(AuditLogParams f)
    {
        var query = db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(f.Category)) query = query.Where(a => a.Category == f.Category);

        if (!string.IsNullOrWhiteSpace(f.Action))
        {
            var action = f.Action.Trim();
            query = query.Where(a => a.Action.StartsWith(action));
        }

        if (!string.IsNullOrWhiteSpace(f.Actor))
        {
            var actor = f.Actor.Trim();
            query = query.Where(a => a.ActorId == actor || (a.ActorEmail != null && a.ActorEmail.Contains(actor)));
        }

        if (!string.IsNullOrWhiteSpace(f.EntityType)) query = query.Where(a => a.EntityType == f.EntityType);
        if (!string.IsNullOrWhiteSpace(f.EntityId)) query = query.Where(a => a.EntityId == f.EntityId);
        if (f.Success is bool ok) query = query.Where(a => a.Success == ok);
        if (f.From is DateTime from) { var d = AsUtc(from); query = query.Where(a => a.Timestamp >= d); }
        if (f.To is DateTime to) { var d = AsUtc(to); query = query.Where(a => a.Timestamp <= d); }

        if (!string.IsNullOrWhiteSpace(f.Q))
        {
            var q = f.Q.Trim();
            query = query.Where(a => a.Action.Contains(q)
                || (a.Summary != null && a.Summary.Contains(q))
                || (a.ActorEmail != null && a.ActorEmail.Contains(q)));
        }

        var ordered = query.OrderByDescending(a => a.Timestamp).ThenBy(a => a.Id);
        var total = await ordered.CountAsync();
        var rows = await ordered.Skip((f.Page - 1) * f.PageSize).Take(f.PageSize).ToListAsync();

        return new PagedResult<AuditLogDto>
        {
            Items = rows.Select(a => new AuditLogDto(
                a.Id, DateTime.SpecifyKind(a.Timestamp, DateTimeKind.Utc), a.Category, a.Action,
                a.ActorId, a.ActorEmail, a.ActorRole, a.EntityType, a.EntityId, a.Summary,
                ParseDetails(a.Details), a.StatusCode, a.Success, a.IpAddress, a.UserAgent, a.TraceId)).ToList(),
            Page = f.Page,
            PageSize = f.PageSize,
            TotalItems = total,
        };
    }
}