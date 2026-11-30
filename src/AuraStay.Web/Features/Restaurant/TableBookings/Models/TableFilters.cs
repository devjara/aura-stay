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
/// <remarks>
/// <b><c>Active</c> es el primero y el de por defecto a propósito.</b> La
/// hostess abre esta pantalla para saber quién viene, no para repasar a quién
/// se le canceló: empezar en «Todas» mezcla las bajas con el servicio de esta
/// noche y obliga a filtrar antes de poder leer nada.
/// </remarks>
public enum TableStatusFilter
{
    Active,
    Pending,
    Confirmed,
    Seated,
    Cancelled,
    NoShow,
    All
}

/// <summary>
/// Lo que la barra de filtros deja elegir.
/// </summary>
/// <remarks>
/// <para>
/// Inmutable y emitido hacia arriba, como en el resto del panel: la barra no
/// guarda estado propio, lo manda entero y la página decide.
/// </para>
/// <para>
/// <b><see cref="Date"/> no es opcional.</b> Esta vista es la agenda de un día
/// concreto: sin fecha no hay aforo que calcular ni turno que llenar. Las otras
/// pantallas filtran por rango porque enseñan histórico; esta enseña un
/// servicio.
/// </para>
/// </remarks>
public sealed record TableBookingFilter
{
    public string? Search { get; init; }

    public DateOnly Date { get; init; }

    /// <summary><c>null</c> = todos los restaurantes.</summary>
    public Guid? VenueId { get; init; }

    /// <summary><c>null</c> = todos los turnos.</summary>
    public MealPeriod? Period { get; init; }

    public TableStatusFilter Status { get; init; } = TableStatusFilter.Active;

    /// <summary>Hay algo puesto además de la fecha.</summary>
    /// <remarks>
    /// La fecha no cuenta: siempre hay una, así que si contara el botón de
    /// limpiar estaría encendido desde que se abre la pantalla.
    /// </remarks>
    public bool HasFilters =>
        !string.IsNullOrWhiteSpace(Search)
        || VenueId is not null
        || Period is not null
        || Status != TableStatusFilter.Active;

    /// <summary>El estado pasa el filtro.</summary>
    public bool Matches(TableStatus status) => Status switch
    {
        TableStatusFilter.All => true,
        TableStatusFilter.Active => status is TableStatus.Pending or TableStatus.Confirmed or TableStatus.Seated,
        TableStatusFilter.Pending => status is TableStatus.Pending,
        TableStatusFilter.Confirmed => status is TableStatus.Confirmed,
        TableStatusFilter.Seated => status is TableStatus.Seated,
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
        TableStatusFilter.Cancelled => "Canceladas",
        TableStatusFilter.NoShow => "No-show",
        _ => "Todas"
    };
}
