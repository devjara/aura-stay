using AuraStay.Web.Features.Hospitality.Availability.Models;
using AuraStay.Web.Features.Hospitality.Availability.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.ManualBlocks.Models;
using AuraStay.Web.Features.Hospitality.ManualBlocks.Services;
using Xunit;

namespace AuraStay.Tests.ManualBlocks;

/// <summary>
/// La pantalla de Bloqueos manuales contra el servicio real, con el dueño de
/// los datos detrás. Lo que se prueba aquí no es la tabla, es lo que la tabla
/// promete: que liberar devuelve inventario a la venta sin falsear el
/// histórico, que un alta en lote no entra a medias, y que editar un bloqueo
/// no choca consigo mismo.
/// </summary>
public class ManualBlockServiceTests
{
    private static (ManualBlockMockService Blocks, AvailabilityMockService Availability) Build()
    {
        var bookings = new BookingMockService();
        var availability = new AvailabilityMockService(bookings);

        return (new ManualBlockMockService(availability), availability);
    }

    /// <summary>
    /// Un hueco lejano: con el seed de reservas a 75 días vista, el día 200
    /// está libre en todas las unidades.
    /// </summary>
    private static DateOnly FarFuture(ManualBlockMockService blocks) => blocks.Today.AddDays(200);

    /// <summary>
    /// Primera unidad libre en [from, to). El seed coloca reservas y bloqueos
    /// a su aire, así que fijar una unidad a mano haría que el test fallara
    /// por el sitio equivocado.
    /// </summary>
    private static async Task<string?> FreeUnitAsync(
        AvailabilityMockService availability,
        DateOnly from,
        DateOnly to)
    {
        foreach (var unit in availability.Units)
        {
            if ((await availability.FindConflictsAsync(unit.Name, from, to)).Count == 0)
                return unit.Name;
        }

        return null;
    }

    // ───────────────────────── Liberar ─────────────────────────

    /// <summary>
    /// La promesa del botón: después de liberar, recepción puede vender esa
    /// unidad esta noche. Da igual si por dentro se borró o se acortó.
    /// </summary>
    [Fact]
    public async Task Releasing_an_active_block_makes_the_unit_sellable_tonight()
    {
        var (blocks, availability) = Build();
        var today = blocks.Today;

        var active = availability.Blocks.FirstOrDefault(b => b.CoversNight(today));
        Assert.NotNull(active);

        Assert.True(await blocks.ReleaseAsync(active!.Id));

        Assert.DoesNotContain(
            availability.Blocks,
            b => b.UnitName == active.UnitName && b.CoversNight(today));
    }

    /// <summary>
    /// Un bloqueo que empezó antes de hoy se <b>acorta</b>, no se borra: esas
    /// noches estuvieron fuera de venta de verdad y el KPI de inventario
    /// perdido del mes tiene que seguir contándolas.
    /// </summary>
    [Fact]
    public async Task Releasing_an_in_progress_block_cuts_it_at_today_and_keeps_the_past_nights()
    {
        var (blocks, availability) = Build();
        var today = blocks.Today;

        var from = today.AddDays(-2);
        var to = today.AddDays(2);

        var unit = await FreeUnitAsync(availability, from, to);
        Assert.NotNull(unit);

        var created = await availability.CreateBlockAsync(
            unit!, from, to, BlockKind.Maintenance, "Obra en curso", default, true, "Marco Ibarra");

        Assert.NotNull(created);
        Assert.Equal(BlockPhase.InProgress, created!.Phase(today));
        Assert.Equal(4, created.Nights);

        Assert.True(await blocks.ReleaseAsync(created.Id));

        var after = availability.FindBlock(created.Id);

        // Sigue existiendo, pero libera hoy: dos noches vividas, cero futuras.
        Assert.NotNull(after);
        Assert.Equal(today, after!.To);
        Assert.Equal(2, after.Nights);
        Assert.Equal(BlockPhase.Finished, after.Phase(today));
        Assert.False(after.CoversNight(today));
    }

    [Fact]
    public async Task Releasing_a_block_that_has_not_started_deletes_it()
    {
        var (blocks, availability) = Build();

        var from = FarFuture(blocks);
        var created = await availability.CreateBlockAsync(
            availability.Units[0].Name, from, from.AddDays(3),
            BlockKind.OwnerUse, null, default, true, "Daniel Ortega");

        Assert.NotNull(created);
        Assert.Equal(BlockPhase.Upcoming, created!.Phase(blocks.Today));

        Assert.True(await blocks.ReleaseAsync(created.Id));
        Assert.Null(availability.FindBlock(created.Id));
    }

    [Fact]
    public async Task Releasing_a_finished_block_removes_it_from_the_history()
    {
        var (blocks, availability) = Build();
        var today = blocks.Today;

        var finished = availability.Blocks
            .FirstOrDefault(b => b.Phase(today) is BlockPhase.Finished);

        Assert.NotNull(finished);

        Assert.True(await blocks.ReleaseAsync(finished!.Id));
        Assert.Null(availability.FindBlock(finished.Id));
    }

    [Fact]
    public async Task Releasing_something_that_does_not_exist_does_not_blow_up()
    {
        var (blocks, _) = Build();

        Assert.False(await blocks.ReleaseAsync(Guid.NewGuid()));
    }

    // ───────────────────────── Alta en lote ─────────────────────────

    [Fact]
    public async Task A_bulk_create_makes_the_same_block_on_every_unit()
    {
        var (blocks, availability) = Build();

        var from = FarFuture(blocks);
        var to = from.AddDays(2);

        var units = availability.Units.Take(3).Select(u => u.Name).ToList();

        var result = await blocks.CreateManyAsync(
            units, from, to, BlockKind.PrivateEvent, "Boda Rivas-Luna", true, "Daniel Ortega");

        Assert.True(result.Succeeded);
        Assert.Equal(3, result.Created.Count);
        Assert.Equal(units, result.Created.Select(b => b.UnitName).ToList());
        Assert.All(result.Created, b =>
        {
            Assert.Equal(from, b.From);
            Assert.Equal(to, b.To);
            Assert.Equal(BlockKind.PrivateEvent, b.Kind);
            Assert.True(b.ExportToIcal);
            Assert.Equal("Daniel Ortega", b.CreatedBy);
        });
    }

    /// <summary>
    /// Todo o nada. Una fumigación de cuatro cabañas en la que entran tres y
    /// falla una deja la cuarta vendiéndose sin que nadie se dé cuenta.
    /// </summary>
    [Fact]
    public async Task If_one_unit_in_the_batch_clashes_none_is_created()
    {
        var (blocks, availability) = Build();

        var from = FarFuture(blocks);
        var to = from.AddDays(2);

        var ocupada = availability.Units[0].Name;
        var libres = availability.Units.Skip(1).Take(2).Select(u => u.Name).ToList();

        // Se bloquea una por adelantado: el lote siguiente la incluye.
        Assert.NotNull(await availability.CreateBlockAsync(
            ocupada, from, to, BlockKind.Maintenance, null, default, true, "Marco Ibarra"));

        var before = availability.Blocks.Count;

        var result = await blocks.CreateManyAsync(
            [ocupada, .. libres], from, to, BlockKind.DeepCleaning, null, true, "Sofía Naranjo");

        Assert.False(result.Succeeded);
        Assert.Empty(result.Created);
        Assert.Contains(result.Conflicts, c => c.StartsWith(ocupada, StringComparison.Ordinal));

        // Ni las que sí estaban libres se escribieron.
        Assert.Equal(before, availability.Blocks.Count);
        Assert.All(libres, unit =>
            Assert.DoesNotContain(availability.Blocks, b => b.UnitName == unit && b.From == from));
    }

    [Fact]
    public async Task A_batch_with_no_units_or_an_invalid_range_creates_nothing()
    {
        var (blocks, availability) = Build();
        var from = FarFuture(blocks);

        var sinUnidades = await blocks.CreateManyAsync(
            [], from, from.AddDays(2), BlockKind.Maintenance, null, true, "Recepción");

        var rangoMalo = await blocks.CreateManyAsync(
            [availability.Units[0].Name], from, from, BlockKind.Maintenance, null, true, "Recepción");

        Assert.False(sinUnidades.Succeeded);
        Assert.False(rangoMalo.Succeeded);
        Assert.NotEmpty(sinUnidades.Conflicts);
        Assert.NotEmpty(rangoMalo.Conflicts);
    }

    // ───────────────────────── Edición ─────────────────────────

    /// <summary>
    /// Un bloqueo siempre solapa consigo mismo. Sin excluirlo del chequeo no
    /// se podría alargar un día una obra ya registrada, que es exactamente lo
    /// que pasa cuando el técnico dice que necesita una jornada más.
    /// </summary>
    [Fact]
    public async Task Extending_a_block_does_not_clash_with_itself()
    {
        var (blocks, availability) = Build();

        var from = FarFuture(blocks);
        var created = await availability.CreateBlockAsync(
            availability.Units[0].Name, from, from.AddDays(2),
            BlockKind.Maintenance, "Fuga", default, true, "Marco Ibarra");

        Assert.NotNull(created);

        var result = await blocks.UpdateAsync(
            created!.Id, from, from.AddDays(5), BlockKind.Maintenance, "Fuga, un día más", true);

        Assert.True(result.Succeeded);

        var after = availability.FindBlock(created.Id);
        Assert.NotNull(after);
        Assert.Equal(5, after!.Nights);
        Assert.Equal("Fuga, un día más", after.Note);

        // Y sigue siendo uno, no dos.
        Assert.Single(availability.Blocks, b => b.Id == created.Id);
    }

    [Fact]
    public async Task Editing_changes_reason_note_and_export_without_touching_the_unit()
    {
        var (blocks, availability) = Build();

        var from = FarFuture(blocks);
        var unit = availability.Units[1].Name;

        var created = await availability.CreateBlockAsync(
            unit, from, from.AddDays(2), BlockKind.Maintenance, "Pintura", default, true, "Marco Ibarra");

        Assert.NotNull(created);

        var result = await blocks.UpdateAsync(
            created!.Id, from, from.AddDays(2), BlockKind.Internal, "Cortesía", exportToIcal: false);

        Assert.True(result.Succeeded);

        var after = availability.FindBlock(created.Id);
        Assert.NotNull(after);
        Assert.Equal(unit, after!.UnitName);
        Assert.Equal(BlockKind.Internal, after.Kind);
        Assert.False(after.ExportToIcal);

        // El autor y la fecha de alta no se reescriben al editar.
        Assert.Equal(created.CreatedBy, after.CreatedBy);
        Assert.Equal(created.CreatedOn, after.CreatedOn);
    }

    [Fact]
    public async Task Editing_onto_a_booking_returns_the_code_in_the_conflict()
    {
        var (blocks, availability) = Build();
        var bookings = await new BookingMockService().QueryAsync(new BookingFilter
        {
            Preset = DateRangePreset.Custom,
            CustomFrom = availability.Today,
            CustomTo = availability.Today.AddDays(60)
        });

        var victim = bookings.First(b => b.Status is not BookingStatus.Cancelled);

        // Un bloqueo libre en la misma unidad, lejos de la reserva.
        var far = FarFuture(blocks);
        var created = await availability.CreateBlockAsync(
            victim.UnitName, far, far.AddDays(2),
            BlockKind.Maintenance, null, default, true, "Marco Ibarra");

        Assert.NotNull(created);

        // Se intenta moverlo encima de la reserva.
        var result = await blocks.UpdateAsync(
            created!.Id, victim.CheckIn, victim.CheckOut, BlockKind.Maintenance, null, true);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Conflicts, c => c.Contains(victim.Code, StringComparison.Ordinal));

        // Y el bloqueo se queda donde estaba.
        var after = availability.FindBlock(created.Id);
        Assert.NotNull(after);
        Assert.Equal(far, after!.From);
    }

    [Fact]
    public async Task Editing_something_that_does_not_exist_returns_a_reason_and_creates_nothing()
    {
        var (blocks, availability) = Build();
        var before = availability.Blocks.Count;

        var from = FarFuture(blocks);
        var result = await blocks.UpdateAsync(
            Guid.NewGuid(), from, from.AddDays(2), BlockKind.Maintenance, null, true);

        Assert.False(result.Succeeded);
        Assert.NotEmpty(result.Conflicts);
        Assert.Equal(before, availability.Blocks.Count);
    }

    // ───────────────────────── Consulta y orden ─────────────────────────

    /// <summary>
    /// Lo que está en curso va arriba. Ordenar todo por fecha de inicio
    /// enterraría lo urgente debajo del archivo.
    /// </summary>
    [Fact]
    public async Task The_list_puts_what_is_in_progress_first()
    {
        var (blocks, _) = Build();
        var today = blocks.Today;

        var list = await blocks.QueryAsync(new ManualBlockFilter { Scope = BlockListScope.All });

        var ranks = list.Select(b => b.Phase(today) switch
        {
            BlockPhase.InProgress => 0,
            BlockPhase.Upcoming => 1,
            _ => 2
        }).ToList();

        Assert.Equal(ranks.OrderBy(r => r).ToList(), ranks);
    }

    [Fact]
    public async Task The_default_scope_brings_no_history()
    {
        var (blocks, _) = Build();
        var today = blocks.Today;

        var list = await blocks.QueryAsync(new ManualBlockFilter());

        Assert.DoesNotContain(list, b => b.Phase(today) is BlockPhase.Finished);
    }

    // ───────────────────────── KPIs ─────────────────────────

    /// <summary>
    /// Los KPIs hablan del total, no de lo filtrado: ver "0 unidades
    /// bloqueadas hoy" por haber filtrado por un motivo haría que la cifra
    /// mintiera justo cuando se usa para decidir si se puede vender.
    /// </summary>
    [Fact]
    public async Task The_kpis_do_not_change_when_filtering()
    {
        var (blocks, _) = Build();

        var antes = blocks.CalculateKpis();
        _ = await blocks.QueryAsync(new ManualBlockFilter { Kind = BlockKind.OwnerUse });

        Assert.Equal(antes, blocks.CalculateKpis());
    }

    [Fact]
    public void Units_blocked_today_counts_distinct_units_not_blocks()
    {
        var (blocks, availability) = Build();
        var today = blocks.Today;

        var esperado = availability.Blocks
            .Where(b => b.CoversNight(today))
            .Select(b => b.UnitName)
            .Distinct(StringComparer.Ordinal)
            .Count();

        var kpis = blocks.CalculateKpis();

        Assert.Equal(esperado, kpis.BlockedUnitsToday);
        Assert.True(kpis.BlockedUnitsToday <= availability.Units.Count);
    }

    [Fact]
    public async Task Scheduled_counts_only_what_starts_within_30_days()
    {
        var (blocks, availability) = Build();

        var antes = blocks.CalculateKpis().ScheduledNext30;

        // Dentro de la ventana.
        var dentro = blocks.Today.AddDays(10);
        var unitDentro = await FreeUnitAsync(availability, dentro, dentro.AddDays(2));
        Assert.NotNull(unitDentro);
        Assert.NotNull(await availability.CreateBlockAsync(
            unitDentro!, dentro, dentro.AddDays(2),
            BlockKind.DeepCleaning, null, default, true, "Sofía Naranjo"));

        // Fuera: el día 200 no cuenta aunque sea un bloqueo perfectamente real.
        var fuera = FarFuture(blocks);
        Assert.NotNull(await availability.CreateBlockAsync(
            availability.Units[0].Name, fuera, fuera.AddDays(2),
            BlockKind.SeasonalClosure, null, default, true, "Daniel Ortega"));

        Assert.Equal(antes + 1, blocks.CalculateKpis().ScheduledNext30);
    }

    /// <summary>
    /// Las noches del mes se recortan al mes. Un bloqueo que cruza el cambio
    /// de mes no puede aportar sus noches enteras a los dos.
    /// </summary>
    [Fact]
    public void The_months_off_sale_nights_match_the_clipped_nights()
    {
        var (blocks, availability) = Build();
        var today = blocks.Today;

        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var nextMonth = monthStart.AddMonths(1);

        var esperado = availability.Blocks.Sum(b => b.NightsWithin(monthStart, nextMonth));
        var kpis = blocks.CalculateKpis();

        Assert.Equal(esperado, kpis.NightsOffSaleThisMonth);

        // Tope duro: no puede haber más noches perdidas que noches vendibles.
        var capacidad = availability.Units.Count * (nextMonth.DayNumber - monthStart.DayNumber);
        Assert.InRange(kpis.NightsOffSaleThisMonth, 0, capacidad);
    }

    [Fact]
    public void Maintenance_is_a_subset_of_what_is_active_today()
    {
        var (blocks, availability) = Build();
        var today = blocks.Today;

        var kpis = blocks.CalculateKpis();

        var activos = availability.Blocks.Count(b => b.CoversNight(today));

        Assert.True(kpis.UnderMaintenanceToday <= activos);
        Assert.Equal(
            availability.Blocks.Count(b =>
                b.CoversNight(today) && b.Kind == BlockKind.Maintenance),
            kpis.UnderMaintenanceToday);
    }

    // ───────────────────────── Seed ─────────────────────────

    /// <summary>
    /// La demo tiene que poder enseñar la pantalla entera: historial para el
    /// filtro de finalizados, un bloqueo que no se exporta para la columna de
    /// OTAs, y varios motivos para que los badges no sean todos del mismo
    /// color.
    /// </summary>
    [Fact]
    public void The_seed_covers_the_cases_the_screen_must_be_able_to_show()
    {
        var (blocks, availability) = Build();
        var today = blocks.Today;

        var all = availability.Blocks;

        Assert.Contains(all, b => b.Phase(today) is BlockPhase.InProgress);
        Assert.Contains(all, b => b.Phase(today) is BlockPhase.Upcoming);
        Assert.Contains(all, b => b.Phase(today) is BlockPhase.Finished);
        Assert.Contains(all, b => !b.ExportToIcal);
        Assert.True(all.Select(b => b.Kind).Distinct().Count() >= 4);
    }

    [Fact]
    public void Every_seeded_block_has_an_author_a_note_and_at_least_one_night()
    {
        var (_, availability) = Build();

        Assert.All(availability.Blocks, b =>
        {
            Assert.False(string.IsNullOrWhiteSpace(b.CreatedBy));
            Assert.False(string.IsNullOrWhiteSpace(b.Note));
            Assert.True(b.Nights >= 1);
            Assert.True(b.To > b.From);
        });
    }

    [Fact]
    public void The_kpi_month_is_rendered_in_spanish()
    {
        var (blocks, _) = Build();

        var esperado = blocks.Today.ToString("MMMM", Money.Culture);

        Assert.Equal(esperado, blocks.MonthLabel);
        Assert.DoesNotContain(blocks.MonthLabel, char.IsUpper);
    }
}
