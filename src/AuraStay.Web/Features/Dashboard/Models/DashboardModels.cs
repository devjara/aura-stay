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
    DashboardCash? Cash,
    DashboardCollections? Collections = null,
    DashboardSales? Sales = null,
    DashboardRestaurant? Restaurant = null,
    DashboardEvents? Events = null,
    DashboardTeam? Team = null,
    DashboardLostProperty? LostProperty = null)
{
    /// <summary>Sin propiedad en la sesión no hay nada que enseñar.</summary>
    public static DashboardSnapshot NoProperty(DateOnly day) =>
        new(day, "", "MXN", null, null, null, null, null, null, null, null);

    public bool HasProperty => PropertyName.Length > 0;

    /// <summary>El usuario no ve ningún bloque: la pantalla explica por qué en vez de quedarse en blanco.</summary>
    public bool IsEmpty => FrontDesk is null && Week is null && Revenue is null && Alerts is null && GuestCare is null
        && Luggage is null && Supplies is null && Cash is null && Collections is null && Sales is null
        && Restaurant is null && Events is null && Team is null && LostProperty is null;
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
    decimal RevPar,
    int NightsSold = 0,
    int NightsAvailable = 0,
    double DirectPct = 0,
    decimal CommissionSaved = 0,
    decimal Addons = 0,
    IReadOnlyList<DashboardPoint>? Trend = null,
    bool WeeklyTrend = false,
    string? TopUnit = null,
    decimal TopUnitRevenue = 0,
    string? TopChannel = null,
    double TopChannelPct = 0);

/// <summary>Los avisos sin leer de la campana y los más recientes.</summary>
public sealed record DashboardAlerts(int Unread, IReadOnlyList<AlertCard> Latest);

/// <summary>Atención al huésped: conversaciones por contestar y pedidos en curso.</summary>
public sealed record DashboardGuestCare(int UnreadConversations, int ActiveOrders);

/// <summary>Equipaje en resguardo.</summary>
public sealed record DashboardLuggage(
    int ActiveTickets,
    int PiecesInStorage,
    int OverdueTickets,
    IReadOnlyList<DashboardLuggageTicket>? Tickets = null);

/// <summary>Objetos perdidos sin entregar, con los primeros para la tarjeta.</summary>
public sealed record DashboardLostProperty(int OpenItems, IReadOnlyList<DashboardLostItem>? Items = null, DateTimeOffset? OldestAt = null);

/// <summary>Insumos bajo mínimo, con los primeros nombres para la tarjeta.</summary>
public sealed record DashboardSupplies(int LowItems, int ExhaustedItems, IReadOnlyList<DashboardSupplyAlert> Items);

/// <summary>Un insumo en mínimo o agotado.</summary>
public sealed record DashboardSupplyAlert(
    string Name,
    decimal Stock,
    decimal Minimum,
    bool Exhausted,
    string? Category = null,
    string? Location = null,
    string? Unit = null,
    string? LastBy = null);

/// <summary>El turno de caja abierto, si lo hay. Lo esperado viene vacío mientras la caja está a ciegas.</summary>
public sealed record DashboardCash(bool ShiftOpen, string? ShiftCode, string? OpenedBy, DateTimeOffset? OpenedAt, decimal? ExpectedCash);

/// <summary>
/// Lo cobrado hoy y ayer, con el mismo criterio que Pagos: cobros aplicados
/// menos devoluciones, por el día en que se cobraron.
/// </summary>
public sealed record DashboardCollections(
    decimal Today,
    decimal Yesterday,
    IReadOnlyList<DashboardMethodTotal> ByMethod,
    decimal Outstanding,
    int PendingCount,
    int FailedToday,
    IReadOnlyList<DashboardPoint>? Trend = null,
    IReadOnlyList<DashboardAgingBucket>? Aging = null)
{
    /// <summary>Variación contra ayer en porcentaje; <c>null</c> si ayer no entró nada.</summary>
    public double? DeltaPct => Yesterday == 0m ? null : Math.Round((double)((Today - Yesterday) / Math.Abs(Yesterday)) * 100d, 1);
}

/// <summary>
/// Cuándo llega quien debe: el tramo de la cartera por cobrar según el día de
/// llegada de la reserva, contado desde hoy.
/// </summary>
public enum DashboardAgingSpan
{
    Overdue,
    Today,
    NextWeek,
    NextMonth,
    Later
}

/// <summary>
/// Un tramo de la cartera por cobrar: el saldo pendiente y cuántas reservas lo
/// deben. Los tramos suman lo mismo que <see cref="DashboardCollections.Outstanding"/>.
/// </summary>
public sealed record DashboardAgingBucket(DashboardAgingSpan Span, decimal Amount, int Bookings);

/// <summary>Lo cobrado hoy por un canal.</summary>
public sealed record DashboardMethodTotal(D.PaymentProvider Provider, decimal Net, int Count);

/// <summary>
/// La venta del día: reservas nuevas, cancelaciones, de dónde vienen y lo que
/// sigue sin confirmar en la próxima semana.
/// </summary>
public sealed record DashboardSales(
    int NewBookings,
    decimal NewBookingsValue,
    int Cancellations,
    IReadOnlyList<DashboardSourceCount> BySource,
    int UnconfirmedNextWeek,
    decimal OnTheBooksNextMonth,
    IReadOnlyList<DashboardPoint>? Trend = null);

/// <summary>Reservas creadas hoy por un canal.</summary>
public sealed record DashboardSourceCount(D.BookingSource Source, int Count, decimal Value);

/// <summary>Las mesas del día en todos los restaurantes de la propiedad.</summary>
public sealed record DashboardRestaurant(
    int Reservations,
    int Covers,
    int Seated,
    int Pending,
    int NoShows,
    int Cancelled,
    IReadOnlyList<DashboardTable> Upcoming);

/// <summary>Una reserva de mesa de hoy.</summary>
public sealed record DashboardTable(
    Guid Id,
    string Restaurant,
    TimeOnly Time,
    string GuestName,
    int PartySize,
    D.TableStatus Status,
    bool InHouseGuest,
    string? DietaryNotes);

/// <summary>Agenda del día y solicitudes de eventos privados.</summary>
public sealed record DashboardEvents(
    IReadOnlyList<DashboardActivity> Today,
    int NewInquiries,
    int InReview,
    IReadOnlyList<DashboardPrivateEvent> Upcoming,
    IReadOnlyList<DashboardPoint>? Trend = null);

/// <summary>Una actividad de la agenda de hoy.</summary>
public sealed record DashboardActivity(Guid Id, string Title, TimeOnly Start, TimeOnly? End, string? Location, int? Capacity, bool Published);

/// <summary>Un evento privado confirmado en los próximos treinta días.</summary>
public sealed record DashboardPrivateEvent(Guid Id, string Title, D.PrivateEventType Type, DateOnly Date, int Guests, string ClientName);

/// <summary>Metas del personal en el mes en curso.</summary>
public sealed record DashboardTeam(
    int Goals,
    int Achieved,
    int AtRisk,
    int OffTarget,
    decimal Average,
    IReadOnlyList<DashboardTeamMember> Members,
    IReadOnlyList<DashboardGoal>? Details = null)
{
    /// <summary>Las metas una por una; vacío si el servicio no las mandó.</summary>
    public IReadOnlyList<DashboardGoal> GoalRows => Details ?? [];
}

/// <summary>El avance de una persona del equipo este mes.</summary>
public sealed record DashboardTeamMember(Guid Id, string Name, string Area, string Role, int Goals, int Achieved, decimal Average);

/// <summary>
/// Una meta del mes: de quién es, lo logrado contra lo pedido y cuándo vence.
/// El avance ya viene calculado con la regla de la meta (mínimo o tope).
/// </summary>
public sealed record DashboardGoal(
    Guid Id,
    Guid MemberId,
    string Title,
    string MemberName,
    string Area,
    string Unit,
    decimal Target,
    decimal Actual,
    decimal Progress,
    bool HighPriority,
    bool IsCap,
    DateOnly End);

/// <summary>Un punto de una mini gráfica: su etiqueta, su valor y si es el periodo en curso.</summary>
public sealed record DashboardPoint(string Label, decimal Value, bool Current);

/// <summary>Un folio de equipaje que sigue en bodega.</summary>
public sealed record DashboardLuggageTicket(Guid Id, string Code, string GuestName, string Rack, int Pieces, DateTimeOffset ReceivedAt, bool Overdue);

/// <summary>Un objeto perdido sin entregar, con dónde se encontró y quién lo encontró.</summary>
public sealed record DashboardLostItem(Guid Id, string Code, string Description, string? Area, string FoundBy, DateTimeOffset FoundAt, bool HighValue);
