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
    private static TableSummary[] Tables => Enumerable.Range(1, 19).Select(i => new TableSummary(Guid.NewGuid(), i == 1 ? "Familia López" : $"Reserva {i}", 2, new(13, 0), i == 1 ? TableStatus.Seated : i == 2 ? TableStatus.NoShow : TableStatus.Pending, false, 0, 0, false)).ToArray();

    [Fact]
    public async Task Search_ignores_accents_filters_by_status_and_resets_the_page()
    {
        await Render(false, async (html, harness) =>
        {
            Assert.Contains("1–8 de 19 reservas", html());
            Assert.Equal(8, Regex.Matches(html(), "class=\"service-reservation-card\"").Count);
            harness.SearchFor("LOPEZ");
            Assert.Contains("1–1 de 1 reserva", html());
            Assert.Contains("Familia López", html());
            harness.FilterBy(TableStatus.NoShow);
            Assert.Contains("No encontramos una reserva", html());
            harness.ClearFilters();
            Assert.Contains("1–8 de 19 reservas", html());
            await Task.CompletedTask;
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reservation_choices_are_disabled_while_an_operation_is_pending(bool busy)
    {
        await Render(busy, async (html, _) =>
        {
            var buttons = Regex.Matches(html(), "<button[^>]*class=\"service-reservation-card\"[^>]*>");
            Assert.Equal(8, buttons.Count);
            Assert.All(buttons.Cast<Match>(), button => Assert.Equal(busy, button.Value.Contains("disabled")));
            await Task.CompletedTask;
        });
    }

    private static async Task Render(bool busy, Func<Func<string>, Harness, Task> check)
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        Harness? harness = null;
        var root = await renderer.Dispatcher.InvokeAsync(() => renderer.RenderComponentAsync<Harness>(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Tables"] = Tables, ["Busy"] = busy, ["Capture"] = (Action<Harness>)(value => harness = value) })));
        await renderer.Dispatcher.InvokeAsync(() => check(() => WebUtility.HtmlDecode(root.ToHtmlString()), harness!));
    }

    public sealed class Harness : ServiceTableDirectory
    {
        [Parameter] public Action<Harness>? Capture { get; set; }
        protected override void OnInitialized() => Capture?.Invoke(this);
        public void SearchFor(string text) { typeof(ServiceTableDirectory).GetMethod("Search", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(this, [new ChangeEventArgs { Value = text }]); StateHasChanged(); }
        public void FilterBy(TableStatus status) { typeof(ServiceTableDirectory).GetMethod("Filter", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(this, [status]); StateHasChanged(); }
        public void ClearFilters() { typeof(ServiceTableDirectory).GetMethod("Clear", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(this, []); StateHasChanged(); }
    }
}
