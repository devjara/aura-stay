using AuraStay.Web.Common.Ui.Actions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>
/// Las acciones de fila compartidas por todas las tablas, y la trampa de los
/// `_Imports.razor` que las dejó sin funcionar la primera vez.
/// </summary>
public class RowActionsTests
{
    /// <summary>
    /// El color es lo que homologa las tablas: cada tono tiene el suyo y
    /// ninguno repite el rojo de Eliminar.
    /// </summary>
    [Theory]
    [InlineData(ActionTone.View, "primary")]
    [InlineData(ActionTone.Edit, "info")]
    [InlineData(ActionTone.Utility, "dark")]
    [InlineData(ActionTone.Positive, "success")]
    [InlineData(ActionTone.Caution, "warning")]
    [InlineData(ActionTone.Danger, "danger")]
    public void Each_tone_maps_to_its_own_color(ActionTone tone, string color) =>
        Assert.Equal(color, RowAction.Color(tone));

    /// <summary>
    /// Ningún tono sale en `secondary`: en Vyzor es rosa y, junto al rojo de
    /// Eliminar, «Duplicar» parecía otra forma de borrar.
    /// </summary>
    [Fact]
    public void No_tone_uses_the_pink_secondary_color() =>
        Assert.DoesNotContain(Enum.GetValues<ActionTone>(), tone => RowAction.Color(tone) == "secondary");

    /// <summary>
    /// El botón de utilidad es el gris sólido; los demás, la variante clara de
    /// su color.
    /// </summary>
    [Theory]
    [InlineData(ActionTone.Utility, "btn-light")]
    [InlineData(ActionTone.Edit, "btn-info-light")]
    [InlineData(ActionTone.Danger, "btn-danger-light")]
    public void Each_tone_has_its_button_class(ActionTone tone, string css) =>
        Assert.Equal(css, RowAction.ButtonClass(tone));

    /// <summary>A partir de cuatro, al menú de tres puntos.</summary>
    [Fact]
    public void More_than_three_actions_go_to_the_menu() =>
        Assert.Equal(3, RowActions.InlineLimit);

    /// <summary>
    /// En tableta y teléfono hasta una sola acción va en los tres puntos: el
    /// menú se pinta siempre y el ancho decide cuál de los dos se ve.
    /// </summary>
    [Theory]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public async Task The_menu_is_always_rendered_and_inline_buttons_only_when_they_fit(int count, bool inline)
    {
        var html = await RenderAsync(Enumerable.Range(1, count)
            .Select(i => new RowAction($"Acción {i}", "ti ti-eye", ActionTone.View, () => Task.CompletedTask)));

        Assert.Contains("ti-dots-vertical", html);
        Assert.Equal(inline, html.Contains("row-actions-inline"));
        Assert.Equal(inline, html.Contains("row-actions-more--compact"));
    }

    /// <summary>Una acción que solo abre un documento es un enlace, también dentro del menú.</summary>
    [Fact]
    public async Task An_action_with_href_renders_links()
    {
        var html = await RenderAsync(
            [new RowAction("Ver PDF", "ti ti-file-text", ActionTone.Utility, () => Task.CompletedTask, Href: "/carta.pdf")]);

        Assert.Equal(2, html.Split("href=\"/carta.pdf\"").Length - 1);
    }

    private static async Task<string> RenderAsync(IEnumerable<RowAction?> actions)
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<RowActions>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["Actions"] = actions }))).ToHtmlString());
    }

    /// <summary>
    /// Todo componente tiene que ver `Microsoft.AspNetCore.Components.Web`
    /// desde algún `_Imports.razor` de su carpeta o de las de arriba.
    /// </summary>
    [Fact]
    public void Every_component_folder_sees_the_web_directives()
    {
        var web = FindWebProject();
        var blind = Directory.EnumerateFiles(web, "*.razor", SearchOption.AllDirectories)
            .Where(f => !IsBuildOutput(web, f))
            .Select(Path.GetDirectoryName)
            .Distinct()
            .Where(dir => !SeesWebDirectives(web, dir!))
            .Select(dir => Path.GetRelativePath(web, dir!))
            .ToList();

        Assert.True(blind.Count == 0,
            $"Carpetas sin Microsoft.AspNetCore.Components.Web en ningún _Imports.razor: {string.Join(", ", blind)}");
    }

    private static bool SeesWebDirectives(string web, string dir)
    {
        for (var current = new DirectoryInfo(dir); current is not null; current = current.Parent)
        {
            var imports = Path.Combine(current.FullName, "_Imports.razor");
            if (File.Exists(imports) &&
                File.ReadAllLines(imports).Any(l => l.Trim() == "@using Microsoft.AspNetCore.Components.Web"))
                return true;

            if (string.Equals(current.FullName.TrimEnd(Path.DirectorySeparatorChar), web.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return false;
    }

    private static bool IsBuildOutput(string web, string file)
    {
        var first = Path.GetRelativePath(web, file).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
        return first is "bin" or "obj";
    }

    private static string FindWebProject([System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Path.GetDirectoryName(source) })
        {
            if (string.IsNullOrEmpty(start) || !Directory.Exists(start)) continue;
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                var candidate = Path.Combine(dir.FullName, "src", "AuraStay.Web");
                if (File.Exists(Path.Combine(candidate, "AuraStay.Web.csproj")))
                    return candidate;
            }
        }

        throw new InvalidOperationException("No se encontró src/AuraStay.Web subiendo desde la salida de las pruebas ni desde su código fuente.");
    }
}
