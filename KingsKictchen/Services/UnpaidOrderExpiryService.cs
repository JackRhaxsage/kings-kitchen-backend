namespace KingsKitchen.Api.Services;

/// <summary>
/// Every few minutes, cancels orders that were never paid and puts their stock back on the shelf.
/// Without this, an abandoned checkout would hold stock forever.
/// </summary>
public class UnpaidOrderExpiryService(IServiceScopeFactory scopes, IConfiguration config, ILogger<UnpaidOrderExpiryService> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var minutes = config.GetValue("Payments:UnpaidOrderExpiryMinutes", 60);
        if (minutes <= 0)
        {
            log.LogInformation("Unpaid-order expiry is switched off.");
            return;
        }

        try { await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); }      // let the app finish starting
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var orders = scope.ServiceProvider.GetRequiredService<IOrderService>();
                var count = await orders.ExpireUnpaidAsync(TimeSpan.FromMinutes(minutes));
                if (count > 0) log.LogInformation("Expired {Count} unpaid order(s)", count);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Unpaid-order cleanup failed; will try again next round");
            }

            try { await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}