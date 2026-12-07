using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace AuraStay.Web.Common.Persistence.Interceptors;

/// <summary>
/// Rota el sello de seguridad cuando cambia algo que debe cerrar las sesiones
/// abiertas de ese usuario.
/// </summary>
public sealed class SecurityStampInterceptor(ILogger<SecurityStampInterceptor> log)
    : SaveChangesInterceptor
{
    /// <summary>
    /// Cambiar cualquiera de estas cierra las sesiones abiertas.
    /// </summary>
    private static readonly string[] Watched =
    [
        nameof(User.IsActive),
        nameof(User.Role),
        nameof(User.PropertyId),
        nameof(User.PasswordHash),

        nameof(User.AccessRoleId)
    ];

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        Rotate(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Rotate(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    /// <summary>
    /// Rota el sello de los usuarios modificados. Devuelve cuántos.
    /// </summary>
    public int Rotate(DbContext? context)
    {
        if (context is null)
        {
            return 0;
        }

        var rotated = 0;

        foreach (var entry in context.ChangeTracker.Entries<User>())
        {
            if (entry.State != EntityState.Modified)
            {
                continue;
            }

            if (Changed(entry.Property(nameof(User.SecurityStamp))))
            {
                continue;
            }

            if (!Watched.Any(property => Changed(entry.Property(property))))
            {
                continue;
            }

            entry.Entity.SecurityStamp = Guid.NewGuid().ToString("N").ToUpperInvariant();
            rotated++;

            log.LogWarning(
                "Sello de seguridad rotado para el usuario {UserId}: sus sesiones abiertas se cerraran.",
                entry.Entity.Id);
        }

        return rotated;
    }

    /// <summary>
    /// Si el valor de verdad es otro, y no solo si EF lo marcó como modificado.
    /// </summary>
    private static bool Changed(PropertyEntry property) =>
        property.IsModified && !Equals(property.OriginalValue, property.CurrentValue);
}
