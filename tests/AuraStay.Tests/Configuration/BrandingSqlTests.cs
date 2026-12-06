using System.Security.Claims;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Persistence.Seed;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Configuration.Appearance.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Configuration;

/// <summary>
/// La marca del negocio contra SQL Server: el color, los logos, la caché y
/// la ruta que los sirve sin sesión.
/// </summary>
/// <remarks>
/// Cada prueba crea su propia propiedad y la borra al terminar: la de la
/// semilla la comparten otras pruebas, y un color que se quedara puesto las
/// cambiaría sin que nadie lo viera.
/// </remarks>
[Collection(SqlCollection.Name)]
public sealed class BrandingSqlTests(SqlTestDatabase database)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// El color se guarda normalizado, queda en la bitácora, y vacío vuelve
    /// al de AuraStay.
    /// </summary>
    [Fact]
    public async Task The_color_is_saved_normalized_audited_and_can_be_reset()
    {
        await WithPropertyAsync(async propertyId =>
        {
            var service = Service(propertyId);

            Assert.Null(await service.SaveColorAsync("#1d4ed8"));
            var saved = await service.GetAsync();
            Assert.Equal("#1D4ED8", saved.Color);
            Assert.True(saved.CanEdit);

            Assert.Null(await service.SaveColorAsync(""));
            var reset = await service.GetAsync();
            Assert.Null(reset.Color);
            Assert.Equal(BrandRules.AuraStayColor, reset.EffectiveColor);

            await using var db = database.CreateContext();
            var actions = await db.AuditEntries.IgnoreQueryFilters()
                .Where(a => a.PropertyId == propertyId)
                .Select(a => a.Action)
                .ToListAsync();

            // Sin orden: SQL Server no ordena los uniqueidentifier por fecha de
            // creación, y las dos entradas pueden caer en el mismo milisegundo.
            Assert.Equivalent(new[] { "Cambió el color del negocio a #1D4ED8", "Volvió al color de AuraStay" }, actions, strict: true);
        });
    }

    /// <summary>
    /// Un color mal escrito no llega a la base. Un color poco legible sí: es
    /// la marca del negocio, y la pantalla es la que avisa.
    /// </summary>
    [Fact]
    public async Task A_bad_color_is_refused_but_an_unreadable_one_is_kept()
    {
        await WithPropertyAsync(async propertyId =>
        {
            var service = Service(propertyId);

            Assert.NotNull(await service.SaveColorAsync("amarillo"));
            Assert.Null((await service.GetAsync()).Color);

            Assert.Null(await service.SaveColorAsync("#FFD400"));
            Assert.Equal("#FFD400", (await service.GetAsync()).Color);
        });
    }

    /// <summary>
    /// Sin permiso de editar no se cambia nada, y la pantalla lo sabe para
    /// enseñarse en solo lectura.
    /// </summary>
    [Fact]
    public async Task Without_edit_permission_nothing_changes()
    {
        await WithPropertyAsync(async propertyId =>
        {
            var service = Service(propertyId, Anonymous);

            Assert.Equal(BrandingService.NoEditMessage, await service.SaveColorAsync("#1D4ED8"));
            Assert.Equal(BrandingService.NoEditMessage,
                await service.UploadLogoAsync(LogoVariant.Wide, new MemoryStream(BrandRulesTests.Png)));
            Assert.Equal(BrandingService.NoEditMessage, await service.RemoveLogoAsync(LogoVariant.Wide));

            var branding = await service.GetAsync();
            Assert.False(branding.CanEdit);
            Assert.Null(branding.Color);
            Assert.Null(branding.Wide);
        });
    }

    /// <summary>
    /// Un logo se sube, se sustituye con otro de la misma forma y se quita.
    /// La dirección cambia con cada subida, para que ningún navegador enseñe
    /// el viejo de su caché.
    /// </summary>
    [Fact]
    public async Task A_logo_is_uploaded_replaced_and_removed()
    {
        await WithPropertyAsync(async propertyId =>
        {
            var clock = new FakeTimeProvider(Now);
            var service = Service(propertyId, clock: clock);

            Assert.Null(await service.UploadLogoAsync(LogoVariant.Wide, new MemoryStream(BrandRulesTests.Png)));
            var first = (await service.GetAsync()).Wide!;
            Assert.Equal("image/png", first.ContentType);
            Assert.StartsWith($"/branding/{propertyId}/logo/wide?v=", first.Url);

            clock.Advance(TimeSpan.FromMinutes(1));
            byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
            Assert.Null(await service.UploadLogoAsync(LogoVariant.Wide, new MemoryStream(jpeg)));

            var second = await service.GetAsync();
            Assert.Equal("image/jpeg", second.Wide!.ContentType);
            Assert.NotEqual(first.Url, second.Wide.Url);
            Assert.Null(second.Square);

            Assert.Null(await service.RemoveLogoAsync(LogoVariant.Wide));
            Assert.Null((await service.GetAsync()).Wide);

            await using var db = database.CreateContext();
            Assert.False(await db.PropertyLogos.IgnoreQueryFilters().AnyAsync(l => l.PropertyId == propertyId));
        });
    }

    /// <summary>
    /// Ni un SVG, ni un archivo vacío, ni uno de más de 1 MB, aunque el
    /// resto del archivo fuera una imagen válida.
    /// </summary>
    [Fact]
    public async Task Svg_empty_and_oversized_files_are_refused()
    {
        await WithPropertyAsync(async propertyId =>
        {
            var service = Service(propertyId);
            var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"u8.ToArray();
            var oversized = new byte[BrandRules.MaxLogoBytes + 1];
            BrandRulesTests.Png.CopyTo(oversized, 0);

            Assert.NotNull(await service.UploadLogoAsync(LogoVariant.Square, new MemoryStream(svg)));
            Assert.NotNull(await service.UploadLogoAsync(LogoVariant.Square, new MemoryStream([])));
            Assert.NotNull(await service.UploadLogoAsync(LogoVariant.Square, new MemoryStream(oversized)));

            Assert.Null((await service.GetAsync()).Square);
        });
    }

    /// <summary>
    /// La ruta pública sirve el logo con su tipo, pero no el de una propiedad
    /// dada de baja, ni una forma que no existe.
    /// </summary>
    [Fact]
    public async Task The_public_route_serves_only_active_properties_and_known_variants()
    {
        await WithPropertyAsync(async propertyId =>
        {
            Assert.Null(await Service(propertyId).UploadLogoAsync(LogoVariant.Square, new MemoryStream(BrandRulesTests.Png)));
            var factory = new Factory(database);

            var file = await BrandingEndpoint.ReadAsync(propertyId, "square", factory, default);
            Assert.NotNull(file);
            Assert.Equal("image/png", file.ContentType);
            Assert.Equal(BrandRulesTests.Png, file.Content);

            Assert.Null(await BrandingEndpoint.ReadAsync(propertyId, "wide", factory, default));
            Assert.Null(await BrandingEndpoint.ReadAsync(propertyId, "favicon", factory, default));

            await using (var db = database.CreateContext())
                await db.Properties.Where(p => p.Id == propertyId).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsActive, false));

            Assert.Null(await BrandingEndpoint.ReadAsync(propertyId, "square", factory, default));
        });
    }

    /// <summary>
    /// Lo que pinta cada página: el color en el formato de la plantilla y las
    /// rutas de los logos que haya.
    /// </summary>
    [Fact]
    public async Task The_snapshot_carries_the_template_color_and_logo_urls()
    {
        await WithPropertyAsync(async propertyId =>
        {
            var service = Service(propertyId);
            Assert.Null(await service.SaveColorAsync("#1D4ED8"));
            Assert.Null(await service.UploadLogoAsync(LogoVariant.Wide, new MemoryStream(BrandRulesTests.Png)));

            await using var db = database.CreateContext();
            var brand = await BrandingCache.LoadAsync(db, propertyId);

            Assert.Equal("29, 78, 216", brand.PrimaryRgb);
            Assert.StartsWith($"/branding/{propertyId}/logo/wide?v=", brand.WideLogoUrl);
            Assert.Null(brand.SquareLogoUrl);
        });
    }

    /// <summary>
    /// Si la marca no se puede leer, la página sale con la de AuraStay en
    /// lugar de fallar: un color no vale una página en blanco.
    /// </summary>
    [Fact]
    public async Task When_the_brand_cannot_be_read_the_default_is_used()
    {
        var broken = new BrandingCache(new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            NullLogger<BrandingCache>.Instance);

        Assert.Same(Web.Features.Configuration.Appearance.Models.BrandSnapshot.None, await broken.ForAsync(Guid.NewGuid()));
        Assert.Same(Web.Features.Configuration.Appearance.Models.BrandSnapshot.None, await broken.ForAsync(null));
    }

    // ──────────────────────────── apoyo ────────────────────────────

    /// <summary>Crea una propiedad propia para la prueba y la borra al final, con todo lo suyo.</summary>
    private async Task WithPropertyAsync(Func<Guid, Task> test)
    {
        var id = Guid.NewGuid();

        await using (var db = database.CreateContext())
        {
            db.Properties.Add(new E.Property
            {
                Id = id,
                Name = "Marca de prueba",
                Slug = $"marca-{id:N}",
                ThemeKey = "aura-cabanas",
                CheckInTime = new TimeOnly(15, 0),
                CheckOutTime = new TimeOnly(12, 0)
            });
            await db.SaveChangesAsync();
        }

        try
        {
            await test(id);
        }
        finally
        {
            await using var db = database.CreateContext();
            await db.AuditEntries.IgnoreQueryFilters().Where(a => a.PropertyId == id).ExecuteDeleteAsync();
            await db.Properties.IgnoreQueryFilters().Where(p => p.Id == id).ExecuteDeleteAsync();
        }
    }

    private static ClaimsPrincipal Admin => new(new ClaimsIdentity(
    [
        new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString()),
        new Claim(ClaimTypes.Role, nameof(UserRole.Admin))
    ], "test"));

    private static ClaimsPrincipal Anonymous => new(new ClaimsIdentity());

    private BrandingService Service(Guid propertyId, ClaimsPrincipal? user = null, TimeProvider? clock = null)
    {
        var principal = new PrincipalAccessor(
            new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user ?? Admin } },
            new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);

        // Admin y anónimo se resuelven sin base: no hace falta proveedor de servicios.
        var emptyScopes = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();

        return new BrandingService(new Factory(database), new FixedProperty(propertyId), new SessionUser(principal), principal,
            new AccessGrantCache(emptyScopes, NullLogger<AccessGrantCache>.Instance),
            new BrandingCache(emptyScopes, NullLogger<BrandingCache>.Instance),
            clock ?? new FakeTimeProvider(Now));
    }

    private sealed class Factory(SqlTestDatabase database) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => database.CreateContext();
    }

    private sealed class FixedProperty(Guid propertyId) : ITenantContext
    {
        public Guid? PropertyId => propertyId;
        public bool IsSuperAdmin => false;
    }
}
