using AuraStay.Web.Features.Dashboard.Models;
using D = AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Dashboard.Services;

/// <summary>
/// Las reglas de las puertas, sin base de datos: qué forma toca a cada categoría
/// y qué dice una puerta un día dado.
/// </summary>
public static class DoorRules
{
    /// <summary>Una categoría con el precio base promedio de sus unidades activas y, si la hay, la puerta elegida a mano.</summary>
    public sealed record CategoryPrice(Guid Id, decimal AveragePrice, int SortOrder, DoorStyle? Chosen = null);

    /// <summary>
    /// La puerta elegida a mano manda. Las demás van por el orden de precio: la más barata es Estándar, la más cara
    /// Suite si hay tres o más, y las de en medio Premium.
    /// </summary>
    public static IReadOnlyDictionary<Guid, DoorStyle> Styles(IEnumerable<CategoryPrice> categories)
    {
        var ordered = categories.OrderBy(c => c.AveragePrice).ThenBy(c => c.SortOrder).ToList();
        var styles = new Dictionary<Guid, DoorStyle>();
        for (var i = 0; i < ordered.Count; i++)
        {
            styles[ordered[i].Id] = ordered[i].Chosen ?? (i == 0
                ? DoorStyle.Standard
                : ordered.Count >= 3 && i == ordered.Count - 1 ? DoorStyle.Suite : DoorStyle.Premium);
        }
        return styles;
    }

    /// <summary>
    /// El estado de una puerta un día. Una salida ya registrada libera la puerta;
    /// una llegada ya registrada hoy cuenta como ocupada.
    /// </summary>
    public static DoorDay Resolve(DateOnly day, DateOnly today, bool maintenance, bool blocked, IEnumerable<DoorStay> stays)
    {
        if (maintenance) return new(day, DoorState.Maintenance, null);
        if (blocked) return new(day, DoorState.Blocked, null);

        var live = stays.Where(s => s.Status != D.BookingStatus.CheckedOut).ToList();
        var arriving = live.FirstOrDefault(s => s.CheckIn == day);
        var leaving = live.FirstOrDefault(s => s.CheckOut == day);
        var staying = live.FirstOrDefault(s => s.CheckIn < day && s.CheckOut > day);

        if (arriving is not null && leaving is not null) return new(day, DoorState.Turnover, arriving);
        if (arriving is not null)
            return new(day, day == today && arriving.InHouse ? DoorState.Occupied : DoorState.Arriving, arriving);
        if (leaving is not null) return new(day, DoorState.Departing, leaving);
        if (staying is not null) return new(day, DoorState.Occupied, staying);
        return new(day, DoorState.Free, null);
    }

    /// <summary>Una puerta que esa noche tiene a alguien dentro.</summary>
    public static bool SleepsTonight(DoorState state) =>
        state is DoorState.Occupied or DoorState.Arriving or DoorState.Turnover;

    public static string Label(DoorState state) => state switch
    {
        DoorState.Occupied => "Ocupada",
        DoorState.Arriving => "Llega",
        DoorState.Departing => "Sale",
        DoorState.Turnover => "Sale y llega",
        DoorState.Maintenance => "Mantenimiento",
        DoorState.Blocked => "Bloqueada",
        _ => "Libre"
    };

    public static string Tone(DoorState state) => state switch
    {
        DoorState.Occupied => "info",
        DoorState.Arriving => "warning",
        DoorState.Departing or DoorState.Turnover => "orange",
        DoorState.Maintenance => "neutral",
        DoorState.Blocked => "purple",
        _ => "success"
    };

    public static string Label(DoorStyle style) => style switch
    {
        DoorStyle.Suite => "Suite",
        DoorStyle.Premium => "Premium",
        _ => "Estándar"
    };
}
