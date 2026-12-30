using System.Net;
using System.Reflection;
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

public sealed class ServiceTableDirectoryTests
{
    private static TableSummary[] Tables => Enumerable.Range(1, 19).Select(i => new TableSummary(Guid.NewGuid(), i == 1 ? "Familia López" : $"Reserva {i}", 2, new(13, 0), i == 1 ? TableStatus.Seated : i == 2 ? TableStatus.Confirmed : TableStatus.Pending, false, 0, 0, false)).ToArray();

    /// <summary>
    /// La búsqueda ignora acentos, los filtros separan sentadas de las que
    /// faltan por llegar, y cualquier cambio vuelve a la primera página.
    /// </summary>
    [Fact]
    public async Task Search_ignores_accents_filters_by_status_and_resets_the_page()
    {
        await Render(Tables, false, async (html, harness) =>
        {
            Assert.Contains("1–8 de 19 mesas", html());
            Assert.Equal(8, Regex.Matches(html(), "class=\"service-reservation-card\"").Count);
            harness.FilterBy("seated");
            Assert.Contains("1–1 de 1 mesa", html());
            harness.FilterBy("arriving");
            Assert.Contains("1–8 de 18 mesas", html());
            harness.SearchFor("LOPEZ");
            Assert.Contains("Ninguna mesa coincide", html());
            harness.ClearFilters();
            Assert.Contains("1–8 de 19 mesas", html());
            harness.SearchFor("LOPEZ");
            Assert.Contains("Familia López", html());
            await Task.CompletedTask;
        });
    }

    /// <summary>Solo la mesa que más lleva esperando a la cocina se resalta; las demás dicen sus minutos sin color.</summary>
    [Fact]
    public async Task Only_the_longest_wait_is_highlighted()
    {
        var now = DateTime.UtcNow;
        TableSummary[] tables =
        [
            new(Guid.NewGuid(), "Camila Gallardo", 2, new(20, 0), TableStatus.Seated, false, 0, 1, false, OldestSentUtc: now.AddMinutes(-5.5)),
            new(Guid.NewGuid(), "Andrea Molina", 2, new(20, 0), TableStatus.Seated, false, 0, 2, false, OldestSentUtc: now.AddMinutes(-12.5))
        ];

        await Render(tables, false, async (html, _) =>
        {
            Assert.Matches("data-tone=\"late\"[^>]*>12 min en cocina", html());
            Assert.Matches("data-tone=\"info\"[^>]*>5 min en cocina", html());
            Assert.Single(Regex.Matches(html(), "data-tone=\"late\""));
            await Task.CompletedTask;
        });
    }

    /// <summary>
    /// Cada mesa dice lo que tiene pendiente sin abrirla, y la de un hospedado
    /// dice en qué cabaña duerme; también se le encuentra por la cabaña.
    /// </summary>
    [Fact]
    public async Task Each_table_shows_what_is_pending_and_where_the_guest_stays()
    {
        TableSummary[] tables =
        [
            new(Guid.NewGuid(), "Camila Gallardo", 2, new(20, 0), TableStatus.Seated, false, 2, 1, false, Clashes: 1),
            new(Guid.NewGuid(), "Andrea Molina", 2, new(20, 0), TableStatus.Seated, true, 0, 0, false, Served: 3, Unit: "Cabaña Marea")
        ];

        await Render(tables, false, async (html, harness) =>
        {
            Assert.Contains("2 por mandar", html());
            Assert.Contains("1 en cocina", html());
            Assert.Contains("1 choque de alergia", html());
            Assert.Contains("Todo servido", html());
            Assert.Contains("Hospedada · Cabaña Marea", html());
            Assert.Contains("Externa", html());
            harness.SearchFor("marea");
            Assert.DoesNotContain("Camila Gallardo", html());
            Assert.Contains("Andrea Molina", html());
            await Task.CompletedTask;
        });
    }

    /// <summary>
    /// Un turno sin mesas no repite el aviso del centro: la lista solo dice
    /// qué aparecerá ahí, sin buscador, filtros ni contador.
    /// </summary>
    [Fact]
    public async Task An_empty_shift_shows_a_single_hint_without_filters()
    {
        await Render([], false, async (html, _) =>
        {
            Assert.Contains("Aquí aparecen las reservas del turno", html());
            Assert.DoesNotContain("Buscar mesa o huésped", html());
            Assert.DoesNotContain("No hay mesas", html());
            Assert.DoesNotContain("Sin mesas para este filtro", html());
            await Task.CompletedTask;
        });
    }

    /// <summary>Mientras corre una operación no se puede cambiar de mesa.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reservation_choices_are_disabled_while_an_operation_is_pending(bool busy)
    {
        await Render(Tables, busy, async (html, _) =>
        {
            var buttons = Regex.Matches(html(), "<button[^>]*class=\"service-reservation-card\"[^>]*>");
            Assert.Equal(8, buttons.Count);
            Assert.All(buttons.Cast<Match>(), button => Assert.Equal(busy, button.Value.Contains("disabled")));
            await Task.CompletedTask;
        });
    }

    private static async Task Render(TableSummary[] tables, bool busy, Func<Func<string>, Harness, Task> check)
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        Harness? harness = null;
        var root = await renderer.Dispatcher.InvokeAsync(() => renderer.RenderComponentAsync<Harness>(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Tables"] = tables, ["Busy"] = busy, ["Capture"] = (Action<Harness>)(value => harness = value) })));
        await renderer.Dispatcher.InvokeAsync(() => check(() => WebUtility.HtmlDecode(root.ToHtmlString()), harness!));
    }

    public sealed class Harness : ServiceTableDirectory
    {
        private static readonly BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        [Parameter] public Action<Harness>? Capture { get; set; }
        protected override void OnInitialized() => Capture?.Invoke(this);
        public void SearchFor(string text) { typeof(ServiceTableDirectory).GetMethod("Search", Private)!.Invoke(this, [new ChangeEventArgs { Value = text }]); StateHasChanged(); }
        public void FilterBy(string filter) { typeof(ServiceTableDirectory).GetMethod("Filter", Private)!.Invoke(this, [filter]); StateHasChanged(); }
        public void ClearFilters() { typeof(ServiceTableDirectory).GetMethod("Clear", Private)!.Invoke(this, []); StateHasChanged(); }
    }
}
