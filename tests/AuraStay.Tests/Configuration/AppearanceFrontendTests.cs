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

    [Fact]
    public async Task Ticket_preview_uses_the_draft_and_hides_the_logo_when_printing_is_disabled()
    {
        var html = await Render<BrandChannelPreview>(new()
        {
            ["Channel"] = "ticket", ["Logo"] = "/custom-logo.png", ["Monochrome"] = "/mono.png",
            ["Draft"] = new BrandStudioDraft { BusinessName = "Alojamiento del Bosque", BusinessContact = "Recepción · 123", TicketFooter = "Red: Bosque\nGracias por visitarnos", TicketWidth = 58, PrintLogo = false }
        });
        Assert.Contains("Alojamiento del Bosque", html);
        Assert.Contains("Red: Bosque", html);
        Assert.Contains("Gracias por visitarnos", html);
        Assert.Contains("is-narrow", html);
        Assert.DoesNotContain("src=\"/mono.png\"", html);
        Assert.Contains("Sin valor fiscal", html);
    }

    [Fact]
    public async Task Guest_preview_honors_neutral_bubbles_and_hidden_extensions()
    {
        var html = await Render<BrandChannelPreview>(new()
        {
            ["Channel"] = "guest", ["Draft"] = new BrandStudioDraft { PortalWelcome = "Solicita tu PIN en recepción.", NeutralBubbles = true, ShowExtensions = false }
        });
        Assert.Contains("Solicita tu PIN en recepción.", html);
        Assert.Contains("background:#263238", html);
        Assert.DoesNotContain("Directorio de extensiones", html);
    }

    [Fact]
    public async Task Login_preview_uses_custom_cover_copy_and_signature_preference()
    {
        var html = await Render<BrandChannelPreview>(new()
        {
            ["Channel"] = "login", ["Draft"] = new BrandStudioDraft { Cover = "/cover.webp", WelcomeTitle = "Bienvenidos a la propiedad", WelcomeSubtitle = "Cada detalle cuenta", ShowSignature = false }
        });
        Assert.Contains("/cover.webp", html);
        Assert.Contains("Bienvenidos a la propiedad", html);
        Assert.Contains("Cada detalle cuenta", html);
        Assert.DoesNotContain("Con el respaldo de AuraStay", html);
    }

    [Fact]
    public async Task Preview_style_scopes_the_color_radius_and_approved_typography()
    {
        var html = await Render<BrandChannelPreview>(new()
        {
            ["Color"] = "#2E5A44", ["Draft"] = new BrandStudioDraft { Radius = 14, Typography = "editorial" }
        });
        Assert.Contains("--primary-rgb:46, 90, 68", html);
        Assert.Contains("--studio-radius:14px", html);
        Assert.Contains("Georgia", html);
        Assert.Contains("Reserva confirmada", html);
    }

    private static async Task<string> Render(Dictionary<string, object?> parameters)
        => await Render<BrandLogoCard>(parameters);

    private static async Task<string> Render<T>(Dictionary<string, object?> parameters) where T : IComponent
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters));
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    private sealed class NoBrowserJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => ValueTask.FromResult(default(TValue)!);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => InvokeAsync<TValue>(identifier, args);
    }
}
