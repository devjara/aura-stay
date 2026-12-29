using AuraStay.Web.Features.Dashboard.Models;

namespace AuraStay.Web.Features.Hospitality.Cleaning.Models;

/// <summary>Cómo está una unidad para Limpieza. <c>None</c> = hoy no toca decir nada.</summary>
public enum CleaningState
{
    None,
    Dirty,
    InProgress,
    Ready
}

/// <summary>Lo que se hizo con una limpieza.</summary>
public enum CleaningAction
{
    Started,
    Finished,
    Reopened
}

/// <summary>La última limpieza de una unidad, con el nombre de quien la empezó o la terminó.</summary>
public sealed record CleaningRecord(Guid UnitId, DateTime DirtyAtUtc, bool AfterStay, DateTime? StartedAtUtc, DateTime? ReadyAtUtc, string? By)
{
    public bool Open => ReadyAtUtc is null;
}

/// <summary>Una unidad en la pestaña Limpieza: su día, su estado y lo que hay que preparar. Sin huésped ni saldo.</summary>
public sealed record CleaningUnit(
    Guid Id,
    string Name,
    string Category,
    string Image,
    DoorState Door,
    CleaningState State,
    string Since,
    int? People = null,
    TimeOnly? Arrival = null,
    DateOnly? Departure = null,
    string? Prepare = null)
{
    public bool Pending => State is CleaningState.Dirty or CleaningState.InProgress;

    /// <summary>Alguien llega hoy a esta unidad.</summary>
    public bool ArrivesToday => Door is DoorState.Arriving or DoorState.Turnover;
}

/// <summary>La pestaña Limpieza de un día.</summary>
public sealed record CleaningBoard(DateOnly Day, DateTime ReadAtUtc, IReadOnlyList<CleaningUnit> Units)
{
    public int Arrivals => Units.Count(u => u.ArrivesToday);
    public int ArrivalsReady => Units.Count(u => u.ArrivesToday && u.State == CleaningState.Ready);
}

/// <summary>Un cambio recién hecho, con lo necesario para deshacerlo si nadie lo tocó después.</summary>
public sealed record CleaningChange(Guid CleaningId, Guid UnitId, string UnitName, CleaningAction Action, byte[] Version);
