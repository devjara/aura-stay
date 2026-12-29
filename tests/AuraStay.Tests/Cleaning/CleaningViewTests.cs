using System.Net;
using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Common.Ui.Toasts;
using AuraStay.Web.Features.Dashboard;
using AuraStay.Web.Features.Dashboard.Models;
using AuraStay.Web.Features.Hospitality.Cleaning.Models;
using AuraStay.Web.Features.Hospitality.Cleaning.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AuraStay.Tests.Cleaning;

/// <summary>La pestaña Limpieza pintada sin base de datos.</summary>
public sealed class CleaningViewTests
{
    private static readonly CleaningBoard Board = new(new(2026, 12, 29), new(2026, 12, 29, 12, 0, 0),
    [
        new(Guid.NewGuid(), "Villa Arena", "Villa", "/a.webp", DoorState.Arriving, CleaningState.Dirty, "Salieron a las 10:40", 6, new(15, 0), null, "Cuna"),
        new(Guid.NewGuid(), "Suite Aura", "Suite", "/b.webp", DoorState.Free, CleaningState.InProgress, "Rosa, desde las 10:50"),
        new(Guid.NewGuid(), "Loft Salina", "Loft", "/c.webp", DoorState.Arriving, CleaningState.Ready, "Luis, a las 9:30", 2, new(15, 0))
    ]);

    /// <summary>Cada cabaña ofrece su siguiente paso y lo que hay que preparar.</summary>
    [Fact]
    public async Task Each_cabin_offers_its_next_step()
    {
        var html = await RenderAsync(Board, canEdit: true);

        Assert.Contains("Empezar Villa Arena", html);
        Assert.Contains("Marcar lista Suite Aura", html);
        Assert.Contains("Volver a limpiar Loft Salina", html);
        Assert.Contains("Cuna", html);
        Assert.Contains("1 de 2", html);
        Assert.Contains("15:00 · 6 personas", html);
    }

    /// <summary>Quien solo puede ver no encuentra botones que no podría usar.</summary>
    [Fact]
    public async Task A_viewer_sees_no_action_buttons()
    {
        var html = await RenderAsync(Board, canEdit: false);

        Assert.Contains("Por limpiar", html);
        Assert.DoesNotContain("Empezar", html);
        Assert.DoesNotContain("Marcar lista", html);
        Assert.DoesNotContain("Volver a limpiar", html);
    }

    /// <summary>Sin unidades lo dice, en vez de quedar en blanco.</summary>
    [Fact]
    public async Task Without_units_it_says_so() =>
        Assert.Contains("Aún no hay unidades", await RenderAsync(Board with { Units = [] }, canEdit: true));

    private static async Task<string> RenderAsync(CleaningBoard board, bool canEdit)
    {
        await using var services = new ServiceCollection().AddLogging()
            .AddSingleton(new ToastService(TimeProvider.System))
            .AddSingleton(new CleaningService(new NoDatabase(), new NoTenant(), StaffMailFixture.Session(), TestGuard.Deny, TimeProvider.System))
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<DashboardCleaning>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Board"] = board,
                ["CanEdit"] = canEdit
            }));
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    private sealed class NoDatabase : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => throw new InvalidOperationException("Esta prueba no usa la base.");
    }

    private sealed class NoTenant : ITenantContext
    {
        public Guid? PropertyId => null;
        public bool IsSuperAdmin => false;
    }
}
