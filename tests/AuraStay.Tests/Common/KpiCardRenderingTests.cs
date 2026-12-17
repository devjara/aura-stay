using System.Net;
using AuraStay.Web.Common.Ui.Kpis;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>La tarjeta de indicador común a todas las pantallas del panel.</summary>
public sealed class KpiCardRenderingTests
{
    /// <summary>
    /// El signo de moneda y el de porcentaje se pintan aparte y más chicos, incluido
    /// el signo de una diferencia de caja.
    /// </summary>
    [Theory]
    [InlineData("$12,480", "$", "12,480")]
    [InlineData("-$350", "−$", "350")]
    [InlineData("+$40", "+$", "40")]
    [InlineData("62.5 %", "", "62.5")]
    public async Task Currency_and_percent_signs_are_split_from_the_number(string value, string prefix, string number)
    {
        var html = await RenderAsync(new() { [nameof(KpiCard.Value)] = value });

        Assert.Matches(Span("kpi-card__number", number), html);
        if (prefix.Length > 0)
            Assert.Matches(Span("kpi-card__affix", prefix), html);
        if (value.EndsWith('%'))
            Assert.Matches(Span("kpi-card__affix kpi-card__affix--after", "%"), html);
    }

    /// <summary>
    /// Una tarjeta que pide atención cambia el periodo por su aviso, y una sin datos
    /// apaga la cifra.
    /// </summary>
    [Fact]
    public async Task Attention_replaces_the_period_and_neutral_quiets_the_card()
    {
        var flagged = await RenderAsync(new()
        {
            [nameof(KpiCard.Tone)] = KpiTone.Danger,
            [nameof(KpiCard.Period)] = "Hoy",
            [nameof(KpiCard.Attention)] = "Revisar"
        });
        var quiet = await RenderAsync(new() { [nameof(KpiCard.Tone)] = KpiTone.Neutral });

        Assert.Contains("kpi-card--attention", flagged);
        Assert.Contains("data-tone=\"danger\"", flagged);
        Assert.Contains("Revisar", flagged);
        Assert.DoesNotContain("kpi-card__period", flagged);
        Assert.Contains("kpi-card--quiet", quiet);
    }

    /// <summary>La barra nunca se sale de su carril, aunque la cifra pase de cien.</summary>
    [Fact]
    public async Task The_meter_is_clamped_to_its_track()
    {
        var html = await RenderAsync(new() { [nameof(KpiCard.Meter)] = 140d, [nameof(KpiCard.Target)] = 75d });

        Assert.Contains("aria-valuenow=\"100\"", html);
        Assert.Contains("width: 100%", html);
        Assert.Contains("left: 75%", html);
    }

    /// <summary>Un span con esa clase y ese texto, sin importar el atributo del CSS aislado.</summary>
    private static string Span(string cssClass, string text) =>
        $"<span class=\"{System.Text.RegularExpressions.Regex.Escape(cssClass)}\"[^>]*>{System.Text.RegularExpressions.Regex.Escape(text)}</span>";

    private static async Task<string> RenderAsync(Dictionary<string, object?> parameters)
    {
        parameters.TryAdd(nameof(KpiCard.Label), "Ingresos");
        parameters.TryAdd(nameof(KpiCard.Value), "$100");
        parameters.TryAdd(nameof(KpiCard.Icon), "ti ti-coin");

        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<KpiCard>(ParameterView.FromDictionary(parameters));
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }
}
