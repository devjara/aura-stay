using System.Collections.Concurrent;
using AuraStay.Web.Common.Documents;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Images;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Persistence.Entities;
using AuraStay.Web.Features.Configuration.Appearance.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Configuration.Appearance.Services;

/// <summary>
/// La marca de cada propiedad, guardada en memoria, para pintarla en cada
/// página sin una consulta por petición.
/// </summary>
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
        _images.TryRemove(propertyId, out _);
        _prints.TryRemove(propertyId, out _);
    }

    private readonly ConcurrentDictionary<Guid, (DateTime At, BrandImage? Image)> _images = new();

    /// <summary>
    /// Los bytes del logo cuadrado, para meterlo dentro de un QR.
    /// </summary>
    public async Task<BrandImage?> SquareLogoAsync(Guid propertyId, CancellationToken ct = default)
    {
        if (_images.TryGetValue(propertyId, out var entry) && DateTime.UtcNow - entry.At < Lifetime)
            return entry.Image;

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.PropertyLogos.IgnoreQueryFilters().AsNoTracking()
                .Where(l => l.PropertyId == propertyId && l.Variant == LogoVariant.Square)
                .Select(l => new { l.ContentType, l.PublicId, l.Version, l.Content })
                .FirstOrDefaultAsync(ct);

            var content = row?.PublicId is { } publicId
                ? await scope.ServiceProvider.GetRequiredService<IImageStore>().DownloadAsync(publicId, row.Version, ct)
                : row?.Content;
            var image = row is not null && content is not null ? new BrandImage(row.ContentType, content) : null;

            _images[propertyId] = (DateTime.UtcNow, image);
            return image;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "No se pudo leer el logo de la propiedad {PropertyId}: el QR sale sin logo.", propertyId);
            return null;
        }
    }

    private const int PrintSide = 480;

    private readonly ConcurrentDictionary<Guid, (DateTime At, PrintLogo? Logo)> _prints = new();

    /// <summary>El logo para un documento impreso: el cuadrado, o el alargado si es el único. <c>null</c> si no hay o no se pudo leer.</summary>
    public async Task<PrintLogo?> PrintLogoAsync(Guid? propertyId, CancellationToken ct = default)
    {
        if (propertyId is not { } id)
            return null;
        if (_prints.TryGetValue(id, out var entry) && DateTime.UtcNow - entry.At < Lifetime)
            return entry.Logo;

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var rows = await db.PropertyLogos.IgnoreQueryFilters().AsNoTracking()
                .Where(l => l.PropertyId == id && l.Variant != LogoVariant.Cover)
                .Select(l => new { l.Variant, l.PublicId, l.Version, l.Content, l.UploadedAtUtc })
                .ToListAsync(ct);
            var row = rows.Find(l => l.Variant == LogoVariant.Square) ?? rows.FirstOrDefault();

            var content = row?.PublicId is { } publicId
                ? await scope.ServiceProvider.GetRequiredService<IImageStore>().DownloadJpegAsync(publicId, row.Version, PrintSide, ct)
                : row?.Content;
            var logo = row is not null && content is not null && SheetJpeg.Read(content, BrandingPaths.LogoUrl(id, row.Variant, row.UploadedAtUtc)) is { } image
                ? new PrintLogo(image, row.Variant == LogoVariant.Wide) : null;

            _prints[id] = (DateTime.UtcNow, logo);
            return logo;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "No se pudo leer el logo de la propiedad {PropertyId}: el documento sale con sus iniciales.", id);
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
            CustomCoverUrl = UrlOf(LogoVariant.Cover),
            Settings = settings is null ? BrandDefaults.Settings : BrandingMapping.ToSettings(settings)
        };
    }
}

/// <summary>Una imagen de la marca, con su tipo.</summary>
public sealed record BrandImage(string ContentType, byte[] Content);

/// <summary>El logo listo para un documento impreso.</summary>
public sealed record PrintLogo(SheetJpeg Image, bool IsWide);

/// <summary>De la fila a los ajustes y de vuelta.</summary>
public static class BrandingMapping
{
    public static BrandStudioSettings ToSettings(PropertyBrandSettings s) => new(
        s.LoginCover, s.LoginTitle, s.LoginSubtitle,
        s.PortalWelcome, s.WifiName, s.WifiPassword, [.. s.PortalQuickMessages],
        [.. s.PortalPhones.Select(p => new PortalPhone(p.Area, p.Number))],
        s.TicketBusinessName, s.TicketContact, s.TicketFooter, s.TicketWidthMm,
        s.QrFrameText, s.MenuPhrase);

    public static void Apply(BrandStudioSettings from, PropertyBrandSettings to)
    {
        to.LoginCover = from.LoginCover;
        to.LoginTitle = from.LoginTitle;
        to.LoginSubtitle = from.LoginSubtitle;
        to.PortalWelcome = from.PortalWelcome;
        to.WifiName = from.WifiName;
        to.WifiPassword = from.WifiPassword;
        to.PortalQuickMessages = [.. from.QuickMessages];
        to.PortalPhones = [.. from.Phones.Select(p => new PortalPhoneLine { Area = p.Area, Number = p.Number })];
        to.TicketBusinessName = from.TicketBusinessName;
        to.TicketContact = from.TicketContact;
        to.TicketFooter = from.TicketFooter;
        to.TicketWidthMm = (byte)from.TicketWidthMm;
        to.QrFrameText = from.QrFrameText;
        to.MenuPhrase = from.MenuPhrase;
    }
}

/// <summary>Las rutas donde se sirven los logos.</summary>
public static class BrandingPaths
{
    public static string Segment(LogoVariant variant) => variant switch
    {
        LogoVariant.Wide => "wide",
        LogoVariant.Square => "square",
        _ => "cover"
    };

    public static LogoVariant? Parse(string segment) => segment switch
    {
        "wide" => LogoVariant.Wide,
        "square" => LogoVariant.Square,
        "cover" => LogoVariant.Cover,
        _ => null
    };

    /// <summary><c>/branding/{propiedad}/logo/{forma}?v={hora de subida}</c>.</summary>
    public static string LogoUrl(Guid propertyId, LogoVariant variant, DateTime uploadedAtUtc) =>
        $"/branding/{propertyId}/logo/{Segment(variant)}?v={uploadedAtUtc.Ticks}";
}
