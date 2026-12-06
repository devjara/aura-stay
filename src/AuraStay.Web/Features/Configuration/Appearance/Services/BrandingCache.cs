using System.Collections.Concurrent;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Configuration.Appearance.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Configuration.Appearance.Services;

/// <summary>
/// La marca de cada propiedad, guardada en memoria, para pintarla en cada
/// página sin una consulta por petición.
/// </summary>
/// <remarks>
/// <para>
/// Singleton, como <c>AccessGrantCache</c>. Lee con un contexto propio y sin
/// filtros, por el id de la propiedad que le pasan: lo llaman
/// <c>App.razor</c>, antes de que haya circuito, y las páginas del huésped,
/// que no tienen sesión.
/// </para>
/// <para>
/// <see cref="BrandingService"/> la invalida al guardar, así que quien cambia
/// la marca la ve al recargar. Las demás sesiones abiertas la ven al cumplirse
/// <see cref="Lifetime"/>.
/// </para>
/// <para>
/// <b>Si la base falla, la página se pinta igual</b> con la marca de AuraStay:
/// un color no vale una página en blanco.
/// </para>
/// </remarks>
public sealed class BrandingCache(IServiceScopeFactory scopes, ILogger<BrandingCache> log)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<Guid, (DateTime At, BrandSnapshot Brand)> _entries = new();

    /// <summary>La marca de la propiedad, o la de AuraStay si no hay propiedad.</summary>
    public async Task<BrandSnapshot> ForAsync(Guid? propertyId, CancellationToken ct = default)
    {
        if (propertyId is not { } id)
            return BrandSnapshot.None;

        if (_entries.TryGetValue(id, out var entry) && DateTime.UtcNow - entry.At < Lifetime)
            return entry.Brand;

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var brand = await LoadAsync(db, id, ct);

            _entries[id] = (DateTime.UtcNow, brand);
            return brand;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "No se pudo leer la marca de la propiedad {PropertyId}: se usa la de AuraStay.", id);
            return BrandSnapshot.None;
        }
    }

    private (DateTime At, Guid? Id)? _installation;

    /// <summary>
    /// La propiedad de una página sin sesión, como el login: la única activa
    /// de la instalación. Si hay más de una, o ninguna, <c>null</c>, y la
    /// página sale con la marca de AuraStay.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Por instalación y nada más.</b> Nunca «la última propiedad vista»:
    /// eso pintaría el login de un negocio con la marca de otro. Con varias
    /// propiedades en la misma instalación hará falta otra señal (la dirección
    /// del sitio, por ejemplo), y hasta entonces queda AuraStay.
    /// </para>
    /// <para>
    /// Si la base falla, <c>null</c>: el login no se cae por una marca.
    /// </para>
    /// </remarks>
    public async Task<Guid?> InstallationPropertyAsync(CancellationToken ct = default)
    {
        if (_installation is { } known && DateTime.UtcNow - known.At < Lifetime)
            return known.Id;

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var id = await SingleActivePropertyAsync(db, ct);

            _installation = (DateTime.UtcNow, id);
            return id;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "No se pudo saber de qué negocio es la instalación: el login sale con la marca de AuraStay.");
            return null;
        }
    }

    /// <summary>La consulta de <see cref="InstallationPropertyAsync"/>, aparte para probarla.</summary>
    public static async Task<Guid?> SingleActivePropertyAsync(AppDbContext db, CancellationToken ct = default)
    {
        var active = await db.Properties.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.Id)
            .Select(p => p.Id)
            .Take(2)
            .ToListAsync(ct);

        return active.Count == 1 ? active[0] : null;
    }

    /// <summary>Olvida la marca guardada: la próxima página la vuelve a leer.</summary>
    public void Invalidate(Guid propertyId)
    {
        _installation = null;
        _entries.TryRemove(propertyId, out _);
        _images.TryRemove((propertyId, LogoVariant.Square), out _);
        _images.TryRemove((propertyId, LogoVariant.Monochrome), out _);
    }

    private readonly ConcurrentDictionary<(Guid, LogoVariant), (DateTime At, BrandImage? Image)> _images = new();

    /// <summary>
    /// Los bytes de una imagen de la marca, para meterla dentro de un QR.
    /// Solo el cuadrado y el monocromático: son los que van al centro.
    /// </summary>
    /// <remarks>
    /// Va dentro del SVG y no como enlace: así el QR que se descarga o se
    /// imprime lleva su logo sin depender de que haya red ni sesión.
    /// </remarks>
    public async Task<BrandImage?> ImageAsync(Guid propertyId, LogoVariant variant, CancellationToken ct = default)
    {
        if (variant is not (LogoVariant.Square or LogoVariant.Monochrome))
            throw new ArgumentOutOfRangeException(nameof(variant), "Solo el logo cuadrado y el monocromático van dentro de un QR.");

        if (_images.TryGetValue((propertyId, variant), out var entry) && DateTime.UtcNow - entry.At < Lifetime)
            return entry.Image;

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var image = await db.PropertyLogos.IgnoreQueryFilters().AsNoTracking()
                .Where(l => l.PropertyId == propertyId && l.Variant == variant)
                .Select(l => new BrandImage(l.ContentType, l.Content))
                .FirstOrDefaultAsync(ct);

            _images[(propertyId, variant)] = (DateTime.UtcNow, image);
            return image;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "No se pudo leer el logo de la propiedad {PropertyId}: el QR sale sin logo.", propertyId);
            return null;
        }
    }

    /// <summary>
    /// La consulta, aparte para poder probarla con un contexto de prueba.
    /// </summary>
    public static async Task<BrandSnapshot> LoadAsync(AppDbContext db, Guid propertyId, CancellationToken ct = default)
    {
        var property = await db.Properties.AsNoTracking()
            .Where(p => p.Id == propertyId)
            .Select(p => new { p.Name, p.BrandColor })
            .FirstOrDefaultAsync(ct);

        var logos = await db.PropertyLogos.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.PropertyId == propertyId)
            .Select(l => new { l.Variant, l.UploadedAtUtc })
            .ToListAsync(ct);

        var settings = await db.PropertyBrandSettings.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(s => s.PropertyId == propertyId, ct);

        string? UrlOf(LogoVariant variant) =>
            logos.FirstOrDefault(l => l.Variant == variant) is { } logo
                ? BrandingPaths.LogoUrl(propertyId, variant, logo.UploadedAtUtc)
                : null;

        var color = property?.BrandColor;

        return new BrandSnapshot(
            color is null ? null : BrandRules.RgbTriplet(color),
            UrlOf(LogoVariant.Wide),
            UrlOf(LogoVariant.Square))
        {
            Color = color,
            PropertyName = property?.Name ?? "",
            MonochromeLogoUrl = UrlOf(LogoVariant.Monochrome),
            CustomCoverUrl = UrlOf(LogoVariant.Cover),
            Settings = settings is null ? BrandDefaults.Settings : BrandingMapping.ToSettings(settings)
        };
    }
}

/// <summary>Una imagen de la marca, con su tipo.</summary>
public sealed record BrandImage(string ContentType, byte[] Content);

/// <summary>De la fila a los ajustes y de vuelta.</summary>
public static class BrandingMapping
{
    public static BrandStudioSettings ToSettings(Common.Persistence.Entities.PropertyBrandSettings s) => new(
        s.Radius, s.Typography, s.LoginCover, s.LoginTitle, s.LoginSubtitle, s.LoginShowSignature,
        s.PortalWelcome, s.PortalNeutralBubbles, s.PortalShowDirectory,
        s.TicketBusinessName, s.TicketContact, s.TicketFooter, s.TicketPrintLogo, s.TicketWidthMm,
        s.AutoMonochrome, s.QrUseBrandColor, s.QrShowLogo, s.QrFrameText);

    public static void Apply(BrandStudioSettings from, Common.Persistence.Entities.PropertyBrandSettings to)
    {
        to.Radius = (byte)from.Radius;
        to.Typography = from.Typography;
        to.LoginCover = from.LoginCover;
        to.LoginTitle = from.LoginTitle;
        to.LoginSubtitle = from.LoginSubtitle;
        to.LoginShowSignature = from.LoginShowSignature;
        to.PortalWelcome = from.PortalWelcome;
        to.PortalNeutralBubbles = from.PortalNeutralBubbles;
        to.PortalShowDirectory = from.PortalShowDirectory;
        to.TicketBusinessName = from.TicketBusinessName;
        to.TicketContact = from.TicketContact;
        to.TicketFooter = from.TicketFooter;
        to.TicketPrintLogo = from.TicketPrintLogo;
        to.TicketWidthMm = (byte)from.TicketWidthMm;
        to.AutoMonochrome = from.AutoMonochrome;
        to.QrUseBrandColor = from.QrUseBrandColor;
        to.QrShowLogo = from.QrShowLogo;
        to.QrFrameText = from.QrFrameText;
    }
}

/// <summary>Las rutas donde se sirven los logos.</summary>
public static class BrandingPaths
{
    public static string Segment(LogoVariant variant) => variant switch
    {
        LogoVariant.Wide => "wide",
        LogoVariant.Square => "square",
        LogoVariant.Monochrome => "monochrome",
        _ => "cover"
    };

    public static LogoVariant? Parse(string segment) => segment switch
    {
        "wide" => LogoVariant.Wide,
        "square" => LogoVariant.Square,
        "monochrome" => LogoVariant.Monochrome,
        "cover" => LogoVariant.Cover,
        _ => null
    };

    /// <summary><c>/branding/{propiedad}/logo/{forma}?v={hora de subida}</c>.</summary>
    public static string LogoUrl(Guid propertyId, LogoVariant variant, DateTime uploadedAtUtc) =>
        $"/branding/{propertyId}/logo/{Segment(variant)}?v={uploadedAtUtc.Ticks}";
}
