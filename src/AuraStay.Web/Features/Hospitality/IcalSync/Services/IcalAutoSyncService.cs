namespace AuraStay.Web.Features.Hospitality.IcalSync.Services;

/// <summary>
/// Sincroniza solos los calendarios encendidos de todas las propiedades.
/// </summary>
/// <remarks>
/// <para>
/// Cada <see cref="Tick"/> mira qué feeds llevan más de
/// <see cref="IcalSyncService.AutoSyncMinutes"/> minutos sin sincronizar y los
/// pasa por <see cref="IcalFeedSync"/>. Uno que se sincronizó a mano hace
/// cinco minutos espera su turno, y la OTA no recibe dos peticiones seguidas.
/// </para>
/// <para>
/// Se apaga con <c>Ical:AutoSync = false</c>. En desarrollo viene apagado: la
/// base de ejemplo apunta a calendarios inventados, y cada vuelta llenaría el
/// log de errores de conexión contra servidores reales.
/// </para>
/// </remarks>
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
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Falló la pasada de sincronización iCal; se reintenta en {Minutes} min.", Tick.TotalMinutes);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
