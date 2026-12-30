using System.Security.Claims;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Modules;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Configuration.Categories.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Configuration.Categories.Services;

/// <summary>
/// Las categorías y subcategorías de los siete catálogos (<c>core.Categories</c> y <c>core.Subcategories</c>).
/// </summary>
public sealed class CategoryService(
    IDbContextFactory<AppDbContext> dbFactory,
    ITenantContext tenant,
    IEditGuard guard,
    PrincipalAccessor principal,
    AccessGrantCache grants,
    PropertyModuleCache modules,
    ILogger<CategoryService> log)
{
    private const string RetryMessage = "La categoría cambió mientras la editabas. Vuelve a abrirla e inténtalo de nuevo.";

    /// <summary>Los catálogos que esta persona puede consultar, con cuántas categorías tiene cada uno.</summary>
    public async Task<IReadOnlyList<CatalogTab>> TabsAsync(CancellationToken ct = default)
    {
        if (principal.Current is not { } user)
            return [];

        var allowed = await grants.ForAsync(user);
        var off = tenant.PropertyId is { } propertyId ? await modules.OffAsync(propertyId, ct) : new HashSet<string>();

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var counts = await db.Categories.AsNoTracking()
            .Where(c => tenant.PropertyId == null || c.PropertyId == tenant.PropertyId)
            .GroupBy(c => c.Catalog)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return
        [
            .. CategoryCatalogs.All
                .Where(c => allowed.Allows(c.ViewModule, AccessLevel.View) && !off.Contains(c.ViewModule))
                .Select(c => new CatalogTab(c, counts.GetValueOrDefault(c.Catalog), allowed.Allows(c.EditModule, AccessLevel.Edit)))
        ];
    }

    /// <summary>Las categorías para elegir en un formulario o en un filtro.</summary>
    public async Task<IReadOnlyList<CategoryOption>> OptionsAsync(CategoryCatalog catalog, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await CategoryLookup.OptionsAsync(db, catalog, tenant.PropertyId, ct);
    }

    /// <summary>Las categorías de un catálogo con lo que tiene cada una.</summary>
    public async Task<IReadOnlyList<CategoryCard>> CardsAsync(CategoryCatalog catalog, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var options = await CategoryLookup.OptionsAsync(db, catalog, tenant.PropertyId, ct);
        var visible = await CountAsync(Uses(db, catalog), ct);
        var every = catalog is CategoryCatalog.Units or CategoryCatalog.MealServices ? await CountAsync(Uses(db, catalog, withDeleted: true), ct) : visible;

        return [.. options.Select(o => new CategoryCard(o, visible.GetValueOrDefault(o.Id), every.GetValueOrDefault(o.Id) > 0))];
    }

    /// <summary>
    /// Crea la categoría o guarda su nombre, su color y sus subcategorías. Los artículos de una subcategoría que se quita se quedan en la categoría.
    /// </summary>
    public async Task<Guid> SaveAsync(CategoryDraft draft, CancellationToken ct = default)
    {
        await guard.RequireAsync(CategoryCatalogs.For(draft.Catalog).EditModule);

        var clean = draft with
        {
            Name = InputSanitizer.Text(draft.Name, CategoryRules.MaxName + 1)?.Trim() ?? "",
            Subcategories = [.. draft.Subcategories.Select(s => s with { Name = InputSanitizer.Text(s.Name, CategoryRules.MaxName + 1)?.Trim() ?? "" })]
        };

        if (CategoryRules.Validate(clean) is { } problem)
            throw new InvalidOperationException(problem);

        var propertyId = RequireProperty();
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var row = clean.Id is { } id ? await FindAsync(db, propertyId, clean.Catalog, id, ct) : null;

        if (await db.Categories.AnyAsync(c => c.PropertyId == propertyId && c.Catalog == clean.Catalog && c.Id != clean.Id && c.Name == clean.Name, ct))
            throw new InvalidOperationException("Ya existe una categoría con ese nombre.");

        var created = row is null;
        if (row is null)
        {
            var last = await db.Categories.Where(c => c.PropertyId == propertyId && c.Catalog == clean.Catalog).MaxAsync(c => (int?)c.SortOrder, ct) ?? 0;
            row = new E.Category { Id = Guid.CreateVersion7(), PropertyId = propertyId, Catalog = clean.Catalog, SortOrder = last + 10 };
            db.Categories.Add(row);
        }

        var before = row.Name;
        row.Name = clean.Name;
        row.Tone = clean.Tone;
        ApplySubcategories(db, row, clean.Subcategories);

        Audit(db, propertyId, clean.Catalog, created ? $"Creó la categoría «{row.Name}»"
            : before == row.Name ? $"Editó la categoría «{row.Name}»" : $"Cambió la categoría «{before}» a «{row.Name}»");

        await SaveOrExplainAsync(db, ct);
        log.LogInformation("Categoría guardada: {Name} · {Catalog} · {Count} subcategorías.", row.Name, row.Catalog, clean.Subcategories.Count);
        return row.Id;
    }

    /// <summary>Sube o baja una categoría un lugar.</summary>
    public async Task MoveAsync(CategoryCatalog catalog, Guid id, int offset, CancellationToken ct = default)
    {
        await guard.RequireAsync(CategoryCatalogs.For(catalog).EditModule);

        var propertyId = RequireProperty();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Categories.Where(c => c.PropertyId == propertyId && c.Catalog == catalog)
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync(ct);

        var order = CategoryRules.Moved([.. rows.Select(c => c.Id)], id, Math.Sign(offset));
        for (var i = 0; i < order.Count; i++)
            rows.First(c => c.Id == order[i]).SortOrder = (i + 1) * 10;

        await SaveOrExplainAsync(db, ct);
    }

    /// <summary>
    /// Quita una categoría. Si tiene artículos, antes pasan a la que se elija; el historial conserva el nombre que ya tenía escrito.
    /// </summary>
    public async Task RemoveAsync(CategoryCatalog catalog, Guid id, Guid? targetId, Guid? targetSubcategoryId, CancellationToken ct = default)
    {
        var info = CategoryCatalogs.For(catalog);
        await guard.RequireAsync(info.EditModule);

        var propertyId = RequireProperty();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var row = await FindAsync(db, propertyId, catalog, id, ct);
        var moved = 0;

        if (targetId is { } target)
        {
            if (target == id)
                throw new InvalidOperationException("Elige una categoría distinta de la que vas a quitar.");

            var tag = await CategoryLookup.ResolveAsync(db, catalog, propertyId, target, targetSubcategoryId, ct);
            if (catalog == CategoryCatalog.MealServices)
                await ClearSharedShiftsAsync(db, row, tag, ct);

            moved = await ReassignAsync(db, catalog, id, tag, ct);
        }

        if (await Uses(db, catalog, withDeleted: true).AnyAsync(c => c == id, ct))
            throw new InvalidOperationException($"«{row.Name}» todavía tiene {info.Plural}. Elige a qué categoría pasan.");

        db.Categories.Remove(row);
        Audit(db, propertyId, catalog, moved == 0 ? $"Quitó la categoría «{row.Name}»" : $"Quitó la categoría «{row.Name}» y pasó {info.Counted(moved)} a otra");

        await SaveOrExplainAsync(db, ct);
        await tx.CommitAsync(ct);
        log.LogInformation("Categoría quitada: {Name} · {Catalog} · {Moved} artículos movidos.", row.Name, catalog, moved);
    }

    private static void ApplySubcategories(AppDbContext db, E.Category row, IReadOnlyList<SubcategoryDraft> drafts)
    {
        var kept = drafts.Where(d => d.Id is not null).Select(d => d.Id!.Value).ToHashSet();
        var current = row.Subcategories.ToDictionary(s => s.Id);

        if (kept.Any(k => !current.ContainsKey(k)))
            throw new InvalidOperationException(RetryMessage);

        db.Subcategories.RemoveRange(row.Subcategories.Where(s => !kept.Contains(s.Id)).ToList());

        for (var i = 0; i < drafts.Count; i++)
        {
            var order = (i + 1) * 10;
            if (drafts[i].Id is { } existing)
            {
                current[existing].Name = drafts[i].Name;
                current[existing].SortOrder = order;
                continue;
            }

            db.Subcategories.Add(new E.Subcategory
            {
                Id = Guid.CreateVersion7(), PropertyId = row.PropertyId, CategoryId = row.Id, Name = drafts[i].Name, SortOrder = order
            });
        }
    }

    /// <summary>La categoría de cada artículo de un catálogo; si se pide, también en las unidades y los restaurantes dados de baja. Un turno cuenta una vez, aunque abra varios días.</summary>
    private static IQueryable<Guid> Uses(AppDbContext db, CategoryCatalog catalog, bool withDeleted = false) => catalog switch
    {
        CategoryCatalog.Units => withDeleted ? db.Units.IgnoreQueryFilters().Select(x => x.UnitCategoryId) : db.Units.Select(x => x.UnitCategoryId),
        CategoryCatalog.Dishes => db.Dishes.Select(x => x.CategoryId),
        CategoryCatalog.MealServices => (withDeleted ? db.Restaurants.IgnoreQueryFilters() : db.Restaurants)
            .SelectMany(r => r.Schedules).Select(s => new { s.RestaurantId, s.CategoryId }).Distinct().Select(s => s.CategoryId),
        CategoryCatalog.Services => db.ServiceCatalogItems.Select(x => x.CategoryId),
        CategoryCatalog.ServiceAreas => db.ServiceCatalogItems.Where(x => x.AreaId != null).Select(x => x.AreaId!.Value),
        CategoryCatalog.Supplies => db.SupplyItems.Select(x => x.CategoryId),
        _ => db.LostItems.Select(x => x.CategoryId)
    };

    private static Task<Dictionary<Guid, int>> CountAsync(IQueryable<Guid> uses, CancellationToken ct) =>
        uses.GroupBy(x => x).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);

    /// <summary>
    /// Un restaurante no puede tener dos turnos del mismo servicio: si ya ofrece el de destino, hay que resolverlo en sus horarios. En los dados de baja se quita el repetido.
    /// </summary>
    private static async Task ClearSharedShiftsAsync(AppDbContext db, E.Category from, CategoryTag to, CancellationToken ct)
    {
        var both = db.Restaurants.IgnoreQueryFilters()
            .Where(r => r.Schedules.Any(s => s.CategoryId == from.Id) && r.Schedules.Any(s => s.CategoryId == to.Id));

        if (await both.Where(r => !r.IsDeleted).OrderBy(r => r.Name).Select(r => r.Name).FirstOrDefaultAsync(ct) is { } name)
            throw new InvalidOperationException($"«{name}» ya tiene un turno de «{to.Name}». Quita antes el de «{from.Name}» en sus horarios o elige otro servicio.");

        var ids = await both.Select(r => r.Id).ToListAsync(ct);
        await db.RestaurantSchedules.Where(s => s.CategoryId == from.Id && ids.Contains(s.RestaurantId)).ExecuteDeleteAsync(ct);
    }

    private static async Task<int> ReassignShiftsAsync(AppDbContext db, Guid from, Guid to, CancellationToken ct)
    {
        var shifts = await db.RestaurantSchedules.Where(x => x.CategoryId == from).Select(x => x.RestaurantId).Distinct().CountAsync(ct);
        await db.RestaurantSchedules.Where(x => x.CategoryId == from).ExecuteUpdateAsync(s => s.SetProperty(x => x.CategoryId, to), ct);
        return shifts;
    }

    private static Task<int> ReassignAsync(AppDbContext db, CategoryCatalog catalog, Guid from, CategoryTag to, CancellationToken ct) => catalog switch
    {
        CategoryCatalog.Units => db.Units.IgnoreQueryFilters().Where(x => x.UnitCategoryId == from)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.UnitCategoryId, to.Id).SetProperty(x => x.SubcategoryId, to.SubcategoryId), ct),
        CategoryCatalog.Dishes => db.Dishes.Where(x => x.CategoryId == from)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CategoryId, to.Id).SetProperty(x => x.SubcategoryId, to.SubcategoryId), ct),
        CategoryCatalog.MealServices => ReassignShiftsAsync(db, from, to.Id, ct),
        CategoryCatalog.Services => db.ServiceCatalogItems.Where(x => x.CategoryId == from)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CategoryId, to.Id).SetProperty(x => x.SubcategoryId, to.SubcategoryId), ct),
        CategoryCatalog.ServiceAreas => db.ServiceCatalogItems.Where(x => x.AreaId == from)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AreaId, to.Id).SetProperty(x => x.Area, to.Name), ct),
        CategoryCatalog.Supplies => db.SupplyItems.Where(x => x.CategoryId == from)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CategoryId, to.Id).SetProperty(x => x.SubcategoryId, to.SubcategoryId), ct),
        _ => db.LostItems.Where(x => x.CategoryId == from)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CategoryId, to.Id).SetProperty(x => x.SubcategoryId, to.SubcategoryId), ct)
    };

    private static async Task<E.Category> FindAsync(AppDbContext db, Guid propertyId, CategoryCatalog catalog, Guid id, CancellationToken ct) =>
        await db.Categories.Include(c => c.Subcategories)
            .FirstOrDefaultAsync(c => c.Id == id && c.PropertyId == propertyId && c.Catalog == catalog, ct)
        ?? throw new InvalidOperationException("Esa categoría ya no existe.");

    private Guid RequireProperty() =>
        tenant.PropertyId ?? throw new InvalidOperationException("Entra con un usuario del negocio para cambiar sus categorías.");

    private async Task SaveOrExplainAsync(AppDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is DbUpdateException or InvalidOperationException)
        {
            log.LogWarning(ex, "No se pudo guardar el cambio de categorías.");
            throw new InvalidOperationException(RetryMessage);
        }
    }

    private void Audit(AppDbContext db, Guid propertyId, CategoryCatalog catalog, string action)
    {
        if (principal.Current is not { } user || SessionUser.ReadId(user) is not { } id)
            return;

        db.AuditEntries.Add(new E.AuditEntry
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            ActorUserId = id,
            ActorName = SessionUser.ReadFullName(user) ?? "Usuario",
            ActorRole = user.FindFirstValue(ClaimTypes.Role) ?? "",
            Module = CategoryCatalogs.For(catalog).EditModule,
            Action = $"{action} de {CategoryCatalogs.For(catalog).Plural}",
            AtUtc = DateTime.UtcNow
        });
    }
}
