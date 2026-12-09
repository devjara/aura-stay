using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Cms.Blocks;
using AuraStay.Web.Features.Cms.Media.Services;
using AuraStay.Web.Features.Cms.Sections.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Cms.Sections.Services;

/// <summary>
/// Las secciones del sitio web de la propiedad, sobre SQL Server: borrador y
/// publicado por idioma, orden por página y referencias a la biblioteca.
/// </summary>
public sealed class CmsSectionService(
    IDbContextFactory<AppDbContext> factory,
    ITenantContext tenant,
    SessionUser session,
    PrincipalAccessor principal,
    IAuthorizationService authorization,
    TimeProvider clock,
    ILogger<CmsSectionService> log)
{
    public const string NoPropertyMessage = "Entra con un usuario de la propiedad para editar su sitio web.";
    public const string NoEditMessage = "Tu perfil permite ver el sitio web, pero no editarlo.";
    public const string ConflictMessage = "Otra persona guardó esta sección mientras la editabas. Cierra el editor para ver su versión y vuelve a aplicar tus cambios.";
    private const string MediaRef = "media";

    public bool HasProperty => tenant.PropertyId is not null;

    /// <summary>Las imágenes de la biblioteca de la propiedad, la más reciente primero.</summary>
    public async Task<IReadOnlyList<MediaChoice>> MediaAsync(CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await MediaOfAsync(db, propertyId, ct);
    }

    /// <summary>Todas las secciones de la propiedad, con el borrador de cada idioma.</summary>
    public async Task<IReadOnlyList<SectionBlock>> AllAsync(CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId) return [];
        await using var db = await factory.CreateDbContextAsync(ct);

        var media = (await MediaOfAsync(db, propertyId, ct)).ToDictionary(m => m.Id, m => m.Url);
        var blocks = await db.CmsBlocks.AsNoTracking()
            .Include(b => b.Page)
            .Include(b => b.Contents)
            .Where(b => b.Page!.PropertyId == propertyId)
            .ToListAsync(ct);

        var userIds = blocks.SelectMany(b => b.Contents).Select(c => c.UpdatedByUserId).OfType<Guid>().Distinct().ToList();
        var names = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        return blocks.Select(b => ToModel(b, media, names))
            .OrderBy(b => PageIndex(b.PageSlug))
            .ThenBy(b => b.SortOrder)
            .ToList();
    }

    /// <summary>Los indicadores de la cabecera, calculados sobre lo ya leído.</summary>
    public static SectionKpis Kpis(IReadOnlyList<SectionBlock> blocks)
    {
        int Coverage(string language) => blocks.Count == 0 ? 100 : (int)Math.Round(blocks.Count(b => b.IsComplete(language)) * 100m / blocks.Count);
        var latest = blocks.OrderByDescending(b => b.UpdatedAt).FirstOrDefault();
        return new(blocks.Count, blocks.Count(b => b.Translations.Values.Any(t => t.IsPublished)), Coverage("es"), Coverage("en"),
            latest?.UpdatedAt ?? DateTime.Now, latest?.UpdatedBy ?? "Sin cambios todavía");
    }

    /// <summary>
    /// Prepara una sección nueva, o un idioma que le falta, para abrirla en el
    /// editor. No escribe nada hasta que se guarda.
    /// </summary>
    public async Task<SectionResult> PrepareAsync(SectionCreateRequest request, CancellationToken ct = default)
    {
        if (await DenyAsync() is { } denied) return denied;
        if (!SectionCatalog.Pages.Any(p => p.Slug == request.PageSlug) || !SectionCatalog.Kinds.Any(k => k.Key == request.Kind)
            || request.Language is not ("es" or "en") || string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 80)
            return Fail("Completa la página, el tipo de bloque y un nombre de hasta 80 caracteres.");

        var blocks = await AllAsync(ct);
        if (blocks.FirstOrDefault(b => b.PageSlug == request.PageSlug && b.SectionKey == request.Kind) is { } existing)
        {
            if (existing.Translation(request.Language) is not null)
                return Fail("Ya existe esa combinación de página, bloque e idioma. Edita la sección o usa Duplicar para una variante opcional.");
            existing.Translations[request.Language] = new() { LanguageCode = request.Language, IsPublished = request.Publish };
            return Done("Completa el idioma pendiente en el editor.", existing);
        }

        return Done("Completa el contenido para guardar la nueva sección.", new SectionBlock
        {
            Id = Guid.CreateVersion7(),
            PageSlug = request.PageSlug,
            SectionKey = request.Kind,
            Name = request.Name.Trim(),
            SortOrder = blocks.Where(b => b.PageSlug == request.PageSlug).Select(b => b.SortOrder).DefaultIfEmpty(0).Max() + 1,
            Translations = new() { [request.Language] = new() { LanguageCode = request.Language, IsPublished = request.Publish } }
        });
    }

    /// <summary>
    /// Guarda el idioma activo. El borrador siempre; lo publicado solo si se pide.
    /// </summary>
    public async Task<SectionResult> SaveAsync(SectionSaveRequest request, CancellationToken ct = default)
    {
        if (await DenyAsync() is { } denied) return denied;
        var propertyId = tenant.PropertyId!.Value;
        var draft = request.Draft;

        if (request.Language is not ("es" or "en") || draft.Translation(request.Language) is not { } active)
            return Fail("Selecciona un idioma válido.");
        if (!active.Content.HasText) return Fail("Escribe contenido antes de guardar este idioma.");
        var errors = SectionRules.Validate(draft.SectionKey, active.Content, request.Publish);
        if (errors.Count > 0) return Fail(errors[0]);
        if (!SectionCatalog.Pages.Any(p => p.Slug == draft.PageSlug) || string.IsNullOrWhiteSpace(draft.Name) || draft.Name.Length > 80)
            return Fail("La página o el nombre de la sección no son válidos.");

        var type = BlockTypes.Require(SectionCatalog.Kind(draft.SectionKey).Key);
        await using var db = await factory.CreateDbContextAsync(ct);

        var library = (await db.MediaAssets.Where(m => m.PropertyId == propertyId).Select(m => m.Id).ToListAsync(ct)).ToHashSet();
        var foreignImage = false;
        Guid? ImageId(string url)
        {
            if (CmsMediaPaths.Parse(url) is { } id && library.Contains(id)) return id;
            foreignImage = true;
            return null;
        }
        var payload = SectionContentMapping.ToPayload(type.Key, active.Content, ImageId);
        if (foreignImage) return Fail("Elige imágenes de la biblioteca de medios.");

        var now = clock.GetUtcNow().UtcDateTime;
        var block = await Tracked(db, propertyId).FirstOrDefaultAsync(b => b.Id == draft.Id, ct);

        if (block is not null && (block.Page!.PageKey != draft.PageSlug || block.BlockKey != draft.SectionKey))
            return Fail("La página y el tipo de una sección existente no se pueden cambiar.");

        if (block is null)
        {
            if (await db.CmsBlocks.AnyAsync(b => b.Page!.PropertyId == propertyId && b.Page.PageKey == draft.PageSlug && b.BlockKey == draft.SectionKey, ct))
                return Fail("Ya existe esa combinación de página y bloque.");

            var page = await db.CmsPages.FirstOrDefaultAsync(p => p.PropertyId == propertyId && p.PageKey == draft.PageSlug, ct);
            if (page is null)
            {
                page = new E.CmsPage { Id = Guid.CreateVersion7(), PropertyId = propertyId, PageKey = draft.PageSlug, SortOrder = PageIndex(draft.PageSlug) + 1, UpdatedAtUtc = now };
                db.CmsPages.Add(page);
            }

            var last = await db.CmsBlocks.Where(b => b.PageId == page.Id).MaxAsync(b => (int?)b.SortOrder, ct) ?? 0;
            block = new E.CmsBlock
            {
                Id = draft.Id, PageId = page.Id, Page = page, BlockKey = draft.SectionKey, BlockType = type.Key,
                SortOrder = last + 1, IsRequired = draft.IsProtected, UpdatedAtUtc = now
            };
            db.CmsBlocks.Add(block);
        }

        block.Name = draft.Name.Trim();

        var content = block.Contents.FirstOrDefault(c => c.LanguageCode == request.Language);
        if (content is null)
        {
            if (active.Version is not null) return Fail(ConflictMessage);
            content = new E.CmsBlockContent { BlockId = block.Id, LanguageCode = request.Language };
            block.Contents.Add(content);
        }
        else
        {
            if (active.Version is null) return Fail(ConflictMessage);
            db.Entry(content).Property(c => c.RowVersion).OriginalValue = active.Version;
        }

        var wasPublished = content.PublishedJson is not null;
        UpgradePublished(content, type);
        content.DraftJson = BlockCodec.Write(type.Key, payload);
        content.UpdatedAtUtc = now;
        content.UpdatedByUserId = session.Id;
        if (request.Publish)
        {
            content.PublishedJson = content.DraftJson;
            content.PublishedAtUtc = now;
        }
        SyncReferences(db, content, type.Key);

        if (await SaveOrExplainAsync(db, ct) is { } failure) return failure;

        return Done(request.Publish ? "Sección publicada en el sitio web."
            : wasPublished ? "Borrador guardado. El sitio sigue mostrando la versión publicada."
            : "Borrador guardado; aún no se ve en el sitio web.");
    }

    /// <summary>Publica el borrador de un idioma, o lo retira del sitio sin borrarlo.</summary>
    public async Task<SectionResult> SetPublishedAsync(Guid id, string language, bool published, CancellationToken ct = default)
    {
        if (await DenyAsync() is { } denied) return denied;
        await using var db = await factory.CreateDbContextAsync(ct);

        var block = await Tracked(db, tenant.PropertyId!.Value).FirstOrDefaultAsync(b => b.Id == id, ct);
        var content = block?.Contents.FirstOrDefault(c => c.LanguageCode == language);
        if (block is null || content is null) return Fail("Completa la traducción antes de publicarla.");

        if (published)
        {
            var draft = Decode(block, content.SchemaVersion, content.DraftJson, mediaId => CmsMediaPaths.Url(mediaId, default));
            if (!draft.HasText) return Fail("Escribe contenido antes de publicar.");
            var issues = SectionRules.Validate(block.BlockKey, draft, true);
            if (issues.Count > 0) return Fail(issues[0]);
            content.PublishedJson = content.DraftJson;
            content.PublishedAtUtc = clock.GetUtcNow().UtcDateTime;
        }
        else
        {
            content.PublishedJson = null;
            content.PublishedAtUtc = null;
        }

        block.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
        SyncReferences(db, content, block.BlockType);

        if (await SaveOrExplainAsync(db, ct) is { } failure) return failure;
        return Done($"«{block.Name}» {(published ? "visible" : "oculta")} en {language.ToUpperInvariant()}.");
    }

    /// <summary>Sube o baja una sección dentro de su página, para todos los idiomas.</summary>
    public async Task<SectionResult> MoveAsync(Guid id, int direction, CancellationToken ct = default)
    {
        if (await DenyAsync() is { } denied) return denied;
        if (direction is not (-1 or 1)) return Fail("No se puede cambiar ese orden.");
        await using var db = await factory.CreateDbContextAsync(ct);

        var block = await db.CmsBlocks.Include(b => b.Page)
            .FirstOrDefaultAsync(b => b.Id == id && b.Page!.PropertyId == tenant.PropertyId, ct);
        if (block is null) return Fail("La sección ya no está disponible.");

        var siblings = await db.CmsBlocks.Where(b => b.PageId == block.PageId).OrderBy(b => b.SortOrder).ToListAsync(ct);
        var index = siblings.FindIndex(b => b.Id == block.Id);
        var target = index + direction;
        if (target < 0 || target >= siblings.Count) return Fail("La sección ya está en el extremo de su página.");

        (siblings[index], siblings[target]) = (siblings[target], siblings[index]);
        var now = clock.GetUtcNow().UtcDateTime;
        for (var i = 0; i < siblings.Count; i++)
        {
            if (siblings[i].SortOrder == i + 1) continue;
            siblings[i].SortOrder = i + 1;
            siblings[i].UpdatedAtUtc = now;
        }

        await db.SaveChangesAsync(ct);
        return Done($"Orden actualizado en {SectionCatalog.PageName(block.Page!.PageKey)} para todos los idiomas.");
    }

    /// <summary>Copia una sección como borrador, con clave nueva y sin publicar.</summary>
    public async Task<SectionResult> DuplicateAsync(Guid id, CancellationToken ct = default)
    {
        if (await DenyAsync() is { } denied) return denied;
        await using var db = await factory.CreateDbContextAsync(ct);

        var source = await db.CmsBlocks.AsNoTracking().Include(b => b.Page).Include(b => b.Contents)
            .FirstOrDefaultAsync(b => b.Id == id && b.Page!.PropertyId == tenant.PropertyId, ct);
        if (source is null) return Fail("La sección ya no está disponible.");

        var keys = await db.CmsBlocks.Where(b => b.PageId == source.PageId).Select(b => new { b.BlockKey, b.SortOrder }).ToListAsync(ct);
        var kind = SectionCatalog.Kind(source.BlockKey).Key;
        var suffix = 2;
        while (keys.Any(k => k.BlockKey == $"{kind}_{suffix}")) suffix++;

        var now = clock.GetUtcNow().UtcDateTime;
        var copy = new E.CmsBlock
        {
            Id = Guid.CreateVersion7(),
            PageId = source.PageId,
            BlockKey = $"{kind}_{suffix}",
            BlockType = source.BlockType,
            Name = source.Name.Length > 72 ? source.Name[..72] + " (copia)" : source.Name + " (copia)",
            SortOrder = keys.Max(k => k.SortOrder) + 1,
            UpdatedAtUtc = now
        };
        foreach (var original in source.Contents)
        {
            var content = new E.CmsBlockContent
            {
                LanguageCode = original.LanguageCode,
                SchemaVersion = original.SchemaVersion,
                DraftJson = original.DraftJson,
                UpdatedAtUtc = now,
                UpdatedByUserId = session.Id
            };
            copy.Contents.Add(content);
            SyncReferences(db, content, copy.BlockType);
        }
        db.CmsBlocks.Add(copy);

        if (await SaveOrExplainAsync(db, ct) is { } failure) return failure;
        return Done("Copia creada como borrador en todos sus idiomas.");
    }

    /// <summary>Elimina una sección con todos sus idiomas y reordena su página.</summary>
    public async Task<SectionResult> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        if (await DenyAsync() is { } denied) return denied;
        await using var db = await factory.CreateDbContextAsync(ct);

        var block = await db.CmsBlocks.FirstOrDefaultAsync(b => b.Id == id && b.Page!.PropertyId == tenant.PropertyId, ct);
        if (block is null) return Fail("La sección ya no está disponible.");
        if (block.IsRequired) return Fail("La portada principal de Inicio está protegida y no puede eliminarse.");

        db.CmsBlocks.Remove(block);
        var order = 1;
        foreach (var sibling in await db.CmsBlocks.Where(b => b.PageId == block.PageId && b.Id != block.Id).OrderBy(b => b.SortOrder).ToListAsync(ct))
            sibling.SortOrder = order++;

        await db.SaveChangesAsync(ct);
        return Done("Sección eliminada en todos sus idiomas.");
    }

    private async Task<SectionResult?> DenyAsync()
    {
        if (tenant.PropertyId is null) return Fail(NoPropertyMessage);
        var user = principal.Current;
        if (user is null || !(await authorization.AuthorizeAsync(user, ModuleAccess.Policy(ModuleAccess.Cms, AccessLevel.Edit))).Succeeded)
            return Fail(NoEditMessage);
        return null;
    }

    private static IQueryable<E.CmsBlock> Tracked(AppDbContext db, Guid propertyId) =>
        db.CmsBlocks
            .Include(b => b.Page)
            .Include(b => b.Contents).ThenInclude(c => c.References)
            .Where(b => b.Page!.PropertyId == propertyId);

    private static async Task<SectionResult?> SaveOrExplainAsync(AppDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            return Fail(ConflictMessage);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Fail("Ya existe esa combinación de página y bloque.");
        }
    }

    /// <summary>
    /// Si el tipo subió de versión, lo publicado se convierte también, porque
    /// borrador y publicado comparten <c>SchemaVersion</c>.
    /// </summary>
    private static void UpgradePublished(E.CmsBlockContent content, BlockType type)
    {
        if (content.PublishedJson is { } published && content.SchemaVersion != type.Version)
            content.PublishedJson = BlockCodec.Write(type.Key, BlockCodec.Read(type.Key, content.SchemaVersion, published));
        content.SchemaVersion = type.Version;
    }

    /// <summary>
    /// Deja en <c>cms.BlockReferences</c> la unión de las imágenes del borrador
    /// y de lo publicado: ninguna de las dos debe poder borrarse.
    /// </summary>
    private static void SyncReferences(AppDbContext db, E.CmsBlockContent content, string blockType)
    {
        var ids = BlockCodec.Read(blockType, content.SchemaVersion, content.DraftJson).MediaIds().ToHashSet();
        if (content.PublishedJson is { } published)
            ids.UnionWith(BlockCodec.Read(blockType, content.SchemaVersion, published).MediaIds());

        foreach (var stale in content.References.Where(r => r.RefKind == MediaRef && !ids.Contains(r.RefId)).ToList())
        {
            content.References.Remove(stale);
            db.CmsBlockReferences.Remove(stale);
        }
        foreach (var id in ids.Where(id => !content.References.Any(r => r.RefKind == MediaRef && r.RefId == id)))
            content.References.Add(new E.CmsBlockReference { RefKind = MediaRef, RefId = id });
    }

    private SectionBlock ToModel(E.CmsBlock block, IReadOnlyDictionary<Guid, string> media, IReadOnlyDictionary<Guid, string> names)
    {
        var latest = block.Contents.OrderByDescending(c => c.UpdatedAtUtc).FirstOrDefault();
        var updated = latest is null || block.UpdatedAtUtc > latest.UpdatedAtUtc ? block.UpdatedAtUtc : latest.UpdatedAtUtc;

        return new SectionBlock
        {
            Id = block.Id,
            PageSlug = block.Page!.PageKey,
            SectionKey = block.BlockKey,
            Name = block.Name,
            SortOrder = block.SortOrder,
            UpdatedAt = DateTime.SpecifyKind(updated, DateTimeKind.Utc).ToLocalTime(),
            UpdatedBy = latest?.UpdatedByUserId is { } userId && names.TryGetValue(userId, out var name) ? name : "Sin registro",
            Translations = block.Contents.ToDictionary(c => c.LanguageCode, c => new SectionTranslation
            {
                LanguageCode = c.LanguageCode,
                Content = Decode(block, c.SchemaVersion, c.DraftJson, id => media.GetValueOrDefault(id, "")),
                IsPublished = c.PublishedJson is not null,
                Version = c.RowVersion
            })
        };
    }

    private SectionContent Decode(E.CmsBlock block, int version, string json, Func<Guid, string> imageUrl)
    {
        try
        {
            var content = SectionContentMapping.ToContent(BlockCodec.Read(block.BlockType, version, json), imageUrl);
            content.PanelName = block.Name;
            return content;
        }
        catch (InvalidOperationException ex)
        {
            log.LogWarning(ex, "No se pudo leer el contenido del bloque {BlockId}; se muestra vacío.", block.Id);
            return new SectionContent { PanelName = block.Name };
        }
    }

    private static async Task<List<MediaChoice>> MediaOfAsync(AppDbContext db, Guid propertyId, CancellationToken ct)
    {
        var rows = await db.MediaAssets.AsNoTracking()
            .Where(m => m.PropertyId == propertyId)
            .OrderByDescending(m => m.CreatedAtUtc)
            .Select(m => new { m.Id, m.FileName, m.ContentType, m.Width, m.Height, m.CreatedAtUtc })
            .ToListAsync(ct);

        return rows.Select(m => new MediaChoice(m.Id, m.FileName, CmsMediaPaths.Url(m.Id, m.CreatedAtUtc),
            $"{Format(m.ContentType)} · {m.Width} × {m.Height}")).ToList();
    }

    private static string Format(string contentType) => contentType switch
    {
        "image/png" => "PNG",
        "image/jpeg" => "JPEG",
        "image/webp" => "WebP",
        _ => contentType
    };

    private static int PageIndex(string slug)
    {
        var index = SectionCatalog.Pages.ToList().FindIndex(p => p.Slug == slug);
        return index < 0 ? int.MaxValue - 1 : index;
    }

    private static SectionResult Fail(string message) => new(false, message);
    private static SectionResult Done(string message, SectionBlock? block = null) => new(true, message, block);
}
