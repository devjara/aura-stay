using System.Security.Claims;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Security;

namespace AuraStay.Web.Common.Persistence;

/// <summary>
/// Alcance de datos de una sesión: qué propiedad ve y si lo ve todo.
/// </summary>
/// <remarks>
/// Es un <c>readonly record struct</c> y no dos salidas sueltas para que no
/// exista el estado imposible «propiedad concreta <i>y además</i> acceso
/// total»: se construye entero o se usa <see cref="None"/>.
/// </remarks>
public readonly record struct TenantScope(Guid? PropertyId, bool IsSuperAdmin)
{
    /// <summary>
    /// Sin alcance: no se ve nada.
    /// </summary>
    /// <remarks>
    /// Es el valor al que se cae ante cualquier duda. Con
    /// <c>PropertyId = null</c> y sin acceso total, los filtros globales
    /// comparan una columna <c>Guid</c> no anulable contra <c>NULL</c>, que en
    /// SQL no casa con ninguna fila: el fallo deja la pantalla vacía en vez de
    /// enseñar los datos de otro hotel. Esa es la dirección correcta del
    /// fallo.
    /// </remarks>
    public static readonly TenantScope None = new(null, false);

    /// <summary>Todas las propiedades: los filtros globales no aplican.</summary>
    public static readonly TenantScope AllProperties = new(null, true);
}

/// <summary>
/// <see cref="ITenantContext"/> real: el alcance sale de la sesión.
/// </summary>
/// <remarks>
/// <para>
/// Sustituye al relleno de desarrollo que devolvía la propiedad semilla para
/// todo el mundo. Ninguna consulta cambia: los filtros globales ya estaban
/// puestos y solo ha cambiado de dónde sale el valor que consumen.
/// </para>
/// <para>
/// <b>De dónde sale el principal</b> lo resuelve
/// <see cref="PrincipalAccessor"/>: hay dos orígenes —<c>HttpContext</c> en
/// una petición y <c>AuthenticationStateProvider</c> dentro de un circuito— y
/// esa lógica la comparte con <see cref="SessionUser"/>, que la necesita para
/// la bitácora de reservas.
/// </para>
/// <para>
/// <b>El valor se fija una sola vez por ámbito</b> (<i>latch</i>). El ámbito
/// de un circuito dura lo que el circuito, y la sesión no cambia por debajo:
/// cerrar sesión navega con recarga y tira el circuito entero. Fijarlo evita
/// además que dos consultas de la misma pantalla se ejecuten con alcances
/// distintos si el proveedor de estado cambiara a media vida.
/// </para>
/// </remarks>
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

            // Se marca resuelto ANTES de resolver: si la lectura falla, el
            // fallo es uno y queda en el log una vez, en vez de repetirse en
            // cada consulta de la pantalla.
            _resolved = true;
            _scope = ReadScope(_principal.Current);

            return _scope;
        }
    }

    /// <summary>
    /// Traduce un principal al alcance de datos que le corresponde.
    /// </summary>
    /// <remarks>
    /// Estática y pura: es la regla que decide quién ve qué, y así se puede
    /// probar sin servidor, sin base de datos y sin circuito.
    /// </remarks>
    public static TenantScope ReadScope(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return TenantScope.None;
        }

        // El rol decide el acceso total, no la ausencia de la claim de
        // propiedad: una claim que falta por un error de programación no debe
        // poder leerse como «puede verlo todo».
        //
        // Se busca `ClaimTypes.Role` a mano en vez de `IsInRole`, que depende
        // del `RoleClaimType` con el que se construyó la identidad. Aquí el
        // tipo de claim lo escribe AuthService y se sabe cuál es.
        if (user.FindAll(ClaimTypes.Role).Any(c => c.Value == nameof(UserRole.SuperAdmin)))
        {
            return TenantScope.AllProperties;
        }

        var claims = user.FindAll(AuthClaims.PropertyId).ToArray();

        // Dos propiedades en la misma sesión no es un caso de uso: es una
        // sesión mal construida. No se elige una.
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
/// <remarks>
/// <para>
/// <c>--seed</c> y <c>--set-password</c> corren sin petición HTTP y sin
/// sesión, así que con <see cref="SessionTenantContext"/> no verían ninguna
/// fila. Siembran y administran la instalación completa, de modo que su
/// alcance es legítimamente todo.
/// </para>
/// <para>
/// <b>Solo se registra cuando el proceso arranca con uno de esos
/// interruptores</b>, y nunca para servir peticiones. Eso lo decide
/// <c>Program.cs</c> leyendo los argumentos antes de construir el
/// contenedor: un interruptor de «ver todo» que se pudiera activar en
/// caliente, por configuración o por una cabecera, sería la forma más
/// silenciosa de anular el aislamiento multi-propiedad.
/// </para>
/// </remarks>
public sealed class SystemTenantContext : ITenantContext
{
    public Guid? PropertyId => null;

    public bool IsSuperAdmin => true;
}
