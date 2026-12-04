using System.Security.Claims;
using AuraStay.Web.Common.Persistence;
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
    CareCategory Category,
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
    /// <summary>Las categorías que admite: los alimentos son de la carta del restaurante.</summary>
    public static readonly IReadOnlyList<CareCategory> Categories =
        [CareCategory.Spa, CareCategory.Assistance, CareCategory.Maintenance];

    public static string KeyFor(Guid id) => $"service:{id}";

    /// <summary>El primer motivo por el que un servicio no se puede guardar, o <c>null</c>.</summary>
    public static string? Validate(ServiceItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Name))
            return "El servicio necesita un nombre.";

        if (item.Name.Trim().Length > 120)
            return "El nombre admite 120 caracteres como máximo.";

        if (!Categories.Contains(item.Category))
            return "Los alimentos se ofrecen desde la carta del restaurante, no desde aquí.";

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
            .OrderBy(i => i.Category)
            .ThenBy(i => i.SortOrder)
            .ThenBy(i => i.Name)
            .Select(i => new CareCatalogItem(i.CatalogKey, i.Name, i.Price, i.Category, i.Area,
                i.Area));

    internal static ServiceItem ToModel(E.ServiceCatalogItem row) => new(
        row.Id, row.Name, row.Description, ServiceOrderMapping.ToView(row.Category), row.Area, row.Price,
        row.IsActive, row.SortOrder);
}

/// <summary>
/// El catálogo propio de servicios contra SQL Server (<c>ops.ServiceCatalogItems</c>).
/// </summary>
/// <remarks>
/// <para>
/// Spa, asistencia y mantenimiento: lo que el huésped pide desde el portal o
/// recepción levanta por teléfono. Los alimentos siguen saliendo de la carta.
/// </para>
/// <para>
/// <b>Permisos en el servidor.</b> Verlo pide <c>Reservaciones · ver</c>, el
/// mismo de Atención al huésped. Cambiarlo pide <c>Tarifas · editar</c>,
/// porque son precios y los fija quien fija los de los extras.
/// </para>
/// <para>
/// Cambiar un precio no toca pedidos ya hechos: cada línea guarda copia del
/// nombre y del precio del momento.
/// </para>
/// </remarks>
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
        var rows = await db.ServiceCatalogItems.AsNoTracking().ToListAsync();

        return [.. rows.Select(ServiceCatalogRules.ToModel).OrderBy(i => i.Category).ThenBy(i => i.SortOrder).ThenBy(i => i.Name)];
    }

    /// <summary>Si quien mira puede cambiar el catálogo: la pantalla esconde los botones si no.</summary>
    public async Task<bool> CanEditAsync() =>
        principal.Current is { } user && (await grants.ForAsync(user)).Allows(ModuleAccess.Pricing, AccessLevel.Edit);

    /// <summary>
    /// Los servicios activos de una propiedad concreta, sin pedir permisos.
    /// </summary>
    /// <remarks>
    /// Lo usa el portal del huésped, que no tiene sesión del personal: la
    /// propiedad es explícita y la consulta ignora el filtro global.
    /// <b>Solo lectura</b>, y solo lo activo.
    /// </remarks>
    public static async Task<IReadOnlyList<ServiceItem>> ActiveForAsync(IDbContextFactory<AppDbContext> factory, Guid propertyId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var rows = await db.ServiceCatalogItems.IgnoreQueryFilters().AsNoTracking()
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

        var row = await db.ServiceCatalogItems.FirstOrDefaultAsync(i => i.Id == item.Id);
        var created = row is null;

        if (row is null)
        {
            var nextOrder = await db.ServiceCatalogItems
                .Where(i => i.Category == ServiceOrderMapping.ToDomain(item.Category))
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
        row.Category = ServiceOrderMapping.ToDomain(item.Category);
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

    // ───────────────────────── apoyo ─────────────────────────

    private static async Task<string?> SaveChangesAsync(AppDbContext db, string? duplicateMessage)
    {
        try
        {
            await db.SaveChangesAsync();
            return null;
        }
        catch (DbUpdateException) when (duplicateMessage is not null)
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
