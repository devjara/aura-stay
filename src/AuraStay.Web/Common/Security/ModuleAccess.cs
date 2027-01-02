using System.Collections.Concurrent;
using System.Security.Claims;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Modules;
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
public static class ModuleAccess
{
    public const string Bookings = "bookings";
    public const string Pricing = "pricing";
    public const string Properties = "properties";
    public const string Units = "units";
    public const string Cleaning = "cleaning";
    public const string Supplies = "supplies";
    public const string Payments = "payments";
    /// <summary>Cargar, cambiar y quitar el sello con que firma el negocio. Ver quién lo cargó es de Propiedad.</summary>
    public const string Seal = "seal";

    public const string Ical = "ical";
    public const string Reports = "reports";
    public const string Cms = "cms";
    public const string Events = "events";
    public const string Restaurant = "restaurant";
    /// <summary>Recibir las comandas y marcar lo que está listo. Tomarlas y servirlas es de Restaurante.</summary>
    public const string Kitchen = "kitchen";

    public const string Luggage = "luggage";
    public const string LostProperty = "lost-property";
    public const string Notifications = "notifications";
    public const string Devices = "devices";
    public const string Users = "users";
    public const string Appearance = "appearance";

    /// <summary>La pantalla de categorías. No está en la matriz: se abre con cualquiera de sus catálogos.</summary>
    public const string Categories = "categories";

    public static readonly IReadOnlyList<string> Keys =
        [Bookings, Pricing, Properties, Units, Cleaning, Supplies, Payments, Seal, Ical, Reports, Cms, Events, Restaurant, Kitchen, Luggage, LostProperty, Notifications, Devices, Users, Appearance];

    public const string Prefix = "module:";

    public const string ViewBookings = Prefix + Bookings + ":view";
    public const string ViewPricing = Prefix + Pricing + ":view";
    public const string ViewProperties = Prefix + Properties + ":view";
    public const string ViewUnits = Prefix + Units + ":view";
    public const string ViewCleaning = Prefix + Cleaning + ":view";
    public const string ViewSupplies = Prefix + Supplies + ":view";
    public const string ViewPayments = Prefix + Payments + ":view";
    public const string ViewIcal = Prefix + Ical + ":view";
    public const string ViewReports = Prefix + Reports + ":view";
    public const string ViewEvents = Prefix + Events + ":view";
    public const string ViewRestaurant = Prefix + Restaurant + ":view";
    public const string ViewLuggage = Prefix + Luggage + ":view";
    public const string ViewLostProperty = Prefix + LostProperty + ":view";
    public const string ViewNotifications = Prefix + Notifications + ":view";
    public const string ViewDevices = Prefix + Devices + ":view";
    public const string ViewUsers = Prefix + Users + ":view";
    public const string ViewAppearance = Prefix + Appearance + ":view";

    public const string ViewCategories = Prefix + Categories + ":view";

    private static readonly string[] CategoryModules = [Units, Restaurant, Bookings, Supplies, LostProperty];

    /// <summary>Los módulos de la matriz que abren esa pantalla: basta con uno.</summary>
    public static IReadOnlyList<string> Openers(string module) =>
        module == Categories ? CategoryModules : [module];

    public static string Policy(string module, AccessLevel level) =>
        $"{Prefix}{module}:{level.ToString().ToLowerInvariant()}";

    public static bool TryParse(string policy, out string module, out AccessLevel level)
    {
        module = "";
        level = AccessLevel.View;

        if (!policy.StartsWith(Prefix, StringComparison.Ordinal))
            return false;

        var parts = policy[Prefix.Length..].Split(':');
        if (parts.Length != 2 || !(Keys.Contains(parts[0]) || parts[0] == Categories) || !Enum.TryParse(parts[1], ignoreCase: true, out level) || !Enum.IsDefined(level))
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

/// <summary>Una excepción vigente o vencida, como la lee la caché.</summary>
public sealed record AccessException(string Module, bool View, bool Edit, bool Critical, DateTime? ExpiresAtUtc);

/// <summary>
/// Las excepciones por persona sobre la matriz de su perfil.
/// </summary>
public static class AccessExceptions
{
    /// <summary>
    /// Lo del perfil con cada excepción vigente encima. Una vencida no cuenta; una sin «ver» quita el módulo.
    /// </summary>
    public static IReadOnlyDictionary<string, (bool View, bool Edit, bool Critical)> Apply(
        IReadOnlyDictionary<string, (bool View, bool Edit, bool Critical)> profile,
        IEnumerable<AccessException> exceptions, DateTime nowUtc)
    {
        var result = new Dictionary<string, (bool View, bool Edit, bool Critical)>(profile);

        foreach (var exception in exceptions)
        {
            if (exception.ExpiresAtUtc is { } end && end <= nowUtc)
                continue;

            if (exception.View)
                result[exception.Module] = (true, exception.Edit, exception.Critical);
            else
                result.Remove(exception.Module);
        }

        return result;
    }
}

/// <summary>Pide un nivel sobre un módulo.</summary>
public sealed record ModuleRequirement(string Module, AccessLevel Level) : IAuthorizationRequirement;

/// <summary>
/// Construye las políticas <c>module:*</c> a partir de su nombre.
/// </summary>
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

/// <summary>
/// Concede una política <c>module:*</c> si la persona tiene el permiso y, en
/// los módulos que se contratan, si además su propiedad lo tiene activo. Un
/// módulo que el negocio marcó como «No se usa» no se abre para nadie.
/// </summary>
public sealed class ModuleAccessHandler(AccessGrantCache cache, PropertyModuleCache modules) : AuthorizationHandler<ModuleRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ModuleRequirement requirement)
    {
        var grants = await cache.ForAsync(context.User);

        foreach (var module in ModuleAccess.Openers(requirement.Module))
        {
            if (!grants.Allows(module, requirement.Level) || !await IsUsableAsync(context.User, module))
                continue;

            context.Succeed(requirement);
            return;
        }
    }

    private async Task<bool> IsUsableAsync(ClaimsPrincipal user, string module)
    {
        var scope = SessionTenantContext.ReadScope(user);

        if (LicensedModules.For(module) is { } licensed && !await modules.IsAvailableAsync(scope, licensed))
            return false;

        return !ModulesInUse.Optional.Contains(module)
            || scope is not { IsSuperAdmin: false, PropertyId: { } propertyId }
            || !(await modules.OffAsync(propertyId)).Contains(module);
    }
}

/// <summary>
/// Los permisos de cada usuario, leídos de la base y guardados unos segundos.
/// </summary>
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

    /// <summary>Los permisos de otra persona por su id, como quien autoriza un reembolso. El administrador lo puede todo.</summary>
    public async Task<UserGrants> ForUserAsync(Guid userId)
    {
        if (_entries.TryGetValue(userId, out var entry) && DateTime.UtcNow - entry.At < Lifetime)
            return entry.Grants;

        var grants = await LoadAsync(userId);
        _entries[userId] = (DateTime.UtcNow, grants);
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
                u.Role,
                IsSystem = u.AccessRole != null && u.AccessRole.IsSystem,
                Grants = u.AccessRole == null
                    ? null
                    : u.AccessRole.Grants.Select(g => new { g.Module, g.CanView, g.CanEdit, g.CanCritical }).ToList()
            })
            .FirstOrDefaultAsync();

        if (row is null || !row.IsActive)
            return UserGrants.None;

        if (row.Role is UserRole.SuperAdmin or UserRole.Admin)
            return UserGrants.Everything;

        if (row.IsSystem)
            return UserGrants.Everything;

        var exceptions = await db.UserAccessExceptions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .Select(x => new AccessException(x.Module, x.CanView, x.CanEdit, x.CanCritical, x.ExpiresAtUtc))
            .ToListAsync();

        if (row.Grants is null && exceptions.Count == 0)
        {
            log.LogInformation("El usuario {UserId} no tiene perfil de acceso: no ve ningún módulo.", userId);
            return UserGrants.None;
        }

        var profile = (row.Grants ?? []).ToDictionary(g => g.Module, g => (g.CanView, g.CanEdit, g.CanCritical));
        return new UserGrants(false, AccessExceptions.Apply(profile, exceptions, DateTime.UtcNow));
    }
}
