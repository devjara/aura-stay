using System.Globalization;

namespace AuraStay.Web.Features.Events.Agenda.Models;

/// <summary>Una actividad de la agenda, tal y como la pintan la tabla y la semana.</summary>
public sealed record ActivityRow(
    Guid Id,
    string Title,
    string? Description,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly? EndTime,
    string? Location,
    int? Capacity,
    bool IsPublished)
{
    /// <summary>La cultura de la agenda. La misma que la del dinero: es la de la casa.</summary>
    public static CultureInfo Culture { get; } = new("es-MX");

    public bool HasCapacity => Capacity is > 0;

    public string CapacityLabel =>
        Capacity is { } cap ? $"Máx. {cap} personas" : "Acceso libre";

    public string LocationLabel =>
        string.IsNullOrWhiteSpace(Location) ? "Sin ubicación" : Location;

    /// <summary>«07:30 – 08:30», o solo la de inicio si no hay fin.</summary>
    public string TimeLabel =>
        EndTime is { } end
            ? $"{StartTime:HH\\:mm} – {end:HH\\:mm}"
            : $"{StartTime:HH\\:mm}";

    /// <summary>«Vie 27 nov», en minúsculas salvo la inicial del día.</summary>
    public string DateLabel =>
        Culture.TextInfo.ToTitleCase(Date.ToString("ddd dd MMM", Culture)).Replace(".", "");

    /// <summary>
    /// Cuándo cae respecto a hoy.
    /// </summary>
    /// <remarks>
    /// Recibe el día en vez de leer el reloj: la tabla, la tira de
    /// indicadores y la semana se pintan en el mismo render, y si cada una
    /// mirase la hora por su cuenta podrían caer a distinto lado de la
    /// medianoche.
    /// </remarks>
    public ActivityWhen When(DateOnly today) =>
        Date == today ? ActivityWhen.Today
        : Date > today ? ActivityWhen.Upcoming
        : ActivityWhen.Past;
}

public enum ActivityWhen { Today, Upcoming, Past }

public static class WhenText
{
    public static string Label(ActivityWhen when) => when switch
    {
        ActivityWhen.Today => "Hoy",
        ActivityWhen.Upcoming => "Próxima",
        _ => "Pasada"
    };

    public static string BadgeClass(ActivityWhen when) => when switch
    {
        ActivityWhen.Today => "bg-success-transparent",
        ActivityWhen.Upcoming => "bg-info-transparent",
        _ => "bg-light text-muted"
    };
}

/// <summary>Los tramos del desplegable de periodo.</summary>
public enum AgendaPeriod { Today, ThisWeek, Next30Days, Past, All }

public static class PeriodText
{
    public static IReadOnlyList<AgendaPeriod> All { get; } = [.. Enum.GetValues<AgendaPeriod>()];

    public static string Label(AgendaPeriod period) => period switch
    {
        AgendaPeriod.Today => "Hoy",
        AgendaPeriod.ThisWeek => "Esta semana",
        AgendaPeriod.Next30Days => "Próximos 30 días",
        AgendaPeriod.Past => "Pasadas",
        _ => "Todas"
    };
}

/// <summary>Qué se enseña según esté publicada o no.</summary>
public enum AgendaVisibility { All, Published, Drafts }

public static class VisibilityText
{
    public static IReadOnlyList<AgendaVisibility> All { get; } = [.. Enum.GetValues<AgendaVisibility>()];

    public static string Label(AgendaVisibility visibility) => visibility switch
    {
        AgendaVisibility.Published => "Publicadas",
        AgendaVisibility.Drafts => "Borradores",
        _ => "Todas"
    };
}

/// <summary>
/// La semana que enseña el modo agenda.
/// </summary>
/// <remarks>
/// Siempre de lunes a domingo, que es como se lee un cuadrante aquí, y no de
/// domingo a sábado como haría <see cref="DayOfWeek"/> por defecto.
/// </remarks>
public readonly record struct AgendaWeek(DateOnly Monday)
{
    public static AgendaWeek Of(DateOnly day)
    {
        // DayOfWeek pone el domingo en 0; se desplaza para que el lunes sea 0
        // y el domingo 6.
        var offset = ((int)day.DayOfWeek + 6) % 7;

        return new AgendaWeek(day.AddDays(-offset));
    }

    public DateOnly Sunday => Monday.AddDays(6);

    public AgendaWeek Previous => new(Monday.AddDays(-7));

    public AgendaWeek Next => new(Monday.AddDays(7));

    public IEnumerable<DateOnly> Days => Enumerable.Range(0, 7).Select(Monday.AddDays);

    public bool Contains(DateOnly day) => day >= Monday && day <= Sunday;

    /// <summary>
    /// «24 – 30 nov 2026», sin repetir el mes ni el año cuando coinciden.
    /// </summary>
    public string RangeLabel()
    {
        var c = ActivityRow.Culture;

        if (Monday.Month == Sunday.Month)
            return $"{Monday.Day} – {Sunday.Day} {Sunday.ToString("MMM yyyy", c).Replace(".", "")}";

        var from = Monday.ToString("d MMM", c).Replace(".", "");
        var to = Sunday.ToString("d MMM yyyy", c).Replace(".", "");

        return $"{from} – {to}";
    }
}

/// <summary>Lo que la barra de filtros deja elegir.</summary>
public sealed record AgendaFilter
{
    public string Search { get; init; } = "";
    public AgendaPeriod Period { get; init; } = AgendaPeriod.All;
    public string? Location { get; init; }
    public AgendaVisibility Visibility { get; init; } = AgendaVisibility.All;

    public bool HasAny =>
        !string.IsNullOrWhiteSpace(Search)
        || Period != AgendaPeriod.All
        || Location is not null
        || Visibility != AgendaVisibility.All;

    /// <summary>
    /// Si la actividad pasa el filtro.
    /// </summary>
    /// <remarks>
    /// Se decide en memoria. La agenda de un resort son decenas de filas al
    /// mes, y traducir estos predicados a SQL obligaría a escribir dos veces
    /// qué es «esta semana»: aquí y en la consulta. El día que discreparan,
    /// la tabla y el cuadrante semanal enseñarían cosas distintas.
    /// </remarks>
    public bool Matches(ActivityRow row, DateOnly today)
    {
        if (!InPeriod(row.Date, today))
            return false;

        if (Visibility == AgendaVisibility.Published && !row.IsPublished)
            return false;

        if (Visibility == AgendaVisibility.Drafts && row.IsPublished)
            return false;

        if (Location is { } place
            && !string.Equals(row.Location, place, StringComparison.OrdinalIgnoreCase))
            return false;

        if (string.IsNullOrWhiteSpace(Search))
            return true;

        var needle = Search.Trim();

        return row.Title.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || (row.Description?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
            || (row.Location?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    private bool InPeriod(DateOnly date, DateOnly today) => Period switch
    {
        AgendaPeriod.Today => date == today,
        AgendaPeriod.ThisWeek => AgendaWeek.Of(today).Contains(date),
        AgendaPeriod.Next30Days => date >= today && date <= today.AddDays(30),
        AgendaPeriod.Past => date < today,
        _ => true
    };
}

/// <summary>Los cuatro indicadores de la tira.</summary>
public sealed record AgendaKpis(
    int Today,
    int NextSevenDays,
    int Published,
    int Total,
    int WithCapacity)
{
    public static AgendaKpis Empty { get; } = new(0, 0, 0, 0, 0);

    public string PublishedLabel => $"{Published} / {Total}";

    /// <summary>
    /// Cuenta sobre el catálogo entero, no sobre lo que el filtro deja ver.
    /// </summary>
    /// <remarks>
    /// «Próximos 7 días» va de hoy inclusive a hoy+6: siete días contando el
    /// de hoy, que es lo que alguien espera de «la semana que viene» cuando
    /// mira la agenda un martes.
    /// </remarks>
    public static AgendaKpis From(IReadOnlyList<ActivityRow> all, DateOnly today)
    {
        var horizon = today.AddDays(6);

        return new AgendaKpis(
            Today: all.Count(a => a.Date == today),
            NextSevenDays: all.Count(a => a.Date >= today && a.Date <= horizon),
            Published: all.Count(a => a.IsPublished),
            Total: all.Count,
            WithCapacity: all.Count(a => a.HasCapacity));
    }
}

/// <summary>Lo que el modal manda al guardar.</summary>
public sealed record ActivityDraft(
    Guid? Id,
    string Title,
    string? Description,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly? EndTime,
    string? Location,
    int? Capacity,
    bool IsPublished,
    IReadOnlyList<DayOfWeek> RepeatOn)
{
    /// <summary>Sin repetición: el caso normal.</summary>
    public static IReadOnlyList<DayOfWeek> NoRepeat { get; } = [];
}
