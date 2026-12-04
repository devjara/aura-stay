using AuraStay.Web.Features.Hospitality.Availability.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Availability.Services;

/// <summary>
/// Arma la cinta del calendario a partir de reservas, bloqueos y retenciones
/// ya leídos.
/// </summary>
/// <remarks>
/// Pura y estática: la usan el servicio contra SQL (<see cref="AvailabilityService"/>)
/// y el de la semilla (<see cref="AvailabilityMockService"/>), para que la
/// cinta se pinte igual venga de donde venga. Una cancelada no ocupa la unidad
/// y no debe llegar aquí.
/// </remarks>
public static class TapeChartBuilder
{
    public static TapeChartData Build(
        AvailabilityFilter filter,
        IReadOnlyList<Unit> allUnits,
        IReadOnlyList<Booking> live,
        IReadOnlyList<ManualBlock> blocks,
        IReadOnlyList<AvailabilityHold> holds,
        DateOnly today,
        DateTime now)
    {
        var windowStart = filter.Anchor;
        var days = filter.Days;

        var units = allUnits
            .Where(u => filter.Family is null || u.Family() == filter.Family)
            .ToList();

        var activeHolds = holds.Where(h => !h.IsExpired(now)).ToList();

        var rows = units
            .Select(unit => BuildRow(unit, live, blocks, activeHolds, windowStart, days, today, now))
            .ToList();

        var columns = BuildColumns(live, blocks, activeHolds, units, windowStart, days, today);

        return new TapeChartData(columns, rows, BuildSummary(columns, live, blocks, activeHolds, units, today));
    }

    private static TapeRow BuildRow(
        Unit unit,
        IReadOnlyList<Booking> live,
        IReadOnlyList<ManualBlock> blocks,
        IReadOnlyList<AvailabilityHold> holds,
        DateOnly windowStart,
        int days,
        DateOnly today,
        DateTime now)
    {
        var segments = new List<TapeSegment>();

        foreach (var booking in live.Where(b => b.UnitName == unit.Name))
        {
            if (TapeSegment.Place(booking.CheckIn, booking.CheckOut, windowStart, days) is not { } geo)
                continue;

            segments.Add(new TapeSegment
            {
                Kind = SegmentKind.Booking,
                SourceId = booking.Id,
                UnitName = unit.Name,
                Label = ShortName(booking.GuestName),
                From = booking.CheckIn,
                To = booking.CheckOut,
                Offset = geo.Offset,
                Width = geo.Width,
                ClippedStart = geo.ClippedStart,
                ClippedEnd = geo.ClippedEnd,
                ToneClass = SourceTone(booking.Source),
                Icon = booking.Source.Icon(),
                Flagged = booking.IsActive && !booking.IsFullyPaid,
                Tooltip = BookingTooltip(booking)
            });
        }

        foreach (var block in blocks.Where(b => b.UnitName == unit.Name))
        {
            if (TapeSegment.Place(block.From, block.To, windowStart, days) is not { } geo)
                continue;

            segments.Add(new TapeSegment
            {
                Kind = SegmentKind.Block,
                SourceId = block.Id,
                UnitName = unit.Name,
                Label = block.Kind.Label(),
                From = block.From,
                To = block.To,
                Offset = geo.Offset,
                Width = geo.Width,
                ClippedStart = geo.ClippedStart,
                ClippedEnd = geo.ClippedEnd,
                ToneClass = "tape-block",
                Icon = block.Kind.Icon(),
                Tooltip = $"{block.Kind.Label()} · {block.From:dd MMM} – {block.To:dd MMM} · "
                          + $"{block.Nights} noche{(block.Nights == 1 ? "" : "s")}"
                          + (string.IsNullOrWhiteSpace(block.Note) ? "" : $"\n{block.Note}")
            });
        }

        foreach (var hold in holds.Where(h => h.UnitName == unit.Name))
        {
            if (TapeSegment.Place(hold.From, hold.To, windowStart, days) is not { } geo)
                continue;

            var minutes = hold.MinutesLeft(now);

            segments.Add(new TapeSegment
            {
                Kind = SegmentKind.Hold,
                SourceId = hold.Id,
                UnitName = unit.Name,
                Label = $"{minutes} min",
                From = hold.From,
                To = hold.To,
                Offset = geo.Offset,
                Width = geo.Width,
                ClippedStart = geo.ClippedStart,
                ClippedEnd = geo.ClippedEnd,
                ToneClass = "tape-hold",
                Icon = "ti ti-hourglass-low",
                Flagged = minutes <= 5,
                Tooltip = $"Checkout en proceso en la web · {hold.From:dd MMM} – {hold.To:dd MMM}\n"
                          + $"Se libera en {minutes} min"
                          + (string.IsNullOrWhiteSpace(hold.GuestHint) ? "" : $" · {hold.GuestHint}")
            });
        }

        // Noches vendidas de la ventana: las de reserva, no las bloqueadas.
        var bookedNights = 0;
        for (var i = 0; i < days; i++)
        {
            var night = windowStart.AddDays(i);
            if (live.Any(b => b.UnitName == unit.Name && b.CheckIn <= night && night < b.CheckOut))
                bookedNights++;
        }

        return new TapeRow
        {
            Unit = unit,
            Segments = segments.OrderBy(s => s.Offset).ToList(),
            UnderMaintenance = blocks.Any(b =>
                b.UnitName == unit.Name && b.Kind == BlockKind.Maintenance && b.CoversNight(today)),
            BookedNights = bookedNights
        };
    }

    private static List<DayColumn> BuildColumns(
        IReadOnlyList<Booking> live,
        IReadOnlyList<ManualBlock> blocks,
        IReadOnlyList<AvailabilityHold> holds,
        IReadOnlyList<Unit> units,
        DateOnly windowStart,
        int days,
        DateOnly today)
    {
        var columns = new List<DayColumn>(days);

        for (var i = 0; i < days; i++)
        {
            var night = windowStart.AddDays(i);

            // Una unidad cuenta como ocupada esa noche por cualquier motivo:
            // vendida, bloqueada o retenida. Lo que recepción puede ofrecer es
            // lo que queda, y da igual por qué no está.
            var occupied = units.Count(u =>
                live.Any(b => b.UnitName == u.Name && b.CheckIn <= night && night < b.CheckOut) ||
                blocks.Any(b => b.UnitName == u.Name && b.CoversNight(night)) ||
                holds.Any(h => h.UnitName == u.Name && h.CoversNight(night)));

            columns.Add(new DayColumn(
                Date: night,
                IsToday: night == today,
                IsPast: night < today,
                Occupied: occupied,
                Total: units.Count));
        }

        return columns;
    }

    private static AvailabilitySummary BuildSummary(
        IReadOnlyList<DayColumn> columns,
        IReadOnlyList<Booking> live,
        IReadOnlyList<ManualBlock> blocks,
        IReadOnlyList<AvailabilityHold> holds,
        IReadOnlyList<Unit> units,
        DateOnly today)
    {
        if (columns.Count == 0 || units.Count == 0)
            return AvailabilitySummary.Empty;

        // Ocupación del periodo = noches ocupadas / noches disponibles.
        var occupiedNights = columns.Sum(c => c.Occupied);
        var totalNights = columns.Count * units.Count;

        // "Libres hoy" siempre mira hoy, aunque se esté viendo otra ventana:
        // es el dato que recepción necesita para contestar el teléfono.
        var freeToday = units.Count(u =>
            !live.Any(b => b.UnitName == u.Name && b.CheckIn <= today && today < b.CheckOut) &&
            !blocks.Any(b => b.UnitName == u.Name && b.CoversNight(today)) &&
            !holds.Any(h => h.UnitName == u.Name && h.CoversNight(today)));

        var first = columns[0].Date;
        var last = columns[^1].Date;

        return new AvailabilitySummary(
            OccupancyPercent: (int)Math.Round(occupiedNights * 100d / totalNights),
            FreeToday: freeToday,
            ActiveBlocks: blocks.Count(b =>
                units.Any(u => u.Name == b.UnitName) && b.OverlapsRange(first, last)));
    }

    /// <summary>
    /// "Bruno Vargas" cabe; "María Fernanda De la Torre" no. Se queda con el
    /// nombre de pila y el primer apellido, que es como lo dice recepción.
    /// </summary>
    private static string ShortName(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length <= 2 ? fullName : $"{parts[0]} {parts[1]}";
    }

    private static string SourceTone(BookingSource source) => source switch
    {
        BookingSource.WebDirect => "tape-web",
        BookingSource.BookingIcal => "tape-booking",
        BookingSource.AirbnbIcal => "tape-airbnb",
        _ => "tape-manual"
    };

    private static string BookingTooltip(Booking booking)
    {
        var nights = booking.Nights == 1 ? "1 noche" : $"{booking.Nights} noches";
        var balance = booking.IsFullyPaid ? "Liquidada" : $"Saldo {Money.Format(booking.Balance)}";

        return $"{booking.Code} · {booking.GuestName}\n"
               + $"{booking.CheckIn:dd MMM} – {booking.CheckOut:dd MMM} · {nights}\n"
               + $"{booking.Status.Label()} · {booking.Source.Label()} · {balance}";
    }
}
