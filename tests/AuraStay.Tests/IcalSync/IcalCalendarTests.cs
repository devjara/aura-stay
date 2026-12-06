using System.Text;
using AuraStay.Web.Features.Hospitality.IcalSync.Services;
using Xunit;

namespace AuraStay.Tests.IcalSync;

/// <summary>
/// Escribir y leer iCalendar sin base ni red: lo que publicamos y lo que
/// aceptamos de una OTA.
/// </summary>
public class IcalCalendarTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);

    /// <summary>
    /// Lo que publicamos cumple el RFC: CRLF, DTSTAMP, texto escapado, líneas
    /// de 75 octetos como mucho y UID con nuestro sufijo.
    /// </summary>
    [Fact]
    public void The_written_calendar_follows_the_rfc()
    {
        var text = IcalCalendar.Write("Cabaña Mar, vista; 1",
            [new IcalBusyRange("booking-1", Today.AddDays(3), Today.AddDays(6), "Reservado")],
            new DateTime(2026, 12, 4, 15, 30, 0, DateTimeKind.Utc));

        Assert.EndsWith("END:VCALENDAR\r\n", text);
        Assert.DoesNotContain("\n", text.Replace("\r\n", ""));
        Assert.Contains("X-WR-CALNAME:Cabaña Mar\\, vista\\; 1\r\n", text);
        Assert.Contains("DTSTAMP:20261204T153000Z\r\n", text);
        Assert.Contains("UID:booking-1@aurastay\r\n", text);
        Assert.Contains("DTSTART;VALUE=DATE:20261207\r\n", text);
        Assert.Contains("DTEND;VALUE=DATE:20261210\r\n", text);
        Assert.All(text.Split("\r\n"), line => Assert.True(Encoding.UTF8.GetByteCount(line) <= 75, line));
    }

    /// <summary>
    /// Una línea larga con acentos se pliega sin partir un carácter, y se
    /// vuelve a leer entera.
    /// </summary>
    [Fact]
    public void A_long_line_is_folded_and_reads_back_whole()
    {
        var name = string.Concat(Enumerable.Repeat("Cabaña ñandú ", 12)).Trim();
        var text = IcalCalendar.Write(name, [new IcalBusyRange("block-1", Today.AddDays(1), Today.AddDays(2), "No disponible")], DateTime.UtcNow);

        Assert.Contains("\r\n ", text);

        var calendar = Ical.Net.Calendar.Load(text)!;
        Assert.Equal(name, calendar.Properties["X-WR-CALNAME"]?.Value);
    }

    /// <summary>
    /// Nuestro propio calendario devuelto por la OTA no se importa: bloquearía
    /// dos veces las mismas noches.
    /// </summary>
    [Fact]
    public void Our_own_events_coming_back_are_ignored()
    {
        var text = IcalCalendar.Write("Unidad", [new IcalBusyRange("booking-1", Today.AddDays(3), Today.AddDays(6), "Reservado")], DateTime.UtcNow);

        var parsed = IcalCalendar.Parse(text, Today);

        Assert.True(parsed.Ok);
        Assert.Empty(parsed.Ranges);
    }

    /// <summary>
    /// Un feed como los de las OTAs: días completos, uno cancelado, uno ya
    /// pasado, uno con hora en UTC, uno con huso, uno sin fin y uno sin UID.
    /// </summary>
    [Fact]
    public void A_typical_ota_feed_becomes_busy_nights()
    {
        const string feed = """
            BEGIN:VCALENDAR
            VERSION:2.0
            PRODID:-//Airbnb Inc//Hosting Calendar 1.0//EN
            BEGIN:VEVENT
            UID:a1@airbnb.com
            DTSTART;VALUE=DATE:20261210
            DTEND;VALUE=DATE:20261213
            SUMMARY:Reserved
            END:VEVENT
            BEGIN:VEVENT
            UID:a2@airbnb.com
            DTSTART;VALUE=DATE:20261215
            DTEND;VALUE=DATE:20261217
            STATUS:CANCELLED
            END:VEVENT
            BEGIN:VEVENT
            UID:a3@airbnb.com
            DTSTART;VALUE=DATE:20261120
            DTEND;VALUE=DATE:20261122
            END:VEVENT
            BEGIN:VEVENT
            UID:a4@airbnb.com
            DTSTART;TZID=America/Mexico_City:20261220T150000
            DTEND;TZID=America/Mexico_City:20261222T110000
            SUMMARY:Airbnb (Not available)
            END:VEVENT
            BEGIN:VEVENT
            UID:a5@airbnb.com
            DTSTART;VALUE=DATE:20261228
            END:VEVENT
            BEGIN:VEVENT
            DTSTART;VALUE=DATE:20270105
            DTEND;VALUE=DATE:20270107
            END:VEVENT
            END:VCALENDAR
            """;

        var parsed = IcalCalendar.Parse(feed.Replace("\n", "\r\n"), Today);

        Assert.True(parsed.Ok);
        Assert.Collection(parsed.Ranges.OrderBy(r => r.Start),
            r => Assert.Equal(("a1@airbnb.com", new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 13), "Reserved"), (r.Uid, r.Start, r.End, r.Summary)),
            r => Assert.Equal(("a4@airbnb.com", new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 22)), (r.Uid, r.Start, r.End)),
            r => Assert.Equal(("a5@airbnb.com", new DateOnly(2026, 12, 28), new DateOnly(2026, 12, 29)), (r.Uid, r.Start, r.End)),
            r => Assert.Equal(("sin-uid-20270105-20270107", new DateOnly(2027, 1, 5)), (r.Uid, r.Start)));
    }

    /// <summary>Algo que no es un calendario se dice claro, sin reventar.</summary>
    [Fact]
    public void Something_that_is_not_a_calendar_is_refused()
    {
        Assert.False(IcalCalendar.Parse("<html><body>Inicia sesión</body></html>", Today).Ok);
        Assert.False(IcalCalendar.Parse("", Today).Ok);
    }

    /// <summary>
    /// La dirección tiene que ser https y sin credenciales, pero no tiene que
    /// acabar en .ics: el enlace de Booking.com no lo hace.
    /// </summary>
    [Fact]
    public void The_feed_address_rules()
    {
        Assert.Null(IcalUrlRules.Validate("https://ical.booking.com/v1/export?t=abc123"));
        Assert.Null(IcalUrlRules.Validate("https://www.airbnb.mx/calendar/ical/123.ics?s=xyz"));
        Assert.NotNull(IcalUrlRules.Validate("http://www.airbnb.mx/calendar/ical/123.ics"));
        Assert.NotNull(IcalUrlRules.Validate("https://user:pass@example.com/cal.ics"));
        Assert.NotNull(IcalUrlRules.Validate("   "));
    }
}
