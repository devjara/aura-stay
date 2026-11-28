using AuraStay.Web.Features.Hospitality.Availability.Models;
using AuraStay.Web.Features.Hospitality.ManualBlocks.Models;
using Xunit;

namespace AuraStay.Tests.ManualBlocks;

/// <summary>
/// El filtro de la lista. Decide qué ve la operación al abrir la pantalla, y
/// un alcance mal resuelto esconde justo lo que hay que resolver hoy.
/// </summary>
public class ManualBlockFilterTests
{
    private static readonly DateOnly Today = new(2026, 11, 25);

    private static ManualBlock Block(
        int fromOffset,
        int nights,
        BlockKind kind = BlockKind.Maintenance,
        string unit = "Suite Poniente",
        string? note = null,
        string createdBy = "Marco Ibarra")
    {
        var from = Today.AddDays(fromOffset);

        return new ManualBlock
        {
            Id = Guid.NewGuid(),
            UnitName = unit,
            From = from,
            To = from.AddDays(nights),
            Kind = kind,
            Note = note,
            CreatedOn = from.AddDays(-2),
            CreatedBy = createdBy
        };
    }

    private static readonly ManualBlock InProgress = Block(-1, 3);
    private static readonly ManualBlock Upcoming = Block(5, 2, BlockKind.DeepCleaning, "Cabaña Sur");
    private static readonly ManualBlock Finished = Block(-10, 3, BlockKind.OwnerUse, "Villa Norte");

    [Fact]
    public void The_default_scope_brings_active_and_upcoming_but_not_history()
    {
        var filter = new ManualBlockFilter();

        Assert.Equal(BlockListScope.ActiveAndUpcoming, filter.Scope);
        Assert.True(filter.Matches(InProgress, Today));
        Assert.True(filter.Matches(Upcoming, Today));
        Assert.False(filter.Matches(Finished, Today));
    }

    [Fact]
    public void In_progress_today_leaves_out_what_has_not_started_yet()
    {
        var filter = new ManualBlockFilter { Scope = BlockListScope.InProgressToday };

        Assert.True(filter.Matches(InProgress, Today));
        Assert.False(filter.Matches(Upcoming, Today));
        Assert.False(filter.Matches(Finished, Today));
    }

    [Fact]
    public void Finished_brings_only_the_history()
    {
        var filter = new ManualBlockFilter { Scope = BlockListScope.Finished };

        Assert.False(filter.Matches(InProgress, Today));
        Assert.False(filter.Matches(Upcoming, Today));
        Assert.True(filter.Matches(Finished, Today));
    }

    [Fact]
    public void All_does_not_clip_by_date()
    {
        var filter = new ManualBlockFilter { Scope = BlockListScope.All };

        Assert.True(filter.Matches(InProgress, Today));
        Assert.True(filter.Matches(Upcoming, Today));
        Assert.True(filter.Matches(Finished, Today));
    }

    [Fact]
    public void The_reason_filters_without_touching_the_scope()
    {
        var filter = new ManualBlockFilter
        {
            Scope = BlockListScope.All,
            Kind = BlockKind.DeepCleaning
        };

        Assert.True(filter.Matches(Upcoming, Today));
        Assert.False(filter.Matches(InProgress, Today));
    }

    [Fact]
    public void The_unit_filters_by_exact_name()
    {
        var filter = new ManualBlockFilter
        {
            Scope = BlockListScope.All,
            UnitName = "Cabaña Sur"
        };

        Assert.True(filter.Matches(Upcoming, Today));
        Assert.False(filter.Matches(InProgress, Today));
    }

    /// <summary>
    /// El buscador mira unidad, motivo, nota y autor. Sin el motivo no se
    /// podría escribir "limpieza" y encontrarla, que es lo primero que hace
    /// quien conoce el trabajo pero no el nombre de la cabaña.
    /// </summary>
    [Theory]
    [InlineData("poniente")]
    [InlineData("MANTENIMIENTO")]
    [InlineData("minisplit")]
    [InlineData("ibarra")]
    public void Search_covers_unit_reason_note_and_author(string needle)
    {
        var block = Block(-1, 3, note: "Cambio de minisplit del cuarto principal.");
        var filter = new ManualBlockFilter { Search = needle };

        Assert.True(filter.Matches(block, Today));
    }

    [Fact]
    public void Search_discards_what_does_not_match()
    {
        var block = Block(-1, 3, note: "Cambio de minisplit.");
        var filter = new ManualBlockFilter { Search = "fumigación" };

        Assert.False(filter.Matches(block, Today));
    }

    /// <summary>
    /// El alcance por defecto no cuenta como filtro puesto: es el estado de
    /// reposo de la pantalla. Si contara, el botón de limpiar saldría siempre
    /// y no significaría nada.
    /// </summary>
    [Fact]
    public void The_resting_state_does_not_count_as_an_active_filter()
    {
        Assert.False(new ManualBlockFilter().HasAnyFilter);
        Assert.True(new ManualBlockFilter { Search = "sur" }.HasAnyFilter);
        Assert.True(new ManualBlockFilter { Scope = BlockListScope.All }.HasAnyFilter);
        Assert.True(new ManualBlockFilter { Kind = BlockKind.OwnerUse }.HasAnyFilter);
        Assert.True(new ManualBlockFilter { UnitName = "Villa Norte" }.HasAnyFilter);
    }
}
