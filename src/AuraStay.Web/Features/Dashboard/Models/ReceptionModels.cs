using AuraStay.Web.Features.Hospitality.Cleaning.Models;
using AuraStay.Web.Features.Hospitality.Reporting.Models;
using D = AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Dashboard.Models;

/// <summary>La vista del panel: la de siempre para Dirección o la de un área.</summary>
public enum DashboardView
{
    Management,
    Reservations,
    Restaurant,
    Cleaning
}

/// <summary>La forma de la puerta de una unidad, según el precio de su categoría.</summary>
public enum DoorStyle
{
    Standard,
    Premium,
    Suite
}

/// <summary>Lo que dice la puerta de una unidad un día dado.</summary>
public enum DoorState
{
    Free,
    Occupied,
    Arriving,
    Departing,
    Turnover,
    Maintenance,
    Blocked
}

/// <summary>La estancia que ocupa una puerta ese día.</summary>
public sealed record DoorStay(
    Guid BookingId,
    string Code,
    string Guest,
    D.BookingStatus Status,
    int Adults,
    int Children,
    DateOnly CheckIn,
    DateOnly CheckOut,
    decimal Balance,
    bool PortalActive,
    int Wristbands = 0)
{
    public int People => Adults + Children;
    public int Nights => CheckOut.DayNumber - CheckIn.DayNumber;
    public bool InHouse => Status == D.BookingStatus.CheckedIn;

    /// <summary>Ya lleva una pulsera cada persona de la estancia.</summary>
    public bool WristbandsComplete => Wristbands >= People;
}

/// <summary>Una puerta un día: su estado y, si la hay, la estancia.</summary>
public sealed record DoorDay(DateOnly Date, DoorState State, DoorStay? Stay);

/// <summary>Una unidad con su forma de puerta, sus días y cómo va hoy su limpieza.</summary>
public sealed record DoorUnit(Guid Id, string Name, string Category, DoorStyle Style, IReadOnlyList<DoorDay> Days, int CategoryOrder = 0,
    CleaningState Cleaning = CleaningState.None);

/// <summary>Las puertas de la propiedad en los próximos días, empezando hoy.</summary>
public sealed record DashboardDoorMap(DateOnly From, IReadOnlyList<DoorUnit> Units, bool UsesWristbands = false)
{
    public int Days => Units.Count == 0 ? 0 : Units[0].Days.Count;
}

/// <summary>Un lector NFC o escáner QR de la propiedad y si respondió a su última prueba.</summary>
public sealed record DashboardReader(string Name, D.DeviceKind Kind, string Station, bool? Ok);

/// <summary>Los accesos de hoy: portales del huésped, inventario de pulseras y lectores.</summary>
public sealed record DashboardAccess(
    int InHouse,
    int PortalsActive,
    int ArrivalsToday,
    int ArrivalsWithoutPortal,
    int WristbandsReady,
    IReadOnlyList<DashboardReader> Readers,
    int WristbandsWorn = 0,
    int WristbandStock = 0)
{
    /// <summary>La propiedad tiene pulseras en el inventario.</summary>
    public bool UsesWristbands => WristbandStock > 0;

    public int ReadersDown => Readers.Count(r => r.Ok == false);
}

/// <summary>
/// Un indicador del área calculado en vivo contra la meta del catálogo. El avance
/// y el estado salen de la misma regla que las metas del personal.
/// </summary>
public sealed record DashboardKpi(string Key, string Title, string Unit, GoalRule Rule, decimal Actual, decimal Target)
{
    public decimal Progress => Rule == GoalRule.Minimum
        ? Target <= 0 ? 100 : Math.Clamp(Actual / Target * 100, 0, 100)
        : Actual <= Target ? 100 : Actual == 0 ? 100 : Math.Clamp(Target / Actual * 100, 0, 100);

    public GoalStatus Status => TeamGoalRules.Status(Progress);
    public bool IsCap => Rule == GoalRule.Maximum;
}

/// <summary>La vista Reservas: las puertas, los accesos de hoy y los indicadores de Recepción.</summary>
public sealed record DashboardReception(DashboardDoorMap Doors, DashboardAccess Access, IReadOnlyList<DashboardKpi> Kpis);

/// <summary>Quién es una persona de la estancia.</summary>
public enum StayPersonRole
{
    Holder,
    Companion,
    Child,
    Unnamed
}

/// <summary>Una persona alojada en la unidad.</summary>
public sealed record StayPerson(string Name, StayPersonRole Role);

/// <summary>Una línea de un pedido a la habitación.</summary>
public sealed record StayOrderLine(string Name, int Quantity, decimal Total, string Category);

/// <summary>Un pedido a la habitación de la estancia.</summary>
public sealed record StayOrder(
    Guid Id,
    string Code,
    DateTime CreatedAtUtc,
    D.ServiceOrderChannel Channel,
    D.ServiceOrderState State,
    decimal Total,
    bool Charged,
    IReadOnlyList<StayOrderLine> Lines)
{
    public bool Open => State is D.ServiceOrderState.Received or D.ServiceOrderState.InProgress;
}

/// <summary>La estancia de hoy en una unidad, con su gente y sus pedidos.</summary>
public sealed record UnitStay(DoorStay Stay, IReadOnlyList<StayPerson> People, IReadOnlyList<StayOrder> Orders)
{
    public int MissingNames => People.Count(p => p.Role == StayPersonRole.Unnamed);
}

/// <summary>Otra unidad con estancia hoy, para saltar a ella desde el detalle.</summary>
public sealed record UnitLink(Guid Id, string Name, DoorState State);

/// <summary>El detalle de una unidad hoy: su cabaña ilustrada, su estancia y las otras unidades con gente.</summary>
public sealed record DashboardUnitToday(
    Guid UnitId,
    string Name,
    string Category,
    DoorStyle Style,
    DateOnly Day,
    DoorState State,
    UnitStay? Stay,
    IReadOnlyList<UnitLink> Others,
    bool UsesWristbands = false,
    string? CabinImage = null);
