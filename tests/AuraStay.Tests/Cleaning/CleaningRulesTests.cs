using AuraStay.Web.Features.Dashboard.Models;
using AuraStay.Web.Features.Hospitality.Cleaning.Models;
using AuraStay.Web.Features.Hospitality.Cleaning.Services;
using Xunit;

namespace AuraStay.Tests.Cleaning;

/// <summary>Las reglas de Limpieza, sin base de datos.</summary>
public sealed class CleaningRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 29);
    private static readonly DateTime Morning = new(2026, 12, 29, 11, 5, 0);

    /// <summary>Una limpieza abierta manda siempre; sin ella, solo está lista la unidad sin nadie dentro.</summary>
    [Theory]
    [InlineData(DoorState.Free, CleaningState.Ready)]
    [InlineData(DoorState.Arriving, CleaningState.Ready)]
    [InlineData(DoorState.Occupied, CleaningState.None)]
    [InlineData(DoorState.Departing, CleaningState.None)]
    [InlineData(DoorState.Turnover, CleaningState.None)]
    [InlineData(DoorState.Maintenance, CleaningState.None)]
    [InlineData(DoorState.Blocked, CleaningState.None)]
    public void An_open_cleaning_wins_over_the_door(DoorState door, CleaningState withoutCleaning)
    {
        Assert.Equal(withoutCleaning, CleaningRules.State(door, null));
        Assert.Equal(withoutCleaning, CleaningRules.State(door, Record(ready: Morning)));
        Assert.Equal(CleaningState.Dirty, CleaningRules.State(door, Record()));
        Assert.Equal(CleaningState.InProgress, CleaningRules.State(door, Record(started: Morning)));
    }

    /// <summary>El aviso al registrar la llegada distingue si ya la están limpiando, y pregunta en vez de impedir.</summary>
    [Fact]
    public void The_arrival_warning_asks_instead_of_blocking()
    {
        Assert.Contains("Por limpiar", CleaningRules.ArrivalWarning(CleaningState.Dirty));
        Assert.Contains("preparando", CleaningRules.ArrivalWarning(CleaningState.InProgress));
        Assert.All([CleaningState.Dirty, CleaningState.InProgress], s => Assert.EndsWith("¿Registras la llegada de todos modos?", CleaningRules.ArrivalWarning(s)));
    }

    /// <summary>Lo pendiente con llegada hoy va antes que nada.</summary>
    [Fact]
    public void Pending_arrivals_come_first()
    {
        CleaningUnit[] units =
        [
            Unit(DoorState.Occupied, CleaningState.None), Unit(DoorState.Free, CleaningState.Ready), Unit(DoorState.Arriving, CleaningState.Ready),
            Unit(DoorState.Free, CleaningState.Dirty), Unit(DoorState.Arriving, CleaningState.InProgress)
        ];

        Assert.Equal(units.Reverse(), units.OrderBy(CleaningRules.Rank));
    }

    /// <summary>Se lee desde cuándo y quién, solo con su nombre de pila.</summary>
    [Fact]
    public void The_caption_tells_when_and_who()
    {
        Assert.Equal("Salieron a las 11:05", Since(CleaningState.Dirty, Record()));
        Assert.Equal("Pendiente desde las 11:05", Since(CleaningState.Dirty, Record() with { AfterStay = false }));
        Assert.Equal("Salieron ayer", Since(CleaningState.Dirty, Record() with { DirtyAtUtc = Morning.AddDays(-1) }));
        Assert.Equal("Salieron el 24 de diciembre", Since(CleaningState.Dirty, Record() with { DirtyAtUtc = Morning.AddDays(-5) }));
        Assert.Equal("Rosa, desde las 11:05", Since(CleaningState.InProgress, Record(started: Morning)));
        Assert.Equal("Rosa, a las 11:05", Since(CleaningState.Ready, Record(ready: Morning)));
        Assert.Equal("Sin limpieza pendiente", Since(CleaningState.Ready, null));
    }

    private static string Since(CleaningState state, CleaningRecord? record) => CleaningRules.Since(state, record, Today, TimeZoneInfo.Utc);

    private static CleaningRecord Record(DateTime? started = null, DateTime? ready = null) => new(Guid.NewGuid(), Morning, true, started, ready, "Rosa Méndez");

    private static CleaningUnit Unit(DoorState door, CleaningState state) => new(Guid.NewGuid(), "Cabaña", "", "", door, state, "");
}
