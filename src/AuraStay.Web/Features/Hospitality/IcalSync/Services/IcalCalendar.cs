using System.Globalization;
using System.Text;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using IcalNetCalendar = Ical.Net.Calendar;

namespace AuraStay.Web.Features.Hospitality.IcalSync.Services;

/// <summary>Un rango de noches ocupadas: <see cref="End"/> es exclusivo, como en todo el modelo.</summary>
public sealed record IcalBusyRange(string Uid, DateOnly Start, DateOnly End, string Summary);

/// <summary>Lo que salió de leer un <c>.ics</c>: los rangos, o el motivo por el que no se pudo.</summary>
public sealed record IcalParseResult(IReadOnlyList<IcalBusyRange> Ranges, string? Error)
{
    public bool Ok => Error is null;
}

/// <summary>
/// Escribir y leer iCalendar (RFC 5545), sin base ni red.
/// </summary>
public static class IcalCalendar
{
    /// <summary>
    /// El sufijo de nuestros UID. Un evento que lo trae es nuestro, devuelto
    /// por la OTA: importarlo bloquearía dos veces las mismas noches.
    /// </summary>
    public const string OwnUidSuffix = "@aurastay";

    /// <summary>Hasta dónde se importa: más allá, ninguna OTA vende y solo engorda la tabla.</summary>
    public const int HorizonDays = 730;

    /// <summary>El tamaño máximo de un <c>.ics</c> remoto.</summary>
    public const int MaxBytes = 5 * 1024 * 1024;

    /// <summary>El calendario que lee la OTA, con CRLF como pide el RFC.</summary>
    public static string Write(string calendarName, IEnumerable<IcalBusyRange> ranges, DateTime nowUtc)
    {
        var sb = new StringBuilder();
        var stamp = nowUtc.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

        Line(sb, "BEGIN:VCALENDAR");
        Line(sb, "VERSION:2.0");
        Line(sb, "PRODID:-//AuraStay//Sincronización iCal//ES");
        Line(sb, "CALSCALE:GREGORIAN");
        Line(sb, "METHOD:PUBLISH");
        Line(sb, $"X-WR-CALNAME:{Escape(calendarName)}");

        foreach (var r in ranges.OrderBy(r => r.Start).ThenBy(r => r.Uid, StringComparer.Ordinal))
        {
            Line(sb, "BEGIN:VEVENT");
            Line(sb, $"UID:{r.Uid}{OwnUidSuffix}");
            Line(sb, $"DTSTAMP:{stamp}");
            Line(sb, $"DTSTART;VALUE=DATE:{r.Start:yyyyMMdd}");

            Line(sb, $"DTEND;VALUE=DATE:{r.End:yyyyMMdd}");
            Line(sb, $"SUMMARY:{Escape(r.Summary)}");
            Line(sb, "TRANSP:OPAQUE");
            Line(sb, "END:VEVENT");
        }

        Line(sb, "END:VCALENDAR");

        return sb.ToString();
    }

    /// <summary>Escapa el texto como pide el RFC: barra, punto y coma, coma y saltos.</summary>
    public static string Escape(string text) =>
        text.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,")
            .Replace("\r\n", "\\n").Replace("\n", "\\n").Replace("\r", "");

    /// <summary>
    /// Escribe una línea plegada a 75 octetos, sin partir un carácter UTF-8.
    /// </summary>
    private static void Line(StringBuilder sb, string line)
    {
        var budget = 75;
        var used = 0;

        foreach (var rune in line.EnumerateRunes())
        {
            var size = rune.Utf8SequenceLength;

            if (used + size > budget)
            {
                sb.Append("\r\n ");

                used = 1;
                budget = 75;
            }

            sb.Append(rune.ToString());
            used += size;
        }

        sb.Append("\r\n");
    }

    /// <summary>
    /// Las noches ocupadas que declara un <c>.ics</c> remoto, a partir de hoy.
    /// </summary>
    public static IcalParseResult Parse(string text, DateOnly today)
    {
        if (string.IsNullOrWhiteSpace(text) || !text.TrimStart('\uFEFF', ' ', '\r', '\n', '\t').StartsWith("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase))
            return new([], "La dirección no devolvió un calendario iCal.");

        IcalNetCalendar? calendar;

        try
        {
            calendar = IcalNetCalendar.Load(MarkMissingUids(text));
        }
        catch (Exception)
        {
            return new([], "El calendario tiene un formato que no se pudo leer.");
        }

        if (calendar is null)
            return new([], "El calendario tiene un formato que no se pudo leer.");

        var horizon = today.AddDays(HorizonDays);
        var ranges = new List<IcalBusyRange>();
        var seen = new HashSet<(string, DateOnly)>();

        foreach (var evt in calendar.Events)
        {
            if (Busy(evt, today, horizon) is not { } range)
                continue;

            if (seen.Add((range.Uid, range.Start)))
                ranges.Add(range);
        }

        return new(ranges, null);
    }

    private static IcalBusyRange? Busy(CalendarEvent evt, DateOnly today, DateOnly horizon)
    {
        if (string.Equals(evt.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase))
            return null;

        if (string.Equals(evt.Transparency, "TRANSPARENT", StringComparison.OrdinalIgnoreCase))
            return null;

        var uid = (evt.Uid ?? "").Trim();

        if (uid == MissingUid)
            uid = "";

        if (uid.EndsWith(OwnUidSuffix, StringComparison.OrdinalIgnoreCase))
            return null;

        if (evt.DtStart is not { } start)
            return null;

        var from = DateOf(start);
        DateOnly to;

        if (evt.DtEnd is { } end)
            to = DateOf(end);
        else if (evt.Duration is { } duration && start.HasTime)
            to = DateOf(start.Add(duration));
        else if (evt.Duration is { } days)
            to = from.AddDays(Math.Max(1, (days.Days ?? 0) + (days.Weeks ?? 0) * 7));
        else
            to = from.AddDays(1);

        if (to <= from)
            to = from.AddDays(1);

        if (to <= today || from >= horizon)
            return null;

        if (uid.Length == 0)
            uid = $"sin-uid-{from:yyyyMMdd}-{to:yyyyMMdd}";

        if (uid.Length > 255)
            uid = uid[..255];

        var summary = (evt.Summary ?? "").Trim();

        return new IcalBusyRange(uid, from, to, summary.Length > 200 ? summary[..200] : summary);
    }

    private const string MissingUid = "x-aurastay-missing-uid";

    /// <summary>
    /// Pone una marca a los eventos que llegan sin <c>UID</c>.
    /// </summary>
    private static string MarkMissingUids(string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n');
        var sb = new StringBuilder(text.Length + 64);
        var inEvent = false;
        var hasUid = false;

        foreach (var line in lines)
        {
            if (line.StartsWith("BEGIN:VEVENT", StringComparison.OrdinalIgnoreCase))
            {
                inEvent = true;
                hasUid = false;
            }
            else if (inEvent && (line.StartsWith("UID:", StringComparison.OrdinalIgnoreCase) || line.StartsWith("UID;", StringComparison.OrdinalIgnoreCase)))
            {
                hasUid = true;
            }
            else if (inEvent && line.StartsWith("END:VEVENT", StringComparison.OrdinalIgnoreCase))
            {
                if (!hasUid)
                    sb.Append("UID:").Append(MissingUid).Append("\r\n");

                inEvent = false;
            }

            sb.Append(line).Append("\r\n");
        }

        return sb.ToString();
    }

    /// <summary>
    /// La fecha local de un valor iCal.
    /// </summary>
    private static DateOnly DateOf(CalDateTime value)
    {
        if (!value.HasTime)
            return value.Date;

        if (value.IsUtc)
            return DateOnly.FromDateTime(value.AsUtc.ToLocalTime());

        return value.Date;
    }
}
