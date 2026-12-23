using System.Net;
using System.Text.RegularExpressions;
using AuraStay.Web.Common.Ui.Kpis;
using AuraStay.Web.Common.Ui.Skeletons;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>Las siluetas grises que ocupan el lugar de lo que se está cargando.</summary>
public sealed class SkeletonTests
{
    /// <summary>
    /// El lector de pantalla oye qué se carga, y nada de lo gris.
    /// </summary>
    [Theory]
    [InlineData(SkeletonShape.Table)]
    [InlineData(SkeletonShape.Cards)]
    [InlineData(SkeletonShape.List)]
    [InlineData(SkeletonShape.Detail)]
    [InlineData(SkeletonShape.Form)]
    [InlineData(SkeletonShape.Report)]
    [InlineData(SkeletonShape.Calendar)]
    [InlineData(SkeletonShape.Month)]
    [InlineData(SkeletonShape.Board)]
    [InlineData(SkeletonShape.Tiles)]
    [InlineData(SkeletonShape.Lines)]
    public async Task Every_shape_announces_the_load_and_hides_its_bars(SkeletonShape shape)
    {
        var html = await RenderAsync<Skeleton>(new()
        {
            [nameof(Skeleton.Shape)] = shape,
            [nameof(Skeleton.Label)] = "Cargando reservaciones…",
            [nameof(Skeleton.Columns)] = new[] { "Unidad", "Estado", "Acciones" }
        });

        Assert.Matches("role=\"status\"[^>]*>Cargando reservaciones…<", html);
        Assert.Contains("placeholder-wave", html);
        Assert.DoesNotMatch("<span class=\"placeholder(?![^>]*aria-hidden=\"true\")[^>]*>", html);
    }

    /// <summary>Lo que ya se sabe no se tapa: la onda no pasa por los encabezados.</summary>
    [Fact]
    public async Task A_table_keeps_its_title_and_headings_out_of_the_wave()
    {
        var html = await RenderAsync<Skeleton>(new()
        {
            [nameof(Skeleton.Shape)] = SkeletonShape.Table,
            [nameof(Skeleton.Label)] = "Cargando cupones…",
            [nameof(Skeleton.Title)] = "Cupones",
            [nameof(Skeleton.Columns)] = new[] { "Código", "Vigencia" }
        });

        var beforeWave = html[..html.IndexOf("placeholder-wave", StringComparison.Ordinal)];
        Assert.Contains("Cupones", beforeWave);
        Assert.Contains("Código", beforeWave);
        Assert.Contains("Vigencia", beforeWave);
    }

    /// <summary>
    /// Mientras carga, un indicador no enseña un cero falso ni pide atención; el
    /// nombre sí se ve.
    /// </summary>
    [Fact]
    public async Task A_loading_indicator_hides_its_figure_and_keeps_its_name()
    {
        var html = await RenderAsync<KpiGrid>(Grid(loading: true));

        Assert.Contains("Llegadas", html);
        Assert.Contains("placeholder", html);
        Assert.DoesNotContain("kpi-card__number", html);
        Assert.DoesNotContain("kpi-card--attention", html);
        Assert.DoesNotContain("Revisar", html);
    }

    /// <summary>Al cambiar un filtro las cifras anteriores siguen a la vista.</summary>
    [Fact]
    public async Task Indicators_turn_gray_only_before_the_first_load()
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<ReloadingGrid>();
            return root.ToHtmlString();
        });

        Assert.Contains("kpi-card__number", html);
        Assert.DoesNotContain("placeholder", html);
    }

    /// <summary>
    /// Una carga de pantalla se dibuja con su silueta. El giro queda solo para los
    /// botones, que usan el tamaño chico, y para el portal del huésped, que tiene su
    /// propio diseño.
    /// </summary>
    [Fact]
    public void No_screen_goes_back_to_a_page_spinner()
    {
        var offenders = Screens()
            .Where(file => Path.GetFileName(file) != "GuestPortal.razor")
            .Where(file => Regex.Matches(File.ReadAllText(file), "spinner-border(?!-)(?<rest>[^\"]*)")
                .Any(match => !match.Groups["rest"].Value.Contains("spinner-border-sm", StringComparison.Ordinal)))
            .Select(Path.GetFileName);

        Assert.Empty(offenders);
    }

    /// <summary>
    /// Los encabezados grises son los de la tabla que llega después: si alguien
    /// cambia una columna, aquí se nota.
    /// </summary>
    [Fact]
    public void Skeleton_headings_match_the_table_that_replaces_them()
    {
        var files = Screens().ToArray();
        var headings = files.ToDictionary(file => file, file => Headings(File.ReadAllText(file)));
        var checkedTables = 0;

        foreach (var file in files)
        {
            foreach (Match match in Regex.Matches(File.ReadAllText(file), "<Skeleton [^\\n]*Columns=\"@\\(\\[(?<list>[^\\n]*?)\\]\\)\""))
            {
                var columns = string.Join('|', Regex.Matches(match.Groups["list"].Value, "\"([^\"]*)\"").Select(x => x.Groups[1].Value));
                Assert.True(headings.Values.Any(value => value == columns), $"{Path.GetFileName(file)}: ninguna tabla tiene «{columns}».");
                checkedTables++;
            }
        }

        Assert.True(checkedTables >= 18, $"Solo se compararon {checkedTables} tablas.");
    }

    private static string Headings(string source) => string.Join('|', Regex.Matches(source, "<th\\b[^>]*>(.*?)</th>", RegexOptions.Singleline)
        .Select(match => Regex.Replace(Regex.Replace(match.Groups[1].Value, "<[^>]+>", ""), "\\s+", " ").Trim())
        .Where(text => text.Length > 0 && text[0] != '@'));

    private static Dictionary<string, object?> Grid(bool loading) => new()
    {
        [nameof(KpiGrid.Label)] = "Resumen",
        [nameof(KpiGrid.Loading)] = loading,
        [nameof(KpiGrid.ChildContent)] = Card
    };

    private static readonly RenderFragment Card = builder =>
    {
        builder.OpenComponent<KpiCard>(0);
        builder.AddComponentParameter(1, nameof(KpiCard.Label), "Llegadas");
        builder.AddComponentParameter(2, nameof(KpiCard.Value), "0");
        builder.AddComponentParameter(3, nameof(KpiCard.Icon), "ti ti-login");
        builder.AddComponentParameter(4, nameof(KpiCard.Attention), "Revisar");
        builder.CloseComponent();
    };

    /// <summary>Una pantalla que ya cargó y vuelve a consultar.</summary>
    private sealed class ReloadingGrid : ComponentBase
    {
        private bool _loading;

        protected override async Task OnInitializedAsync()
        {
            await Task.Yield();
            _loading = true;
        }

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.OpenComponent<KpiGrid>(0);
            builder.AddMultipleAttributes(1, Grid(_loading)!);
            builder.CloseComponent();
        }
    }

    private static async Task<string> RenderAsync<T>(Dictionary<string, object?> parameters) where T : IComponent
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () => WebUtility.HtmlDecode(
            (await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters))).ToHtmlString()));
    }

    private static IEnumerable<string> Screens()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "src", "AuraStay.Web", "Features")))
            folder = folder.Parent;
        return Directory.EnumerateFiles(Path.Combine(folder!.FullName, "src", "AuraStay.Web", "Features"), "*.razor", SearchOption.AllDirectories);
    }
}
