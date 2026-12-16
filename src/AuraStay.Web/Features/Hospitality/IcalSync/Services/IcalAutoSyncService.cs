namespace AuraStay.Web.Features.Hospitality.IcalSync.Services;

/// <summary>
/// Sincroniza solos los calendarios encendidos de todas las propiedades.
/// </summary>
public sealed class IcalAutoSyncService(IServiceScopeFactory scopes, IConfiguration config, ILogger<IcalAutoSyncService> log) : BackgroundService
{
    /// <summary>Cada cuánto mira si a algún feed le toca.</summary>
    public static readonly TimeSpan Tick = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.GetValue("Ical:AutoSync", true))
        {
            log.LogInformation("Sincronización iCal automática apagada (Ical:AutoSync = false).");
            return;
        }

        using var timer = new PeriodicTimer(Tick);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var sync = scope.ServiceProvider.GetRequiredService<IcalFeedSync>();
                var (total, failed) = await sync.SyncDueAsync(TimeSpan.FromMinutes(IcalSyncService.AutoSyncMinutes), stoppingToken);

                if (total > 0)
                    log.LogInformation("Sincronización iCal automática: {Total} calendarios, {Failed} con error.", total, failed);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(ex, "Falló la pasada de sincronización iCal; se reintenta en {Minutes} min.", Tick.TotalMinutes);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
