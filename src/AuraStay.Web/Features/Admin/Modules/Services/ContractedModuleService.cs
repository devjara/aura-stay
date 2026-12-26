using AuraStay.Web.Common.Modules;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Admin.Modules.Services;

/// <summary>Una propiedad, si tiene contratado el sitio web y si eligió usar el suyo.</summary>
public sealed record ContractedModuleRow(Guid PropertyId, string Name, string Slug, bool IsActive, bool CmsEnabled, bool OwnWebsite);

/// <summary>
/// Activa o desactiva los módulos contratados de cada propiedad. Solo
/// SuperAdmin: es una decisión comercial, no de la propiedad.
/// </summary>
public sealed class ContractedModuleService(
    IDbContextFactory<AppDbContext> factory,
    ITenantContext tenant,
    SessionUser session,
    PropertyModuleCache cache)
{
    public const string NotAllowedMessage = "Solo SuperAdmin puede activar o desactivar módulos contratados.";

    /// <summary>Todas las propiedades, activas primero, con su estado del sitio web.</summary>
    public async Task<IReadOnlyList<ContractedModuleRow>> GetAsync(CancellationToken ct = default)
    {
        RequireSuperAdmin();
        await using var db = await factory.CreateDbContextAsync(ct);

        var offKey = ModulesInUse.KeyFor(ModuleAccess.Cms);

        return await db.Properties.IgnoreQueryFilters().AsNoTracking()
            .OrderByDescending(p => p.IsActive).ThenBy(p => p.Name)
            .Select(p => new ContractedModuleRow(
                p.Id, p.Name, p.Slug, p.IsActive,
                db.PropertyModules.IgnoreQueryFilters()
                    .Any(m => m.PropertyId == p.Id && m.ModuleKey == LicensedModules.Cms && m.IsEnabled),
                db.PropertyModules.IgnoreQueryFilters()
                    .Any(m => m.PropertyId == p.Id && m.ModuleKey == offKey && !m.IsEnabled)))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Activa o desactiva el sitio web de una propiedad y lo deja en su bitácora.
    /// Crea la fila si la propiedad es anterior a la tabla de módulos.
    /// </summary>
    public async Task SetCmsAsync(Guid propertyId, bool enabled, CancellationToken ct = default)
    {
        RequireSuperAdmin();
        await using var db = await factory.CreateDbContextAsync(ct);

        if (!await db.Properties.IgnoreQueryFilters().AnyAsync(p => p.Id == propertyId, ct))
            throw new InvalidOperationException("Esa propiedad ya no existe.");

        var row = await db.PropertyModules.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.PropertyId == propertyId && m.ModuleKey == LicensedModules.Cms, ct);

        if (row is null)
        {
            row = new E.PropertyModule { PropertyId = propertyId, ModuleKey = LicensedModules.Cms };
            db.PropertyModules.Add(row);
        }
        else if (row.IsEnabled == enabled)
        {
            return;
        }

        row.IsEnabled = enabled;
        db.AuditEntries.Add(new E.AuditEntry
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            ActorUserId = session.Id,
            ActorName = string.IsNullOrWhiteSpace(session.FullName) ? "SuperAdmin" : session.FullName!,
            ActorRole = "SuperAdmin",
            Module = ModuleAccess.Cms,
            Action = enabled ? "Activó el sitio web (CMS)" : "Desactivó el sitio web (CMS)",
            AtUtc = DateTime.UtcNow
        });

        await db.SaveChangesAsync(ct);
        cache.Invalidate(propertyId);
    }

    private void RequireSuperAdmin()
    {
        if (!tenant.IsSuperAdmin)
            throw new InvalidOperationException(NotAllowedMessage);
    }
}
