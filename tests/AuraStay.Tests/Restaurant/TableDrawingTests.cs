using System.Net;
using System.Text.RegularExpressions;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.TableService;
using AuraStay.Web.Features.Restaurant.TableService.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AuraStay.Tests.Restaurant;

/// <summary>El dibujo de la mesa y el panel para juntar mesas.</summary>
public sealed class TableDrawingTests
{
    private static readonly IReadOnlyDictionary<int, IReadOnlyList<DietFlag>> NoFlags = new Dictionary<int, IReadOnlyList<DietFlag>>();

    /// <summary>Hay una silla por persona, ni una más, y cada una se puede tocar y dice cómo va.</summary>
    [Fact]
    public async Task Every_person_has_a_chair_that_says_how_it_is_going()
    {
        var html = await RenderAsync<TableDrawing>(new()
        {
            ["Sizes"] = new[] { 4, 3 }, ["Live"] = true, ["Selected"] = 2, ["Focus"] = ((int, int)?)(1, 4),
            ["Looks"] = SeatLook.All(7, NoFlags, [new(2, TableLineState.Pending, false, false, 2)])
        });

        Assert.Equal(7, Regex.Matches(html, "<button[^>]*class=\"table-seat\"").Count);
        Assert.Matches("aria-pressed=\"true\"[^>]*aria-label=\"Silla 2, 2 por mandar\"", html);
        Assert.Equal(3, Regex.Matches(html, "data-dim=\"true\"").Count);
        Assert.Contains("Mesa A", html);
        Assert.Contains("Mesa B", html);
        Assert.DoesNotContain("Mesa C", html);
    }

    [Fact]
    public async Task A_preview_has_no_buttons_and_a_small_table_is_round()
    {
        var html = await RenderAsync<TableDrawing>(new() { ["Sizes"] = new[] { 2 }, ["Caption"] = "2 personas en una mesa" });

        Assert.DoesNotContain("<button", html);
        Assert.Contains("data-round", html);
        Assert.Contains("aria-label=\"2 personas en una mesa\"", html);
        Assert.DoesNotContain("Mesa A", html);
    }

    /// <summary>De entrada cada mesa conserva su cuenta y no se puede guardar sin elegir otra mesa.</summary>
    [Fact]
    public async Task The_panel_keeps_separate_checks_by_default()
    {
        var html = await RenderAsync<JoinTablesPanel>(new() { ["View"] = Table(4), ["Others"] = new[] { Summary("Ana Torres", 2) } });

        Assert.Matches("aria-pressed=\"true\"[^>]*><span[^>]*><strong[^>]*>Cada mesa conserva su cuenta", html);
        Assert.Contains("Ana Torres", html);
        Assert.Matches("disabled[^>]*>Elige otra mesa", html);
        Assert.Contains("Más mesas<", html);
    }

    /// <summary>Sin otra mesa sentada solo se puede cambiar cuántas mesas usa el grupo.</summary>
    [Fact]
    public async Task Alone_the_group_can_only_take_more_tables()
    {
        var html = await RenderAsync<JoinTablesPanel>(new() { ["View"] = Table(12) });

        Assert.Contains("12 personas en 3 mesas juntas", html);
        Assert.Contains("Guardar mesas", html);
        Assert.DoesNotContain("¿Y las cuentas?", html);
    }

    private static TableView Table(int people) =>
        new(Guid.NewGuid(), Guid.NewGuid(), "Brasa", new(20, 0), null, "Grupo Salgado", people, TableStatus.Seated, null, NoFlags, [], []);

    private static TableSummary Summary(string name, int people) => new(Guid.NewGuid(), name, people, new(20, 0), TableStatus.Seated, false, 0, 0, false);

    private static async Task<string> RenderAsync<T>(Dictionary<string, object?> parameters) where T : IComponent
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () => WebUtility.HtmlDecode(
            (await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters))).ToHtmlString()));
    }
}
