using System.Security.Claims;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>
/// El alcance de datos de una sesión.
/// </summary>
public class SessionTenantContextTests
{
    private static readonly Guid Hotel = new("0199c0de-0000-7000-8000-000000000001");
    private static readonly Guid OtherHotel = new("0199c0de-0000-7000-8000-0000000000ff");

    /// <summary>Construye el principal igual que lo hace <c>AuthService</c>.</summary>
    private static ClaimsPrincipal CreatePrincipal(UserRole role, params string[] propertyClaims)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new(ClaimTypes.Name, "Gerencia"),
            new(ClaimTypes.Email, "gerencia@aura-cabanas.test"),
            new(ClaimTypes.Role, role.ToString())
        };

        claims.AddRange(propertyClaims.Select(v => new Claim(AuthClaims.PropertyId, v)));

        return new ClaimsPrincipal(
            new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    [Fact]
    public void An_Admin_with_a_property_sees_that_property()
    {
        var scope = SessionTenantContext.ReadScope(CreatePrincipal(UserRole.Admin, Hotel.ToString()));

        Assert.Equal(Hotel, scope.PropertyId);
        Assert.False(scope.IsSuperAdmin);
    }

    [Fact]
    public void A_Staff_user_is_bound_to_their_property_too()
    {
        var scope = SessionTenantContext.ReadScope(CreatePrincipal(UserRole.Staff, OtherHotel.ToString()));

        Assert.Equal(OtherHotel, scope.PropertyId);
        Assert.False(scope.IsSuperAdmin);
    }

    [Fact]
    public void The_SuperAdmin_sees_everything_and_has_no_property()
    {
        var scope = SessionTenantContext.ReadScope(CreatePrincipal(UserRole.SuperAdmin));

        Assert.True(scope.IsSuperAdmin);
        Assert.Null(scope.PropertyId);
    }

    /// <summary>
    /// El rol manda sobre la claim: si por lo que sea llegan las dos cosas, el
    /// SuperAdmin sigue viéndolo todo y no queda encerrado en un hotel.
    /// </summary>
    [Fact]
    public void The_SuperAdmin_role_beats_the_property_claim()
    {
        var scope = SessionTenantContext.ReadScope(
            CreatePrincipal(UserRole.SuperAdmin, Hotel.ToString()));

        Assert.True(scope.IsSuperAdmin);
    }

    [Fact]
    public void With_no_principal_it_sees_nothing()
    {
        Assert.Equal(TenantScope.None, SessionTenantContext.ReadScope(null));
    }

    [Fact]
    public void Unauthenticated_it_sees_nothing()
    {
        var anonymous = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(AuthClaims.PropertyId, Hotel.ToString())]));

        Assert.False(anonymous.Identity!.IsAuthenticated);
        Assert.Equal(TenantScope.None, SessionTenantContext.ReadScope(anonymous));
    }

    /// <summary>
    /// El caso que motiva omitir la claim en vez de mandarla vacía: un Admin
    /// sin propiedad no es un SuperAdmin, es una sesión mal construida.
    /// </summary>
    [Fact]
    public void An_Admin_without_a_property_claim_does_NOT_become_SuperAdmin()
    {
        var scope = SessionTenantContext.ReadScope(CreatePrincipal(UserRole.Admin));

        Assert.Equal(TenantScope.None, scope);
        Assert.False(scope.IsSuperAdmin);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no-soy-un-guid")]
    [InlineData("0199c0de-0000-7000-8000-00000000000")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("' OR 1=1 --")]
    public void A_property_claim_that_is_not_a_Guid_sees_nothing(string value)
    {
        Assert.Equal(
            TenantScope.None,
            SessionTenantContext.ReadScope(CreatePrincipal(UserRole.Admin, value)));
    }

    /// <summary>
    /// Dos propiedades en la misma sesión no es un caso de uso: no se elige
    /// una, ni la primera ni la última.
    /// </summary>
    [Fact]
    public void Two_property_claims_see_nothing()
    {
        var scope = SessionTenantContext.ReadScope(
            CreatePrincipal(UserRole.Admin, Hotel.ToString(), OtherHotel.ToString()));

        Assert.Equal(TenantScope.None, scope);
    }

    [Fact]
    public void The_same_property_repeated_is_not_valid_either()
    {
        var scope = SessionTenantContext.ReadScope(
            CreatePrincipal(UserRole.Admin, Hotel.ToString(), Hotel.ToString()));

        Assert.Equal(TenantScope.None, scope);
    }

    [Fact]
    public void On_an_HTTP_request_the_scope_comes_from_the_HttpContext()
    {
        var tenant = CreateTenantContext(
            http: new DefaultHttpContext { User = CreatePrincipal(UserRole.Admin, Hotel.ToString()) });

        Assert.Equal(Hotel, tenant.PropertyId);
        Assert.False(tenant.IsSuperAdmin);
    }

    /// <summary>
    /// Dentro de un circuito no hay <c>HttpContext</c>, y el principal lo
    /// tiene el <c>AuthenticationStateProvider</c>.
    /// </summary>
    [Fact]
    public void On_a_circuit_the_scope_comes_from_the_authentication_state()
    {
        var tenant = CreateTenantContext(
            http: null,
            stateProvider: new FixedAuthenticationStateProvider(CreatePrincipal(UserRole.Admin, Hotel.ToString())));

        Assert.Equal(Hotel, tenant.PropertyId);
    }

    /// <summary>
    /// Si el estado del circuito todavía no está disponible, no se bloquea el
    /// hilo esperándolo: se resuelve sin alcance. La pantalla sale vacía, que
    /// es preferible a colgar el circuito o a enseñar otro hotel.
    /// </summary>
    [Fact]
    public void An_incomplete_authentication_state_sees_nothing()
    {
        var pendingState = new TaskCompletionSource<AuthenticationState>();

        var tenant = CreateTenantContext(http: null, stateProvider: new PendingAuthenticationStateProvider(pendingState.Task));

        Assert.Null(tenant.PropertyId);
        Assert.False(tenant.IsSuperAdmin);
    }

    [Fact]
    public void With_no_HttpContext_and_no_state_provider_it_sees_nothing()
    {
        var tenant = CreateTenantContext(http: null, stateProvider: null);

        Assert.Null(tenant.PropertyId);
        Assert.False(tenant.IsSuperAdmin);
    }

    /// <summary>
    /// El alcance se fija una sola vez por ámbito: cambiar el principal por
    /// debajo no reabre la sesión a otra propiedad a media pantalla.
    /// </summary>
    [Fact]
    public void The_scope_is_resolved_only_once()
    {
        var context = new DefaultHttpContext { User = CreatePrincipal(UserRole.Admin, Hotel.ToString()) };
        var tenant = CreateTenantContext(http: context);

        Assert.Equal(Hotel, tenant.PropertyId);

        context.User = CreatePrincipal(UserRole.Admin, OtherHotel.ToString());

        Assert.Equal(Hotel, tenant.PropertyId);
    }

    [Fact]
    public void The_console_context_sees_everything()
    {
        var consoleContext = new SystemTenantContext();

        Assert.True(consoleContext.IsSuperAdmin);
        Assert.Null(consoleContext.PropertyId);
    }

    /// <summary>
    /// La sesión llega hasta el SQL.
    /// </summary>
    [Fact]
    public void The_generated_SQL_filters_by_the_session_property()
    {
        using var db = CreateDbContext(new FixedTenantContext(Hotel, false));

        var sql = db.Bookings.ToQueryString();

        Assert.Contains("[PropertyId]", Where(sql), StringComparison.Ordinal);
        Assert.Contains(Hotel.ToString(), sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(OtherHotel.ToString(), sql, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Sin alcance no sale ninguna fila.
    /// </summary>
    [Fact]
    public void With_no_scope_the_SQL_cannot_return_rows()
    {
        using var db = CreateDbContext(new FixedTenantContext(null, false));

        var sql = db.Bookings.ToQueryString();
        var where = Where(sql);

        Assert.DoesNotContain(Hotel.ToString(), sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("[PropertyId]", where, StringComparison.Ordinal);

        Assert.Contains("IsSuperAdmin", where, StringComparison.Ordinal);
        Assert.Contains("= CAST(0 AS bit)", sql, StringComparison.Ordinal);
    }

    /// <summary>Recorta el SQL a partir de su WHERE.</summary>
    private static string Where(string sql)
    {
        var at = sql.IndexOf("WHERE", StringComparison.Ordinal);

        Assert.True(at >= 0, $"El SQL no trae WHERE, asi que no hay filtro global:\n{sql}");

        return sql[at..];
    }

    private static SessionTenantContext CreateTenantContext(
        HttpContext? http,
        AuthenticationStateProvider? stateProvider = null) =>
        new(CreatePrincipalAccessor(http, stateProvider));

    /// <summary>
    /// El accesor con los dos orígenes del principal.
    /// </summary>
    private static PrincipalAccessor CreatePrincipalAccessor(
        HttpContext? http,
        AuthenticationStateProvider? stateProvider = null)
    {
        var services = new ServiceCollection();

        if (stateProvider is not null)
        {
            services.AddSingleton(stateProvider);
        }

        return new PrincipalAccessor(
            new HttpContextAccessor { HttpContext = http },
            services.BuildServiceProvider(),
            NullLogger<PrincipalAccessor>.Instance);
    }

    private static AppDbContext CreateDbContext(ITenantContext tenant)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=no-se-usa;Database=no-se-usa;Trusted_Connection=True")
            .Options;

        return new AppDbContext(options, tenant);
    }

    private sealed class FixedTenantContext(Guid? propertyId, bool isSuperAdmin) : ITenantContext
    {
        public Guid? PropertyId => propertyId;

        public bool IsSuperAdmin => isSuperAdmin;
    }

    private sealed class FixedAuthenticationStateProvider(ClaimsPrincipal user) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
            Task.FromResult(new AuthenticationState(user));
    }

    private sealed class PendingAuthenticationStateProvider(Task<AuthenticationState> pendingState)
        : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => pendingState;
    }
}
