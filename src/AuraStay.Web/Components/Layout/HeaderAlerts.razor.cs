using AuraStay.Web.Common.Live;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Common.Ui.Empty;
using AuraStay.Web.Features.Notifications.Center.Models;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace AuraStay.Web.Components.Layout;

/// <summary>
/// La campana de la barra superior, con los avisos de verdad.
/// </summary>
public sealed partial class HeaderAlerts : ComponentBase, IAsyncDisposable
{
    /// <summary>Cuántos avisos caben en el menú antes de mandar a «Ver todos».</summary>
    private const int Take = 8;

    private static readonly TimeSpan Refresh = TimeSpan.FromSeconds(60);

    [Inject] private NotificationCenterService Notifications { get; set; } = default!;
    [Inject] private IChatBroadcaster Broadcaster { get; set; } = default!;
    [Inject] private LiveFeed Live { get; set; } = default!;
    [Inject] private ITenantContext Tenant { get; set; } = default!;
    [Inject] private PrincipalAccessor Principal { get; set; } = default!;
    [Inject] private AccessGrantCache Grants { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private TimeProvider Clock { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;
    [Inject] private ILogger<HeaderAlerts> Log { get; set; } = default!;

    private readonly CancellationTokenSource _lifetime = new();

    /// <summary>Los eventos que esta sesión puede ver, o <c>null</c> para todos.</summary>
    private string[]? _events;

    private string[] _skipped = [];

    private IReadOnlyList<AlertCard> _alerts = [];
    private LoadFailure? _failure;
    private readonly ArrivalTracker _arrivals = new();
    private IDisposable? _subscription;
    private IDisposable? _liveAlerts;
    private IJSObjectReference? _module;
    private Task? _clockTask;
    private int _unread;
    private bool _allowed;
    private bool _busy;
    private bool _muted;
    private string? _error;

    private static bool IsService(AlertCard alert) => alert.EventKey == GuestCareAlerts.ServiceEvent;
    private static string AlertIcon(AlertCard alert) => IsService(alert) ? "ri-service-bell-line"
        : alert.EventKey == GuestCareAlerts.MessageEvent ? "ri-chat-3-line" : alert.Icon;
    private static string AlertColor(AlertCard alert) => IsService(alert) ? "warning"
        : alert.EventKey == GuestCareAlerts.MessageEvent ? "primary" : alert.Color;

    /// <summary>El botón de una llegada dice lo que hará.</summary>
    private string ActionLabel(AlertCard alert) => alert.IsOverbooking ? "Revisar"
        : !AlertScope.CanOpen(alert.EventKey, _events) ? "Enterado"
        : IsService(alert) || alert.EventKey == GuestCareAlerts.AssignedEvent ? "Ver pedido"
        : alert.EventKey == GuestCareAlerts.MessageEvent ? "Responder" : "Abrir";

    private static string ActionTone(AlertCard alert) => alert.IsOverbooking ? "danger"
        : alert.EventKey == GuestCareAlerts.MessageEvent ? "primary" : "plain";

    private string ArrivalsTitle => $"Acaban de llegar · {_arrivals.Items.Count}";

    private string AriaLabel => _unread switch
    {
        0 => "Avisos, ninguno sin leer",
        1 => "Avisos, uno sin leer",
        _ => $"Avisos, {_unread} sin leer"
    };

    protected override async Task OnInitializedAsync()
    {
        if (Principal.Current is not { } user) return;
        if (Tenant.PropertyId is null) return;

        var grants = await Grants.ForAsync(user);
        _events = AlertScope.EventsFor(grants);
        _skipped = AlertScope.SkippedFor(grants);
        if (_events is { Length: 0 }) return;

        _allowed = true;
        await LoadAsync();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender || !_allowed) return;

        if (Tenant.PropertyId is { } propertyId)
        {
            _liveAlerts = Live.Subscribe(propertyId, LiveFeed.Alerts, this, OnAlertAsync);
            _subscription = Broadcaster.Subscribe(e => e.PropertyId == propertyId && GuestCareAlerts.ShouldChime(e), OnGuestRequestAsync);
        }

        _clockTask = RefreshClockAsync();

        try
        {
            _module = await Js.InvokeAsync<IJSObjectReference>("import", "./js/alert-chime.js");
            _muted = await _module.InvokeAsync<bool>("isMuted");
            StateHasChanged();
        }
        catch (JSDisconnectedException) { }
        catch (Exception ex)
        {
            Log.LogWarning(ex, "No se pudo preparar el aviso sonoro de la campana.");
        }
    }

    /// <summary>
    /// Un mensaje o un pedido del huésped: suena y la campana se pone al día.
    /// </summary>
    private Task OnGuestRequestAsync(ChatEvent chatEvent) => InvokeAsync(async () =>
    {
        if (_lifetime.IsCancellationRequested) return;
        var fresh = await LoadAsync();
        StateHasChanged();
        if (fresh > 0 || AlertScope.HearsGuests(_events)) await ChimeAsync();
    });

    /// <summary>Acaba de salir un aviso del equipo: la campana lo busca y suena solo si le toca a esta persona.</summary>
    private Task OnAlertAsync() => InvokeAsync(async () =>
    {
        if (_lifetime.IsCancellationRequested) return;
        var fresh = await LoadAsync();
        StateHasChanged();
        if (fresh > 0) await ChimeAsync();
    });

    /// <summary>
    /// Suena, si hay módulo y no está silenciado.
    /// </summary>
    private async Task ChimeAsync()
    {
        if (_module is null || _muted) return;
        try
        {
            await _module.InvokeVoidAsync("chime", TimeSpan.FromSeconds(3));
        }
        catch (JSDisconnectedException) { }
        catch (Exception ex)
        {
            Log.LogWarning(ex, "No se pudo reproducir el aviso sonoro.");
        }
    }

    /// <summary>
    /// Relee la campana y devuelve cuántos avisos llegaron desde la lectura anterior.
    /// </summary>
    private async Task<int> LoadAsync()
    {
        try
        {
            (_alerts, _unread) = await Notifications.GetBellAsync(Take, _events, _lifetime.Token, _skipped);
            _failure = null;
            return _arrivals.Observe(_alerts, Clock.GetUtcNow().UtcDateTime);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        catch (Exception ex)
        {
            _failure = Log.ReportLoad(ex, "los avisos de la campana");
        }

        return 0;
    }

    /// <summary>Abre una llegada desde el panel y la quita de ahí.</summary>
    private async Task OpenArrivalAsync(AlertCard alert)
    {
        _arrivals.Remove(alert.Id);
        await OpenAsync(alert);
    }

    private void DismissArrivals() => _arrivals.Clear();

    /// <summary>«Ver en la campana»: cierra el panel y abre el menú de la campana.</summary>
    private async Task ShowBellAsync()
    {
        _arrivals.Clear();
        if (_module is null) return;
        try
        {
            await _module.InvokeVoidAsync("openBell");
        }
        catch (JSDisconnectedException) { }
        catch (Exception ex)
        {
            Log.LogWarning(ex, "No se pudo abrir el menú de la campana.");
        }
    }

    private async Task RefreshClockAsync()
    {
        using var timer = new PeriodicTimer(Refresh);
        try
        {
            while (await timer.WaitForNextTickAsync(_lifetime.Token))
                await InvokeAsync(async () =>
                {
                    if (_busy) return;
                    var fresh = await LoadAsync();
                    StateHasChanged();
                    if (fresh > 0) await ChimeAsync();
                });
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
    }

    /// <summary>Abre el módulo del aviso y lo deja leído.</summary>
    private async Task OpenAsync(AlertCard alert)
    {
        if (_busy) return;
        _busy = true;
        _error = null;
        try
        {
            if (!alert.IsRead) await Notifications.SetReadAsync(alert.Id, true, _lifetime.Token);
        }
        catch (Exception ex)
        {
            Log.LogWarning(ex, "No se pudo marcar como leído el aviso {AlertId}.", alert.Id);
            _error = "No se pudo marcar el aviso como leído. Inténtalo de nuevo.";
            return;
        }
        finally
        {
            _busy = false;
        }

        await LoadAsync();
        if (AlertScope.CanOpen(alert.EventKey, _events))
            Navigation.NavigateTo(alert.Destination);
    }

    private async Task MarkAllReadAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            await Notifications.MarkAllReadAsync(_events, _lifetime.Token, _skipped);
        }
        catch (Exception ex)
        {
            Log.LogWarning(ex, "No se pudieron marcar los avisos como leídos.");
        }
        finally
        {
            _busy = false;
        }

        await LoadAsync();
    }

    private async Task ToggleMuteAsync(ChangeEventArgs args)
    {
        _muted = args.Value is true;
        if (_module is null) return;
        try
        {
            await _module.InvokeAsync<bool>("setMuted", _muted);
        }
        catch (JSDisconnectedException) { }
    }

    public async ValueTask DisposeAsync()
    {
        _subscription?.Dispose();
        _liveAlerts?.Dispose();
        if (!_lifetime.IsCancellationRequested) await _lifetime.CancelAsync();
        if (_clockTask is not null)
        {
            try { await _clockTask; } catch (OperationCanceledException) { }
        }
        _lifetime.Dispose();
        if (_module is not null)
        {
            try { await _module.DisposeAsync(); } catch (JSDisconnectedException) { }
        }
    }
}
