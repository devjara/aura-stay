using AuraStay.Web.Features.Notifications.Center.Services;

namespace AuraStay.Web.Features.Hospitality.IcalSync.Services;

/// <summary>Un feed, con lo que el aviso necesita para decir de cuál se trata.</summary>
public sealed record IcalAlertFeed(Guid PropertyId, Guid FeedId, string Unit, string Platform)
{
    /// <summary>La referencia corta que enseña la campana: «ICAL-3F9A2C».</summary>
    public string Code => $"ICAL-{FeedId.ToString("N")[..6].ToUpperInvariant()}";
}

/// <summary>Los avisos de la sincronización iCal.</summary>
public interface IIcalAlerts
{
    /// <summary>El feed dejó de sincronizar.</summary>
    Task FailedAsync(IcalAlertFeed feed, string error, CancellationToken ct = default);

    /// <summary>La OTA trae noches que ya tienen una reserva propia.</summary>
    Task OverbookingAsync(IcalAlertFeed feed, IReadOnlyList<string> bookingCodes, CancellationToken ct = default);

    /// <summary>El feed sincronizó bien después de fallar, o por primera vez.</summary>
    Task SyncedAsync(IcalAlertFeed feed, int events, CancellationToken ct = default);
}

/// <summary>
/// Los avisos de iCal, por el centro de notificaciones.
/// </summary>
/// <remarks>
/// <para>
/// <b>Avisa de cambios, no de estados.</b> Quien llama decide cuándo, y lo
/// hace al pasar de correcto a error, al aparecer un choque nuevo o al volver
/// a funcionar. Un feed caído toda la noche avisa una vez, no cada 15 minutos.
/// </para>
/// <para>
/// <b>Un aviso que falla no rompe la sincronización.</b> Los bloqueos ya están
/// guardados cuando se avisa; si el centro de notificaciones falla, se deja
/// en el log y la siguiente vuelta sigue igual.
/// </para>
/// <para>
/// La propiedad va explícita: el trabajo en segundo plano no tiene sesión, y
/// <see cref="NotificationCenterService.PublishAsync(Guid, string, string, string, string?, Guid?, object, CancellationToken)"/>
/// existe justo para eso.
/// </para>
/// </remarks>
public sealed class IcalAlerts(NotificationCenterService notifications, ILogger<IcalAlerts> log) : IIcalAlerts
{
    public const string ErrorEvent = "ical.sync_error";
    public const string CompletedEvent = "ical.sync_completed";

    public Task FailedAsync(IcalAlertFeed feed, string error, CancellationToken ct = default) =>
        PublishAsync(feed, ErrorEvent,
            $"No se pudo sincronizar {feed.Platform} · {feed.Unit}",
            $"{error} Mientras no responda, lo que venda {feed.Platform} para {feed.Unit} no se bloquea aquí.",
            new { feedId = feed.Code, provider = feed.Platform, unit = feed.Unit, error }, ct);

    public Task OverbookingAsync(IcalAlertFeed feed, IReadOnlyList<string> bookingCodes, CancellationToken ct = default) =>
        PublishAsync(feed, ErrorEvent,
            $"Posible sobreventa · {feed.Unit}",
            $"{feed.Platform} tiene vendidas noches de {feed.Unit} que aquí ya están reservadas ({string.Join(", ", bookingCodes)}). Revisa cuál de las dos se queda.",
            new { feedId = feed.Code, provider = feed.Platform, unit = feed.Unit, error = "overbooking", bookings = bookingCodes }, ct);

    public Task SyncedAsync(IcalAlertFeed feed, int events, CancellationToken ct = default) =>
        PublishAsync(feed, CompletedEvent,
            $"{feed.Platform} · {feed.Unit} sincronizado",
            events == 1 ? $"Se trajo 1 evento de {feed.Platform}." : $"Se trajeron {events} eventos de {feed.Platform}.",
            new { feedId = feed.Code, unit = feed.Unit, importedEvents = events }, ct);

    private async Task PublishAsync(IcalAlertFeed feed, string eventKey, string title, string message, object data, CancellationToken ct)
    {
        try
        {
            await notifications.PublishAsync(feed.PropertyId, eventKey, title, message, feed.Code, feed.FeedId, data, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "No se pudo avisar de {Event} del calendario iCal {FeedId}.", eventKey, feed.FeedId);
        }
    }
}
