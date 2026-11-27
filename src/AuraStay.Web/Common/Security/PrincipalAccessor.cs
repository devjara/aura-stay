using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace AuraStay.Web.Common.Security;

/// <summary>
/// El usuario de la sesión actual, venga de donde venga.
/// </summary>
/// <remarks>
/// <para>
/// <b>Dos orígenes, porque hay dos mundos.</b> En una petición HTTP —el
/// renderizado estático de <c>/login</c> y <c>/logout</c>, y las futuras
/// Minimal APIs— el principal está en el <c>HttpContext</c>. Dentro de un
/// circuito de Blazor Server <b>no hay <c>HttpContext</c></b>: la petición que
/// lo abrió terminó hace rato, y pedirlo devuelve <c>null</c>. Ahí el
/// principal lo tiene el <c>AuthenticationStateProvider</c>, que el circuito
/// rellena al arrancar desde la cookie.
/// </para>
/// <para>
/// Esto estaba dentro de <c>SessionTenantContext</c> y salió de ahí cuando el
/// servicio de reservas necesitó el <b>id del usuario</b> para la bitácora de
/// estados y para los cobros. Dos copias de esta lógica serían dos sitios
/// donde arreglar el día que Blazor cambie de dónde cuelga el estado; y la que
/// se olvidara seguiría compilando.
/// </para>
/// <para>
/// <b>Se resuelve una sola vez por ámbito</b> (<i>latch</i>). El ámbito de un
/// circuito dura lo que el circuito y la sesión no cambia por debajo: cerrar
/// sesión navega con recarga y tira el circuito entero. Fijarlo evita además
/// que dos consultas de la misma pantalla vean principales distintos, y que un
/// fallo de lectura llene el log con la misma advertencia por consulta.
/// </para>
/// </remarks>
public sealed class PrincipalAccessor
{
    private readonly IHttpContextAccessor _http;
    private readonly IServiceProvider _services;
    private readonly ILogger<PrincipalAccessor> _log;

    private bool _resolved;
    private ClaimsPrincipal? _principal;

    public PrincipalAccessor(
        IHttpContextAccessor http,
        IServiceProvider services,
        ILogger<PrincipalAccessor> log)
    {
        _http = http;
        _services = services;
        _log = log;
    }

    /// <summary><c>null</c> si no hay sesión legible. Nunca lanza.</summary>
    public ClaimsPrincipal? Current
    {
        get
        {
            if (_resolved)
            {
                return _principal;
            }

            // Se marca resuelto ANTES de resolver: si la lectura falla, el
            // fallo es uno y queda en el log una vez.
            _resolved = true;
            _principal = Resolve();

            return _principal;
        }
    }

    private ClaimsPrincipal? Resolve()
    {
        // Petición HTTP: renderizado estático y APIs.
        if (_http.HttpContext is { } context)
        {
            return context.User;
        }

        // Circuito de Blazor Server.
        var provider = _services.GetService<AuthenticationStateProvider>();

        if (provider is null)
        {
            _log.LogWarning(
                "Sin HttpContext y sin AuthenticationStateProvider: la sesion queda sin alcance y las consultas no devolveran filas.");
            return null;
        }

        try
        {
            var state = provider.GetAuthenticationStateAsync();

            // No se espera la tarea: a esto lo consumen los filtros globales
            // de EF Core, que son sincronos, y bloquear aqui en el hilo del
            // circuito es como se cuelga una aplicacion Blazor. En la practica
            // ya esta completada: el renderizador fija el estado de
            // autenticacion antes de renderizar el componente raiz, asi que
            // cualquier consulta de una pantalla llega despues.
            if (!state.IsCompletedSuccessfully)
            {
                _log.LogWarning(
                    "El estado de autenticacion del circuito aun no esta disponible: la consulta se resuelve sin alcance.");
                return null;
            }

            return state.Result.User;
        }
        catch (InvalidOperationException ex)
        {
            // ServerAuthenticationStateProvider lanza esto si nadie fijo el
            // estado todavia.
            _log.LogWarning(ex, "No se pudo leer el estado de autenticacion del circuito.");
            return null;
        }
    }
}
