using System.Text.Json;
using KingsKitchen.Api.Models;
using KingsKitchen.Api.Services;

namespace KingsKitchen.Api.Middleware;

public class AuditMiddleware(RequestDelegate next, IAuditService audit)
{
    private static readonly HashSet<string> Writes = new(StringComparer.OrdinalIgnoreCase)
        { "POST", "PUT", "PATCH", "DELETE" };

    public async Task InvokeAsync(HttpContext ctx)
    {
        var status = 0;
        string? code = null;

        try
        {
            await next(ctx);
            status = ctx.Response.StatusCode;
        }
        catch (AppException ex)                    // a friendly refusal, e.g. out of stock
        {
            status = ex.Status;
            code = ex.Code;
            throw;
        }
        catch
        {
            status = 500;
            throw;
        }
        finally
        {
            Record(ctx, status, code);
        }
    }

    private void Record(HttpContext ctx, int status, string? code)
    {
        try
        {
            var method = ctx.Request.Method;
            var worthRecording = Writes.Contains(method) || status == 403 || status >= 500;
            if (!worthRecording || ctx.Request.Path.StartsWithSegments("/swagger")) return;

            var route = ctx.Request.RouteValues;
            var controller = route["controller"]?.ToString();
            var action = route["action"]?.ToString();
            var id = (route["id"] ?? route["orderId"] ?? route["slug"] ?? route["reference"])?.ToString();

            audit.Write(new AuditLog
            {
                Category = "request",
                Action = controller is null ? $"{method.ToLowerInvariant()}.unknown" : $"{controller}.{action}".ToLowerInvariant(),
                EntityType = controller,
                EntityId = id,
                Summary = $"{method} {ctx.Request.Path} -> {status}",
                StatusCode = status,
                Success = status is >= 200 and < 400,
                Details = code is null ? null : JsonSerializer.Serialize(new { code }),
            });
        }
        catch
        {
            /* auditing must never break a request */
        }
    }
}