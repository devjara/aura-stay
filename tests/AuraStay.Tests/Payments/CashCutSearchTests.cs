using AuraStay.Web.Features.Hospitality.Payments.Models;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using ClosedXML.Excel;
using Xunit;

namespace AuraStay.Tests.Payments;

public sealed class CashCutSearchTests
{
    private static readonly CashAuditStamp Ana = new("a", "Ana Pérez", new DateTimeOffset(2026, 12, 28, 18, 0, 0, TimeSpan.Zero));
    private static readonly CashAuditStamp Luis = new("l", "Luis Soto", Ana.At);
    private static readonly CashOutflowRow Ice = new(Guid.NewGuid(), Ana.At, "Hielo para el bar", 120m, Luis, false);
    private static readonly CashShiftRow Shift = new(Guid.NewGuid(), "T-20261228-01", Ana, 500m, 0m, 0m, [Ice], []);

    private static CashCutRow Cut(string code, CashCutKind kind, CashAuditStamp? receiver) => new(Guid.NewGuid(), Guid.NewGuid(), code, kind, Shift,
        [new CashDenominationRow(100m, true, 4)], [], Ana, receiver, Ana, 0m, "", "PIN");

    private static readonly CashCutRow[] Cuts = [Cut("X-0001", CashCutKind.Partial, null), Cut("Z-0002", CashCutKind.Final, Luis)];

    [Theory]
    [InlineData(null, 2)]
    [InlineData("  ", 2)]
    [InlineData("perez", 2)]
    [InlineData("z-0002", 1)]
    [InlineData("soto", 1)]
    [InlineData("28/12/2026", 2)]
    [InlineData("nadie", 0)]
    public void Cuts_are_found_by_code_person_or_day(string? text, int expected) =>
        Assert.Equal(expected, CashCutSearch.Cuts(Cuts, text).Count);

    [Theory]
    [InlineData("HIELO", 1)]
    [InlineData("manual", 1)]
    [InlineData("insumos", 0)]
    public void Outflows_are_found_by_concept_or_origin(string text, int expected) =>
        Assert.Equal(expected, CashCutSearch.Outflows([Ice], text).Count);

    /// <summary>
    /// El corte X y el Z de una misma caja llevan las mismas salidas: en el Excel no se cuentan dos veces.
    /// </summary>
    [Fact]
    public void The_workbook_lists_every_cut_and_each_outflow_once()
    {
        using var workbook = new XLWorkbook(new MemoryStream(CashCutWorkbook.Build(Cuts)));
        Assert.Equal(3, workbook.Worksheet("Cortes").LastRowUsed()!.RowNumber());
        Assert.Equal(2, workbook.Worksheet("Salidas").LastRowUsed()!.RowNumber());
        Assert.Equal(20m, workbook.Worksheet("Cortes").Cell(2, 10).GetValue<decimal>());
    }
}
