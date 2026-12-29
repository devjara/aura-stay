using AuraStay.Web.Common.Modules;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Cleaning.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Hospitality.Cleaning.Services;

/// <summary>Lo que otras pantallas leen y escriben de las limpiezas. Trabaja sobre el contexto de quien llama.</summary>
public static class CleaningRecords
{
    private static readonly string OffKey = ModulesInUse.KeyFor(ModuleAccess.Cleaning);

    /// <summary>Si el negocio lleva la limpieza en el sistema. Se apaga en la matriz de permisos.</summary>
    public static async Task<bool> InUseAsync(AppDbContext db, Guid propertyId, CancellationToken ct) =>
        !await db.PropertyModules.IgnoreQueryFilters().AnyAsync(m => m.PropertyId == propertyId && m.ModuleKey == OffKey && !m.IsEnabled, ct);

    /// <summary>La última limpieza de cada unidad; la abierta va antes que cualquier otra.</summary>
    public static async Task<IReadOnlyDictionary<Guid, CleaningRecord>> LatestAsync(AppDbContext db, Guid propertyId, CancellationToken ct)
    {
        var rows = await db.UnitCleanings.AsNoTracking()
            .Where(c => c.PropertyId == propertyId)
            .GroupBy(c => c.UnitId)
            .Select(g => g.OrderBy(c => c.ReadyAtUtc == null ? 0 : 1).ThenByDescending(c => c.ReadyAtUtc).First())
            .ToListAsync(ct);

        var people = rows.Select(c => c.ReadyByUserId ?? c.StartedByUserId).OfType<Guid>().Distinct().ToArray();
        var names = await db.Users.AsNoTracking().Where(u => people.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        return rows.ToDictionary(c => c.UnitId, c => new CleaningRecord(c.UnitId, c.DirtyAtUtc, c.BookingId is not null, c.StartedAtUtc, c.ReadyAtUtc,
            (c.ReadyByUserId ?? c.StartedByUserId) is { } id ? names.GetValueOrDefault(id) : null));
    }

    /// <summary>
    /// Deja la unidad «Por limpiar» al registrar la salida. Si ya había una limpieza abierta, vuelve a empezar.
    /// </summary>
    public static async Task RequestAsync(AppDbContext db, Guid propertyId, Guid unitId, Guid bookingId, DateTime now, CancellationToken ct)
    {
        if (!await InUseAsync(db, propertyId, ct)) return;

        var open = await db.UnitCleanings.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.UnitId == unitId && c.ReadyAtUtc == null, ct);

        if (open is null)
        {
            open = new E.UnitCleaning { Id = Guid.CreateVersion7(), PropertyId = propertyId, UnitId = unitId };
            db.UnitCleanings.Add(open);
        }

        open.BookingId = bookingId;
        open.DirtyAtUtc = now;
        open.StartedAtUtc = null;
        open.StartedByUserId = null;
        await db.SaveChangesAsync(ct);
    }
}
