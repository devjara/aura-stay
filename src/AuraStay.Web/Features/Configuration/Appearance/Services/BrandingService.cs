using System.Security.Claims;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Images;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Configuration.Appearance.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Configuration.Appearance.Services;

/// <summary>
/// La marca del negocio: su color y su logo, que el panel y las pantallas del
/// huésped enseñan en lugar de los de AuraStay.
/// </summary>
public sealed class BrandingService(
    IDbContextFactory<AppDbContext> factory,
    ITenantContext tenant,
    SessionUser session,
    PrincipalAccessor principal,
    AccessGrantCache grants,
    BrandingCache cache,
    IImageStore images,
    TimeProvider clock)
{
    public const string NoEditMessage = "Tu perfil permite ver la apariencia, pero no cambiarla.";

    /// <summary>La marca actual, con sus ajustes, y si quien mira puede cambiarla.</summary>
    public async Task<BrandStudio> GetAsync(CancellationToken ct = default)
    {
        var propertyId = tenant.PropertyId
            ?? throw new InvalidOperationException("Selecciona una propiedad para ver su apariencia.");

        await using var db = await factory.CreateDbContextAsync(ct);

        var property = await db.Properties.AsNoTracking()
            .Where(p => p.Id == propertyId)
            .Select(p => new { p.Name, p.BrandColor })
            .FirstAsync(ct);

        var row = await db.PropertyBrandSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.PropertyId == propertyId, ct);

        var images = await db.PropertyLogos.AsNoTracking()
            .Where(l => l.PropertyId == propertyId)
            .Select(l => new LogoInfo(l.Variant, "", l.ContentType, l.SizeBytes, l.UploadedAtUtc))
            .ToListAsync(ct);

        LogoInfo? Of(LogoVariant variant) =>
            images.FirstOrDefault(l => l.Variant == variant) is { } image
                ? image with { Url = BrandingPaths.LogoUrl(propertyId, variant, image.UploadedAtUtc) }
                : null;

        return new BrandStudio(
            row is null ? BrandDefaults.Settings : BrandingMapping.ToSettings(row),
            property.Name,
            property.BrandColor,
            Of(LogoVariant.Wide),
            Of(LogoVariant.Square),
            Of(LogoVariant.Cover),
            row?.UpdatedAtUtc,
            await ActorAsync() is not null);
    }

    /// <summary>
    /// Guarda el color y los ajustes de una vez: o todo o nada. Un color vacío vuelve al de AuraStay.
    /// </summary>
    public async Task<string?> SaveAsync(string? colorInput, BrandStudioSettings input, CancellationToken ct = default)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        if (!BrandRules.TryNormalizeColor(colorInput, out var color))
            return "Ese color no es válido. Usa el formato #RRGGBB, por ejemplo #0F766E.";

        await using var db = await factory.CreateDbContextAsync(ct);

        var hasCover = await db.PropertyLogos
            .AnyAsync(l => l.PropertyId == actor.PropertyId && l.Variant == LogoVariant.Cover, ct);

        if (BrandDefaults.Validate(input, hasCover, out var clean) is { } error)
            return error;

        var property = await db.Properties.FirstAsync(p => p.Id == actor.PropertyId, ct);
        var row = await db.PropertyBrandSettings.FirstOrDefaultAsync(s => s.PropertyId == actor.PropertyId, ct);
        var before = row is null ? BrandDefaults.Settings : BrandingMapping.ToSettings(row);

        if (property.BrandColor == color && before == clean)
            return null;

        if (property.BrandColor != color)
        {
            property.BrandColor = color;
            Audit(db, actor, color is null
                ? "Volvió al color de AuraStay"
                : $"Cambió el color del negocio a {color}");
        }

        if (before != clean)
        {
            if (row is null)
            {
                row = new E.PropertyBrandSettings { PropertyId = actor.PropertyId };
                db.PropertyBrandSettings.Add(row);
            }

            BrandingMapping.Apply(clean, row);
            row.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
            row.UpdatedByUserId = actor.UserId;
            Audit(db, actor, $"Cambió la marca del negocio: {Describe(before, clean)}");
        }

        await db.SaveChangesAsync(ct);
        cache.Invalidate(actor.PropertyId);

        return null;
    }

    /// <summary>
    /// Qué bloques cambiaron, en palabras, para la bitácora. Los textos no se
    /// copian: la bitácora dice qué se tocó, no guarda una segunda copia.
    /// </summary>
    public static string Describe(BrandStudioSettings before, BrandStudioSettings after)
    {
        var parts = new List<string>();

        if (before.LoginCover != after.LoginCover || before.LoginTitle != after.LoginTitle || before.LoginSubtitle != after.LoginSubtitle)
            parts.Add("inicio de sesión");
        if (before.PortalWelcome != after.PortalWelcome || !before.QuickMessages.SequenceEqual(after.QuickMessages))
            parts.Add("portal del huésped");
        if (before.WifiName != after.WifiName || before.WifiPassword != after.WifiPassword)
            parts.Add("Wi-Fi");
        if (!before.Phones.SequenceEqual(after.Phones))
            parts.Add("teléfonos");
        if (before.TicketBusinessName != after.TicketBusinessName || before.TicketContact != after.TicketContact ||
            before.TicketFooter != after.TicketFooter || before.TicketWidthMm != after.TicketWidthMm)
            parts.Add("ticket");
        if (before.QrFrameText != after.QrFrameText)
            parts.Add("códigos QR");
        if (before.MenuPhrase != after.MenuPhrase)
            parts.Add("carta");

        return string.Join(", ", parts);
    }

    /// <summary>Lo más que puede pesar cada imagen.</summary>
    public static int MaxBytes(LogoVariant variant) =>
        variant == LogoVariant.Cover ? BrandDefaults.MaxCoverBytes : BrandRules.MaxLogoBytes;

    /// <summary>
    /// Sube una imagen de la marca; si ya había una de esa forma, la sustituye.
    /// </summary>
    public async Task<string?> UploadLogoAsync(LogoVariant variant, Stream content, CancellationToken ct = default)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        var max = MaxBytes(variant);
        var tooBig = variant == LogoVariant.Cover
            ? "La portada pesa más de 4 MB. Redúcela antes de subirla."
            : "El logo pesa más de 1 MB. Redúcelo antes de subirlo.";
        byte[] bytes;

        try
        {
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;

            while ((read = await content.ReadAsync(chunk, ct)) > 0)
            {
                if (buffer.Length + read > max)
                    return tooBig;

                buffer.Write(chunk, 0, read);
            }

            bytes = buffer.ToArray();
        }
        catch (IOException)
        {
            return "No se pudo leer el archivo. Vuelve a intentarlo.";
        }

        if (bytes.Length == 0)
            return "El archivo está vacío.";

        var contentType = BrandRules.DetectImageType(bytes);

        if (contentType is null)
            return variant == LogoVariant.Cover
                ? "La portada tiene que ser una imagen PNG, JPG o WebP."
                : "El logo tiene que ser una imagen PNG, JPG o WebP.";

        StoredImage stored;
        try
        {
            stored = await images.UploadAsync(bytes, actor.PropertyId, "branding", ImageAccess.Public, ct);
        }
        catch (ImageStoreException ex)
        {
            return ex.Message;
        }

        await using var db = await factory.CreateDbContextAsync(ct);
        var logo = await db.PropertyLogos
            .FirstOrDefaultAsync(l => l.PropertyId == actor.PropertyId && l.Variant == variant, ct);

        if (logo is null)
        {
            logo = new E.PropertyLogo { PropertyId = actor.PropertyId, Variant = variant };
            db.PropertyLogos.Add(logo);
        }

        var replaced = logo.PublicId;
        logo.ContentType = contentType;
        logo.Content = null;
        logo.PublicId = stored.PublicId;
        logo.Version = stored.Version;
        logo.SizeBytes = bytes.Length;
        logo.UploadedAtUtc = clock.GetUtcNow().UtcDateTime;
        logo.UploadedByUserId = actor.UserId;

        if (variant == LogoVariant.Cover)
            await UseOwnCoverAsync(db, actor, own: true, ct);

        Audit(db, actor, $"Subió {VariantLabel(variant)} ({Math.Max(1, bytes.Length / 1024)} KB)");

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            await images.DeleteAsync(stored.PublicId, ImageAccess.Public, CancellationToken.None);
            return "No se pudo guardar la imagen. Vuelve a intentarlo.";
        }
        cache.Invalidate(actor.PropertyId);

        if (replaced is not null)
            await images.DeleteAsync(replaced, ImageAccess.Public, CancellationToken.None);

        return null;
    }

    /// <summary>Quita el logo en una de sus formas: vuelve el de AuraStay.</summary>
    public async Task<string?> RemoveLogoAsync(LogoVariant variant, CancellationToken ct = default)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        await using var db = await factory.CreateDbContextAsync(ct);
        var logo = await db.PropertyLogos
            .FirstOrDefaultAsync(l => l.PropertyId == actor.PropertyId && l.Variant == variant, ct);

        if (logo is null)
            return null;

        db.PropertyLogos.Remove(logo);

        if (variant == LogoVariant.Cover)
            await UseOwnCoverAsync(db, actor, own: false, ct);

        Audit(db, actor, $"Quitó {VariantLabel(variant)}");

        await db.SaveChangesAsync(ct);
        cache.Invalidate(actor.PropertyId);

        if (logo.PublicId is { } publicId)
            await images.DeleteAsync(publicId, ImageAccess.Public, CancellationToken.None);

        return null;
    }

    /// <summary>
    /// Elige o deja de elegir la portada propia. Sin fila de ajustes la crea
    /// con los de AuraStay, porque es donde vive la elección.
    /// </summary>
    private async Task UseOwnCoverAsync(AppDbContext db, Actor actor, bool own, CancellationToken ct)
    {
        var row = await db.PropertyBrandSettings.FirstOrDefaultAsync(s => s.PropertyId == actor.PropertyId, ct);

        if (row is null)
        {
            if (!own)
                return;

            row = new E.PropertyBrandSettings { PropertyId = actor.PropertyId };
            BrandingMapping.Apply(BrandDefaults.Settings, row);
            db.PropertyBrandSettings.Add(row);
        }

        row.LoginCover = own ? BrandDefaults.CustomCover : row.LoginCover == BrandDefaults.CustomCover ? "resort" : row.LoginCover;

        row.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
        row.UpdatedByUserId = actor.UserId;
    }

    private static string VariantLabel(LogoVariant variant) => variant switch
    {
        LogoVariant.Wide => "el logo horizontal",
        LogoVariant.Square => "el logo cuadrado",
        _ => "la portada del login"
    };

    private static void Audit(AppDbContext db, Actor actor, string action) =>
        db.AuditEntries.Add(new E.AuditEntry
        {
            Id = Guid.CreateVersion7(),
            PropertyId = actor.PropertyId,
            ActorUserId = actor.UserId,
            ActorName = actor.Name,
            ActorRole = actor.Role,
            Module = ModuleAccess.Appearance,
            Action = action,
            AtUtc = DateTime.UtcNow
        });

    /// <summary>Quien escribe, si puede editar y hay propiedad activa; si no, <c>null</c>.</summary>
    private async Task<Actor?> ActorAsync()
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Appearance, AccessLevel.Edit))
            return null;

        if (session.Id is not { } id || tenant.PropertyId is not { } propertyId)
            return null;

        return new Actor(propertyId, id, string.IsNullOrWhiteSpace(session.FullName) ? "Usuario" : session.FullName!,
            user.FindFirstValue(ClaimTypes.Role) ?? "");
    }

    private sealed record Actor(Guid PropertyId, Guid UserId, string Name, string Role);
}

/// <summary>Lo que sirve <c>/branding/{propiedad}/logo/{forma}</c>.</summary>
public static class BrandingEndpoint
{
    /// <summary>Dónde está el logo: en Cloudinary, o todavía en la base si el arranque no lo ha subido.</summary>
    public sealed record LogoFile(string ContentType, string? Url, byte[]? Content);

    /// <summary>
    /// El logo de una propiedad activa, sin sesión: lo ven el huésped y la
    /// carta del QR. Una forma que no existe da <c>null</c>, igual que un logo
    /// que no se ha subido.
    /// </summary>
    public static async Task<LogoFile?> ReadAsync(Guid propertyId, string segment,
        IDbContextFactory<AppDbContext> factory, IImageStore images, CancellationToken ct)
    {
        if (BrandingPaths.Parse(segment) is not { } variant)
            return null;

        await using var db = await factory.CreateDbContextAsync(ct);

        var logo = await (
                from l in db.PropertyLogos.IgnoreQueryFilters().AsNoTracking()
                join p in db.Properties on l.PropertyId equals p.Id
                where l.PropertyId == propertyId && l.Variant == variant && p.IsActive
                select new { l.ContentType, l.PublicId, l.Version, l.Content })
            .FirstOrDefaultAsync(ct);

        if (logo is null)
            return null;

        if (logo.PublicId is { } publicId && images.PublicUrl(publicId, logo.Version) is { Length: > 0 } url)
            return new LogoFile(logo.ContentType, url, null);

        return logo.Content is { } content ? new LogoFile(logo.ContentType, null, content) : null;
    }
}
