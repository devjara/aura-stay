using System.Net;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Configuration.Appearance;
using AuraStay.Web.Features.Configuration.Appearance.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace AuraStay.Tests.Configuration;

public sealed class AppearanceFrontendTests
{
    [Theory]
    [InlineData(LogoVariant.Wide)]
    [InlineData(LogoVariant.Square)]
    public async Task Read_only_logo_has_both_backgrounds_without_mutation_controls(LogoVariant variant)
    {
        var html = await Render(new()
        {
            ["Variant"] = variant,
            ["Logo"] = new LogoInfo(variant, "/branding/sample.png", "image/png", 1200, DateTime.UtcNow),
            ["CanEdit"] = false
        });
        Assert.Contains("Fondo claro", html);
        Assert.Contains("Fondo oscuro", html);
        Assert.Contains("/branding/sample.png", html);
        Assert.DoesNotContain("type=\"file\"", html);
        Assert.DoesNotContain("Quitar logo", html);
        Assert.DoesNotContain("Guardar logo", html);
    }

    [Fact]
    public async Task Selected_logo_is_previewed_on_both_backgrounds_before_explicit_save()
    {
        var html = await Render(new()
        {
            ["CanEdit"] = true, ["PreviewUrl"] = "data:image/png;base64,aGVsbG8="
        });
        Assert.Equal(2, html.Split("data:image/png;base64,aGVsbG8=").Length - 1);
        Assert.Contains("todavía no se ha guardado", html);
        Assert.Contains("Guardar logo", html);
        Assert.Contains("Cancelar", html);
    }

    [Fact]
    public async Task Busy_logo_disables_upload_and_save_controls()
    {
        var html = await Render(new()
        {
            ["CanEdit"] = true, ["Busy"] = true, ["PreviewUrl"] = "data:image/png;base64,aGVsbG8="
        });
        Assert.Contains("<fieldset disabled", html);
        Assert.Contains("accept=\"image/png,image/jpeg,image/webp\"", html);
        Assert.Contains("disabled", html);
    }

    private static async Task<string> Render(Dictionary<string, object?> parameters)
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<BrandLogoCard>(ParameterView.FromDictionary(parameters));
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    private sealed class NoBrowserJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => ValueTask.FromResult(default(TValue)!);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => InvokeAsync<TValue>(identifier, args);
    }
}
