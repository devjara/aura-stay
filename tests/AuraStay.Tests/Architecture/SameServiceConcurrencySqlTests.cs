using System.Security.Claims;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Devices.Registry.Services;
using AuraStay.Web.Features.Hospitality.Addons.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.Coupons.Services;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using AuraStay.Web.Features.Hospitality.Pricing.Services;
using AuraStay.Web.Features.Luggage.Storage.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Architecture;

/// <summary>
/// Varias lecturas a la vez sobre una misma instancia de cada servicio, como en una pestaña con un temporizador y dos clics seguidos. Con el contexto del circuito compartido, la segunda lanzaba «A second operation was started on this context instance».
/// </summary>
[Collection("SQL Server")]
public sealed class SameServiceConcurrencySqlTests(SqlTestDatabase database)
{
    private const int Overlap = 6;

    /// <summary>Reservas: el listado y sus cifras a la vez.</summary>
    [Fact]
    public async Task Bookings_answer_overlapping_reads()
    {
        var service = Bookings();

        await OverlapAsync(
            () => service.QueryAsync(new BookingFilter()),
            () => service.GetAddonsAsync(),
            () => service.GetCouponsAsync());
    }

    /// <summary>Caja: el estado de la caja pedido desde dos sitios a la vez.</summary>
    [Fact]
    public async Task Cash_answers_overlapping_reads()
    {
        var service = new CashShiftStore(Factory, TimeProvider.System, NullLogger<CashShiftStore>.Instance);

        await OverlapAsync(() => service.GetSnapshotAsync(SeedIds.Property, SeedIds.Reception));
    }

    /// <summary>Cupones, extras y el catálogo de Tarifas.</summary>
    [Fact]
    public async Task Coupons_addons_and_pricing_answer_overlapping_reads()
    {
        var coupons = new CouponService(Factory, new FixedProperty(), AuraStay.Tests.Support.TestGuard.Allow, NullLogger<CouponService>.Instance);
        var addons = new AddonService(Factory, new FixedProperty(), AuraStay.Tests.Support.TestGuard.Allow, NullLogger<AddonService>.Instance);
        var pricing = new PricingCatalog(Factory);

        await OverlapAsync(
            () => coupons.AllAsync(),
            () => coupons.CalculateKpisAsync(),
            () => addons.AllAsync(),
            () => addons.CalculateKpisAsync(),
            () => pricing.GetAddonsAsync(),
            () => pricing.GetCouponsAsync());
    }

    /// <summary>Equipaje: cifras y ocupación de los racks a la vez.</summary>
    [Fact]
    public async Task Luggage_answers_overlapping_reads()
    {
        var service = new LuggageService(Factory, new FixedProperty(), AuraStay.Tests.Support.TestSession.For(null), AuraStay.Tests.Support.TestGuard.Allow, NullLogger<LuggageService>.Instance);

        await OverlapAsync(() => service.KpisAsync(), () => service.OccupancyAsync());
    }

    /// <summary>Dispositivos: el listado y sus cifras, que vuelven a leer el listado por dentro.</summary>
    [Fact]
    public async Task Hardware_answers_overlapping_reads()
    {
        var service = new HardwareService(Factory, new FixedProperty(), AuraStay.Tests.Support.TestGuard.Allow, NullLogger<HardwareService>.Instance);

        await OverlapAsync(() => service.GetPeripheralsAsync(), () => service.GetKpisAsync());
    }

    private SqlContextFactory Factory => new(database);

    /// <summary>Lanza cada lectura varias veces a la vez y espera a todas: ninguna puede fallar.</summary>
    private static async Task OverlapAsync(params Func<Task>[] reads)
    {
        var all = Enumerable.Range(0, Overlap).SelectMany(_ => reads).Select(read => read()).ToArray();
        await Task.WhenAll(all);

        Assert.All(all, task => Assert.True(task.IsCompletedSuccessfully));
    }

    private BookingService Bookings()
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString())], "test");
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
        var principal = new PrincipalAccessor(http, new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);

        return new BookingService(Factory, new FixedProperty(), new SessionUser(principal), AuraStay.Tests.Support.TestGuard.Allow, NullLogger<BookingService>.Instance);
    }

    private sealed class FixedProperty : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
