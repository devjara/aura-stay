using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Images;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Cms.Sections.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Cms.Media.Services;

/// <summary>Una imagen de la biblioteca y las secciones que la usan.</summary>
public sealed record MediaItem(MediaChoice Media, IReadOnlyList<string> UsedIn);

/// <summary>El resultado de una acción sobre la biblioteca.</summary>
public sealed record MediaResult(bool Ok, string Message);

/// <summary>
/// La biblioteca de imágenes del sitio: subir, listar con su uso y borrar.
/// </summary>
public sealed class CmsMediaService(
    IDbContextFactory<AppDbContext> factory,
    ITenantContext tenant,
    SessionUser session,
    PrincipalAccessor principal,
    IAuthorizationService authorization,
    IImageStore images,
    TimeProvider clock,
    ILogger<CmsMediaService> log)
{
    public const int MaxBytes = 4 * 1024 * 1024;
    public const int MaxSide = 8000;
    public const string NoPropertyMessage = "Entra con un usuario de la propiedad para administrar sus imágenes.";
    public const string NoEditMessage = "Tu perfil permite ver la biblioteca, pero no cambiarla.";

    public bool HasProperty => tenant.PropertyId is not null;

    /// <summary>Las imágenes de la propiedad, la más reciente primero, con dónde se usa cada una.</summary>
    public async Task<IReadOnlyList<MediaItem>> ListAsync(CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId) return [];
        await using var db = await factory.CreateDbContextAsync(ct);

        var media = await db.MediaAssets.AsNoTracking()
            .Where(m => m.PropertyId == propertyId)
            .OrderByDescending(m => m.CreatedAtUtc)
            .Select(m => new { m.Id, m.FileName, m.ContentType, m.Width, m.Height, m.CreatedAtUtc })
            .ToListAsync(ct);

        var uses = (await UsesAsync(db, propertyId, media.Select(m => m.Id).ToList(), ct))
            .ToLookup(u => u.MediaId, u => u.Label);

        return media.Select(m => new MediaItem(
            new MediaChoice(m.Id, m.FileName, CmsMediaPaths.Url(m.Id, m.CreatedAtUtc), $"{Format(m.ContentType)} · {m.Width} × {m.Height}"),
            uses[m.Id].ToList())).ToList();
    }

    /// <summary>
    /// Sube una imagen. El tipo sale de la firma del archivo y las dimensiones
    /// de su cabecera; el nombre y la extensión no cuentan.
    /// </summary>
    public async Task<MediaResult> UploadAsync(string fileName, Stream content, CancellationToken ct = default)
    {
        if (await DenyAsync() is { } denied) return denied;

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        if (buffer.Length == 0) return Fail("El archivo está vacío.");
        if (buffer.Length > MaxBytes) return Fail("La imagen pesa más de 4 MB. Redúcela antes de subirla.");

        var bytes = buffer.ToArray();
        if (ImageHeader.Read(bytes) is not { } info) return Fail("Sube una imagen PNG, JPG o WebP.");
        if (info.Width > MaxSide || info.Height > MaxSide) return Fail($"La imagen mide más de {MaxSide} px por lado. Redúcela antes de subirla.");

        var propertyId = tenant.PropertyId!.Value;
        StoredImage stored;
        try
        {
            stored = await images.UploadAsync(bytes, propertyId, "cms", ImageAccess.Public, ct);
        }
        catch (ImageStoreException ex)
        {
            return Fail(ex.Message);
        }

        await using var db = await factory.CreateDbContextAsync(ct);
        db.MediaAssets.Add(new E.MediaAsset
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            FileName = Name(fileName),
            ContentType = info.ContentType,
            PublicId = stored.PublicId,
            Version = stored.Version,
            SizeBytes = bytes.Length,
            Width = info.Width,
            Height = info.Height,
            UploadedByUserId = session.Id,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            log.LogError(ex, "No se guardó la imagen {PublicId} de la propiedad {PropertyId}; se borra de Cloudinary.", stored.PublicId, propertyId);
            await images.DeleteAsync(stored.PublicId, ImageAccess.Public, CancellationToken.None);
            return Fail("No se pudo guardar la imagen. Vuelve a intentarlo.");
        }

        return new(true, "Imagen agregada a la biblioteca.");
    }

    /// <summary>Borra una imagen que ninguna sección usa, ni en borrador ni publicada.</summary>
    public async Task<MediaResult> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        if (await DenyAsync() is { } denied) return denied;
        var propertyId = tenant.PropertyId!.Value;
        await using var db = await factory.CreateDbContextAsync(ct);

        var media = await db.MediaAssets.FirstOrDefaultAsync(m => m.Id == id && m.PropertyId == propertyId, ct);
        if (media is null) return Fail("La imagen ya no está disponible.");

        var uses = await UsesAsync(db, propertyId, [id], ct);
        if (uses.Count > 0)
            return Fail($"Esta imagen se usa en {string.Join(", ", uses.Select(u => u.Label).Distinct())}. Quítala de esas secciones antes de borrarla.");

        db.MediaAssets.Remove(media);
        await db.SaveChangesAsync(ct);
        await images.DeleteAsync(media.PublicId, ImageAccess.Public, CancellationToken.None);
        return new(true, $"«{media.FileName}» se borró de la biblioteca.");
    }

    private static async Task<List<(Guid MediaId, string Label)>> UsesAsync(AppDbContext db, Guid propertyId, List<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return [];

        var rows = await db.CmsBlockReferences.AsNoTracking()
            .Where(r => r.RefKind == "media" && ids.Contains(r.RefId) && r.Content!.Block!.Page!.PropertyId == propertyId)
            .Select(r => new { r.RefId, r.Content!.Block!.Name, r.Content.Block.Page!.PageKey, r.LanguageCode })
            .ToListAsync(ct);

        return rows
            .GroupBy(r => (r.RefId, r.Name, r.PageKey))
            .Select(g => (g.Key.RefId, $"«{g.Key.Name}» ({SectionCatalog.PageName(g.Key.PageKey)} · {string.Join("/", g.Select(r => r.LanguageCode.ToUpperInvariant()).Distinct().Order())})"))
            .ToList();
    }

    private async Task<MediaResult?> DenyAsync()
    {
        if (tenant.PropertyId is null) return Fail(NoPropertyMessage);
        var user = principal.Current;
        if (user is null || !(await authorization.AuthorizeAsync(user, ModuleAccess.Policy(ModuleAccess.Cms, AccessLevel.Edit))).Succeeded)
            return Fail(NoEditMessage);
        return null;
    }

    private static string Name(string fileName) =>
        InputSanitizer.Text(Path.GetFileName(fileName), 200) is { Length: > 0 } clean ? clean : "imagen";

    private static string Format(string contentType) => contentType switch
    {
        "image/png" => "PNG",
        "image/jpeg" => "JPEG",
        "image/webp" => "WebP",
        _ => contentType
    };

    private static MediaResult Fail(string message) => new(false, message);
}
