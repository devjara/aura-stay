using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using Xunit;
using Xunit.Abstractions;

namespace AuraStay.Tests.Bookings;

/// <summary>
/// Comprobaciones sobre el seed de datos de prueba. No validan reglas de
/// negocio reales (todavía no existen), sino que el dataset que ve la vista
/// sea variado, denso y coherente.
/// </summary>
public class BookingMockServiceTests(ITestOutputHelper output)
{
    [Fact]
    public async Task Seed_cubre_los_cuatro_origenes()
    {
        var store = new BookingMockService();
        var all = await AllBookingsAsync(store);

        var bySource = all
            .GroupBy(b => b.Source)
            .ToDictionary(g => g.Key, g => g.Count());

        foreach (var (source, count) in bySource.OrderByDescending(kv => kv.Value))
            output.WriteLine($"{source,-14} {count}");

        Assert.Equal(4, bySource.Count);
    }

    [Fact]
    public async Task Seed_cubre_los_cinco_estados()
    {
        var store = new BookingMockService();
        var all = await AllBookingsAsync(store);

        var byStatus = all
            .GroupBy(b => b.Status)
            .ToDictionary(g => g.Key, g => g.Count());

        foreach (var (status, count) in byStatus.OrderByDescending(kv => kv.Value))
            output.WriteLine($"{status,-12} {count}");

        Assert.Equal(5, byStatus.Count);
    }

    [Fact]
    public async Task Mes_en_curso_tiene_volumen_suficiente_para_la_vista()
    {
        var store = new BookingMockService();

        var thisMonth = await store.QueryAsync(
            new BookingFilter { Preset = DateRangePreset.ThisMonth });

        output.WriteLine($"Reservas en el mes en curso: {thisMonth.Count}");

        var sources = thisMonth.GroupBy(b => b.Source).ToDictionary(g => g.Key, g => g.Count());
        foreach (var (source, count) in sources)
            output.WriteLine($"  {source,-14} {count}");

        // La tabla pagina de 8 en 8: con menos de 2 páginas la demo se ve pobre.
        Assert.True(thisMonth.Count >= 16, $"Solo {thisMonth.Count} reservas en el mes en curso.");

        // Y el mes debe mostrar más de un canal, o los badges parecen rotos.
        Assert.True(sources.Count >= 3, $"Solo {sources.Count} orígenes distintos en el mes.");
    }

    [Fact]
    public async Task Ninguna_unidad_tiene_doble_ocupacion()
    {
        var store = new BookingMockService();
        var active = (await AllBookingsAsync(store))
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
    public async Task Los_importes_cuadran_con_el_desglose()
    {
        var store = new BookingMockService();

        foreach (var b in await AllBookingsAsync(store))
        {
            var expected = b.RoomSubtotal - b.DiscountAmount + b.AddonsTotal + b.Taxes;

            Assert.Equal(expected, b.Total);
            Assert.Equal(b.Total - b.Paid, b.Balance);
            Assert.InRange(b.PaidPercent, 0, 100);
        }
    }


    [Fact]
    public async Task Los_acompanantes_nunca_exceden_la_ocupacion_declarada()
    {
        var store = new BookingMockService();
        var all = await AllBookingsAsync(store);

        foreach (var b in all)
        {
            // El titular ocupa una plaza, así que sobran GuestCount - 1.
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

        // La demo tiene que enseñar los dos casos: lista completa e incompleta.
        Assert.True(conRoster > 0, "Ninguna reserva trae acompañantes.");
        Assert.True(incompletos > 0, "Ninguna reserva muestra el aviso de nombres pendientes.");
    }

    /// <summary>Rango amplio para recuperar todo el seed de una vez.</summary>
    private static Task<IReadOnlyList<Booking>> AllBookingsAsync(BookingMockService store) =>
        store.QueryAsync(new BookingFilter
        {
            Preset = DateRangePreset.Custom,
            CustomFrom = store.Today.AddYears(-2),
            CustomTo = store.Today.AddYears(2)
        });
}

public class BookingSeedPhoneTests
{
    private static Task<IReadOnlyList<Booking>> LoadAsync()
    {
        var store = new BookingMockService();

        return store.QueryAsync(new BookingFilter
        {
            Preset = DateRangePreset.Custom,
            CustomFrom = store.Today.AddYears(-2),
            CustomTo = store.Today.AddYears(2)
        });
    }

    [Fact]
    public async Task Hay_huespedes_de_varios_paises()
    {
        var bookings = await LoadAsync();
        var countries = bookings.Select(b => b.GuestPhoneCountry).Distinct().ToList();

        // Si el seed solo trajera mexicanos, el selector de país no se vería
        // nunca en la demo y la vista mentiría sobre a quién recibe el hotel.
        Assert.True(countries.Count >= 5, $"Solo salieron {countries.Count} países: {string.Join(", ", countries)}");
        Assert.Contains("MX", countries);
    }

    [Fact]
    public async Task Todo_telefono_del_seed_esta_completo_para_su_pais()
    {
        var bookings = await LoadAsync();

        var broken = bookings
            .Where(b => !InputSanitizer.IsCompletePhone(b.GuestPhone, b.PhoneCountry))
            .Select(b => $"{b.Code} {b.GuestPhoneCountry} '{b.GuestPhone}'")
            .ToList();

        Assert.Empty(broken);
    }

    [Fact]
    public async Task Los_telefonos_son_solo_digitos_sin_lada()
    {
        var bookings = await LoadAsync();

        foreach (var booking in bookings)
        {
            Assert.True(booking.GuestPhone.All(char.IsAsciiDigit),
                $"{booking.Code} guarda '{booking.GuestPhone}' con algo que no es dígito.");

            // La lada va en GuestPhoneCountry, no pegada al número.
            Assert.DoesNotContain('+', booking.GuestPhone);
        }
    }

    [Fact]
    public async Task Todos_se_pueden_contactar_por_whatsapp()
    {
        var bookings = await LoadAsync();

        // Ningún país del seed es el comodín, así que todos deben dar enlace.
        Assert.All(bookings, b => Assert.True(b.HasReachablePhone, $"{b.Code} no da enlace."));
        Assert.All(bookings, b => Assert.StartsWith("+", b.PhoneDisplay));
    }
}
