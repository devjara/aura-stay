using System.Security.Claims;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Ui.Empty;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Ui.Categories;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Services.GuestCare.Models;
using AuraStay.Web.Features.Services.GuestCare.Services;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Services.Catalog.Services;

/// <summary>Un servicio del catálogo, como lo ven la pantalla y Atención al huésped.</summary>
public sealed record ServiceItem(
    Guid Id,
    string Name,
    string? Description,
    CategoryTag Category,
    string Area,
    decimal Price,
    bool IsActive,
    int SortOrder)
{
    /// <summary>La clave con que lo guarda cada línea de pedido.</summary>
    public string CatalogKey => ServiceCatalogRules.KeyFor(Id);
}

/// <summary>
/// Las reglas del catálogo de servicios que no dependen de la base.
/// </summary>
public static class ServiceCatalogRules
{
    public static string KeyFor(Guid id) => $"service:{id}";

    /// <summary>El primer motivo por el que un servicio no se puede guardar, o <c>null</c>.</summary>
    public static string? Validate(ServiceItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Name))
            return "El servicio necesita un nombre.";

        if (item.Name.Trim().Length > 120)
            return "El nombre admite 120 caracteres como máximo.";

        if (item.Category.Id == Guid.Empty)
            return "Elige una categoría.";

        if (string.IsNullOrWhiteSpace(item.Area))
            return "Indica qué área lo atiende.";

        if (item.Price < 0m)
            return "El precio no puede ser negativo.";

        if (item.Description is { Length: > 300 })
            return "La descripción admite 300 caracteres como máximo.";

        return null;
    }

    /// <summary>Los servicios activos como renglones del catálogo de pedidos.</summary>
    public static IEnumerable<CareCatalogItem> ToCatalog(IEnumerable<ServiceItem> items) =>
        items
            .Where(i => i.IsActive)
            .OrderByCategory(i => i.Category)
            .ThenBy(i => i.SortOrder)
            .ThenBy(i => i.Name)
            .Select(i => new CareCatalogItem(i.CatalogKey, i.Name, i.Price, i.Category, i.Area,
                i.Area));

    internal static ServiceItem ToModel(E.ServiceCatalogItem row) => new(
        row.Id, row.Name, row.Description, CategoryLookup.Tag(row.Category, row.Subcategory), row.Area, row.Price,
        row.IsActive, row.SortOrder);
}

/// <summary>
/// El catálogo propio de servicios contra SQL Server (<c>ops.ServiceCatalogItems</c>).
/// </summary>
public sealed class ServiceCatalogService(
    IDbContextFactory<AppDbContext> factory,
    ITenantContext tenant,
    SessionUser session,
    PrincipalAccessor principal,
    AccessGrantCache grants)
{
    public const string NoEditMessage = "Tu perfil permite ver el catálogo, pero no cambiarlo: pide «Tarifas · editar».";

    private const string AuditModule = "services";

    /// <summary>Todo el catálogo, activos y apagados, en orden de categoría.</summary>
    public async Task<IReadOnlyList<ServiceItem>> ListAsync()
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Bookings, AccessLevel.View))
            throw new InvalidOperationException("Tu perfil no permite ver el catálogo de servicios.");

        await using var db = await factory.CreateDbContextAsync();
        var rows = await db.ServiceCatalogItems.AsNoTracking()
            .Include(i => i.Category).Include(i => i.Subcategory)
            .ToListAsync();

        return [.. rows.Select(ServiceCatalogRules.ToModel).OrderByCategory(i => i.Category).ThenBy(i => i.SortOrder).ThenBy(i => i.Name)];
    }

    /// <summary>Las categorías de servicios, en el orden que eligió el negocio.</summary>
    public async Task<IReadOnlyList<CategoryOption>> CategoriesAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await CategoryLookup.OptionsAsync(db, CategoryCatalog.Services, tenant.PropertyId);
    }

    /// <summary>Si quien mira puede cambiar el catálogo: la pantalla esconde los botones si no.</summary>
    public async Task<bool> CanEditAsync() =>
        principal.Current is { } user && (await grants.ForAsync(user)).Allows(ModuleAccess.Pricing, AccessLevel.Edit);

    /// <summary>
    /// Los servicios activos de una propiedad concreta, sin pedir permisos.
    /// </summary>
    public static async Task<IReadOnlyList<ServiceItem>> ActiveForAsync(IDbContextFactory<AppDbContext> factory, Guid propertyId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var rows = await db.ServiceCatalogItems.IgnoreQueryFilters().AsNoTracking()
            .Include(i => i.Category).Include(i => i.Subcategory)
            .Where(i => i.PropertyId == propertyId && i.IsActive)
            .ToListAsync();

        return [.. rows.Select(ServiceCatalogRules.ToModel)];
    }

    /// <summary>Da de alta o edita. Devuelve el error, o <c>null</c>.</summary>
    public async Task<string?> SaveAsync(ServiceItem item)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        if (ServiceCatalogRules.Validate(item) is { } invalid)
            return invalid;

        await using var db = await factory.CreateDbContextAsync();

        var name = item.Name.Trim();
        var lowered = name.ToLower();

        if (await db.ServiceCatalogItems.AnyAsync(i => i.Id != item.Id && i.Name.ToLower() == lowered))
            return $"Ya hay un servicio llamado «{name}».";

        try
        {
            await CategoryLookup.ResolveAsync(db, CategoryCatalog.Services, actor.PropertyId, item.Category.Id, item.Category.SubcategoryId);
        }
        catch (InvalidOperationException ex) when (ex.IsExplained())
        {
            return ex.Message;
        }

        var row = await db.ServiceCatalogItems.FirstOrDefaultAsync(i => i.Id == item.Id);
        var created = row is null;

        if (row is null)
        {
            var nextOrder = await db.ServiceCatalogItems
                .Where(i => i.CategoryId == item.Category.Id)
                .MaxAsync(i => (int?)i.SortOrder) ?? 0;

            row = new E.ServiceCatalogItem
            {
                Id = item.Id == Guid.Empty ? Guid.CreateVersion7() : item.Id,
                PropertyId = actor.PropertyId,
                SortOrder = nextOrder + 10,
                CreatedAtUtc = DateTime.UtcNow
            };
            db.ServiceCatalogItems.Add(row);
        }

        var priceChanged = !created && row.Price != item.Price;

        row.Name = name;
        row.Description = string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim();
        row.CategoryId = item.Category.Id;
        row.SubcategoryId = item.Category.SubcategoryId;
        row.Area = item.Area.Trim();
        row.Price = item.Price;
        row.IsActive = item.IsActive;

        Audit(db, actor, created
            ? $"Alta del servicio «{name}» ({item.Price:C2})"
            : priceChanged ? $"Edición del servicio «{name}»: precio a {item.Price:C2}" : $"Edición del servicio «{name}»");

        return await SaveChangesAsync(db, $"Ya hay un servicio llamado «{name}».");
    }

    /// <summary>Lo ofrece o deja de ofrecerlo, sin borrarlo.</summary>
    public async Task<string?> ToggleAsync(Guid id, bool active)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        await using var db = await factory.CreateDbContextAsync();
        var row = await db.ServiceCatalogItems.FirstOrDefaultAsync(i => i.Id == id);

        if (row is null)
            return "Ese servicio ya no está en el catálogo.";

        row.IsActive = active;
        Audit(db, actor, $"{(active ? "Activó" : "Desactivó")} el servicio «{row.Name}»");

        return await SaveChangesAsync(db, null);
    }

    /// <summary>
    /// Lo borra del catálogo. Los pedidos que ya lo tienen no cambian: sus
    /// líneas guardan copia del nombre y del precio.
    /// </summary>
    public async Task<string?> DeleteAsync(Guid id)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        await using var db = await factory.CreateDbContextAsync();
        var row = await db.ServiceCatalogItems.FirstOrDefaultAsync(i => i.Id == id);

        if (row is null)
            return "Ese servicio ya no está en el catálogo.";

        db.ServiceCatalogItems.Remove(row);
        Audit(db, actor, $"Borró el servicio «{row.Name}» del catálogo");

        return await SaveChangesAsync(db, null);
    }

    private static async Task<string?> SaveChangesAsync(AppDbContext db, string? duplicateMessage)
    {
        try
        {
            await db.SaveChangesAsync();
            return null;
        }
        catch (DbUpdateException ex) when (duplicateMessage is not null && SqlConflicts.IsDuplicate(ex))
        {
            return duplicateMessage;
        }
    }

    private static void Audit(AppDbContext db, Actor actor, string action) =>
        db.AuditEntries.Add(new E.AuditEntry
        {
            Id = Guid.CreateVersion7(),
            PropertyId = actor.PropertyId,
            ActorUserId = actor.UserId,
            ActorName = actor.Name,
            ActorRole = actor.Role,
            Module = AuditModule,
            Action = action.Length > 500 ? action[..500] : action,
            AtUtc = DateTime.UtcNow
        });

    private async Task<Actor?> ActorAsync()
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Pricing, AccessLevel.Edit))
            return null;

        if (session.Id is not { } id || tenant.PropertyId is not { } propertyId)
            return null;

        return new Actor(propertyId, id, string.IsNullOrWhiteSpace(session.FullName) ? "Usuario" : session.FullName!,
            user.FindFirstValue(ClaimTypes.Role) ?? "");
    }

    private sealed record Actor(Guid PropertyId, Guid UserId, string Name, string Role);
}
