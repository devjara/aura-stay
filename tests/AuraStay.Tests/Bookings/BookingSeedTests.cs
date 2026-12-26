using AuraStay.Web.Common.Input;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using Xunit;
using Xunit.Abstractions;

namespace AuraStay.Tests.Bookings;

/// <summary>
/// Las reservas que se siembran en la base de pruebas son variadas y coherentes.
/// </summary>
public class BookingSeedTests(ITestOutputHelper output)
{
    [Fact]
    public void Seed_covers_all_four_sources()
    {
        var seed = new BookingSeed();
        var all = seed.Bookings;

        var bySource = all
            .GroupBy(b => b.Source)
            .ToDictionary(g => g.Key, g => g.Count());

        foreach (var (source, count) in bySource.OrderByDescending(kv => kv.Value))
            output.WriteLine($"{source,-14} {count}");

        Assert.Equal(4, bySource.Count);
    }

    [Fact]
    public void Seed_covers_all_five_statuses()
    {
        var seed = new BookingSeed();
        var all = seed.Bookings;

        var byStatus = all
            .GroupBy(b => b.Status)
            .ToDictionary(g => g.Key, g => g.Count());

        foreach (var (status, count) in byStatus.OrderByDescending(kv => kv.Value))
            output.WriteLine($"{status,-12} {count}");

        Assert.Equal(5, byStatus.Count);
    }

    [Fact]
    public void The_current_month_has_enough_volume_for_the_view()
    {
        var seed = new BookingSeed();

        var (from, to) = new BookingFilter { Preset = DateRangePreset.ThisMonth }.ResolveRange(seed.Today);
        var thisMonth = seed.Bookings.Where(b => b.OverlapsRange(from, to)).ToList();

        output.WriteLine($"Reservas en el mes en curso: {thisMonth.Count}");

        var sources = thisMonth.GroupBy(b => b.Source).ToDictionary(g => g.Key, g => g.Count());
        foreach (var (source, count) in sources)
            output.WriteLine($"  {source,-14} {count}");

        Assert.True(thisMonth.Count >= 16, $"Solo {thisMonth.Count} reservas en el mes en curso.");

        Assert.True(sources.Count >= 3, $"Solo {sources.Count} orígenes distintos en el mes.");
    }

    [Fact]
    public void No_unit_is_double_booked()
    {
        var seed = new BookingSeed();
        var active = seed.Bookings
            .Where(b => b.Status != BookingStatus.Cancelled)
            .ToList();

        var clashes =
            (from a in active
             from b in active
             where a.Id != b.Id
                   && a.UnitName == b.UnitName
                   && a.CheckIn < b.CheckOut && b.CheckIn < a.CheckOut
             select $"{a.Code} vs {b.Code} en {a.UnitName}")
            .ToList();

        Assert.Empty(clashes);
    }

    [Fact]
    public void The_amounts_match_the_breakdown()
    {
        var seed = new BookingSeed();

        foreach (var b in seed.Bookings)
        {
            var expected = b.RoomSubtotal - b.DiscountAmount + b.AddonsTotal + b.Taxes;

            Assert.Equal(expected, b.Total);
            Assert.Equal(b.Total - b.Paid, b.Balance);
            Assert.InRange(b.PaidPercent, 0, 100);
        }
    }


    [Fact]
    public void Companions_never_exceed_the_declared_occupancy()
    {
        var seed = new BookingSeed();
        var all = seed.Bookings;

        foreach (var b in all)
        {
            Assert.True(
                b.Companions.Count <= b.GuestCount - 1,
                $"{b.Code}: {b.Companions.Count} acompañantes para {b.GuestCount} personas.");

            Assert.True(b.Companions.Count(c => c.IsChild) <= b.Children, $"{b.Code}: demasiados menores.");
            Assert.All(b.Companions, c => Assert.False(string.IsNullOrWhiteSpace(c.Name)));
        }

        var conRoster = all.Count(b => b.Companions.Count > 0);
        var incompletos = all.Count(b => b.IsGroup && !b.HasFullRoster);
        output.WriteLine($"Con acompañantes: {conRoster} de {all.Count}");
        output.WriteLine($"Grupos con lista incompleta: {incompletos}");

        Assert.True(conRoster > 0, "Ninguna reserva trae acompañantes.");
        Assert.True(incompletos > 0, "Ninguna reserva muestra el aviso de nombres pendientes.");
    }
}

public class BookingSeedPhoneTests
{
    private static IReadOnlyList<Booking> Load() => new BookingSeed().Bookings;

    [Fact]
    public void There_are_guests_from_several_countries()
    {
        var bookings = Load();
        var countries = bookings.Select(b => b.GuestPhoneCountry).Distinct().ToList();

        Assert.True(countries.Count >= 5, $"Solo salieron {countries.Count} países: {string.Join(", ", countries)}");
        Assert.Contains("MX", countries);
    }

    [Fact]
    public void Every_seeded_phone_is_complete_for_its_country()
    {
        var bookings = Load();

        var broken = bookings
            .Where(b => !InputSanitizer.IsCompletePhone(b.GuestPhone, b.PhoneCountry))
            .Select(b => $"{b.Code} {b.GuestPhoneCountry} '{b.GuestPhone}'")
            .ToList();

        Assert.Empty(broken);
    }

    [Fact]
    public void Phones_are_digits_only_without_the_dialling_code()
    {
        var bookings = Load();

        foreach (var booking in bookings)
        {
            Assert.True(booking.GuestPhone.All(char.IsAsciiDigit),
                $"{booking.Code} guarda '{booking.GuestPhone}' con algo que no es dígito.");

            Assert.DoesNotContain('+', booking.GuestPhone);
        }
    }

    [Fact]
    public void Everyone_can_be_reached_on_whatsapp()
    {
        var bookings = Load();

        Assert.All(bookings, b => Assert.True(b.HasReachablePhone, $"{b.Code} no da enlace."));
        Assert.All(bookings, b => Assert.StartsWith("+", b.PhoneDisplay));
    }
}
