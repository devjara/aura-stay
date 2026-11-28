using D = AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Hospitality.IcalSync.Models;

/// <summary>
/// Un feed de importación tal y como lo pinta la tabla.
/// </summary>
/// <remarks>
/// Trae ya resueltos el nombre y la categoría de la unidad: la tabla los
/// enseña en cada fila y hacer que el componente navegue a la entidad
/// obligaría a mantener vivo el seguimiento de EF hasta el render.
/// </remarks>
public sealed record FeedRow(
    Guid Id,
    Guid UnitId,
    string UnitName,
    string CategoryName,
    D.IcalPlatform Platform,
    string Url,
    bool IsActive,
    DateTime? LastSyncedAtUtc,
    D.SyncStatus? LastStatus,
    string? LastError,
    int EventCount)
{
    /// <summary>
    /// Lo que pinta la pastilla de estado.
    /// </summary>
    /// <remarks>
    /// «Pausado» gana a «error»: un feed apagado no se está sincronizando, así
    /// que su último error es historia y enseñarlo en rojo haría que la tira
    /// de salud contara como roto algo que nadie está intentando usar.
    /// </remarks>
    public FeedHealth Health =>
        !IsActive ? FeedHealth.Paused
        : LastStatus == D.SyncStatus.Error ? FeedHealth.Failing
        : LastSyncedAtUtc is null ? FeedHealth.Pending
        : FeedHealth.Healthy;

    public string EventsLabel => EventCount switch
    {
        0 => "sin eventos",
        1 => "1 evento",
        var n => $"{n:N0} eventos"
    };
}

/// <summary>Estado de un feed de cara a la pantalla.</summary>
public enum FeedHealth
{
    /// <summary>Encendido y con su última sincronización correcta.</summary>
    Healthy,

    /// <summary>Encendido pero la última sincronización falló.</summary>
    Failing,

    /// <summary>Apagado a mano.</summary>
    Paused,

    /// <summary>Encendido y todavía sin sincronizar ni una vez.</summary>
    Pending
}

/// <summary>Una unidad y su enlace público de exportación.</summary>
public sealed record ExportRow(
    Guid UnitId,
    string UnitName,
    string CategoryName,
    string? Token)
{
    /// <summary>
    /// La ruta que se pega en la OTA. Vacía mientras no haya token.
    /// </summary>
    public string Path =>
        Token is null ? "" : $"/api/ical/{UnitId}/{Token}.ics";

    public bool HasLink => Token is not null;
}

/// <summary>Los cuatro indicadores de la tira.</summary>
public sealed record IcalKpis(
    int ActiveFeeds,
    int CoveredUnits,
    int TotalUnits,
    int HealthyFeeds,
    int FailingFeeds,
    DateTime? LastSyncUtc,
    int ExternalBlocks)
{
    public static IcalKpis Empty { get; } = new(0, 0, 0, 0, 0, null, 0);

    public bool AllHealthy => FailingFeeds == 0;

    public string CoverageLabel => $"{CoveredUnits} / {TotalUnits} unidades";

    /// <summary>
    /// «Hace 6 min», en tiempo relativo.
    /// </summary>
    /// <remarks>
    /// Recibe el ahora en vez de leer el reloj: así la pantalla y las pruebas
    /// miran la misma hora, y dos indicadores pintados en el mismo render no
    /// pueden discrepar por los milisegundos que tardó el primero.
    /// </remarks>
    public string LastSyncLabel(DateTime nowUtc) => Relative(LastSyncUtc, nowUtc);

    public static string Relative(DateTime? whenUtc, DateTime nowUtc)
    {
        if (whenUtc is not { } when)
            return "Nunca";

        var span = nowUtc - when;

        // Un reloj adelantado en el servidor no debe producir «hace -3 min».
        if (span < TimeSpan.Zero)
            span = TimeSpan.Zero;

        return span.TotalMinutes switch
        {
            < 1 => "Hace un momento",
            < 60 => $"Hace {(int)span.TotalMinutes} min",
            < 24 * 60 => $"Hace {(int)span.TotalHours} h",
            < 48 * 60 => "Ayer",
            _ => $"Hace {(int)span.TotalDays} días"
        };
    }
}

/// <summary>Lo que la barra de filtros deja elegir.</summary>
public sealed record IcalFilter
{
    public string Search { get; init; } = "";
    public Guid? UnitId { get; init; }
    public D.IcalPlatform? Platform { get; init; }
    public FeedHealth? Health { get; init; }

    public bool HasAny =>
        !string.IsNullOrWhiteSpace(Search) || UnitId is not null
        || Platform is not null || Health is not null;

    /// <summary>
    /// Si la fila pasa el filtro.
    /// </summary>
    /// <remarks>
    /// Se decide en memoria y no en SQL. Son pocas filas —como mucho una por
    /// unidad y plataforma— y <see cref="FeedRow.Health"/> es una propiedad
    /// derivada: traducirla a una consulta sería escribir dos veces la regla
    /// de «pausado gana a error», y el día que discreparan la tabla y el
    /// filtro dirían cosas distintas de la misma fila.
    /// </remarks>
    public bool Matches(FeedRow row)
    {
        if (UnitId is { } unit && row.UnitId != unit)
            return false;

        if (Platform is { } platform && row.Platform != platform)
            return false;

        if (Health is { } health && row.Health != health)
            return false;

        if (string.IsNullOrWhiteSpace(Search))
            return true;

        var needle = Search.Trim();

        return row.UnitName.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || row.CategoryName.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || PlatformText.Label(row.Platform).Contains(needle, StringComparison.OrdinalIgnoreCase)
            || row.Url.Contains(needle, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>Cómo se llama y se pinta cada plataforma.</summary>
public static class PlatformText
{
    public static IReadOnlyList<D.IcalPlatform> All { get; } =
        [.. Enum.GetValues<D.IcalPlatform>()];

    public static string Label(D.IcalPlatform platform) => platform switch
    {
        D.IcalPlatform.Booking => "Booking",
        D.IcalPlatform.Airbnb => "Airbnb",
        D.IcalPlatform.Expedia => "Expedia",
        _ => "Otra"
    };

    /// <summary>
    /// El color de la etiqueta.
    /// </summary>
    /// <remarks>
    /// No son los colores de marca de cada OTA: la paleta del panel es verde
    /// y teal, y meter el rojo de Airbnb junto al azul de Booking competiría
    /// con las pastillas de estado, que son las que de verdad hay que mirar.
    /// Son tonos suaves del tema, solo para distinguir una fila de otra.
    /// </remarks>
    public static string BadgeClass(D.IcalPlatform platform) => platform switch
    {
        D.IcalPlatform.Booking => "bg-primary-transparent",
        D.IcalPlatform.Airbnb => "bg-danger-transparent",
        D.IcalPlatform.Expedia => "bg-warning-transparent",
        _ => "bg-secondary-transparent"
    };

    public static string Icon(D.IcalPlatform platform) => platform switch
    {
        D.IcalPlatform.Booking => "ti ti-building-skyscraper",
        D.IcalPlatform.Airbnb => "ti ti-home-heart",
        D.IcalPlatform.Expedia => "ti ti-plane",
        _ => "ti ti-world"
    };
}

/// <summary>Cómo se llama y se pinta cada estado.</summary>
public static class HealthText
{
    public static IReadOnlyList<FeedHealth> All { get; } = [.. Enum.GetValues<FeedHealth>()];

    public static string Label(FeedHealth health) => health switch
    {
        FeedHealth.Healthy => "Sincronizado",
        FeedHealth.Failing => "Error",
        FeedHealth.Paused => "Pausado",
        _ => "Sin sincronizar"
    };

    public static string BadgeClass(FeedHealth health) => health switch
    {
        FeedHealth.Healthy => "bg-success-transparent",
        FeedHealth.Failing => "bg-danger-transparent",
        FeedHealth.Paused => "bg-secondary-transparent",
        _ => "bg-info-transparent"
    };

    public static string Icon(FeedHealth health) => health switch
    {
        FeedHealth.Healthy => "ti ti-circle-check",
        FeedHealth.Failing => "ti ti-alert-circle",
        FeedHealth.Paused => "ti ti-player-pause",
        _ => "ti ti-clock"
    };
}

/// <summary>Lo que el modal manda al guardar.</summary>
public sealed record FeedDraft(
    Guid? Id,
    Guid UnitId,
    D.IcalPlatform Platform,
    string Url,
    bool IsActive);

/// <summary>Resultado de pulsar «Probar enlace» en el modal.</summary>
public sealed record UrlProbe(bool Ok, string Message, int Events);
