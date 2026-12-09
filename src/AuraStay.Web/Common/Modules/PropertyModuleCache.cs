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

    private readonly ConcurrentDictionary<Guid, (DateTime At, IReadOnlySet<string> Enabled)> _entries = new();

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
    public async Task<IReadOnlySet<string>> EnabledAsync(Guid propertyId, CancellationToken ct = default)
    {
        if (_entries.TryGetValue(propertyId, out var entry) && DateTime.UtcNow - entry.At < Lifetime)
            return entry.Enabled;

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var enabled = await LoadAsync(db, propertyId, ct);

            _entries[propertyId] = (DateTime.UtcNow, enabled);
            return enabled;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "No se pudieron leer los módulos contratados de la propiedad {PropertyId}: se ocultan hasta poder leerlos.", propertyId);
            return Nothing;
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

    /// <summary>Olvida lo guardado de la propiedad: la próxima comprobación vuelve a leer.</summary>
    public void Invalidate(Guid propertyId) => _entries.TryRemove(propertyId, out _);
}
