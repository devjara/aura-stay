using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.TableService.Models;
using Xunit;

namespace AuraStay.Tests.Restaurant;

public sealed class ShiftPulseTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 2, 30, 0, DateTimeKind.Utc);

    /// <summary>
    /// El pulso sale de las mesas ya cargadas: cuántas están sentadas, lo que
    /// falta mandar, lo más antiguo en cocina y quién tiene un choque sin servir.
    /// </summary>
    [Fact]
    public void The_pulse_adds_up_the_loaded_tables()
    {
        TableSummary[] tables =
        [
            new(Guid.NewGuid(), "Camila Gallardo", 2, new(20, 0), TableStatus.Seated, false, 2, 1, false, Clashes: 1, OldestSentUtc: Now.AddMinutes(-9)),
            new(Guid.NewGuid(), "Familia Lozano", 5, new(20, 0), TableStatus.Seated, true, 1, 4, false, OldestSentUtc: Now.AddMinutes(-14)),
            new(Guid.NewGuid(), "Emilio Vargas", 3, new(20, 0), TableStatus.Confirmed, false, 0, 0, false)
        ];

        var pulse = ShiftPulse.From(tables, Now).ToDictionary(f => f.Key);

        Assert.Equal((2, "7 comensales en sala"), (pulse["seated"].Value, pulse["seated"].Hint));
        Assert.Equal((3, "En 2 mesas"), (pulse["pending"].Value, pulse["pending"].Hint));
        Assert.Equal((5, "Familia Lozano espera hace 14 min"), (pulse["kitchen"].Value, pulse["kitchen"].Hint));
        Assert.Equal((1, "Camila Gallardo"), (pulse["clash"].Value, pulse["clash"].Hint));
    }

    /// <summary>Lo listo va antes que la espera, porque alguien tiene que ir por ello, y la mesa no está servida del todo.</summary>
    [Fact]
    public void Ready_dishes_come_first()
    {
        TableSummary[] tables = [new(Guid.NewGuid(), "Camila Gallardo", 2, new(20, 0), TableStatus.Seated, false, 0, 1, false, 3, OldestSentUtc: Now.AddMinutes(-9), Ready: 2)];

        Assert.Equal("2 listos para servir", ShiftPulse.From(tables, Now).Single(f => f.Key == "kitchen").Hint);
        Assert.False((tables[0] with { InKitchen = 0 }).AllServed);
    }

    /// <summary>Con una sola mesa pendiente se dice cuál, para ir directo a ella.</summary>
    [Fact]
    public void A_single_pending_table_is_named()
    {
        TableSummary[] tables = [new(Guid.NewGuid(), "Camila Gallardo", 2, new(20, 0), TableStatus.Seated, false, 2, 0, false)];

        Assert.Equal("En Camila Gallardo", ShiftPulse.From(tables, Now).Single(f => f.Key == "pending").Hint);
    }

    /// <summary>Un turno tranquilo lo dice con palabras, no con ceros sin explicar.</summary>
    [Fact]
    public void A_quiet_shift_says_so()
    {
        var pulse = ShiftPulse.From([], Now).ToDictionary(f => f.Key);

        Assert.All(pulse.Values, f => Assert.Equal(0, f.Value));
        Assert.Equal("0 comensales en sala", pulse["seated"].Hint);
        Assert.Equal("Nada esperando", pulse["pending"].Hint);
        Assert.Equal("Cocina libre", pulse["kitchen"].Hint);
        Assert.Equal("Sin choques por servir", pulse["clash"].Hint);
    }

    /// <summary>Con choques en varias mesas se nombra la primera y se cuentan las demás.</summary>
    [Fact]
    public void Several_clashing_tables_name_the_first_and_count_the_rest()
    {
        TableSummary[] tables =
        [
            new(Guid.NewGuid(), "Camila Gallardo", 2, new(20, 0), TableStatus.Seated, false, 1, 0, false, Clashes: 1),
            new(Guid.NewGuid(), "Iván Prado", 4, new(20, 0), TableStatus.Seated, false, 0, 2, false, Clashes: 2),
            new(Guid.NewGuid(), "Andrea Molina", 2, new(20, 0), TableStatus.Seated, false, 0, 1, false, Clashes: 1)
        ];

        var clash = ShiftPulse.From(tables, Now).Single(f => f.Key == "clash");

        Assert.Equal(4, clash.Value);
        Assert.Equal("Camila Gallardo y 2 mesas más", clash.Hint);
    }
}
