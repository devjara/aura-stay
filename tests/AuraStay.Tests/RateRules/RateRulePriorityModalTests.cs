using System.Net;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.RateRules;
using AuraStay.Web.Features.Hospitality.RateRules.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace AuraStay.Tests.RateRules;

public sealed class RateRulePriorityModalTests
{
    private static readonly DateOnly Day = new(2027, 5, 10);

    private static RateRule Rule(int priority) => new()
    {
        Id = Guid.NewGuid(),
        Name = "Temporada alta",
        UnitName = "Suite",
        From = Day,
        Through = Day.AddDays(5),
        RatePerNight = 2000m,
        Priority = priority
    };

    private static async Task<string> RenderAsync(string parameter, RateRule rule)
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<RateRuleModal>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["IsOpen"] = true,
                ["Today"] = Day,
                ["Units"] = new[] { new Unit("Suite", "Suite", 1000m) },
                [parameter] = rule
            }));
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    /// <summary>
    /// Una regla guardada con la escala anterior, de 1 a 100, se puede seguir
    /// editando: la prioridad queda en 10 y el modal explica el cambio.
    /// </summary>
    [Theory]
    [InlineData("Editing")]
    [InlineData("Duplicating")]
    public async Task A_rule_from_the_old_scale_is_capped_at_ten_with_a_notice(string parameter)
    {
        var html = await RenderAsync(parameter, Rule(50));

        Assert.Contains("Esta regla tenía prioridad 50", html);
        Assert.Contains("quedará en 10", html);
    }

    /// <summary>
    /// Una prioridad válida no muestra ningún aviso.
    /// </summary>
    [Fact]
    public async Task A_rule_within_range_shows_no_notice()
    {
        var html = await RenderAsync("Editing", Rule(5));

        Assert.DoesNotContain("Esta regla tenía prioridad", html);
    }

    /// <summary>El botón impide enviar tarifas fuera de rango y permite ambos límites.</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(500000, true)]
    [InlineData(500001, false)]
    public async Task Submit_availability_respects_the_rate_bounds(int amount, bool enabled)
    {
        var html = await RenderAsync("Editing", Rule(5) with { RatePerNight = amount });
        var button = System.Text.RegularExpressions.Regex.Match(html, "<button[^>]*type=\"submit\"[^>]*>").Value;
        Assert.NotEmpty(button);
        Assert.Equal(!enabled, button.Contains("disabled", StringComparison.Ordinal));
    }

    /// <summary>Los otros campos obligatorios también bloquean el guardado.</summary>
    [Theory]
    [InlineData("name")]
    [InlineData("days")]
    [InlineData("minimumLow")]
    [InlineData("minimumHigh")]
    [InlineData("reversedDates")]
    [InlineData("longDates")]
    public async Task Invalid_rule_fields_disable_submit(string scenario)
    {
        var rule = Rule(5);
        rule = scenario switch
        {
            "name" => rule with { Name = "" },
            "days" => rule with { Days = RuleDays.None },
            "minimumLow" => rule with { MinNights = 0 },
            "minimumHigh" => rule with { MinNights = 31 },
            "reversedDates" => rule with { Through = Day.AddDays(-1) },
            _ => rule with { Through = Day.AddDays(731) }
        };
        var html = await RenderAsync("Editing", rule);
        var button = System.Text.RegularExpressions.Regex.Match(html, "<button[^>]*type=\"submit\"[^>]*>").Value;
        Assert.NotEmpty(button);
        Assert.Contains("disabled", button);
    }

    /// <summary>Duplicar exige seleccionar las unidades de destino antes de crear.</summary>
    [Fact]
    public async Task Duplicating_without_destination_units_disables_submit()
    {
        var html = await RenderAsync("Duplicating", Rule(5));
        var button = System.Text.RegularExpressions.Regex.Match(html, "<button[^>]*type=\"submit\"[^>]*>").Value;
        Assert.NotEmpty(button);
        Assert.Contains("disabled", button);
    }

    private sealed class NoBrowserJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            => ValueTask.FromException<TValue>(new InvalidOperationException("El render estático no ejecuta JavaScript."));
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => InvokeAsync<TValue>(identifier, args);
    }
}
