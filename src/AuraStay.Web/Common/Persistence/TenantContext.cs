using System.Security.Claims;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Security;

namespace AuraStay.Web.Common.Persistence;

/// <summary>
/// Alcance de datos de una sesión: qué propiedad ve y si lo ve todo.
/// </summary>
public readonly record struct TenantScope(Guid? PropertyId, bool IsSuperAdmin)
{
    /// <summary>
    /// Sin alcance: no se ve nada.
    /// </summary>
    public static readonly TenantScope None = new(null, false);

    /// <summary>Todas las propiedades: los filtros globales no aplican.</summary>
    public static readonly TenantScope AllProperties = new(null, true);
}

/// <summary>
/// <see cref="ITenantContext"/> real: el alcance sale de la sesión.
/// </summary>
public sealed class SessionTenantContext : ITenantContext
{
    private readonly PrincipalAccessor _principal;

    private bool _resolved;
    private TenantScope _scope = TenantScope.None;

    public SessionTenantContext(PrincipalAccessor principal) => _principal = principal;

    public Guid? PropertyId => Scope.PropertyId;

    public bool IsSuperAdmin => Scope.IsSuperAdmin;

    private TenantScope Scope
    {
        get
        {
            if (_resolved)
            {
                return _scope;
            }

            _resolved = true;
            _scope = ReadScope(_principal.Current);

            return _scope;
        }
    }

    /// <summary>
    /// Traduce un principal al alcance de datos que le corresponde.
    /// </summary>
    public static TenantScope ReadScope(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return TenantScope.None;
        }

        if (user.FindAll(ClaimTypes.Role).Any(c => c.Value == nameof(UserRole.SuperAdmin)))
        {
            return TenantScope.AllProperties;
        }

        var claims = user.FindAll(AuthClaims.PropertyId).ToArray();

        if (claims.Length != 1)
        {
            return TenantScope.None;
        }

        return Guid.TryParse(claims[0].Value, out var propertyId) && propertyId != Guid.Empty
            ? new TenantScope(propertyId, false)
            : TenantScope.None;
    }
}

/// <summary>
/// <see cref="ITenantContext"/> de las herramientas de consola.
/// </summary>
public sealed class SystemTenantContext : ITenantContext
{
    public Guid? PropertyId => null;

    public bool IsSuperAdmin => true;
}
