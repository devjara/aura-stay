namespace AuraStay.Web.Features.Hospitality.Opportunities.Services;

/// <summary>Cada hora mira si a algún competidor le toca que se lea su precio.</summary>
public sealed class MarketPriceWorker(IServiceScopeFactory scopes, IMarketPriceSource source, ILogger<MarketPriceWorker> log) : BackgroundService
{
    public static readonly TimeSpan Tick = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!source.IsEnabled)
        {
            log.LogInformation("Lectura automática de precios de la zona apagada: falta MarketPrices:ApiKey.");
            return;
        }

        using var timer = new PeriodicTimer(Tick);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var found = await scope.ServiceProvider.GetRequiredService<MarketPriceService>().RefreshDueAsync(stoppingToken);

                if (found > 0)
                    log.LogInformation("Precios de la zona: {Count} actualizados.", found);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(ex, "Falló la lectura de precios de la zona; se reintenta en {Minutes} min.", Tick.TotalMinutes);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
