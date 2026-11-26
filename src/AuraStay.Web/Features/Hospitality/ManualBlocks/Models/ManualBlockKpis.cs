namespace AuraStay.Web.Features.Hospitality.ManualBlocks.Models;

/// <summary>
/// Las cuatro cifras de la tira de KPIs.
/// </summary>
/// <remarks>
/// Se calculan sobre <b>todos</b> los bloqueos, no sobre los filtrados. Un KPI
/// que cambia al tocar un filtro no sirve para decidir nada: "unidades
/// bloqueadas hoy" tiene que decir 2 aunque la tabla esté enseñando solo
/// mantenimiento.
/// </remarks>
public sealed record ManualBlockKpis(
    /// <summary>Unidades distintas fuera de venta esta noche, por cualquier motivo.</summary>
    int BlockedUnitsToday,

    /// <summary>Bloqueos que empiezan en los próximos 30 días.</summary>
    int ScheduledNext30,

    /// <summary>
    /// Noches de inventario perdidas en el mes en curso, recortadas al mes.
    /// </summary>
    int NightsOffSaleThisMonth,

    /// <summary>De los activos hoy, cuántos son por mantenimiento.</summary>
    int UnderMaintenanceToday)
{
    public static readonly ManualBlockKpis Empty = new(0, 0, 0, 0);
}
