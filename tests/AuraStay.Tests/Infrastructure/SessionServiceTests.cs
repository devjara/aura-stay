using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Xunit;

namespace AuraStay.Tests.Infrastructure;

public sealed class SessionServiceTests
{
    /// <summary>
    /// Antes de que salga la respuesta, el aspecto del panel se guarda y se lee igual.
    /// </summary>
    [Fact]
    public async Task The_state_round_trips_before_the_response_starts()
    {
        var (service, session, _) = Build(started: false);

        await service.SetAppStateToSession(new AppState { ColorTheme = "dark" });

        Assert.Equal("dark", (await service.GetAppStateFromSession()).ColorTheme);
        Assert.Equal(1, session.Writes);
    }

    /// <summary>
    /// Con la respuesta ya empezada no se toca la sesión: antes eso lanzaba
    /// «The session cannot be established after the response has started» y
    /// salía en el log como «Error initializing AppState».
    /// </summary>
    [Fact]
    public async Task Nothing_is_written_once_the_response_has_started()
    {
        var (service, session, _) = Build(started: true);

        await service.SetAppStateToSession(new AppState());
        await service.SetInitalAppStateToSession(new AppState());
        service.DeleteAppStateFromSession();

        Assert.Equal(0, session.Writes);
    }

    /// <summary>
    /// Sin petición, sin middleware de sesión o con un valor dañado, se usa el
    /// aspecto por defecto en vez de lanzar.
    /// </summary>
    [Fact]
    public async Task Missing_or_broken_sessions_fall_back_to_the_default()
    {
        var none = new SessionService(new HttpContextAccessor());
        Assert.NotNull(await none.GetAppStateFromSession());
        Assert.Null(await none.GetInitalAppStateFromSession());

        var bare = new SessionService(new HttpContextAccessor { HttpContext = new DefaultHttpContext() });
        Assert.NotNull(await bare.GetAppStateFromSession());

        var (service, session, _) = Build(started: false);
        session.SetString("AppState", "{no es json");
        Assert.Equal(new AppState().ColorTheme, (await service.GetAppStateFromSession()).ColorTheme);
    }

    private static (SessionService, FakeSession, DefaultHttpContext) Build(bool started)
    {
        var context = new DefaultHttpContext();
        var session = new FakeSession();
        context.Features.Set<ISessionFeature>(new TestSessionFeature { Session = session });
        context.Features.Set<IHttpResponseFeature>(new ResponseFeature(started));
        return (new SessionService(new HttpContextAccessor { HttpContext = context }), session, context);
    }

    private sealed class TestSessionFeature : ISessionFeature
    {
        public ISession Session { get; set; } = null!;
    }

    private sealed class ResponseFeature(bool started) : HttpResponseFeature
    {
        public override bool HasStarted => started;
    }

    private sealed class FakeSession : ISession
    {
        private readonly Dictionary<string, byte[]> _values = [];

        public int Writes { get; private set; }
        public bool IsAvailable => true;
        public string Id => "test";
        public IEnumerable<string> Keys => _values.Keys;

        public void Clear() => _values.Clear();
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Remove(string key) { Writes++; _values.Remove(key); }
        public void Set(string key, byte[] value) { Writes++; _values[key] = value; }
        public bool TryGetValue(string key, [NotNullWhen(true)] out byte[]? value) => _values.TryGetValue(key, out value);
    }
}
