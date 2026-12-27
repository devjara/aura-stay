using System.Security.Claims;
using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Images;
using AuraStay.Web.Common.Persistence;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Configuration.Appearance.Models;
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

            Assert.Null(await service.SaveAsync("#1d4ed8", BrandDefaults.Settings));
            var saved = await service.GetAsync();
            Assert.Equal("#1D4ED8", saved.Color);
            Assert.True(saved.CanEdit);

            Assert.Null(await service.SaveAsync("", BrandDefaults.Settings));
            var reset = await service.GetAsync();
            Assert.Null(reset.Color);
            Assert.Equal(BrandRules.AuraStayColor, reset.EffectiveColor);

            await using var db = database.CreateContext();
            var actions = await db.AuditEntries.IgnoreQueryFilters()
                .Where(a => a.PropertyId == propertyId)
                .Select(a => a.Action)
                .ToListAsync();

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

            Assert.NotNull(await service.SaveAsync("amarillo", BrandDefaults.Settings));
            Assert.Null((await service.GetAsync()).Color);

            Assert.Null(await service.SaveAsync("#FFD400", BrandDefaults.Settings));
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

            Assert.Equal(BrandingService.NoEditMessage, await service.SaveAsync("#1D4ED8", BrandDefaults.Settings));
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
    /// El logo se sube a Cloudinary sin dejar bytes en la base, y la ruta
    /// pública lleva a él; no para una propiedad dada de baja ni una forma
    /// que no existe.
    /// </summary>
    [Fact]
    public async Task The_public_route_serves_only_active_properties_and_known_variants()
    {
        await WithPropertyAsync(async propertyId =>
        {
            Assert.Null(await Service(propertyId).UploadLogoAsync(LogoVariant.Square, new MemoryStream(BrandRulesTests.Png)));
            var factory = new Factory(database);

            var (publicId, stored) = _images.Stored.Single();
            Assert.Equal(BrandRulesTests.Png, stored.Content);
            Assert.Equal(ImageAccess.Public, stored.Access);
            await using (var db = database.CreateContext())
                Assert.Null(await db.PropertyLogos.Where(l => l.PropertyId == propertyId).Select(l => l.Content).SingleAsync());

            var file = await BrandingEndpoint.ReadAsync(propertyId, "square", factory, _images, default);
            Assert.NotNull(file);
            Assert.Equal(_images.PublicUrl(publicId, 1), file.Url);

            Assert.Null(await BrandingEndpoint.ReadAsync(propertyId, "wide", factory, _images, default));
            Assert.Null(await BrandingEndpoint.ReadAsync(propertyId, "favicon", factory, _images, default));

            await using (var db = database.CreateContext())
                await db.Properties.Where(p => p.Id == propertyId).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsActive, false));

            Assert.Null(await BrandingEndpoint.ReadAsync(propertyId, "square", factory, _images, default));
        });
    }

    /// <summary>
    /// Cambiar el logo borra el anterior de Cloudinary, y quitarlo borra el último.
    /// </summary>
    [Fact]
    public async Task Replacing_or_removing_a_logo_deletes_the_old_image()
    {
        await WithPropertyAsync(async propertyId =>
        {
            var service = Service(propertyId);
            Assert.Null(await service.UploadLogoAsync(LogoVariant.Square, new MemoryStream(BrandRulesTests.Png)));
            var first = _images.Stored.Keys.Single();

            Assert.Null(await service.UploadLogoAsync(LogoVariant.Square, new MemoryStream(BrandRulesTests.Png)));
            var second = _images.Stored.Keys.Single();
            Assert.Equal([first], _images.Deleted);

            Assert.Null(await service.RemoveLogoAsync(LogoVariant.Square));
            Assert.Contains(second, _images.Deleted);
            Assert.Empty(_images.Stored);
        });
    }

    /// <summary>
    /// Un logo que sigue en la base, de antes de Cloudinary, se sirve tal cual
    /// hasta que el arranque lo sube; después la ruta lleva a Cloudinary.
    /// </summary>
    [Fact]
    public async Task A_logo_still_in_the_database_is_served_until_it_is_moved()
    {
        await WithPropertyAsync(async propertyId =>
        {
            await using (var db = database.CreateContext())
            {
                db.PropertyLogos.Add(new E.PropertyLogo
                {
                    PropertyId = propertyId, Variant = LogoVariant.Square, ContentType = "image/png",
                    Content = BrandRulesTests.Png, SizeBytes = BrandRulesTests.Png.Length, UploadedAtUtc = Now.UtcDateTime
                });
                await db.SaveChangesAsync();
            }
            var factory = new Factory(database);

            var before = await BrandingEndpoint.ReadAsync(propertyId, "square", factory, _images, default);
            Assert.Null(before!.Url);
            Assert.Equal(BrandRulesTests.Png, before.Content);

            var scopes = new ServiceCollection().AddScoped(_ => database.CreateContext()).BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
            var moved = await new ImageBackfillService(scopes, _images, NullLogger<ImageBackfillService>.Instance).MoveLogosAsync(default);

            Assert.True(moved >= 1);
            var after = await BrandingEndpoint.ReadAsync(propertyId, "square", factory, _images, default);
            Assert.StartsWith("https://images.test/", after!.Url);
            await using (var db = database.CreateContext())
                Assert.Null(await db.PropertyLogos.Where(l => l.PropertyId == propertyId).Select(l => l.Content).SingleAsync());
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
            Assert.Null(await service.SaveAsync("#1D4ED8", BrandDefaults.Settings));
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

    private static BrandStudioSettings Custom => BrandDefaults.Settings with
    {
        LoginCover = "forest",
        LoginTitle = "  Bienvenidos al bosque  ",
        PortalWelcome = "Pide tu PIN en recepción.",
        WifiName = "Lago_Huespedes",
        WifiPassword = "clave-de-prueba",
        QuickMessages = ["Leña", "Toallas extra"],
        Phones = [new("Recepción", "0"), new("Spa", "105")],
        TicketBusinessName = "Cabañas del Lago",
        TicketContact = "Km 4 carretera al lago",
        TicketFooter = "¡Gracias!\r\nVuelve pronto",
        TicketWidthMm = 58,
        QrFrameText = "Escanea para ver la carta",
        MenuPhrase = "Del lago a tu mesa."
    };

    /// <summary>
    /// Sin nada guardado se ven los de AuraStay. Guardados, vuelven igual al
    /// leer, recortados y con un solo tipo de salto de línea, y la bitácora
    /// dice qué bloques cambiaron.
    /// </summary>
    [Fact]
    public async Task Studio_settings_start_as_defaults_and_round_trip()
    {
        await WithPropertyAsync(async propertyId =>
        {
            var service = Service(propertyId);

            var fresh = await service.GetAsync();
            Assert.Equal(BrandDefaults.Settings, fresh.Settings);
            Assert.Null(fresh.UpdatedAtUtc);
            Assert.Equal("Marca de prueba", fresh.PropertyName);
            Assert.True(fresh.CanEdit);

            Assert.Null(await service.SaveAsync("", Custom));

            var saved = await service.GetAsync();
            Assert.Equal(Custom with { LoginTitle = "Bienvenidos al bosque", TicketFooter = "¡Gracias!\nVuelve pronto" }, saved.Settings);
            Assert.Equal(Now.UtcDateTime, saved.UpdatedAtUtc);

            await using var db = database.CreateContext();
            var action = await db.AuditEntries.IgnoreQueryFilters()
                .Where(a => a.PropertyId == propertyId)
                .Select(a => a.Action)
                .SingleAsync();
            Assert.Equal("Cambió la marca del negocio: inicio de sesión, portal del huésped, Wi-Fi, teléfonos, ticket, códigos QR, carta", action);
        });
    }

    /// <summary>
    /// Un valor fuera de lista o un texto de más rechaza el guardado entero:
    /// no queda nada a medias.
    /// </summary>
    [Theory]
    [InlineData("wifi")]
    [InlineData("phone")]
    [InlineData("messages")]
    [InlineData("message")]
    [InlineData("cover")]
    [InlineData("width")]
    [InlineData("title")]
    [InlineData("control")]
    public async Task An_invalid_value_saves_nothing(string broken)
    {
        await WithPropertyAsync(async propertyId =>
        {
            var service = Service(propertyId);
            var input = broken switch
            {
                "wifi" => Custom with { WifiName = "" },
                "phone" => Custom with { Phones = [new("Spa", "")] },
                "messages" => Custom with { QuickMessages = [.. Enumerable.Range(1, BrandDefaults.MaxQuickMessages + 1).Select(i => $"Mensaje {i}")] },
                "message" => Custom with { QuickMessages = [new string('a', BrandDefaults.QuickMessageMax + 1)] },
                "cover" => Custom with { LoginCover = "/etc/passwd" },
                "width" => Custom with { TicketWidthMm = 110 },
                "title" => Custom with { LoginTitle = new string('a', BrandDefaults.TitleMax + 1) },
                _ => Custom with { TicketBusinessName = "Cabañas\u0007" }
            };

            Assert.NotNull(await service.SaveAsync("", input));

            var studio = await service.GetAsync();
            Assert.Equal(BrandDefaults.Settings, studio.Settings);
            Assert.Null(studio.UpdatedAtUtc);
        });
    }

    /// <summary>
    /// El color y los textos se guardan juntos: un color malo tampoco deja
    /// pasar los textos. Los logos no se tocan.
    /// </summary>
    [Fact]
    public async Task Color_and_texts_are_saved_together_and_logos_stay()
    {
        await WithPropertyAsync(async propertyId =>
        {
            var service = Service(propertyId);
            Assert.Null(await service.UploadLogoAsync(LogoVariant.Square, new MemoryStream(BrandRulesTests.Png)));

            Assert.NotNull(await service.SaveAsync("verde", Custom));
            Assert.Equal(BrandDefaults.Settings, (await service.GetAsync()).Settings);

            Assert.Null(await service.SaveAsync("#2E5A44", Custom));

            var brand = await service.GetAsync();
            Assert.Equal("#2E5A44", brand.Color);
            Assert.Equal("Lago_Huespedes", brand.Settings.WifiName);
            Assert.NotNull(brand.Square);
        });
    }

    /// <summary>
    /// Los renglones vacíos y los mensajes repetidos se quitan solos, y las
    /// listas pueden quedar vacías.
    /// </summary>
    [Fact]
    public async Task Lists_are_cleaned_and_can_be_empty()
    {
        await WithPropertyAsync(async propertyId =>
        {
            var service = Service(propertyId);

            Assert.Null(await service.SaveAsync("", Custom with
            {
                QuickMessages = [" Leña ", "leña", " "],
                Phones = [new(" Spa ", " 105 "), new("", " ")]
            }));

            var saved = (await service.GetAsync()).Settings;
            Assert.Equal(["Leña"], saved.QuickMessages);
            Assert.Equal([new PortalPhone("Spa", "105")], saved.Phones);

            Assert.Null(await service.SaveAsync("", saved with { QuickMessages = [], Phones = [] }));
            saved = (await service.GetAsync()).Settings;
            Assert.Empty(saved.QuickMessages);
            Assert.Empty(saved.Phones);
        });
    }

    /// <summary>La clave del Wi-Fi no se escribe en la bitácora.</summary>
    [Fact]
    public async Task The_wifi_password_never_reaches_the_audit_log()
    {
        await WithPropertyAsync(async propertyId =>
        {
            Assert.Null(await Service(propertyId).SaveAsync("", Custom));

            await using var db = database.CreateContext();
            var entries = await db.AuditEntries.IgnoreQueryFilters().Where(a => a.PropertyId == propertyId).ToListAsync();
            Assert.NotEmpty(entries);
            Assert.DoesNotContain(entries, a => System.Text.Json.JsonSerializer.Serialize(a).Contains("clave-de-prueba"));
        });
    }

    /// <summary>
    /// La portada propia se elige al subirla y no antes; quitarla vuelve a la
    /// de AuraStay. Pesa hasta 4 MB, no 1 como un logo.
    /// </summary>
    [Fact]
    public async Task The_custom_cover_is_chosen_on_upload_and_dropped_on_removal()
    {
        await WithPropertyAsync(async propertyId =>
        {
            var service = Service(propertyId);

            Assert.Equal("Sube primero la portada propia.",
                await service.SaveAsync("", Custom with { LoginCover = BrandDefaults.CustomCover }));

            var photo = new byte[2 * 1_048_576];
            BrandRulesTests.Png.CopyTo(photo, 0);
            Assert.Null(await service.UploadLogoAsync(LogoVariant.Cover, new MemoryStream(photo)));

            var studio = await service.GetAsync();
            Assert.Equal(BrandDefaults.CustomCover, studio.Settings.LoginCover);
            Assert.StartsWith($"/branding/{propertyId}/logo/cover?v=", studio.Cover!.Url);

            await using (var db = database.CreateContext())
            {
                var brand = await BrandingCache.LoadAsync(db, propertyId);
                Assert.Equal(studio.Cover.Url, brand.LoginCoverUrl);
            }

            Assert.Null(await service.RemoveLogoAsync(LogoVariant.Cover));
            Assert.Equal("resort", (await service.GetAsync()).Settings.LoginCover);

            var tooBig = new byte[BrandDefaults.MaxCoverBytes + 1];
            BrandRulesTests.Png.CopyTo(tooBig, 0);
            Assert.NotNull(await service.UploadLogoAsync(LogoVariant.Cover, new MemoryStream(tooBig)));
        });
    }

    /// <summary>Sin permiso de editar, los ajustes tampoco cambian.</summary>
    [Fact]
    public async Task Without_edit_permission_the_studio_does_not_change()
    {
        await WithPropertyAsync(async propertyId =>
        {
            var service = Service(propertyId, Anonymous);

            Assert.Equal(BrandingService.NoEditMessage, await service.SaveAsync("", Custom));
            Assert.Equal(BrandingService.NoEditMessage,
                await service.UploadLogoAsync(LogoVariant.Cover, new MemoryStream(BrandRulesTests.Png)));

            var studio = await service.GetAsync();
            Assert.False(studio.CanEdit);
            Assert.Equal(BrandDefaults.Settings, studio.Settings);
        });
    }

    /// <summary>
    /// Lo que pintan las páginas: el nombre del ticket (el de la propiedad si va vacío) y el favicon.
    /// </summary>
    [Fact]
    public async Task The_snapshot_carries_the_studio_for_every_channel()
    {
        await WithPropertyAsync(async propertyId =>
        {
            var service = Service(propertyId);
            Assert.Null(await service.SaveAsync("", Custom with { TicketBusinessName = "" }));
            Assert.Null(await service.UploadLogoAsync(LogoVariant.Square, new MemoryStream(BrandRulesTests.Png)));

            await using var db = database.CreateContext();
            var brand = await BrandingCache.LoadAsync(db, propertyId);

            Assert.Equal("Del lago a tu mesa.", brand.Settings.MenuPhrase);
            Assert.Equal("Marca de prueba", brand.TicketBusinessName);
            Assert.Equal(brand.SquareLogoUrl, brand.FaviconUrl);
            Assert.Equal(BrandDefaults.Covers["forest"], brand.LoginCoverUrl);
        });
    }

    /// <summary>
    /// El login sin sesión toma la marca de la única propiedad activa. Con
    /// dos activas no hay forma de saber cuál: ninguna, y sale AuraStay.
    /// </summary>
    [Fact]
    public async Task The_login_brand_is_the_only_active_property_or_none()
    {
        await WithPropertyAsync(async propertyId =>
        {
            await using var db = database.CreateContext();

            Assert.Null(await BrandingCache.SingleActivePropertyAsync(db));

            var others = await db.Properties.IgnoreQueryFilters()
                .Where(p => p.Id != propertyId && p.IsActive)
                .Select(p => p.Id)
                .ToListAsync();

            await using var tx = await db.Database.BeginTransactionAsync();
            await db.Properties.IgnoreQueryFilters().Where(p => others.Contains(p.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsActive, false));

            Assert.Equal(propertyId, await BrandingCache.SingleActivePropertyAsync(db));

            await tx.RollbackAsync();
        });
    }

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

        var emptyScopes = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();

        return new BrandingService(new Factory(database), new FixedProperty(propertyId), new SessionUser(principal), principal,
            new AccessGrantCache(emptyScopes, NullLogger<AccessGrantCache>.Instance),
            new BrandingCache(emptyScopes, NullLogger<BrandingCache>.Instance),
            _images,
            clock ?? new FakeTimeProvider(Now));
    }

    private readonly FakeImageStore _images = new();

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
