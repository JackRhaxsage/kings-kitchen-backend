using System.Text.Json;

namespace KingsKitchen.Api.Middleware;

/// <summary>Throw this anywhere to return a clean error: { success:false, message, code, errors }.</summary>
public class AppException(string code, string message, int status = 400) : Exception(message)
{
    public string Code { get; } = code;
    public int Status { get; } = status;
}

public class ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> log, IHostEnvironment env)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task InvokeAsync(HttpContext ctx)
    {
        try
        {
            await next(ctx);
        }
        catch (AppException ex)
        {
            await Write(ctx, ex.Status, ex.Code, ex.Message);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Unhandled exception on {Method} {Path}", ctx.Request.Method, ctx.Request.Path);

            // Details only in Development. Production never reveals internals.
            var message = env.IsDevelopment()
                ? $"{ex.GetType().Name}: {ex.GetBaseException().Message}"
                : "Something went wrong on our side. Please try again.";

            await Write(ctx, 500, "SERVER_ERROR", message);
        }
    }

    private static Task Write(HttpContext ctx, int status, string code, string message)
    {
        if (ctx.Response.HasStarted) return Task.CompletedTask;
        ctx.Response.StatusCode = status;
        ctx.Response.ContentType = "application/json";
        var body = new { success = false, message, code, errors = Array.Empty<object>() };
        return ctx.Response.WriteAsync(JsonSerializer.Serialize(body, Json));
    }
}