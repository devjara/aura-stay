using AuraStay.Web.Features.Hospitality.Availability.Models;
using AuraStay.Web.Features.Hospitality.Availability.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using Xunit;

namespace AuraStay.Tests.Availability;

public class AvailabilityMockServiceTests
{
    private static (AvailabilityMockService Store, BookingMockService Bookings) Build()
    {
        var bookings = new BookingMockService();
        return (new AvailabilityMockService(bookings), bookings);
    }

    private static AvailabilityFilter Window(AvailabilityMockService store, WindowSize size = WindowSize.Fortnight) =>
        new() { Anchor = store.Today, Size = size };

    [Theory]
    [InlineData(WindowSize.Week)]
    [InlineData(WindowSize.Fortnight)]
    [InlineData(WindowSize.Month)]
    public async Task La_rejilla_trae_una_columna_por_dia(WindowSize size)
    {
        var (store, _) = Build();
        var data = await store.BuildChartAsync(Window(store, size));

        Assert.Equal((int)size, data.Days.Count);
        Assert.Equal(store.Today, data.Days[0].Date);
        Assert.Equal(store.Today.AddDays((int)size - 1), data.Days[^1].Date);
    }

    [Fact]
    public async Task Hay_una_fila_por_unidad_y_la_columna_de_hoy_esta_marcada()
    {
        var (store, _) = Build();
        var data = await store.BuildChartAsync(Window(store));

        Assert.Equal(store.Units.Count, data.Rows.Count);
        Assert.Single(data.Days, d => d.IsToday);
        Assert.All(data.Rows, r => Assert.Equal(store.Units.Count, data.Rows.Count));
    }

    [Fact]
    public async Task Dentro_de_una_fila_ninguna_barra_se_encima_con_otra()
    {
        // Es la garantía que sostiene toda la vista: una unidad no puede estar
        // vendida dos veces, y si lo estuviera el calendario lo taparía
        // pintando una barra encima de la otra.
        var (store, _) = Build();

        foreach (var size in new[] { WindowSize.Week, WindowSize.Fortnight, WindowSize.Month })
        {
            foreach (var shift in new[] { -30, 0, 30 })
            {
                var filter = Window(store, size) with { Anchor = store.Today.AddDays(shift) };
                var data = await store.BuildChartAsync(filter);

                foreach (var row in data.Rows)
                {
                    var ordered = row.Segments.OrderBy(s => s.Offset).ToList();

                    for (var i = 1; i < ordered.Count; i++)
                    {
                        var previous = ordered[i - 1];
                        var current = ordered[i];

                        Assert.True(
                            previous.Offset + previous.Width <= current.Offset + 1e-9,
                            $"{row.Unit.Name}: '{previous.Label}' acaba en "
                            + $"{previous.Offset + previous.Width} y '{current.Label}' "
                            + $"empieza en {current.Offset}.");
                    }
                }
            }
        }
    }

    [Fact]
    public async Task Las_reservas_canceladas_no_ocupan_la_unidad()
    {
        var (store, bookings) = Build();

        var all = await bookings.QueryAsync(new BookingFilter
        {
            Preset = DateRangePreset.Custom,
            CustomFrom = store.Today,
            CustomTo = store.Today.AddDays(13)
        });

        var victim = all.First(b => b.Status is BookingStatus.Pending or BookingStatus.Confirmed);

        var before = await store.BuildChartAsync(Window(store));
        var beforeCount = before.Rows
            .First(r => r.Unit.Name == victim.UnitName)
            .Segments.Count(s => s.SourceId == victim.Id);

        Assert.Equal(1, beforeCount);

        await bookings.TransitionAsync(victim.Id, BookingStatus.Cancelled);

        var after = await store.BuildChartAsync(Window(store));
        var afterCount = after.Rows
            .First(r => r.Unit.Name == victim.UnitName)
            .Segments.Count(s => s.SourceId == victim.Id);

        Assert.Equal(0, afterCount);
    }

    [Fact]
    public async Task La_ocupacion_de_una_columna_nunca_pasa_del_total()
    {
        var (store, _) = Build();
        var data = await store.BuildChartAsync(Window(store, WindowSize.Month));

        Assert.All(data.Days, day =>
        {
            Assert.InRange(day.Occupied, 0, day.Total);
            Assert.InRange(day.OccupancyPercent, 0, 100);
        });
    }

    [Fact]
    public async Task El_filtro_de_categoria_deja_solo_su_familia()
    {
        var (store, _) = Build();

        foreach (var family in store.Families)
        {
            var data = await store.BuildChartAsync(Window(store) with { Family = family });

            Assert.NotEmpty(data.Rows);
            Assert.All(data.Rows, r => Assert.Equal(family, r.Family));

            // El total de la columna baja con el filtro: si no, el porcentaje
            // de ocupación estaría mintiendo sobre un inventario que no se ve.
            Assert.All(data.Days, d => Assert.Equal(data.Rows.Count, d.Total));
        }
    }

    [Fact]
    public async Task El_seed_deja_un_mantenimiento_activo_hoy()
    {
        // Es lo que enciende el punto rojo junto al nombre de la unidad. Sin
        // un caso en los datos de prueba, ese detalle no se vería nunca.
        var (store, _) = Build();
        var data = await store.BuildChartAsync(Window(store));

        Assert.Contains(data.Rows, r => r.UnderMaintenance);
    }

    [Fact]
    public async Task El_seed_deja_bloqueos_y_retenciones_visibles()
    {
        var (store, _) = Build();
        var data = await store.BuildChartAsync(Window(store));

        var kinds = data.Rows.SelectMany(r => r.Segments).Select(s => s.Kind).Distinct().ToList();

        Assert.Contains(SegmentKind.Booking, kinds);
        Assert.Contains(SegmentKind.Block, kinds);
        Assert.Contains(SegmentKind.Hold, kinds);
    }

    [Fact]
    public async Task No_se_puede_bloquear_sobre_una_reserva()
    {
        var (store, bookings) = Build();

        var victim = (await bookings.QueryAsync(new BookingFilter
        {
            Preset = DateRangePreset.Custom,
            CustomFrom = store.Today,
            CustomTo = store.Today.AddDays(20)
        })).First(b => b.Status is not BookingStatus.Cancelled);

        var conflicts = await store.FindConflictsAsync(victim.UnitName, victim.CheckIn, victim.CheckOut);
        Assert.NotEmpty(conflicts);

        var block = await store.CreateBlockAsync(
            victim.UnitName, victim.CheckIn, victim.CheckOut, BlockKind.Maintenance, null);

        Assert.Null(block);
    }

    [Fact]
    public async Task Entrar_el_dia_que_otro_sale_no_es_conflicto()
    {
        // Mismo criterio que las medias celdas: [a,b) y [b,c) no se solapan.
        var (store, bookings) = Build();

        var victim = (await bookings.QueryAsync(new BookingFilter
        {
            Preset = DateRangePreset.Custom,
            CustomFrom = store.Today,
            CustomTo = store.Today.AddDays(30)
        })).First(b => b.Status is not BookingStatus.Cancelled);

        var conflicts = await store.FindConflictsAsync(
            victim.UnitName, victim.CheckOut, victim.CheckOut.AddDays(1));

        Assert.DoesNotContain(conflicts, c => c.Contains(victim.Code, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Un_bloqueo_creado_aparece_en_la_cinta_y_al_liberarlo_desaparece()
    {
        var (store, _) = Build();

        // Un hueco lejano: con el seed a 75 días vista, el día 200 está libre.
        var from = store.Today.AddDays(200);
        var to = from.AddDays(3);
        var unit = store.Units[0].Name;

        Assert.Empty(await store.FindConflictsAsync(unit, from, to));

        var block = await store.CreateBlockAsync(unit, from, to, BlockKind.OwnerUse, "Prueba");
        Assert.NotNull(block);

        var filter = new AvailabilityFilter { Anchor = from, Size = WindowSize.Week };
        var data = await store.BuildChartAsync(filter);

        var segment = data.Rows
            .First(r => r.Unit.Name == unit)
            .Segments.Single(s => s.SourceId == block!.Id);

        Assert.Equal(SegmentKind.Block, segment.Kind);
        Assert.Equal(0.5, segment.Offset);
        Assert.Equal(3.0, segment.Width);

        Assert.True(await store.ReleaseBlockAsync(block!.Id));

        var after = await store.BuildChartAsync(filter);
        Assert.DoesNotContain(
            after.Rows.SelectMany(r => r.Segments),
            s => s.SourceId == block.Id);
    }

    [Theory]
    [InlineData(0)]      // mismo día: cero noches
    [InlineData(-2)]     // al revés
    public async Task Un_rango_invalido_no_crea_bloqueo(int dayOffset)
    {
        var (store, _) = Build();
        var from = store.Today.AddDays(200);

        var block = await store.CreateBlockAsync(
            store.Units[0].Name, from, from.AddDays(dayOffset), BlockKind.Internal, null);

        Assert.Null(block);
    }

    [Fact]
    public async Task Libres_hoy_cuenta_solo_lo_que_se_puede_vender_hoy()
    {
        var (store, bookings) = Build();
        var data = await store.BuildChartAsync(Window(store));

        var today = store.Today;

        var sold = (await bookings.QueryAsync(new BookingFilter
            {
                Preset = DateRangePreset.Custom,
                CustomFrom = today,
                CustomTo = today
            }))
            .Where(b => b.Status is not BookingStatus.Cancelled && b.CheckIn <= today && today < b.CheckOut)
            .Select(b => b.UnitName)
            .Distinct()
            .Count();

        // Libres + vendidas no tiene que sumar el total (hay bloqueos y
        // retenciones), pero libres nunca puede pasar de lo que queda.
        Assert.InRange(data.Summary.FreeToday, 0, store.Units.Count - sold);
    }

    [Fact]
    public async Task El_resumen_del_periodo_se_mantiene_en_rango()
    {
        var (store, _) = Build();
        var data = await store.BuildChartAsync(Window(store, WindowSize.Month));

        Assert.InRange(data.Summary.OccupancyPercent, 0, 100);
        Assert.InRange(data.Summary.FreeToday, 0, store.Units.Count);
        Assert.True(data.Summary.ActiveBlocks >= 0);
    }

    [Fact]
    public async Task Las_barras_de_reserva_apuntan_a_una_reserva_que_existe()
    {
        // El clic en una barra abre el detalle buscando por SourceId: si el id
        // no resolviera, el panel se abriría vacío.
        var (store, bookings) = Build();
        var data = await store.BuildChartAsync(Window(store, WindowSize.Month));

        var ids = data.Rows
            .SelectMany(r => r.Segments)
            .Where(s => s.Kind == SegmentKind.Booking)
            .Select(s => s.SourceId);

        Assert.All(ids, id => Assert.NotNull(bookings.FindById(id)));
    }

    [Fact]
    public async Task Cada_barra_cae_en_la_fila_de_su_unidad()
    {
        var (store, _) = Build();
        var data = await store.BuildChartAsync(Window(store, WindowSize.Month));

        foreach (var row in data.Rows)
            Assert.All(row.Segments, s => Assert.Equal(row.Unit.Name, s.UnitName));
    }

    [Fact]
    public void La_ventana_se_mueve_de_ventana_en_ventana()
    {
        var filter = new AvailabilityFilter { Anchor = new DateOnly(2026, 11, 24), Size = WindowSize.Week };

        Assert.Equal(new DateOnly(2026, 12, 1), filter.Shift(1).Anchor);
        Assert.Equal(new DateOnly(2026, 11, 17), filter.Shift(-1).Anchor);

        // El último día visible y el fin exclusivo no son lo mismo, y
        // confundirlos deja fuera una columna.
        Assert.Equal(new DateOnly(2026, 11, 30), filter.LastDay);
        Assert.Equal(new DateOnly(2026, 12, 1), filter.EndExclusive);
    }

    [Theory]
    [InlineData("Cabaña Marea", UnitFamily.Cabin)]
    [InlineData("Suite Aura", UnitFamily.Suite)]
    [InlineData("Villa Arena", UnitFamily.Villa)]
    [InlineData("Loft Salina", UnitFamily.Other)]
    public void La_familia_se_deduce_de_la_unidad(string name, UnitFamily expected)
    {
        var (store, _) = Build();
        var unit = store.Units.First(u => u.Name == name);

        Assert.Equal(expected, unit.Family());
    }
}
