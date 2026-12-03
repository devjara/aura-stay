using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Notifications.Center.Models;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace AuraStay.Web.Components.Layout;

/// <summary>
/// La campana de la barra superior, con los avisos de verdad.
/// </summary>
/// <remarks>
/// <para>
/// Las filas salen de <c>notify.Notifications</c>, las mismas que enseña el
/// centro de notificaciones: no hay una segunda lista que acabe discrepando.
/// Las tres tarjetas de ejemplo que traía la plantilla se fueron.
/// </para>
/// <para>
/// <b>Lo que el huésped pide suena al momento.</b> El aviso del chat llega por
/// <see cref="IChatBroadcaster"/>, el mismo repartidor que ya usan el panel y
/// el portal, así que no hace falta un Hub aparte. Quien escribe la fila es
/// <c>GuestCareAlertService</c>, y lo hace antes de repartir el aviso: cuando
/// esto relee, la fila ya está.
/// </para>
/// <para>
/// El refresco de 60 s es el respaldo, por si se pierde un aviso o lo emite
/// otro módulo sin pasar por el chat.
/// </para>
/// <para>
/// <b>Quién la oye.</b> Con <c>módulo notificaciones: ver</c> se ve la campana
/// entera. Con solo <c>módulo bookings: ver</c> —el caso de recepción— se ve
/// acotada a los dos avisos del chat del huésped: oye lo que le toca atender
/// sin que se le enseñen los pagos ni los errores de iCal. Quien no tenga
/// ninguno de los dos no ve la campana ni la oye.
/// </para>
/// </remarks>
public sealed partial class HeaderAlerts : ComponentBase, IAsyncDisposable
{
    /// <summary>Cuántos avisos caben en el menú antes de mandar a «Ver todos».</summary>
    private const int Take = 8;

    private static readonly TimeSpan Refresh = TimeSpan.FromSeconds(60);

    [Inject] private NotificationCenterService Notifications { get; set; } = default!;
    [Inject] private IChatBroadcaster Broadcaster { get; set; } = default!;
    [Inject] private ITenantContext Tenant { get; set; } = default!;
    [Inject] private PrincipalAccessor Principal { get; set; } = default!;
    [Inject] private AccessGrantCache Grants { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;
    [Inject] private ILogger<HeaderAlerts> Log { get; set; } = default!;

    private readonly CancellationTokenSource _lifetime = new();

    /// <summary>Los eventos que esta sesión puede ver, o <c>null</c> para todos.</summary>
    private string[]? _events;

    private IReadOnlyList<AlertCard> _alerts = [];
    private IDisposable? _subscription;
    private IJSObjectReference? _module;
    private Task? _clockTask;
    private int _unread;
    private bool _allowed;
    private bool _busy;
    private bool _muted;
    private string? _error;

    // Los dos avisos del huésped se distinguen de un vistazo: lo que pide un
    // servicio en ámbar, lo que escribe en azul. Los demás módulos se quedan
    // con el icono y el color de su tarjeta.
    //
    // Antes esto comparaba también con `guest.message_received` y
    // `guest.service_order_created`. Esos nombres no los emite nadie: los
    // únicos eventos del chat son los dos del catálogo. Las ramas se fueron.
    private static bool IsService(AlertCard alert) => alert.EventKey == GuestCareAlerts.ServiceEvent;
    private static string AlertIcon(AlertCard alert) => IsService(alert) ? "ri-service-bell-line"
        : alert.EventKey == GuestCareAlerts.MessageEvent ? "ri-chat-3-line" : alert.Icon;
    private static string AlertColor(AlertCard alert) => IsService(alert) ? "warning"
        : alert.EventKey == GuestCareAlerts.MessageEvent ? "primary" : alert.Color;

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
        if (grants.Allows(ModuleAccess.Notifications, AccessLevel.View)) _events = null;
        else if (grants.Allows(ModuleAccess.Bookings, AccessLevel.View)) _events = GuestCareAlerts.Events;
        else return;

        _allowed = true;
        await LoadAsync();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // En render estático no se llama, así que la suscripción y el módulo de
        // sonido solo existen donde pueden servir: dentro de un circuito.
        if (!firstRender || !_allowed) return;

        if (Tenant.PropertyId is { } propertyId)
            _subscription = Broadcaster.Subscribe(e => e.PropertyId == propertyId && GuestCareAlerts.ShouldChime(e), OnGuestRequestAsync);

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
            // Sin sonido la campana sigue contando, que es lo que no se puede perder.
            Log.LogWarning(ex, "No se pudo preparar el aviso sonoro de la campana.");
        }
    }

    /// <summary>
    /// Un mensaje o un pedido del huésped: suena y la campana se pone al día.
    /// </summary>
    private Task OnGuestRequestAsync(ChatEvent chatEvent) => InvokeAsync(async () =>
    {
        if (_lifetime.IsCancellationRequested) return;
        await LoadAsync();
        StateHasChanged();
        await ChimeAsync();
    });

    /// <summary>
    /// Suena, si hay módulo y no está silenciado.
    /// </summary>
    /// <remarks>
    /// El navegador puede negarse mientras nadie haya tocado la pestaña. No se
    /// insiste: el contador de la campana ya cambió, y eso se ve.
    /// </remarks>
    private async Task ChimeAsync()
    {
        if (_module is null || _muted) return;
        try
        {
            // Plazo corto: en un circuito desconectado la llamada no vuelve
            // hasta el minuto, y un aviso sonoro tardío ya no avisa de nada.
            await _module.InvokeVoidAsync("chime", TimeSpan.FromSeconds(3));
        }
        catch (JSDisconnectedException) { }
        catch (Exception ex)
        {
            Log.LogWarning(ex, "No se pudo reproducir el aviso sonoro.");
        }
    }

    private async Task LoadAsync()
    {
        try
        {
            (_alerts, _unread) = await Notifications.GetBellAsync(Take, _events, _lifetime.Token);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        catch (Exception ex)
        {
            // La barra superior sale en todas las pantallas: si los avisos
            // fallan, no se puede llevar por delante la página entera.
            Log.LogWarning(ex, "No se pudieron leer los avisos de la campana.");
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
                    await LoadAsync();
                    StateHasChanged();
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
        Navigation.NavigateTo(alert.Destination);
    }

    private async Task MarkAllReadAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            await Notifications.MarkAllReadAsync(_events, _lifetime.Token);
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
