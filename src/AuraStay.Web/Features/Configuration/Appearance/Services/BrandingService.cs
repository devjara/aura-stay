using System.Security.Claims;
using AuraStay.Web.Common.Domain;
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
/// <remarks>
/// <para>
/// <b>Es de la propiedad, no del navegador.</b> La configura quien administra
/// y la ven todos los que entran a esa propiedad. El modo claro u oscuro
/// sigue siendo de cada equipo, en <c>StateService</c>.
/// </para>
/// <para>
/// <b>Cambiarla pide el mismo permiso que la ficha de Propiedad</b>
/// (Unidades · editar). Verla, solo la sesión: la marca se ve en todas las
/// páginas de todos modos.
/// </para>
/// <para>
/// Los métodos que escriben devuelven el error en castellano, o <c>null</c>
/// si salió bien, como <c>MenuService</c>.
/// </para>
/// </remarks>
public sealed class BrandingService(
    IDbContextFactory<AppDbContext> factory,
    ITenantContext tenant,
    SessionUser session,
    PrincipalAccessor principal,
    AccessGrantCache grants,
    BrandingCache cache,
    TimeProvider clock)
{
    public const string NoEditMessage = "Tu perfil permite ver la apariencia, pero no cambiarla.";

    /// <summary>La marca actual y si quien mira puede cambiarla.</summary>
    public async Task<Branding> GetAsync(CancellationToken ct = default)
    {
        var propertyId = tenant.PropertyId
            ?? throw new InvalidOperationException("Selecciona una propiedad para ver su apariencia.");

        await using var db = await factory.CreateDbContextAsync(ct);

        var color = await db.Properties.AsNoTracking()
            .Where(p => p.Id == propertyId)
            .Select(p => p.BrandColor)
            .FirstOrDefaultAsync(ct);

        var logos = await db.PropertyLogos.AsNoTracking()
            .Where(l => l.PropertyId == propertyId)
            .Select(l => new LogoInfo(l.Variant, "", l.ContentType, l.SizeBytes, l.UploadedAtUtc))
            .ToListAsync(ct);

        LogoInfo? Of(LogoVariant variant) =>
            logos.FirstOrDefault(l => l.Variant == variant) is { } logo
                ? logo with { Url = BrandingPaths.LogoUrl(propertyId, variant, logo.UploadedAtUtc) }
                : null;

        return new Branding(color, Of(LogoVariant.Wide), Of(LogoVariant.Square), await ActorAsync() is not null);
    }

    /// <summary>
    /// El resto del Centro de Marca: estilo, login, portal, ticket,
    /// monocromático y QR, con la portada y el PNG monocromático propios.
    /// </summary>
    /// <remarks>
    /// Sin nada guardado devuelve <see cref="BrandDefaults.Settings"/> y
    /// <c>UpdatedAtUtc</c> nulo.
    /// </remarks>
    public async Task<BrandStudio> GetStudioAsync(CancellationToken ct = default)
    {
        var propertyId = tenant.PropertyId
            ?? throw new InvalidOperationException("Selecciona una propiedad para ver su apariencia.");

        await using var db = await factory.CreateDbContextAsync(ct);

        var name = await db.Properties.AsNoTracking()
            .Where(p => p.Id == propertyId)
            .Select(p => p.Name)
            .FirstOrDefaultAsync(ct) ?? "";

        var row = await db.PropertyBrandSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.PropertyId == propertyId, ct);

        var images = await db.PropertyLogos.AsNoTracking()
            .Where(l => l.PropertyId == propertyId && (l.Variant == LogoVariant.Monochrome || l.Variant == LogoVariant.Cover))
            .Select(l => new LogoInfo(l.Variant, "", l.ContentType, l.SizeBytes, l.UploadedAtUtc))
            .ToListAsync(ct);

        LogoInfo? Of(LogoVariant variant) =>
            images.FirstOrDefault(l => l.Variant == variant) is { } image
                ? image with { Url = BrandingPaths.LogoUrl(propertyId, variant, image.UploadedAtUtc) }
                : null;

        return new BrandStudio(
            row is null ? BrandDefaults.Settings : BrandingMapping.ToSettings(row),
            name,
            Of(LogoVariant.Monochrome),
            Of(LogoVariant.Cover),
            row?.UpdatedAtUtc,
            await ActorAsync() is not null);
    }

    /// <summary>
    /// Guarda todos los ajustes del Centro de Marca de una vez.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Todo o nada, y solo lo suyo.</b> Si un valor no pasa
    /// <see cref="BrandDefaults.Validate"/> no se guarda ninguno. El color y
    /// las imágenes no se tocan aquí: tienen sus propias operaciones.
    /// </para>
    /// <para>
    /// La portada propia y el monocromático propio se suben antes con
    /// <see cref="UploadLogoAsync"/>; aquí solo se eligen.
    /// </para>
    /// </remarks>
    public async Task<string?> SaveStudioAsync(BrandStudioSettings input, CancellationToken ct = default)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        await using var db = await factory.CreateDbContextAsync(ct);

        var uploaded = await db.PropertyLogos
            .Where(l => l.PropertyId == actor.PropertyId && (l.Variant == LogoVariant.Monochrome || l.Variant == LogoVariant.Cover))
            .Select(l => l.Variant)
            .ToListAsync(ct);

        if (BrandDefaults.Validate(input, uploaded.Contains(LogoVariant.Cover), uploaded.Contains(LogoVariant.Monochrome),
                out var clean) is { } error)
            return error;

        var row = await db.PropertyBrandSettings.FirstOrDefaultAsync(s => s.PropertyId == actor.PropertyId, ct);
        var before = row is null ? BrandDefaults.Settings : BrandingMapping.ToSettings(row);

        if (row is not null && before == clean)
            return null;

        if (row is null)
        {
            row = new E.PropertyBrandSettings { PropertyId = actor.PropertyId };
            db.PropertyBrandSettings.Add(row);
        }

        BrandingMapping.Apply(clean, row);
        row.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
        row.UpdatedByUserId = actor.UserId;

        Audit(db, actor, $"Cambió la marca del negocio: {Describe(before, clean)}");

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

        if (before.Radius != after.Radius || before.Typography != after.Typography)
            parts.Add("estilo");
        if (before.LoginCover != after.LoginCover || before.LoginTitle != after.LoginTitle ||
            before.LoginSubtitle != after.LoginSubtitle || before.LoginShowSignature != after.LoginShowSignature)
            parts.Add("login");
        if (before.PortalWelcome != after.PortalWelcome || before.PortalNeutralBubbles != after.PortalNeutralBubbles ||
            before.PortalShowDirectory != after.PortalShowDirectory)
            parts.Add("portal");
        if (before.TicketBusinessName != after.TicketBusinessName || before.TicketContact != after.TicketContact ||
            before.TicketFooter != after.TicketFooter || before.TicketPrintLogo != after.TicketPrintLogo ||
            before.TicketWidthMm != after.TicketWidthMm)
            parts.Add("ticket");
        if (before.AutoMonochrome != after.AutoMonochrome)
            parts.Add("monocromático");
        if (before.QrUseBrandColor != after.QrUseBrandColor || before.QrShowLogo != after.QrShowLogo ||
            before.QrFrameText != after.QrFrameText)
            parts.Add("códigos QR");

        return parts.Count == 0 ? "primer guardado, sin cambios" : string.Join(", ", parts);
    }

    /// <summary>Lo más que puede pesar cada imagen.</summary>
    public static int MaxBytes(LogoVariant variant) =>
        variant == LogoVariant.Cover ? BrandDefaults.MaxCoverBytes : BrandRules.MaxLogoBytes;

    /// <summary>
    /// Guarda el color del negocio. Vacío vuelve al de AuraStay.
    /// </summary>
    /// <remarks>
    /// Un color poco legible <b>se guarda igual</b>: es la marca del negocio.
    /// La pantalla avisa con <see cref="BrandRules.IsReadable"/> y ofrece
    /// <see cref="BrandRules.ReadableShade"/>.
    /// </remarks>
    public async Task<string?> SaveColorAsync(string? input, CancellationToken ct = default)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        if (!BrandRules.TryNormalizeColor(input, out var color))
            return "Ese color no es válido. Usa el formato #RRGGBB, por ejemplo #0F766E.";

        await using var db = await factory.CreateDbContextAsync(ct);
        var property = await db.Properties.FirstAsync(p => p.Id == actor.PropertyId, ct);

        if (property.BrandColor == color)
            return null;

        property.BrandColor = color;
        Audit(db, actor, color is null
            ? "Volvió al color de AuraStay"
            : $"Cambió el color del negocio a {color}");

        await db.SaveChangesAsync(ct);
        cache.Invalidate(actor.PropertyId);

        return null;
    }

    /// <summary>
    /// Sube una imagen de la marca; si ya había una de esa forma, la sustituye.
    /// </summary>
    /// <remarks>
    /// <para>Los logos, hasta 1 MB; la portada, hasta 4 MB. El monocromático, solo PNG.</para>
    /// <para>
    /// <b>Subir la portada la elige</b>, y subir el monocromático apaga el
    /// automático: quien sube una imagen propia es para usarla. Quitarlas
    /// vuelve a la portada de AuraStay y al monocromático automático.
    /// </para>
    /// </remarks>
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
            // Se lee con tope en vez de fiarse del tamaño que declara el
            // navegador: un byte de más ya basta para rechazarlo.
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

        if (variant == LogoVariant.Monochrome && contentType != "image/png")
            return "La versión monocromática tiene que ser una imagen PNG.";

        if (contentType is null)
            return variant == LogoVariant.Cover
                ? "La portada tiene que ser una imagen PNG, JPG o WebP."
                : "El logo tiene que ser una imagen PNG, JPG o WebP.";

        await using var db = await factory.CreateDbContextAsync(ct);
        var logo = await db.PropertyLogos
            .FirstOrDefaultAsync(l => l.PropertyId == actor.PropertyId && l.Variant == variant, ct);

        if (logo is null)
        {
            logo = new E.PropertyLogo { PropertyId = actor.PropertyId, Variant = variant };
            db.PropertyLogos.Add(logo);
        }

        logo.ContentType = contentType;
        logo.Content = bytes;
        logo.SizeBytes = bytes.Length;
        logo.UploadedAtUtc = clock.GetUtcNow().UtcDateTime;
        logo.UploadedByUserId = actor.UserId;

        if (variant is LogoVariant.Cover or LogoVariant.Monochrome)
            await UseOwnImageAsync(db, actor, variant, own: true, ct);

        Audit(db, actor, $"Subió {VariantLabel(variant)} ({Math.Max(1, bytes.Length / 1024)} KB)");

        await db.SaveChangesAsync(ct);
        cache.Invalidate(actor.PropertyId);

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

        if (variant is LogoVariant.Cover or LogoVariant.Monochrome)
            await UseOwnImageAsync(db, actor, variant, own: false, ct);

        Audit(db, actor, $"Quitó {VariantLabel(variant)}");

        await db.SaveChangesAsync(ct);
        cache.Invalidate(actor.PropertyId);

        return null;
    }

    /// <summary>
    /// Elige o deja de elegir la imagen propia: la portada <c>custom</c> o el
    /// monocromático no automático. Sin fila de ajustes la crea con los de
    /// AuraStay, porque es donde vive la elección.
    /// </summary>
    private async Task UseOwnImageAsync(AppDbContext db, Actor actor, LogoVariant variant, bool own, CancellationToken ct)
    {
        var row = await db.PropertyBrandSettings.FirstOrDefaultAsync(s => s.PropertyId == actor.PropertyId, ct);

        if (row is null)
        {
            // Quitar algo que nunca se eligió no necesita fila.
            if (!own)
                return;

            row = new E.PropertyBrandSettings { PropertyId = actor.PropertyId };
            BrandingMapping.Apply(BrandDefaults.Settings, row);
            db.PropertyBrandSettings.Add(row);
        }

        if (variant == LogoVariant.Cover)
            row.LoginCover = own ? BrandDefaults.CustomCover : row.LoginCover == BrandDefaults.CustomCover ? "resort" : row.LoginCover;
        else
            row.AutoMonochrome = !own;

        row.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
        row.UpdatedByUserId = actor.UserId;
    }

    private static string VariantLabel(LogoVariant variant) => variant switch
    {
        LogoVariant.Wide => "el logo horizontal",
        LogoVariant.Square => "el logo cuadrado",
        LogoVariant.Monochrome => "el logo monocromático",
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
            Module = ModuleAccess.Units,
            Action = action,
            AtUtc = DateTime.UtcNow
        });

    /// <summary>Quien escribe, si puede editar y hay propiedad activa; si no, <c>null</c>.</summary>
    private async Task<Actor?> ActorAsync()
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Units, AccessLevel.Edit))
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
    public sealed record LogoFile(string ContentType, byte[] Content);

    /// <summary>
    /// El logo de una propiedad activa, sin sesión: lo ven el huésped y la
    /// carta del QR. Una forma que no existe da <c>null</c>, igual que un logo
    /// que no se ha subido.
    /// </summary>
    public static async Task<LogoFile?> ReadAsync(Guid propertyId, string segment,
        IDbContextFactory<AppDbContext> factory, CancellationToken ct)
    {
        if (BrandingPaths.Parse(segment) is not { } variant)
            return null;

        await using var db = await factory.CreateDbContextAsync(ct);

        return await (
                from l in db.PropertyLogos.IgnoreQueryFilters().AsNoTracking()
                join p in db.Properties on l.PropertyId equals p.Id
                where l.PropertyId == propertyId && l.Variant == variant && p.IsActive
                select new LogoFile(l.ContentType, l.Content))
            .FirstOrDefaultAsync(ct);
    }
}
