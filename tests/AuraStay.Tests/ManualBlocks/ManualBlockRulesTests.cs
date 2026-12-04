using AuraStay.Web.Features.Hospitality.Availability.Models;
using AuraStay.Web.Features.Hospitality.Availability.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.ManualBlocks.Models;
using AuraStay.Web.Features.Hospitality.ManualBlocks.Services;
using Xunit;

namespace AuraStay.Tests.ManualBlocks;

/// <summary>
/// Orden, filtro y KPIs de la lista de bloqueos, sobre los bloqueos que siembra
/// la semilla. Crear, editar y liberar se prueban contra SQL en
/// <see cref="ManualBlockStoreSqlTests"/>.
/// </summary>
public class ManualBlockRulesTests
{
    private static AvailabilityMockService Seed() => new(new BookingMockService());

    // ───────────────────────── Consulta y orden ─────────────────────────

    /// <summary>
    /// Lo que está en curso va arriba. Ordenar todo por fecha de inicio
    /// enterraría lo urgente debajo del archivo.
    /// </summary>
    [Fact]
    public void The_list_puts_what_is_in_progress_first()
    {
        var seed = Seed();
        var today = seed.Today;

        var list = ManualBlockRules.Query(seed.Blocks, new ManualBlockFilter { Scope = BlockListScope.All }, today);

        var ranks = list.Select(b => b.Phase(today) switch
        {
            BlockPhase.InProgress => 0,
            BlockPhase.Upcoming => 1,
            _ => 2
        }).ToList();

        Assert.Equal(ranks.OrderBy(r => r).ToList(), ranks);
    }

    [Fact]
    public void The_default_scope_brings_no_history()
    {
        var seed = Seed();

        var list = ManualBlockRules.Query(seed.Blocks, new ManualBlockFilter(), seed.Today);

        Assert.DoesNotContain(list, b => b.Phase(seed.Today) is BlockPhase.Finished);
    }

    // ───────────────────────── KPIs ─────────────────────────

    [Fact]
    public void Units_blocked_today_counts_distinct_units_not_blocks()
    {
        var seed = Seed();
        var today = seed.Today;

        var expected = seed.Blocks.Where(b => b.CoversNight(today)).Select(b => b.UnitName).Distinct(StringComparer.Ordinal).Count();
        var kpis = ManualBlockRules.Kpis(seed.Blocks, today);

        Assert.Equal(expected, kpis.BlockedUnitsToday);
        Assert.True(kpis.BlockedUnitsToday <= seed.Units.Count);
    }

    [Fact]
    public void Scheduled_counts_only_what_starts_within_30_days()
    {
        var seed = Seed();
        var today = seed.Today;
        var before = ManualBlockRules.Kpis(seed.Blocks, today).ScheduledNext30;

        List<ManualBlock> blocks =
        [
            .. seed.Blocks,
            Block(today.AddDays(10), 2),
            // El día 200 no cuenta aunque sea un bloqueo perfectamente real.
            Block(today.AddDays(200), 2)
        ];

        Assert.Equal(before + 1, ManualBlockRules.Kpis(blocks, today).ScheduledNext30);
    }

    /// <summary>
    /// Las noches del mes se recortan al mes. Un bloqueo que cruza el cambio
    /// de mes no puede aportar sus noches enteras a los dos.
    /// </summary>
    [Fact]
    public void The_months_off_sale_nights_match_the_clipped_nights()
    {
        var seed = Seed();
        var today = seed.Today;
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var nextMonth = monthStart.AddMonths(1);

        var kpis = ManualBlockRules.Kpis(seed.Blocks, today);

        Assert.Equal(seed.Blocks.Sum(b => b.NightsWithin(monthStart, nextMonth)), kpis.NightsOffSaleThisMonth);
        Assert.InRange(kpis.NightsOffSaleThisMonth, 0, seed.Units.Count * (nextMonth.DayNumber - monthStart.DayNumber));
    }

    [Fact]
    public void Maintenance_is_a_subset_of_what_is_active_today()
    {
        var seed = Seed();
        var today = seed.Today;
        var kpis = ManualBlockRules.Kpis(seed.Blocks, today);

        Assert.True(kpis.UnderMaintenanceToday <= seed.Blocks.Count(b => b.CoversNight(today)));
        Assert.Equal(seed.Blocks.Count(b => b.CoversNight(today) && b.Kind == BlockKind.Maintenance), kpis.UnderMaintenanceToday);
    }

    [Fact]
    public void The_kpi_month_is_rendered_in_spanish()
    {
        var today = Seed().Today;
        var label = ManualBlockRules.MonthLabel(today);

        Assert.Equal(today.ToString("MMMM", Money.Culture), label);
        Assert.DoesNotContain(label, char.IsUpper);
    }

    // ───────────────────────── Semilla ─────────────────────────

    /// <summary>
    /// La demo tiene que poder enseñar la pantalla entera: historial, un
    /// bloqueo que no se exporta y varios motivos.
    /// </summary>
    [Fact]
    public void The_seed_covers_the_cases_the_screen_must_be_able_to_show()
    {
        var seed = Seed();
        var today = seed.Today;

        Assert.Contains(seed.Blocks, b => b.Phase(today) is BlockPhase.InProgress);
        Assert.Contains(seed.Blocks, b => b.Phase(today) is BlockPhase.Upcoming);
        Assert.Contains(seed.Blocks, b => b.Phase(today) is BlockPhase.Finished);
        Assert.Contains(seed.Blocks, b => !b.ExportToIcal);
        Assert.True(seed.Blocks.Select(b => b.Kind).Distinct().Count() >= 4);
    }

    [Fact]
    public void Every_seeded_block_has_an_author_a_note_and_at_least_one_night()
    {
        Assert.All(Seed().Blocks, b =>
        {
            Assert.False(string.IsNullOrWhiteSpace(b.CreatedBy));
            Assert.False(string.IsNullOrWhiteSpace(b.Note));
            Assert.True(b.Nights >= 1);
            Assert.True(b.To > b.From);
        });
    }

    /// <summary>Los bloqueos de la sincronización iCal no se ofrecen al bloquear a mano.</summary>
    [Fact]
    public void External_ical_is_not_a_selectable_reason()
    {
        Assert.DoesNotContain(BlockKind.ExternalIcal, BlockKindRules.Selectable);
        Assert.Equal(Enum.GetValues<BlockKind>().Length - 1, BlockKindRules.Selectable.Length);
    }

    private static ManualBlock Block(DateOnly from, int nights) => new()
    {
        Id = Guid.NewGuid(),
        UnitName = "Prueba",
        From = from,
        To = from.AddDays(nights),
        Kind = BlockKind.DeepCleaning
    };
}
