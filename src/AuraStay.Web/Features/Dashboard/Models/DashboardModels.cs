using AuraStay.Web.Features.Notifications.Center.Models;
using D = AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Dashboard.Models;

/// <summary>
/// El día de la propiedad en una sola lectura. Cada bloque es <c>null</c> cuando
/// el usuario no tiene permiso de ver su módulo o la propiedad no lo contrató:
/// la pantalla oculta la tarjeta y no muestra un cero engañoso.
/// </summary>
public sealed record DashboardSnapshot(
    DateOnly Day,
    string PropertyName,
    string Currency,
    DashboardFrontDesk? FrontDesk,
    IReadOnlyList<DashboardNight>? Week,
    DashboardRevenue? Revenue,
    DashboardAlerts? Alerts,
    DashboardGuestCare? GuestCare,
    DashboardLuggage? Luggage,
    DashboardSupplies? Supplies,
    DashboardCash? Cash)
{
    /// <summary>Sin propiedad en la sesión no hay nada que enseñar.</summary>
    public static DashboardSnapshot NoProperty(DateOnly day) =>
        new(day, "", "MXN", null, null, null, null, null, null, null, null);

    public bool HasProperty => PropertyName.Length > 0;

    /// <summary>El usuario no ve ningún bloque: la pantalla explica por qué en vez de quedarse en blanco.</summary>
    public bool IsEmpty => FrontDesk is null && Revenue is null && Alerts is null && GuestCare is null
        && Luggage is null && Supplies is null && Cash is null;
}

/// <summary>Recepción hoy: ocupación de esta noche, llegadas y salidas.</summary>
public sealed record DashboardFrontDesk(
    int SellableUnits,
    int OccupiedTonight,
    int OutOfService,
    int GuestsInHouse,
    IReadOnlyList<DashboardStay> Arrivals,
    IReadOnlyList<DashboardStay> Departures)
{
    /// <summary>Unidades ocupadas sobre unidades activas (sin las de mantenimiento ni las inactivas), de 0 a 100.</summary>
    public double OccupancyPct =>
        SellableUnits == 0 ? 0 : Math.Round(OccupiedTonight * 100d / SellableUnits, 1);

    public int ArrivalsPending => Arrivals.Count(a => !a.Done);
    public int DeparturesPending => Departures.Count(d => !d.Done);

    /// <summary>Lo que falta cobrar a quien llega o se va hoy.</summary>
    public decimal BalanceDue => Arrivals.Concat(Departures).Sum(s => s.Balance);
}

/// <summary>Una llegada o una salida del día.</summary>
public sealed record DashboardStay(
    Guid BookingId,
    string BookingCode,
    string GuestName,
    string UnitName,
    D.BookingStatus Status,
    int Adults,
    int Children,
    decimal Balance,
    TimeOnly Time,
    string? Notes,
    bool Done)
{
    /// <summary>Reserva sin confirmar: conviene llamar antes de que llegue.</summary>
    public bool Unconfirmed => Status == D.BookingStatus.Pending;

    public bool IsSettled => Balance <= 0m;
}

/// <summary>Una noche de los próximos siete días.</summary>
public sealed record DashboardNight(DateOnly Date, int Occupied, int Available, int Arrivals)
{
    public double OccupancyPct => Available == 0 ? 0 : Math.Round(Occupied * 100d / Available, 1);
}

/// <summary>Ingresos del mes en curso contra el mismo tramo del mes anterior.</summary>
public sealed record DashboardRevenue(
    decimal MonthToDate,
    decimal PreviousPeriod,
    double? DeltaPct,
    double OccupancyPct,
    decimal Adr,
    decimal RevPar);

/// <summary>Los avisos sin leer de la campana y los más recientes.</summary>
public sealed record DashboardAlerts(int Unread, IReadOnlyList<AlertCard> Latest);

/// <summary>Atención al huésped: conversaciones por contestar y pedidos en curso.</summary>
public sealed record DashboardGuestCare(int UnreadConversations, int ActiveOrders);

/// <summary>Guardaequipaje y objetos perdidos.</summary>
public sealed record DashboardLuggage(int ActiveTickets, int PiecesInStorage, int OverdueTickets, int LostItemsOpen);

/// <summary>Insumos bajo mínimo, con los primeros nombres para la tarjeta.</summary>
public sealed record DashboardSupplies(int LowItems, int ExhaustedItems, IReadOnlyList<DashboardSupplyAlert> Items);

/// <summary>Un insumo en mínimo o agotado.</summary>
public sealed record DashboardSupplyAlert(string Name, decimal Stock, decimal Minimum, bool Exhausted);

/// <summary>El turno de caja abierto, si lo hay.</summary>
public sealed record DashboardCash(bool ShiftOpen, string? ShiftCode, string? OpenedBy, DateTimeOffset? OpenedAt, decimal ExpectedCash);
