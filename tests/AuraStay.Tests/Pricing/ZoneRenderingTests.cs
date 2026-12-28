using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Common.Ui;
using AuraStay.Web.Common.Ui.Toasts;
using AuraStay.Web.Features.Hospitality.Opportunities.Services;
using AuraStay.Web.Features.Hospitality.Zone;
using AuraStay.Web.Features.Hospitality.Zone.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.HtmlRendering.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace AuraStay.Tests.Pricing;

/// <summary>
/// «Tu zona» y «Lo que viene» se pintan enteras con datos de SQL Server.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class ZoneRenderingTests(SqlTestDatabase database) : IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.ZonePosts.IgnoreQueryFilters().ExecuteDeleteAsync();
        await db.LocalEvents.IgnoreQueryFilters().ExecuteDeleteAsync();
        await db.Competitors.IgnoreQueryFilters().ExecuteDeleteAsync();
    }

    /// <summary>La ocupación, los competidores y las publicaciones salen juntos.</summary>
    [Fact]
    public async Task The_zone_renders_with_its_data()
    {
        await using var services = Services();
        Assert.Null(await services.GetRequiredService<OpportunityService>().SaveCompetitorsAsync([new("Villa Pino", 2400m)]));
        Assert.Null(await services.GetRequiredService<ZoneService>().AddPostAsync(new("https://www.tiktok.com/@cabanas/video/7301234567890123456", new(2036, 6, 1), true, null, "Fogata", null)));

        var html = await RenderAsync<Zone>(services);

        Assert.Contains("Tu ocupación", html);
        Assert.Contains("que hacer esta semana", html);
        Assert.Contains("Villa Pino", html);
        Assert.Contains("Ver tus publicaciones", html);
        Assert.Contains("zone-chart__own", html);
        Assert.DoesNotContain("load-error", html);
    }

    /// <summary>La feria anotada sale con su plan y con lo que falta por saber.</summary>
    [Fact]
    public async Task The_plan_renders_with_its_fair()
    {
        await using var services = Services();
        Assert.Null(await services.GetRequiredService<OpportunityService>()
            .AddLocalEventAsync(new("Feria del pueblo", new(2036, 6, 20), new(2036, 6, 23), DemandLevel.High, "Centro")));

        var html = await RenderAsync<Upcoming>(services);

        Assert.Contains("Feria del pueblo", html);
        Assert.Contains("Faltan 15 días", html);
        Assert.Contains("Falta anotarlo", html);
        Assert.Contains("Cómo llegar y qué traer", html);
        Assert.DoesNotContain("load-error", html);
    }

    private static async Task<string> RenderAsync<TComponent>(IServiceProvider services) where TComponent : IComponent
    {
        await using var renderer = new PageRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return System.Net.WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = renderer.BeginRenderingComponent(typeof(TComponent), ParameterView.Empty);
            await root.QuiescenceTask;
            return root.ToHtmlString();
        }));
    }

    /// <summary>Pinta también las páginas que piden modo interactivo.</summary>
    private sealed class PageRenderer(IServiceProvider services, ILoggerFactory loggers) : StaticHtmlRenderer(services, loggers)
    {
        protected override IComponent ResolveComponentForRenderMode(Type componentType, int? parentComponentId, IComponentActivator componentActivator,
            IComponentRenderMode renderMode) => componentActivator.CreateInstance(componentType);
    }

    private ServiceProvider Services()
    {
        var session = TestSession.For(SeedIds.Reception);
        Assert.NotNull(session.Id);

        return new ServiceCollection()
            .AddLogging()
            .AddSingleton<IDbContextFactory<AppDbContext>>(new SqlContextFactory(database))
            .AddSingleton<ITenantContext>(new FixedProperty())
            .AddSingleton<TimeProvider>(new FixedClock())
            .AddSingleton<NavigationManager>(new FixedNavigation())
            .AddSingleton<IJSRuntime>(new SilentScript())
            .AddSingleton(session)
            .AddSingleton<IEditGuard>(TestGuard.Allow)
            .AddScoped<ToastService>()
            .AddScoped<EditGate>()
            .AddScoped<OpportunityService>()
            .AddScoped<ZoneService>()
            .AddScoped<PlanService>()
            .BuildServiceProvider();
    }

    private sealed class FixedNavigation : NavigationManager
    {
        public FixedNavigation() => Initialize("http://localhost/", "http://localhost/hospitality/opportunities/zone");
    }

    private sealed class SilentScript : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => default;

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => default;
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2036, 6, 5, 18, 0, 0, TimeSpan.Zero);
    }

    private sealed class FixedProperty : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
