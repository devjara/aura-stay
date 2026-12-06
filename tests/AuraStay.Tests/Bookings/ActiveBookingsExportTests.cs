using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using D = AuraStay.Web.Common.Domain;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Bookings;

/// <summary>
/// El padrón de reservas activas contra SQL Server.
/// </summary>
/// <remarks>
/// El «hoy» de estas pruebas está a más de ocho años: la base es compartida y
/// el padrón trae todo lo que sigue vivo desde ese día, así que hay que
/// quedarse lejos de la semilla y de las fechas de las demás pruebas. Aun
/// así, cada prueba solo mira sus propios folios.
/// </remarks>
[Collection(SqlCollection.Name)]
public sealed class ActiveBookingsExportSqlTests(SqlTestDatabase database)
{
    private static readonly DateOnly Day = DateOnly.FromDateTime(DateTime.Today).AddDays(3000);

    /// <summary>
    /// Entra quien duerme aquí y quien va a llegar. No entra lo cancelado, lo
    /// ya cerrado ni lo que terminó antes de hoy: en una hoja de emergencia
    /// solo estorbaría.
    /// </summary>
    [Fact]
    public async Task The_register_has_live_stays_only()
    {
        var unit = await UnitAsync();
        var inHouse = await BookingAsync(unit, Day.AddDays(-1), Day.AddDays(2), D.BookingStatus.CheckedIn);
        var arriving = await BookingAsync(unit, Day, Day.AddDays(3), D.BookingStatus.Confirmed);
        var leaving = await BookingAsync(unit, Day.AddDays(-2), Day, D.BookingStatus.CheckedIn);
        var upcoming = await BookingAsync(unit, Day.AddDays(5), Day.AddDays(7), D.BookingStatus.Pending);
        var cancelled = await BookingAsync(unit, Day, Day.AddDays(2), D.BookingStatus.Cancelled);
        var closed = await BookingAsync(unit, Day.AddDays(-3), Day.AddDays(1), D.BookingStatus.CheckedOut);
        var past = await BookingAsync(unit, Day.AddDays(-6), Day.AddDays(-2), D.BookingStatus.Confirmed);

        await using var db = database.CreateContext();
        var service = Service(db);
        var rows = (await service.ActiveBookingsAsync(service.Today)).ToDictionary(r => r.BookingCode);

        Assert.Equal(DayMovement.InHouse, rows[inHouse].Movement);
        Assert.Equal(DayMovement.Arrival, rows[arriving].Movement);
        Assert.Equal(DayMovement.Departure, rows[leaving].Movement);
        Assert.Equal(DayMovement.Upcoming, rows[upcoming].Movement);
        Assert.DoesNotContain(cancelled, rows.Keys);
        Assert.DoesNotContain(closed, rows.Keys);
        Assert.DoesNotContain(past, rows.Keys);
    }

    /// <summary>
    /// La fila trae lo que recepción necesita sin sistema: el teléfono con su
    /// lada, el saldo que falta y la hora de la casa si la reserva no pactó
    /// otra. Una reserva de iCal sin huésped dice de dónde vino.
    /// </summary>
    [Fact]
    public async Task A_row_carries_phone_balance_and_house_times()
    {
        var unit = await UnitAsync();
        var withGuest = await BookingAsync(unit, Day.AddDays(10), Day.AddDays(12), D.BookingStatus.Confirmed,
            guest: ("Ana", "Ruiz", "5512345678", "MX"), paid: 400m);
        var fromAirbnb = await BookingAsync(unit, Day.AddDays(14), Day.AddDays(15), D.BookingStatus.Confirmed,
            source: D.BookingSource.AirbnbIcal);

        await using var db = database.CreateContext();
        var service = Service(db);
        var house = await db.Properties.Where(p => p.Id == SeedIds.Property)
            .Select(p => new { p.CheckInTime, p.CheckOutTime }).SingleAsync();
        var rows = (await service.ActiveBookingsAsync(service.Today)).ToDictionary(r => r.BookingCode);

        var ana = rows[withGuest];
        Assert.Equal("Ana Ruiz", ana.Guest);
        Assert.Equal("+52 5512345678", ana.Phone);
        Assert.Equal(600m, ana.Balance);
        Assert.Equal(house.CheckInTime, ana.CheckInTime);
        Assert.Equal(house.CheckOutTime, ana.CheckOutTime);

        Assert.Equal("Sin datos · reserva de Airbnb", rows[fromAirbnb].Guest);
        Assert.Null(rows[fromAirbnb].Phone);
    }

    private ActiveBookingsExport Service(AppDbContext db) =>
        new(db, new FixedProperty(), new FakeTimeProvider(new DateTimeOffset(Day.ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero)));

    private async Task<Guid> UnitAsync()
    {
        await using var db = database.CreateContext();

        return await db.Units.IgnoreQueryFilters()
            .Where(u => u.PropertyId == SeedIds.Property)
            .OrderBy(u => u.Name)
            .Select(u => u.Id)
            .FirstAsync();
    }

    private async Task<string> BookingAsync(Guid unitId, DateOnly from, DateOnly to, D.BookingStatus status,
        (string First, string Last, string Phone, string Country)? guest = null,
        decimal paid = 0m, D.BookingSource source = D.BookingSource.Manual)
    {
        await using var db = database.CreateContext();
        var now = DateTime.UtcNow;

        Guid? guestId = null;
        if (guest is { } g)
        {
            var row = new E.Guest
            {
                Id = Guid.CreateVersion7(),
                PropertyId = SeedIds.Property,
                FirstName = g.First,
                LastName = g.Last,
                Email = $"{Guid.NewGuid():N}@example.com",
                PhoneNational = g.Phone,
                PhoneCountryCode = g.Country,
                CreatedAtUtc = now
            };
            db.Guests.Add(row);
            guestId = row.Id;
        }

        var booking = new E.Booking
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            UnitId = unitId,
            GuestId = guestId,
            BookingCode = $"CNT-{Guid.NewGuid():N}"[..20],
            Source = source,
            CheckIn = from,
            CheckOut = to,
            Adults = 2,
            Status = status,
            Currency = "MXN",
            SubtotalAmount = 1000m,
            TotalAmount = 1000m,
            PaidAmount = paid,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.Bookings.Add(booking);
        await db.SaveChangesAsync();

        return booking.BookingCode;
    }

    private sealed class FixedProperty : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}

/// <summary>
/// El CSV del padrón y la situación de cada fecha, sin base de datos.
/// </summary>
public sealed class ActiveBookingsExportTests
{
    private static ActiveBookingRow Row(string guest = "Ana Ruiz", string? notes = null, decimal balance = 1234.5m) =>
        new("AUR-2026-0001", guest, "+52 5512345678", "Cabaña Coral", DayMovement.Arrival, D.BookingStatus.Confirmed,
            new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 8), new TimeOnly(15, 0), new TimeOnly(11, 0),
            2, 1, balance, "MXN", notes);

    /// <summary>
    /// Punto y coma, decimales con punto y el teléfono tal cual: es lo que
    /// abre bien en un Excel en español.
    /// </summary>
    [Fact]
    public void The_csv_uses_semicolons_and_invariant_numbers()
    {
        var lines = ActiveBookingsExport.BuildCsv([Row()]).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        Assert.StartsWith("Folio;Huesped;Telefono", lines[0]);
        Assert.Equal("AUR-2026-0001;Ana Ruiz;+52 5512345678;Cabaña Coral;Llegada;Confirmada;2026-12-05;15:00;2026-12-08;11:00;2;1;1234.50;MXN;", lines[1]);
    }

    /// <summary>
    /// Un nombre con punto y coma no parte la fila, y un texto que Excel
    /// tomaría por fórmula entra como texto.
    /// </summary>
    [Fact]
    public void The_csv_escapes_separators_and_formulas()
    {
        var csv = ActiveBookingsExport.BuildCsv([Row(guest: "Ruiz; Ana", notes: "=HYPERLINK(\"x\")")]);

        Assert.Contains(";\"Ruiz; Ana\";", csv);
        Assert.Contains(";\"'=HYPERLINK(\"\"x\"\")\"", csv);
    }

    /// <summary>
    /// Llegar gana a todo; salir, a dormir aquí; lo que empieza después es
    /// una llegada futura.
    /// </summary>
    [Theory]
    [InlineData(0, 3, DayMovement.Arrival)]
    [InlineData(-2, 0, DayMovement.Departure)]
    [InlineData(-1, 2, DayMovement.InHouse)]
    [InlineData(4, 6, DayMovement.Upcoming)]
    public void Movement_follows_the_dates(int fromOffset, int toOffset, DayMovement expected)
    {
        var day = new DateOnly(2026, 12, 5);

        Assert.Equal(expected, ActiveBookingsExport.MovementOn(day, day.AddDays(fromOffset), day.AddDays(toOffset)));
    }
}
