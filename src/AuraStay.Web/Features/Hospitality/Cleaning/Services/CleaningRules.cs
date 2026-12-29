using AuraStay.Web.Features.Dashboard.Models;
using AuraStay.Web.Features.Hospitality.Cleaning.Models;

namespace AuraStay.Web.Features.Hospitality.Cleaning.Services;

/// <summary>Las reglas de Limpieza, sin base de datos.</summary>
public static class CleaningRules
{
    /// <summary>
    /// El estado de una unidad hoy. Una limpieza abierta manda; sin ella, solo está lista la que está libre o espera una llegada.
    /// </summary>
    public static CleaningState State(DoorState door, CleaningRecord? last) => last switch
    {
        { Open: true, StartedAtUtc: null } => CleaningState.Dirty,
        { Open: true } => CleaningState.InProgress,
        _ => door is DoorState.Free or DoorState.Arriving ? CleaningState.Ready : CleaningState.None
    };

    /// <summary>El orden de la pestaña: primero lo pendiente con llegada hoy, luego lo demás pendiente, lo listo y lo ocupado.</summary>
    public static int Rank(CleaningUnit unit) => unit switch
    {
        { Pending: true, ArrivesToday: true } => 0,
        { Pending: true } => 1,
        { ArrivesToday: true } => 2,
        { State: CleaningState.Ready } => 3,
        _ => 4
    };

    public static string Label(CleaningState state) => state switch
    {
        CleaningState.Dirty => "Por limpiar",
        CleaningState.InProgress => "Limpiando",
        CleaningState.Ready => "Lista",
        _ => ""
    };

    public static string Tone(CleaningState state) => state switch
    {
        CleaningState.Dirty => "dirty",
        CleaningState.InProgress => "cleaning",
        _ => "ready"
    };

    public static string DoorLabel(DoorState state) => state switch
    {
        DoorState.Arriving => "Llega hoy",
        DoorState.Departing => "Sale hoy",
        DoorState.Turnover => "Sale y llega hoy",
        DoorState.Occupied => "Ocupada",
        DoorState.Maintenance => "Mantenimiento",
        DoorState.Blocked => "Bloqueada",
        _ => "Disponible"
    };

    /// <summary>Desde cuándo está así y quién lo hizo: «Salieron a las 11:05», «Rosa, desde las 10:50».</summary>
    public static string Since(CleaningState state, CleaningRecord? last, DateOnly today, TimeZoneInfo zone)
    {
        if (last is null || state == CleaningState.None) return state == CleaningState.Ready ? "Sin limpieza pendiente" : "";

        return state switch
        {
            CleaningState.Dirty => last.AfterStay ? $"Salieron {At(last.DirtyAtUtc, "a")}" : $"Pendiente {At(last.DirtyAtUtc, "desde")}",
            CleaningState.InProgress => $"{Who(last.By)}, {At(last.StartedAtUtc!.Value, "desde")}",
            _ => $"{Who(last.By)}, {At(last.ReadyAtUtc!.Value, "a")}"
        };

        string At(DateTime utc, string link)
        {
            var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);
            var day = DateOnly.FromDateTime(local);
            var from = link == "desde" ? "desde " : "";
            return day == today ? $"{link} las {local:HH:mm}"
                : day == today.AddDays(-1) ? $"{from}ayer"
                : $"{from}el {local.ToString("d 'de' MMMM", DashboardText.Spanish)}";
        }
    }

    /// <summary>Lo que se avisa al registrar una llegada en una unidad que no está lista. No la impide.</summary>
    public static string ArrivalWarning(CleaningState state) => state == CleaningState.InProgress
        ? "Limpieza la está preparando todavía. ¿Registras la llegada de todos modos?"
        : "Sigue «Por limpiar» desde la última salida. ¿Registras la llegada de todos modos?";

    /// <summary>Lo que se lee al terminar una acción, junto al botón Deshacer.</summary>
    public static string Done(CleaningChange change) => change.Action switch
    {
        CleaningAction.Started => $"Empezaste {change.UnitName}.",
        CleaningAction.Finished => $"{change.UnitName} está lista. Recepción ya lo ve.",
        _ => $"{change.UnitName} vuelve a «Por limpiar»."
    };

    private static string Who(string? name) => name?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "Sin nombre";
}
