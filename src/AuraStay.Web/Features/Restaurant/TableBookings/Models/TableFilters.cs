using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Restaurant.TableBookings.Models;

/// <summary>Cómo se ve la agenda del día.</summary>
public enum TableViewMode
{
    /// <summary>Una fila por reserva, ordenada por hora.</summary>
    Table,

    /// <summary>Agrupada por restaurante y horario, con el cupo a la vista.</summary>
    Agenda
}

/// <summary>
/// Qué estados deja pasar el filtro.
/// </summary>
public enum TableStatusFilter
{
    Active,
    Pending,
    Confirmed,
    Seated,
    Released,
    Cancelled,
    NoShow,
    All
}

/// <summary>
/// Lo que la barra de filtros deja elegir.
/// </summary>
public sealed record TableBookingFilter
{
    public string? Search { get; init; }

    public DateOnly Date { get; init; }

    /// <summary><c>null</c> = todos los restaurantes.</summary>
    public Guid? VenueId { get; init; }

    /// <summary><c>null</c> = todos los servicios.</summary>
    public Guid? ServiceId { get; init; }

    public TableStatusFilter Status { get; init; } = TableStatusFilter.Active;

    /// <summary>Hay algo puesto además de la fecha.</summary>
    public bool HasFilters =>
        !string.IsNullOrWhiteSpace(Search)
        || VenueId is not null
        || ServiceId is not null
        || Status != TableStatusFilter.Active;

    /// <summary>El estado pasa el filtro.</summary>
    public bool Matches(TableStatus status) => Status switch
    {
        TableStatusFilter.All => true,
        TableStatusFilter.Active => status is TableStatus.Pending or TableStatus.Confirmed or TableStatus.Seated,
        TableStatusFilter.Pending => status is TableStatus.Pending,
        TableStatusFilter.Confirmed => status is TableStatus.Confirmed,
        TableStatusFilter.Seated => status is TableStatus.Seated,
        TableStatusFilter.Released => status is TableStatus.Released,
        TableStatusFilter.Cancelled => status is TableStatus.Cancelled,
        _ => status is TableStatus.NoShow
    };

    /// <summary>Deja la fecha y limpia lo demás.</summary>
    public TableBookingFilter Cleared() => new() { Date = Date };
}

/// <summary>Las etiquetas de los desplegables.</summary>
public static class TableFilterText
{
    public static readonly TableStatusFilter[] AllStatuses = Enum.GetValues<TableStatusFilter>();

    public static string Label(this TableStatusFilter filter) => filter switch
    {
        TableStatusFilter.Active => "Activas (Pendiente, Confirmada, Sentada)",
        TableStatusFilter.Pending => "Pendientes",
        TableStatusFilter.Confirmed => "Confirmadas",
        TableStatusFilter.Seated => "Sentadas",
        TableStatusFilter.Released => "Liberadas (ya pagaron)",
        TableStatusFilter.Cancelled => "Canceladas",
        TableStatusFilter.NoShow => "No-show",
        _ => "Todas"
    };
}
