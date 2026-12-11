using D = AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Dashboard.Models;

/// <summary>
/// Una mesa del día: una reserva de restaurante. AuraStay no guarda mesas
/// físicas, así que cada reserva es una mesa en el salón de su turno.
/// </summary>
public sealed record FloorTable(
    Guid Id,
    Guid RestaurantId,
    TimeOnly Time,
    string Guest,
    int Party,
    D.TableStatus Status,
    Guid? BookingId,
    string? Unit,
    string? Diet)
{
    /// <summary>Sigue contando para el turno: ni cancelada ni «no llegó».</summary>
    public bool Live => Status is not (D.TableStatus.Cancelled or D.TableStatus.NoShow);

    public bool InHouse => BookingId is not null;
    public bool HasDiet => !string.IsNullOrWhiteSpace(Diet);
}

/// <summary>Un restaurante con su cupo por turno y los turnos que tiene reservados ese día.</summary>
public sealed record FloorRestaurant(Guid Id, string Name, int Capacity, IReadOnlyList<TimeOnly> Turns)
{
    public int DayCapacity => Capacity * Turns.Count;
}

/// <summary>Los cubiertos de un día de la semana, en todos los restaurantes.</summary>
public sealed record FloorDay(DateOnly Day, int Covers, int Tables);

/// <summary>El salón de un día: restaurantes, mesas sin las canceladas y la semana que viene.</summary>
public sealed record RestaurantFloor(
    DateOnly Day,
    IReadOnlyList<FloorRestaurant> Restaurants,
    IReadOnlyList<FloorTable> Tables,
    IReadOnlyList<FloorDay> Week)
{
    public int Covers => Tables.Where(t => t.Live).Sum(t => t.Party);
    public int DayCapacity => Restaurants.Sum(r => r.DayCapacity);
    public int InHouseCovers => Tables.Where(t => t.Live && t.InHouse).Sum(t => t.Party);
}

/// <summary>La vista Restaurante: el salón y los indicadores del restaurante.</summary>
public sealed record DashboardRestaurantView(RestaurantFloor Floor, IReadOnlyList<DashboardKpi> Kpis);

/// <summary>Una mesa abierta en su propia pantalla, con quién viene y las demás mesas de su turno.</summary>
public sealed record DashboardTableToday(
    FloorTable Table,
    string Restaurant,
    string? BookingCode,
    IReadOnlyList<StayPerson> People,
    IReadOnlyList<FloorTable> SameTurn);
