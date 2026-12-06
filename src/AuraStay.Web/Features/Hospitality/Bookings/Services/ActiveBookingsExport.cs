using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using Microsoft.EntityFrameworkCore;
using D = AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>
/// El padrón de reservas activas en CSV: lo que está en casa y lo que va a
/// llegar, para atender con una hoja de cálculo si el sistema no está
/// disponible.
/// </summary>
/// <remarks>
/// <para>
/// <b>Datos reales, contra SQL Server.</b> Nació en la pantalla de
/// continuidad, que se retiró; el padrón se quedó aquí, junto a las reservas.
/// La hoja del día impresa es <c>ReportingService.DaySheetAsync</c>.
/// </para>
/// <para>
/// <b>El aislamiento no está aquí.</b> <c>core.Bookings</c>, <c>core.Units</c>
/// y <c>core.Guests</c> llevan filtro global por propiedad, así que ninguna
/// lectura nombra <c>PropertyId</c>. Solo se pide para las horas de la casa,
/// y <c>core.Properties</c> no tiene filtro.
/// </para>
/// </remarks>
public sealed class ActiveBookingsExport(AppDbContext db, ITenantContext tenant, TimeProvider clock)
{
    private Guid PropertyId => tenant.PropertyId
        ?? throw new InvalidOperationException("Selecciona una propiedad para descargar su padrón de reservas.");

    /// <summary>Hoy, en la hora del servidor: la misma que usa recepción.</summary>
    public DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    /// <summary>
    /// Toda reserva viva desde <paramref name="day"/>: las que están en casa y
    /// las que van a llegar.
    /// </summary>
    /// <remarks>
    /// Es el padrón para llevarse en una hoja de cálculo antes de un corte.
    /// Fuera lo cancelado y lo ya cerrado.
    /// </remarks>
    public async Task<IReadOnlyList<ActiveBookingRow>> ActiveBookingsAsync(DateOnly day, CancellationToken ct = default)
    {
        var property = await PropertyAsync(ct);

        var rows = await RowsAsync(b => b.Status != D.BookingStatus.Cancelled
                                        && b.Status != D.BookingStatus.CheckedOut
                                        && b.CheckOut >= day,
            property, day, ct);

        return rows
            .OrderBy(r => r.CheckIn)
            .ThenBy(r => r.Unit, StringComparer.CurrentCulture)
            .ToList();
    }

    private async Task<(string Name, TimeOnly CheckIn, TimeOnly CheckOut)> PropertyAsync(CancellationToken ct)
    {
        var id = PropertyId;
        var property = await db.Properties.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new { p.Name, p.CheckInTime, p.CheckOutTime })
            .SingleAsync(ct);

        return (property.Name, property.CheckInTime, property.CheckOutTime);
    }

    private async Task<List<ActiveBookingRow>> RowsAsync(
        System.Linq.Expressions.Expression<Func<Common.Persistence.Entities.Booking, bool>> filter,
        (string Name, TimeOnly CheckIn, TimeOnly CheckOut) property, DateOnly day, CancellationToken ct)
    {
        var bookings = await (from b in db.Bookings.AsNoTracking().Where(filter)
                              join u in db.Units.AsNoTracking() on b.UnitId equals u.Id
                              join g in db.Guests.AsNoTracking() on b.GuestId equals g.Id into guests
                              from g in guests.DefaultIfEmpty()
                              select new
                              {
                                  b.BookingCode,
                                  b.Source,
                                  FirstName = g == null ? null : g.FirstName,
                                  LastName = g == null ? null : g.LastName,
                                  PhoneNational = g == null ? null : g.PhoneNational,
                                  PhoneCountryCode = g == null ? null : g.PhoneCountryCode,
                                  Unit = u.Name,
                                  b.Status,
                                  b.CheckIn,
                                  b.CheckOut,
                                  b.CheckInTime,
                                  b.CheckOutTime,
                                  b.Adults,
                                  b.Children,
                                  b.TotalAmount,
                                  b.PaidAmount,
                                  b.Currency,
                                  b.SpecialRequests
                              })
            .ToListAsync(ct);

        return bookings.Select(b => new ActiveBookingRow(
                b.BookingCode,
                GuestName(b.FirstName, b.LastName, b.Source),
                Phone(b.PhoneNational, b.PhoneCountryCode),
                b.Unit,
                MovementOn(day, b.CheckIn, b.CheckOut),
                b.Status,
                b.CheckIn,
                b.CheckOut,
                b.CheckInTime ?? property.CheckIn,
                b.CheckOutTime ?? property.CheckOut,
                b.Adults,
                b.Children,
                Math.Max(0m, b.TotalAmount - b.PaidAmount),
                b.Currency,
                string.IsNullOrWhiteSpace(b.SpecialRequests) ? null : b.SpecialRequests.Trim()))
            .ToList();
    }

    /// <summary>
    /// El padrón en CSV, listo para abrir en Excel.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Punto y coma y números en cultura invariante, como el CSV de Pagos: en
    /// un Excel en español la coma es el separador decimal.
    /// </para>
    /// <para>
    /// Un texto que empieza por <c>=</c>, <c>+</c>, <c>-</c> o <c>@</c> lleva
    /// un apóstrofo delante: Excel lo tomaría por una fórmula, y el nombre o
    /// la nota de una reserva que llega de una OTA no es de fiar. El teléfono
    /// no pasa por ahí: lo arma este servicio con dígitos guardados limpios.
    /// </para>
    /// </remarks>
    public static string BuildCsv(IReadOnlyList<ActiveBookingRow> rows)
    {
        var csv = new System.Text.StringBuilder();

        csv.AppendLine(string.Join(';',
            "Folio", "Huesped", "Telefono", "Unidad", "Situacion", "Estado",
            "Llegada", "Hora de llegada", "Salida", "Hora de salida",
            "Adultos", "Menores", "Saldo pendiente", "Moneda", "Notas"));

        var invariant = System.Globalization.CultureInfo.InvariantCulture;

        foreach (var r in rows)
        {
            csv.AppendLine(string.Join(';',
                Cell(Text(r.BookingCode)),
                Cell(Text(r.Guest)),
                Cell(r.Phone),
                Cell(Text(r.Unit)),
                Cell(ActiveBookingLabels.Movement(r.Movement)),
                Cell(ActiveBookingLabels.Status(r.Status)),
                Cell(r.CheckIn.ToString("yyyy-MM-dd", invariant)),
                Cell(r.CheckInTime.ToString("HH:mm", invariant)),
                Cell(r.CheckOut.ToString("yyyy-MM-dd", invariant)),
                Cell(r.CheckOutTime.ToString("HH:mm", invariant)),
                Cell(r.Adults.ToString(invariant)),
                Cell(r.Children.ToString(invariant)),
                Cell(r.Balance.ToString("0.00", invariant)),
                Cell(r.Currency),
                Cell(Text(r.SpecialRequests))));
        }

        return csv.ToString();
    }

    private static string? Text(string? value) =>
        value is { Length: > 0 } && value[0] is '=' or '+' or '-' or '@' ? "'" + value : value;

    private static string Cell(string? value)
    {
        var text = value ?? "";

        return text.Contains(';') || text.Contains('"') || text.Contains('\n') || text.Contains('\r')
            ? '"' + text.Replace("\"", "\"\"") + '"'
            : text;
    }

    /// <summary>
    /// Qué le toca a una estancia en <paramref name="day"/>.
    /// </summary>
    /// <remarks>
    /// Una estancia de un día para otro que llega y sale el mismo día no
    /// existe (<c>CheckOut &gt; CheckIn</c>), así que llegar gana sin ambigüedad.
    /// </remarks>
    public static DayMovement MovementOn(DateOnly day, DateOnly checkIn, DateOnly checkOut) =>
        checkIn == day ? DayMovement.Arrival
        : checkOut == day ? DayMovement.Departure
        : checkIn > day ? DayMovement.Upcoming
        : DayMovement.InHouse;

    /// <summary>
    /// El nombre para el papel. Una reserva que vino por iCal no trae
    /// huésped: se dice de dónde vino, para que recepción sepa a quién
    /// preguntar.
    /// </summary>
    private static string GuestName(string? first, string? last, D.BookingSource source)
    {
        var name = $"{first} {last}".Trim();
        if (name.Length > 0) return name;

        return source switch
        {
            D.BookingSource.BookingIcal => "Sin datos · reserva de Booking",
            D.BookingSource.AirbnbIcal => "Sin datos · reserva de Airbnb",
            _ => "Sin datos del huésped"
        };
    }

    private static string? Phone(string? national, string? countryIso)
    {
        if (string.IsNullOrWhiteSpace(national)) return null;

        var dial = PhoneCountries.Find(countryIso).DialCode;
        return string.IsNullOrEmpty(dial) ? national : $"+{dial} {national}";
    }
}
