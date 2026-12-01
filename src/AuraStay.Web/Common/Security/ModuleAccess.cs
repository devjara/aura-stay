using System.Collections.Concurrent;
using System.Security.Claims;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AuraStay.Web.Common.Security;

/// <summary>Qué se pide sobre un módulo.</summary>
public enum AccessLevel
{
    View,
    Edit,
    Critical
}

/// <summary>
/// Los módulos del panel y las políticas de autorización que los protegen.
/// </summary>
/// <remarks>
/// <para>
/// Una política por módulo y nivel, con nombre <c>module:{clave}:{nivel}</c>.
/// No se registran una a una: <see cref="ModulePolicyProvider"/> las construye
/// al vuelo a partir del nombre. Las constantes existen porque un atributo
/// solo acepta constantes: <c>[Authorize(Policy = ModuleAccess.ViewBookings)]</c>.
/// </para>
/// <para>
/// Las claves son las de la matriz de Usuarios y roles y las que se guardan en
/// <c>auth.AccessRoleGrants.Module</c>. Cambiar una deja huérfanas sus filas.
/// </para>
/// </remarks>
public static class ModuleAccess
{
    public const string Bookings = "bookings";
    public const string Pricing = "pricing";
    public const string Units = "units";
    public const string Payments = "payments";
    public const string Ical = "ical";
    public const string Reports = "reports";
    public const string Cms = "cms";
    public const string Events = "events";
    public const string Restaurant = "restaurant";
    public const string Luggage = "luggage";
    public const string Notifications = "notifications";
    public const string Devices = "devices";
    public const string Users = "users";

    public static readonly IReadOnlyList<string> Keys =
        [Bookings, Pricing, Units, Payments, Ical, Reports, Cms, Events, Restaurant, Luggage, Notifications, Devices, Users];

    public const string Prefix = "module:";

    public const string ViewBookings = Prefix + Bookings + ":view";
    public const string ViewPricing = Prefix + Pricing + ":view";
    public const string ViewUnits = Prefix + Units + ":view";
    public const string ViewPayments = Prefix + Payments + ":view";
    public const string ViewIcal = Prefix + Ical + ":view";
    public const string ViewReports = Prefix + Reports + ":view";
    public const string ViewEvents = Prefix + Events + ":view";
    public const string ViewRestaurant = Prefix + Restaurant + ":view";
    public const string ViewLuggage = Prefix + Luggage + ":view";
    public const string ViewNotifications = Prefix + Notifications + ":view";
    public const string ViewDevices = Prefix + Devices + ":view";
    public const string ViewUsers = Prefix + Users + ":view";

    public static string Policy(string module, AccessLevel level) =>
        $"{Prefix}{module}:{level.ToString().ToLowerInvariant()}";

    public static bool TryParse(string policy, out string module, out AccessLevel level)
    {
        module = "";
        level = AccessLevel.View;

        if (!policy.StartsWith(Prefix, StringComparison.Ordinal))
            return false;

        var parts = policy[Prefix.Length..].Split(':');
        if (parts.Length != 2 || !Keys.Contains(parts[0]) || !Enum.TryParse(parts[1], ignoreCase: true, out level) || !Enum.IsDefined(level))
            return false;

        module = parts[0];
        return true;
    }
}

/// <summary>Lo que un usuario puede hacer en cada módulo.</summary>
public sealed record UserGrants(bool All, IReadOnlyDictionary<string, (bool View, bool Edit, bool Critical)> Modules)
{
    public static readonly UserGrants None = new(false, new Dictionary<string, (bool, bool, bool)>());
    public static readonly UserGrants Everything = new(true, new Dictionary<string, (bool, bool, bool)>());

    public bool Allows(string module, AccessLevel level)
    {
        if (All)
            return true;

        if (!Modules.TryGetValue(module, out var grant))
            return false;

        return level switch
        {
            AccessLevel.View => grant.View,
            AccessLevel.Edit => grant.View && grant.Edit,
            _ => grant.View && grant.Critical
        };
    }
}

/// <summary>Pide un nivel sobre un módulo.</summary>
public sealed record ModuleRequirement(string Module, AccessLevel Level) : IAuthorizationRequirement;

/// <summary>
/// Construye las políticas <c>module:*</c> a partir de su nombre.
/// </summary>
/// <remarks>Las demás las sigue resolviendo el proveedor de serie.</remarks>
public sealed class ModulePolicyProvider(IOptions<AuthorizationOptions> options)
    : DefaultAuthorizationPolicyProvider(options)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (ModuleAccess.TryParse(policyName, out var module, out var level))
        {
            return new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new ModuleRequirement(module, level))
                .Build();
        }

        return await base.GetPolicyAsync(policyName);
    }
}

public sealed class ModuleAccessHandler(AccessGrantCache cache) : AuthorizationHandler<ModuleRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ModuleRequirement requirement)
    {
        var grants = await cache.ForAsync(context.User);
        if (grants.Allows(requirement.Module, requirement.Level))
            context.Succeed(requirement);
    }
}

/// <summary>
/// Los permisos de cada usuario, leídos de la base y guardados unos segundos.
/// </summary>
/// <remarks>
/// <para>
/// <b>De la base y no de la cookie.</b> Si los permisos viajaran como claims,
/// quitarle un módulo a un perfil no surtiría efecto hasta que cada persona
/// volviera a iniciar sesión. Aquí surte efecto en <see cref="Lifetime"/>
/// como mucho, y al instante en este servidor, porque la pantalla de Usuarios
/// llama a <see cref="Invalidate"/> al guardar.
/// </para>
/// <para>
/// <b>Un ámbito propio por consulta.</b> En un circuito de Blazor el
/// <c>AppDbContext</c> es uno por pestaña y la pantalla puede estar usándolo:
/// compartirlo daría «A second operation was started». El ámbito nuevo no
/// tiene sesión, así que la consulta salta los filtros globales y busca por el
/// id del usuario, que es más estricto que cualquier filtro.
/// </para>
/// <para>
/// SuperAdmin y Admin lo tienen todo, sin consulta: su rol viaja en la cookie,
/// y cambiarlo rota el sello de seguridad.
/// </para>
/// </remarks>
public sealed class AccessGrantCache(IServiceScopeFactory scopes, ILogger<AccessGrantCache> log)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<Guid, (DateTime At, UserGrants Grants)> _entries = new();

    public async Task<UserGrants> ForAsync(ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated != true)
            return UserGrants.None;

        if (user.IsInRole(nameof(UserRole.SuperAdmin)) || user.IsInRole(nameof(UserRole.Admin)))
            return UserGrants.Everything;

        if (SessionUser.ReadId(user) is not { } id)
            return UserGrants.None;

        if (_entries.TryGetValue(id, out var entry) && DateTime.UtcNow - entry.At < Lifetime)
            return entry.Grants;

        var grants = await LoadAsync(id);
        _entries[id] = (DateTime.UtcNow, grants);
        return grants;
    }

    /// <summary>Olvida todo lo guardado. Se llama al cambiar perfiles, matrices o personas.</summary>
    public void Invalidate() => _entries.Clear();

    private async Task<UserGrants> LoadAsync(Guid userId)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var row = await db.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.IsActive,
                IsSystem = u.AccessRole != null && u.AccessRole.IsSystem,
                Grants = u.AccessRole == null
                    ? null
                    : u.AccessRole.Grants.Select(g => new { g.Module, g.CanView, g.CanEdit, g.CanCritical }).ToList()
            })
            .FirstOrDefaultAsync();

        if (row is null || !row.IsActive)
            return UserGrants.None;

        if (row.IsSystem)
            return UserGrants.Everything;

        if (row.Grants is null)
        {
            log.LogInformation("El usuario {UserId} no tiene perfil de acceso: no ve ningún módulo.", userId);
            return UserGrants.None;
        }

        return new UserGrants(false, row.Grants.ToDictionary(g => g.Module, g => (g.CanView, g.CanEdit, g.CanCritical)));
    }
}
