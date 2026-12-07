using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace AuraStay.Web.Common.Security;

/// <summary>
/// El usuario de la sesión actual, venga de donde venga.
/// </summary>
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

            _resolved = true;
            _principal = Resolve();

            return _principal;
        }
    }

    private ClaimsPrincipal? Resolve()
    {
        if (_http.HttpContext is { } context)
        {
            return context.User;
        }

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
            _log.LogWarning(ex, "No se pudo leer el estado de autenticacion del circuito.");
            return null;
        }
    }
}
