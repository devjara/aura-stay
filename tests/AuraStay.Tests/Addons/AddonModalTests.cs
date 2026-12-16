using System.Net;
using System.Text.RegularExpressions;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Addons;
using AuraStay.Web.Features.Hospitality.Addons.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace AuraStay.Tests.Addons;

public sealed class AddonModalTests
{
    private static Addon Service(decimal price) => new()
    {
        Id = Guid.NewGuid(),
        Name = "Traslado al aeropuerto",
        Price = price,
        PricingType = AddonPricingType.PerStay
    };

    private static async Task<string> RenderAsync(Addon? addon, string parameter = "Editing")
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<AddonModal>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["IsOpen"] = true,
                [parameter] = addon
            }));
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    /// <summary>El precio cero es cortesía y ambos límites válidos permiten guardar.</summary>
    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(1000000, true)]
    [InlineData(1000001, false)]
    public async Task Submit_respects_price_bounds_without_blocking_complimentary_services(int price, bool enabled)
    {
        var html = await RenderAsync(Service(price));
        var button = Regex.Match(html, "<button[^>]*type=\"submit\"[^>]*>").Value;
        Assert.NotEmpty(button);
        Assert.Equal(!enabled, button.Contains("disabled", StringComparison.Ordinal));
        if (price == 0) Assert.Contains("Cortesía", html);
    }

    /// <summary>Un servicio nuevo necesita nombre antes de poder crearse.</summary>
    [Fact]
    public async Task A_new_service_without_a_name_cannot_be_submitted()
    {
        var html = await RenderAsync(null);
        Assert.Contains("disabled", Regex.Match(html, "<button[^>]*type=\"submit\"[^>]*>").Value);
    }

    /// <summary>El precio conserva símbolo, miles y centavos al abrir la edición.</summary>
    [Fact]
    public async Task Editing_displays_the_exact_monetary_price()
    {
        var html = await RenderAsync(Service(2500.50m));
        Assert.Contains("value=\"$2,500.50\"", html);
    }

    /// <summary>Un tipo de cobro ajeno al catálogo no puede guardarse.</summary>
    [Fact]
    public async Task An_unknown_pricing_type_disables_submit()
    {
        var html = await RenderAsync(Service(100m) with { PricingType = (AddonPricingType)99 });
        Assert.Contains("disabled", Regex.Match(html, "<button[^>]*type=\"submit\"[^>]*>").Value);
    }

    private sealed class NoBrowserJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            => ValueTask.FromException<TValue>(new InvalidOperationException("El render estático no ejecuta JavaScript."));

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => InvokeAsync<TValue>(identifier, args);
    }
}
