using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

/// <summary>
/// Guarda el aspecto del panel (tema, menú, dirección) en la sesión de ASP.NET.
/// Solo escribe mientras la respuesta no ha empezado a salir; después lo omite.
/// </summary>
public class SessionService
{
    private const string AppStateKey = "AppState";
    private const string InitialAppStateKey = "InitalAppState";

    private readonly IHttpContextAccessor _httpContextAccessor;

    public SessionService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Task SetAppStateToSession(AppState state)
    {
        Write(AppStateKey, state);
        return Task.CompletedTask;
    }

    public void DeleteAppStateFromSession()
    {
        if (WritableSession() is { } session)
            session.Remove(AppStateKey);
    }

    public Task<AppState> GetAppStateFromSession() =>
        Task.FromResult(Read(AppStateKey) ?? new AppState());

    public Task SetInitalAppStateToSession(AppState state)
    {
        Write(InitialAppStateKey, state);
        return Task.CompletedTask;
    }

    public Task<AppState?> GetInitalAppStateFromSession() =>
        Task.FromResult(Read(InitialAppStateKey));

    /// <summary>
    /// La sesión de la petición en curso, o nada si no hay petición o si esta
    /// no pasó por el middleware de sesión.
    /// </summary>
    private ISession? CurrentSession() =>
        _httpContextAccessor.HttpContext?.Features.Get<ISessionFeature>()?.Session;

    /// <summary>
    /// La sesión solo si todavía se puede escribir: con la respuesta ya
    /// empezada, ASP.NET no puede mandar la cookie y lanzaría una excepción.
    /// </summary>
    private ISession? WritableSession() =>
        _httpContextAccessor.HttpContext is { Response.HasStarted: false } ? CurrentSession() : null;

    private void Write(string key, AppState state)
    {
        if (WritableSession() is { } session)
            session.SetString(key, JsonSerializer.Serialize(state));
    }

    private AppState? Read(string key)
    {
        var json = CurrentSession()?.GetString(key);
        if (json is null)
            return null;

        try
        {
            return JsonSerializer.Deserialize<AppState>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
