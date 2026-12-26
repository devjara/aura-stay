using System.Collections.Concurrent;
using AuraStay.Web.Common.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Common.Modules;

/// <summary>
/// Los módulos contratados de cada propiedad, guardados unos segundos para no
/// consultar la base en cada comprobación de permisos.
/// </summary>
public sealed class PropertyModuleCache(IServiceScopeFactory scopes, ILogger<PropertyModuleCache> log)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);

    private static readonly IReadOnlySet<string> Nothing = new HashSet<string>();

    private readonly ConcurrentDictionary<Guid, (DateTime At, IReadOnlySet<string> Enabled, IReadOnlySet<string> Off)> _entries = new();

    /// <summary>
    /// Si la sesión puede usar un módulo contratado. SuperAdmin siempre: es
    /// quien prepara el contenido y activa el módulo.
    /// </summary>
    public async Task<bool> IsAvailableAsync(TenantScope scope, string moduleKey, CancellationToken ct = default)
    {
        if (scope.IsSuperAdmin)
            return true;

        if (scope.PropertyId is not { } propertyId)
            return false;

        return (await EnabledAsync(propertyId, ct)).Contains(moduleKey);
    }

    /// <summary>Las claves activas de la propiedad. Si la base no responde, ninguna.</summary>
    public async Task<IReadOnlySet<string>> EnabledAsync(Guid propertyId, CancellationToken ct = default) =>
        (await ReadAsync(propertyId, ct)).Enabled;

    /// <summary>Los módulos que el negocio marcó como «No se usa». Si la base no responde, ninguno.</summary>
    public async Task<IReadOnlySet<string>> OffAsync(Guid propertyId, CancellationToken ct = default) =>
        (await ReadAsync(propertyId, ct)).Off;

    private async Task<(IReadOnlySet<string> Enabled, IReadOnlySet<string> Off)> ReadAsync(Guid propertyId, CancellationToken ct)
    {
        if (_entries.TryGetValue(propertyId, out var entry) && DateTime.UtcNow - entry.At < Lifetime)
            return (entry.Enabled, entry.Off);

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var enabled = await LoadAsync(db, propertyId, ct);
            var off = await LoadOffAsync(db, propertyId, ct);

            _entries[propertyId] = (DateTime.UtcNow, enabled, off);
            return (enabled, off);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "No se pudieron leer los módulos contratados de la propiedad {PropertyId}: se ocultan hasta poder leerlos.", propertyId);
            return (Nothing, Nothing);
        }
    }

    /// <summary>La consulta, aparte para poder probarla contra SQL Server.</summary>
    public static async Task<IReadOnlySet<string>> LoadAsync(AppDbContext db, Guid propertyId, CancellationToken ct = default)
    {
        var keys = await db.PropertyModules.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.PropertyId == propertyId && m.IsEnabled)
            .Select(m => m.ModuleKey)
            .ToListAsync(ct);

        return keys.ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Lo que el negocio apagó, leído de la base sin pasar por la caché.</summary>
    public static async Task<IReadOnlySet<string>> LoadOffAsync(AppDbContext db, Guid propertyId, CancellationToken ct = default)
    {
        var rows = await db.PropertyModules.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.PropertyId == propertyId && !m.IsEnabled)
            .Select(m => m.ModuleKey)
            .ToListAsync(ct);

        return ModulesInUse.Off(rows.Select(key => (key, false)));
    }

    /// <summary>Olvida lo guardado de la propiedad: la próxima comprobación vuelve a leer.</summary>
    public void Invalidate(Guid propertyId) => _entries.TryRemove(propertyId, out _);
}
