using System.Net;
using System.Text.RegularExpressions;
using AuraStay.Web.Features.Events.Agenda;
using AuraStay.Web.Features.Events.Agenda.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AuraStay.Tests.Events;

public sealed class AgendaWeekBoardTests
{
    private static readonly DateOnly Today = new(2026, 12, 16);

    private static ActivityRow Row(int day, string title, int? capacity, bool published, int hour = 10) =>
        new(Guid.NewGuid(), title, null, new(2026, 12, day), new(hour, 0), null, "Terraza", capacity, published);

    /// <summary>
    /// La semana pinta hoy resaltado, los días pasados atenuados, el día vacío
    /// dicho con palabras y cada tarjeta con su cupo o «Acceso libre».
    /// </summary>
    [Fact]
    public async Task The_week_marks_today_past_days_and_each_card_capacity()
    {
        var html = await Render([Row(14, "Yoga", 20, true), Row(16, "Coctelería", 12, false), Row(16, "Aquaeróbics", null, true, 9)]);

        Assert.Matches("class=\"agenda-day\" data-today=\"true\"", html);
        Assert.Matches("class=\"agenda-day\" data-today=\"false\" data-past=\"true\"", html);
        Assert.Contains("0 de 20 lugares", html);
        Assert.Contains("Acceso libre", html);
        Assert.Contains("Sin actividades", html);
        Assert.Contains("3 de 3 actividades caen en esta semana", html);
        Assert.Matches("class=\"agenda-act\" data-published=\"false\"", html);
    }

    /// <summary>
    /// Las actividades de un día van por hora, y el cuadrante no usa el
    /// <c>title</c> nativo: lo que hay que leer va en <c>aria-label</c>.
    /// </summary>
    [Fact]
    public async Task Cards_follow_the_clock_and_carry_no_native_tooltip()
    {
        var html = await Render([Row(16, "Noche de cine", null, true, 20), Row(16, "Aquaeróbics", null, true, 9)]);

        Assert.True(html.IndexOf("Aquaeróbics", StringComparison.Ordinal) < html.IndexOf("Noche de cine", StringComparison.Ordinal));
        Assert.DoesNotMatch("\\stitle=\"", html);
        Assert.Contains("Programar una actividad el miércoles 16 de diciembre", html);
    }

    private static async Task<string> Render(IReadOnlyList<ActivityRow> rows)
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var parameters = new Dictionary<string, object?>
        {
            ["Rows"] = rows,
            ["Week"] = AgendaWeek.Of(Today),
            ["WeekChanged"] = EventCallback.Factory.Create<AgendaWeek>(new object(), _ => { }),
            ["Today"] = Today
        };
        return await renderer.Dispatcher.InvokeAsync(async () => WebUtility.HtmlDecode((await renderer.RenderComponentAsync<AgendaWeekBoard>(ParameterView.FromDictionary(parameters))).ToHtmlString()));
    }
}
