using System.Net;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.TableService;
using AuraStay.Web.Features.Restaurant.TableService.Models;
using AuraStay.Web.Features.Restaurant.TableService.Services;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AuraStay.Tests.Restaurant;

public sealed class TipsHistoryTests
{
    private static readonly DateOnly Today = new(2026, 12, 30);
    private static readonly DateTime Noon = new(2026, 12, 29, 18, 0, 0, DateTimeKind.Utc);

    private static TipRange Range(int lines = 1) => new(TipRange.Earliest(Today), Today,
        [.. Enumerable.Range(1, lines).Select(i => new TipLine(Guid.NewGuid(), $"CHK-{i:0000}", "Camila", Noon, null, "Ana Ruiz", 90, 60))],
        [new(Guid.NewGuid(), Noon, TipPayoutMethod.Equal, 100, Guid.NewGuid(), [new(Guid.NewGuid(), "Ana Ruiz", 60), new(Guid.NewGuid(), "Luis Paz", 40)])]);

    /// <summary>Noventa días contando hoy: el día 91 hacia atrás ya no se consulta.</summary>
    [Theory]
    [InlineData(-89, 0, null)]
    [InlineData(-90, 0, "90 días")]
    [InlineData(0, 0, null)]
    [InlineData(0, 1, "no han llegado")]
    [InlineData(-1, -2, "después del último")]
    public void Only_the_last_ninety_days_can_be_consulted(int from, int to, string? problem)
    {
        var found = TipRange.Problem(Today.AddDays(from), Today.AddDays(to), Today);
        if (problem is null) Assert.Null(found);
        else Assert.Contains(problem, found);
    }

    [Fact]
    public void The_workbook_carries_the_summary_every_check_and_every_share()
    {
        using var stream = new MemoryStream(TipWorkbook.Build(Range(25), TimeProvider.System));
        using var workbook = new XLWorkbook(stream);

        Assert.Equal(["Resumen", "Cuentas", "Repartos"], workbook.Worksheets.Select(s => s.Name));
        Assert.Equal(3750d, workbook.Worksheet("Resumen").Cell(4, 2).GetDouble());
        Assert.Equal(26, workbook.Worksheet("Cuentas").LastRowUsed()!.RowNumber());
        Assert.Equal("Luis Paz", workbook.Worksheet("Repartos").Cell(3, 3).GetString());
        Assert.Equal(40d, workbook.Worksheet("Repartos").Cell(3, 4).GetDouble());
    }

    /// <summary>La hoja que se imprime lleva todo el periodo, no solo la página a la vista.</summary>
    [Fact]
    public async Task The_printed_sheet_lists_every_check_and_payout()
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?> { ["Id"] = "tips-print", ["Range"] = Range(25) });
        var html = await renderer.Dispatcher.InvokeAsync(async () => WebUtility.HtmlDecode((await renderer.RenderComponentAsync<TipsSheet>(parameters)).ToHtmlString()));

        Assert.Contains("id=\"tips-print\"", html);
        Assert.Contains("CHK-0001", html);
        Assert.Contains("CHK-0025", html);
        Assert.Contains("Ana Ruiz $60 · Luis Paz $40", html);
    }
}
