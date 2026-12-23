using System.Net;
using System.Text.RegularExpressions;
using AuraStay.Web.Common.Ui.Empty;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>
/// El vacío compartido por todas las pantallas del panel.
/// </summary>
public sealed class EmptyStateTests
{
    /// <summary>Un módulo sin dibujo dejaría un hueco sin que nada fallara.</summary>
    [Fact]
    public void Every_art_has_its_file_with_the_art_fragment()
    {
        foreach (var art in Enum.GetValues<EmptyArt>())
        {
            var file = Path.Combine(WebRoot(), "assets", "images", "aurastay", "empty", $"{art.FileName()}.svg");
            Assert.True(File.Exists(file), $"Falta {file}");
            Assert.Contains("id=\"art\"", File.ReadAllText(file));
        }
    }

    /// <summary>Un color fijo no cambiaría en modo oscuro.</summary>
    [Fact]
    public void Art_files_take_their_colors_from_the_theme()
    {
        foreach (var art in Enum.GetValues<EmptyArt>())
        {
            var svg = File.ReadAllText(Path.Combine(WebRoot(), "assets", "images", "aurastay", "empty", $"{art.FileName()}.svg"));
            Assert.DoesNotMatch("(fill|stroke)=\"#(?!fff\")", svg);
        }
    }

    /// <summary>Sin a dónde ir, un botón sería mentira.</summary>
    [Fact]
    public async Task No_handler_means_no_button()
    {
        var html = await RenderAsync(new() { ["Kind"] = EmptyKind.NoMatches, ["Title"] = "Nada coincide" });
        Assert.Contains("Nada coincide", html);
        Assert.DoesNotContain("Limpiar filtros", html);
    }

    /// <summary>La situación trae su botón; la pantalla solo pone la acción.</summary>
    [Theory]
    [InlineData(EmptyKind.NoMatches, "Limpiar filtros")]
    [InlineData(EmptyKind.NoneInPeriod, "Elegir otro día")]
    [InlineData(EmptyKind.LoadFailed, "Reintentar")]
    public async Task Each_kind_brings_its_own_action(EmptyKind kind, string label)
    {
        var html = await RenderAsync(new()
        {
            ["Kind"] = kind, ["Title"] = "Vacío",
            ["OnAction"] = EventCallback.Factory.Create(this, () => { })
        });
        Assert.Matches($"<button[^>]*>\\s*(<i[^>]*></i>)?\\s*{label}", html);
    }

    /// <summary>Con destino, el botón es un enlace de verdad.</summary>
    [Fact]
    public async Task A_destination_renders_a_link()
    {
        var html = await RenderAsync(new()
        {
            ["Kind"] = EmptyKind.Notice, ["Title"] = "Vacío", ["Action"] = "Ir", ["Href"] = "/destino"
        });
        Assert.Matches("<a[^>]*href=\"/destino\"", html);
        Assert.DoesNotContain("<button", html);
    }

    /// <summary>En un renglón no cabe el dibujo: queda el icono.</summary>
    [Theory]
    [InlineData(EmptySize.Line, false)]
    [InlineData(EmptySize.Block, true)]
    [InlineData(EmptySize.Page, true)]
    public async Task The_line_size_never_shows_the_art(EmptySize size, bool art)
    {
        var html = await RenderAsync(new()
        {
            ["Kind"] = EmptyKind.FirstUse, ["Title"] = "Vacío", ["Size"] = size, ["Art"] = EmptyArt.Units
        });
        Assert.Equal(art, Regex.IsMatch(html, "empty/units\\.svg#art"));
    }

    /// <summary>Un fallo de carga se anuncia; un vacío normal no interrumpe.</summary>
    [Theory]
    [InlineData(EmptyKind.LoadFailed, true)]
    [InlineData(EmptyKind.FirstUse, false)]
    public async Task Only_a_failure_is_announced(EmptyKind kind, bool alert)
    {
        var html = await RenderAsync(new() { ["Kind"] = kind, ["Title"] = "Vacío" });
        Assert.Equal(alert, html.Contains("role=\"alert\""));
    }

    /// <summary>El «+» del dibujo promete crear algo: sin ese botón, no sale.</summary>
    [Theory]
    [InlineData(EmptyKind.FirstUse, true, true)]
    [InlineData(EmptyKind.FirstUse, false, false)]
    [InlineData(EmptyKind.NoneInPeriod, true, false)]
    public async Task The_plus_badge_needs_a_create_button(EmptyKind kind, bool hasAction, bool badge)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["Kind"] = kind, ["Title"] = "Vacío", ["Art"] = EmptyArt.Units, ["Action"] = "Seguir"
        };
        if (hasAction) parameters["OnAction"] = EventCallback.Factory.Create(this, () => { });
        Assert.Equal(badge, (await RenderAsync(parameters)).Contains("data-create"));
    }

    /// <summary>Donde de verdad no hay nada va la ilustración del módulo, no un icono suelto.</summary>
    [Fact]
    public void Every_truly_empty_view_carries_its_art()
    {
        var web = Directory.GetParent(WebRoot())!.FullName;
        var missing = new[] { "Features", "Components" }
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(web, folder), "*.razor", SearchOption.AllDirectories))
            .Where(file => Path.GetFileName(file) != "DashboardEmpty.razor")
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), "<EmptyState [\\s\\S]*?(/>|\">)")
                .Where(tag => Regex.IsMatch(tag.Value, "EmptyKind\\.(FirstUse|NoneInPeriod|AllDone)")
                    && !tag.Value.Contains("EmptySize.Line") && !tag.Value.Contains("Art="))
                .Select(tag => $"{Path.GetFileName(file)}: {tag.Value}"));
        Assert.Empty(missing);
    }

    private static async Task<string> RenderAsync(Dictionary<string, object?> parameters)
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () => WebUtility.HtmlDecode(
            (await renderer.RenderComponentAsync<EmptyState>(ParameterView.FromDictionary(parameters))).ToHtmlString()));
    }

    private static string WebRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "src", "AuraStay.Web", "wwwroot")))
            folder = folder.Parent;
        return Path.Combine(folder!.FullName, "src", "AuraStay.Web", "wwwroot");
    }
}
