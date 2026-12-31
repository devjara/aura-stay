using AuraStay.Web.Features.Configuration.Appearance.Models;
using AuraStay.Web.Features.Configuration.Appearance.Services;
using AuraStay.Web.Features.Services.GuestCare.Models;
using AuraStay.Web.Common.Ui.Empty;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.Menus.Services;
using AuraStay.Web.Features.Services.GuestCare.Services;
using AuraStay.Web.Common.Domain;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.JSInterop;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

public partial class GuestPortal
{
    [Inject] private AuraStay.Web.Features.Configuration.Appearance.Services.BrandingCache BrandCache { get; set; } = default!;
    private AuraStay.Web.Features.Configuration.Appearance.Models.BrandSnapshot _brand = AuraStay.Web.Features.Configuration.Appearance.Models.BrandSnapshot.None;
    private string BrandStyle => _brand.PrimaryRgb is { } rgb ? $"--primary-rgb: {rgb}; --guest-accent: {BrandRules.ReadableShade(_brand.Color!)};" : "";
    private IReadOnlyList<PortalPhone> Phones => _brand.Settings.Phones;
    [Inject] private GuestPortalService Portal { get; set; } = default!;
    [Inject] private GuestOrderService Orders { get; set; } = default!;
    [Inject] private PublicMenuReader Menus { get; set; } = default!;
    [Inject] private ProtectedLocalStorage Storage { get; set; } = default!;
    [Inject] private ILogger<GuestPortal> Log { get; set; } = default!;
    [Inject] private IHttpContextAccessor HttpContextAccessor { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;
    [Parameter] public string? PropertySlug { get; set; }
    [Parameter] public string UnitSlug { get; set; } = "";
    [PersistentState] public string? ClientIp { get; set; }

    private PortalUnit? _unit;
    private PortalSession? _session;
    private InHouseStay? _stay;
    private IReadOnlyList<StoredMessage> _messages = [];
    private IReadOnlyList<CareCatalogItem> _catalog = [];
    private IReadOnlyList<CareOrderRow> _orders = [];
    private IReadOnlyList<PortalVenue> _venues = [];
    private readonly Dictionary<string, int> _cart = [];
    private readonly Dictionary<string, Guid> _quickIds = [];
    private readonly CancellationTokenSource _lifetime = new();
    /// <summary>
    /// Un solo trabajo con la base a la vez en este circuito: el temporizador, los avisos de recepción y lo que hace el huésped comparten el mismo contexto de EF.
    /// </summary>
    private readonly SemaphoreSlim _dbGate = new(1, 1);
    private CancellationTokenSource? _expiry;
    private IDisposable? _subscription;
    private IJSObjectReference? _module;
    private DotNetObjectReference<GuestPortal>? _reference;
    private Task? _watchTask;
    private bool _ready, _active, _busy, _scrollPending, _focusPending, _sheetPending, _unread, _copied, _disposed;
    private bool _phonesOpen, _orderOpen, _scheduled;
    private PortalTab _tab;
    private string _pin = "", _text = "", _notes = "";
    private Guid _category;
    private Guid? _subcategory;
    private TimeOnly? _scheduledTime;
    private string? _error, _notice, _orderError;
    private DateTime _scheduledDate = DateTime.Today;
    private Guid? _pendingId, _orderCommand;
    private string StorageKey => $"aurastay.guest.{_unit!.UnitId:N}";
    private IReadOnlyList<CategoryTag> Categories => [.. _catalog.Select(x => x.Category).DistinctBy(x => x.Id)];
    private IReadOnlyList<CategoryTag> Subcategories => [.. _catalog.Select(x => x.Category).Where(x => x.Id == _category && x.SubcategoryId is not null).DistinctBy(x => x.SubcategoryId)];
    private int ItemCount => _cart.Values.Sum();
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);
    private bool HasOwnPhoto => _brand.Settings.LoginCover == BrandDefaults.CustomCover && _brand.CustomCoverUrl is not null;
    private int Quantity(string key) => _cart.GetValueOrDefault(key);
    private IEnumerable<CareCatalogItem> CartItems => _catalog.Where(x => Quantity(x.Key) > 0);
    private decimal CartTotal => CartItems.Sum(x => x.Price * Quantity(x.Key));
    private IEnumerable<CareCatalogItem> VisibleCatalog => _catalog.Where(x => new CategoryFilter(_category, _subcategory).Matches(x.Category));
    private void PickCategory(Guid id) => (_category, _subcategory) = (id, null);
    private sealed record ThreadEntry(DateTimeOffset At, StoredMessage? Message, CareOrderRow? Order);
    private IEnumerable<ThreadEntry> Timeline => _messages.Where(x => !x.IsInternal).Select(x => new ThreadEntry(new DateTimeOffset(DateTime.SpecifyKind(x.SentAtUtc, DateTimeKind.Utc)), x, null))
        .Concat(_orders.Where(x => x.Channel == CareChannel.Portal).Select(x => new ThreadEntry(x.CreatedAt, null, x))).OrderBy(x => x.At);
    private static DateTime LocalTime(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
    private static string Price(decimal value) => value == 0 ? "Sin costo" : Money(value);
    private static string Money(decimal value) => value.ToString(value == decimal.Truncate(value) ? "C0" : "C2", System.Globalization.CultureInfo.GetCultureInfo("es-MX"));

    protected override async Task OnInitializedAsync()
    {
        if (!RendererInfo.IsInteractive) ClientIp ??= HttpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
        _unit = await Portal.ResolveAsync(PropertySlug, UnitSlug, _lifetime.Token);
        if (_unit is not null)
        {
            _brand = await BrandCache.ForAsync(_unit.PropertyId, _lifetime.Token);
            _active = await Portal.HasActiveStayAsync(_unit, _lifetime.Token);
        }
    }
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        try
        {
            if (firstRender)
            {
                _module = await Js.InvokeAsync<IJSObjectReference>("import", "./js/guest-portal.js");
                _reference = DotNetObjectReference.Create(this);
                await _module.InvokeVoidAsync("mount", _reference);
                if (_unit is not null)
                {
                    await _dbGate.WaitAsync(_lifetime.Token);
                    try
                    {
                        var stored = await Storage.GetAsync<string>(StorageKey);
                        var session = stored.Success && _active ? await Portal.ResumeAsync(stored.Value) : null;
                        if (session is not null && session.UnitId == _unit.UnitId && session.PropertyId == _unit.PropertyId) await OpenAsync(session);
                        else if (stored.Success) { await Storage.DeleteAsync(StorageKey); _notice = "Tu sesión expiró o el PIN fue actualizado por recepción."; }
                    }
                    catch (System.Security.Cryptography.CryptographicException) { await Storage.DeleteAsync(StorageKey); }
                    finally { _dbGate.Release(); }
                }
                _ready = true;
                _watchTask = WatchAsync();
                StateHasChanged();
                return;
            }
            if (_module is not null)
            {
                if (_sheetPending) { _sheetPending = false; await _module.InvokeVoidAsync("openSheet"); }
                if (_scrollPending && _tab == PortalTab.Chat) { _scrollPending = false; await _module.InvokeVoidAsync("scrollThread"); }
                if (_focusPending && _session is not null) { _focusPending = false; await _module.InvokeVoidAsync("focusComposer"); }
            }
        }
        catch (JSDisconnectedException) { }
        catch (OperationCanceledException) when (_disposed) { }
    }
    private async Task SignInAsync()
    {
        if (_busy || _unit is null || !_active) return;
        _busy = true; _error = null;
        await _dbGate.WaitAsync(_lifetime.Token);
        try
        {
            var session = await Portal.SignInAsync(_unit, _pin.Trim(), ClientIp, _lifetime.Token);
            await Storage.SetAsync(StorageKey, session.Token);
            _pin = ""; _notice = null;
            await OpenAsync(session);
        }
        catch (InvalidOperationException ex) when (ex.IsExplained()) { _error = ex.Message; _active = await Portal.HasActiveStayAsync(_unit, _lifetime.Token); }
        catch (Exception ex) when (ex is not (OperationCanceledException or JSDisconnectedException))
        { Log.LogError(ex, "El portal no pudo abrir la sesión de un huésped."); _error = "No pudimos entrar en este momento. Inténtalo de nuevo o avisa a recepción."; }
        finally { _dbGate.Release(); _busy = false; }
    }
    /// <summary>Abre la conversación. Quien llama ya tiene el turno de <see cref="_dbGate"/>.</summary>
    private async Task OpenAsync(PortalSession session)
    {
        CloseTableForm();
        _invoiceOpen = false;
        _session = session; _tab = PortalTab.Home; _unread = _copied = false;
        _subscription?.Dispose();
        _subscription = Portal.Subscribe(session, change => InvokeAsync(async () =>
        {
            if (_disposed || _session is null) return;
            if (_busy && change.MessageId != Guid.Empty) return;
            await ReloadAsync(); StateHasChanged();
        }));
        _catalog = await Orders.GetCatalogAsync(session.PropertyId);
        _venues = [.. (await Menus.VenuesAsync(session.PropertyId, _lifetime.Token)).Select(v => new PortalVenue(v.Id, v.Name, VenueHours.Today(v, Today.DayOfWeek), PortalTableRules.TakesTables(v)))];
        if (Categories.All(c => c.Id != _category)) PickCategory(Categories.FirstOrDefault()?.Id ?? Guid.Empty);
        await LoadInvoiceAsync(session);
        await ReloadCoreAsync();
    }
    private async Task ReloadAsync()
    {
        await _dbGate.WaitAsync(_lifetime.Token);
        try { await ReloadCoreAsync(); }
        finally { _dbGate.Release(); }
    }
    /// <summary>Recarga la conversación. Quien llama ya tiene el turno de <see cref="_dbGate"/>.</summary>
    private async Task ReloadCoreAsync()
    {
        try
        {
            if (_session is not { } current) return;
            var stay = await Portal.GetStayAsync(current, _lifetime.Token);
            var tab = _tab;
            var thread = await Portal.GetThreadAsync(current, tab == PortalTab.Chat, _lifetime.Token);
            var messages = thread.Messages;
            var orders = await Orders.GetPortalAsync(current);
            var tables = await Tables.GetAsync(current, _lifetime.Token);
            if (_session != current) return;
            var changed = _messages.LastOrDefault()?.Id != messages.LastOrDefault()?.Id || _orders.Count != orders.Count ||
                _orders.Zip(orders).Any(pair => pair.First.Id != pair.Second.Id || pair.First.State != pair.Second.State);
            _stay = stay; _messages = messages; _orders = orders; _tables = tables;
            if (_tab == tab) _unread = thread.HasUnread;
            _scrollPending |= changed;
            _expiry?.Cancel(); _expiry?.Dispose();
            _expiry = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            _ = ExpireAtAsync(stay.CheckoutAt, _expiry.Token);
        }
        catch (InvalidOperationException ex) when (ex.IsExplained()) { await CloseAsync("Tu sesión expiró o el PIN fue actualizado por recepción."); }
        catch (Exception ex) when (_stay is not null && ex is not OperationCanceledException) { Log.LogWarning(ex, "El portal no pudo actualizarse; conserva lo que ya mostraba."); }
    }
    private async Task ExpireAtAsync(DateTimeOffset at, CancellationToken ct)
    {
        try { await Task.Delay(at > DateTimeOffset.UtcNow ? at - DateTimeOffset.UtcNow : TimeSpan.Zero, ct); await InvokeAsync(async () => { await ReloadAsync(); StateHasChanged(); }); }
        catch (OperationCanceledException) { }
    }
    private async Task WatchAsync()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        try
        {
            while (await timer.WaitForNextTickAsync(_lifetime.Token)) await InvokeAsync(async () =>
            {
                if (_busy || _disposed || !await _dbGate.WaitAsync(0)) return;
                try
                {
                    if (_session is not null) await ReloadCoreAsync();
                    else if (_unit is not null) _active = await Portal.HasActiveStayAsync(_unit, _lifetime.Token);
                }
                finally { _dbGate.Release(); }
                StateHasChanged();
            });
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Log.LogWarning(ex, "No se pudo refrescar el portal del huésped."); }
    }
    private async Task SendAsync()
    {
        if (_busy || _session is null || string.IsNullOrWhiteSpace(_text)) return;
        _pendingId ??= Guid.CreateVersion7();
        if (await SendMessageAsync(_text, _pendingId.Value)) { _text = ""; _pendingId = null; }
        _focusPending = true;
    }
    private async Task QuickSendAsync(string text)
    {
        if (_busy || _session is null) return;
        if (!_quickIds.TryGetValue(text, out var id)) _quickIds[text] = id = Guid.CreateVersion7();
        if (await SendMessageAsync(text, id)) _quickIds.Remove(text);
    }
    private async Task<bool> SendMessageAsync(string text, Guid id)
    {
        if (_session is not { } current) return false;
        _busy = true; _error = null;
        await _dbGate.WaitAsync(_lifetime.Token);
        try { await Portal.SendAsync(current, id, text, _lifetime.Token); await ReloadCoreAsync(); _scrollPending = true; return true; }
        catch (InvalidOperationException ex) when (ex.IsExplained())
        {
            if (await Portal.ResumeAsync(current.Token, _lifetime.Token) is null) await CloseAsync("Tu sesión expiró o el PIN fue actualizado por recepción.");
            else _error = ex.Message;
            return false;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        { Log.LogWarning(ex, "El portal no pudo enviar un mensaje."); _error = "No se pudo enviar. Revisa tu conexión e inténtalo de nuevo."; return false; }
        finally { _dbGate.Release(); _busy = false; }
    }
    private async Task OpenChatAsync()
    {
        _tab = PortalTab.Chat; _unread = false; _scrollPending = true;
        await ReloadAsync();
    }
    private void OpenOrder(Guid category) { PickCategory(category); _tab = PortalTab.Order; }
    private async Task CopyWifiKeyAsync()
    {
        if (_module is null) return;
        _copied = await _module.InvokeAsync<bool>("copyText", _brand.Settings.WifiPassword);
    }
    private void ChangeQuantity(string key, int delta)
    {
        if (_busy) return;
        var quantity = Math.Clamp(Quantity(key) + delta, 0, 20);
        if (quantity == 0) _cart.Remove(key); else _cart[key] = quantity;
        _orderCommand = null;
    }
    private void OpenPhones() { _phonesOpen = true; _orderOpen = false; _tableOpen = null; _sheetPending = true; }
    private void OpenOrderSheet() { _orderOpen = true; _phonesOpen = false; _tableOpen = null; _orderError = null; _sheetPending = true; }
    [JSInvokable] public void CloseSheet() { _phonesOpen = _orderOpen = false; _tableOpen = null; StateHasChanged(); }
    [JSInvokable] public async Task ConnectionRestoredAsync() { if (!_disposed && _session is not null && !_busy) { await ReloadAsync(); StateHasChanged(); } }
    private async Task SubmitOrderAsync()
    {
        if (_busy || _session is not { } current || ItemCount == 0) return;
        _busy = true; _orderError = null; _orderCommand ??= Guid.CreateVersion7();
        await _dbGate.WaitAsync(_lifetime.Token);
        try
        {
            DateTime? scheduled = null;
            if (_scheduled)
            {
                if (_scheduledTime is not { } time) throw new InvalidOperationException("Selecciona la hora de entrega.");
                scheduled = _scheduledDate.Date.Add(time.ToTimeSpan());
            }
            await Orders.SubmitAsync(current, _orderCommand.Value, new() { StayId = current.BookingId, Quantities = new(_cart), Scheduled = _scheduled, ScheduledAt = scheduled, Notes = _notes });
            _cart.Clear(); _notes = ""; _orderCommand = null; _scheduled = false; CloseSheet(); _tab = PortalTab.Home;
            await ReloadCoreAsync();
        }
        catch (InvalidOperationException ex) when (ex.IsExplained())
        {
            if (await Portal.ResumeAsync(current.Token, _lifetime.Token) is null) await CloseAsync("Tu sesión expiró o el PIN fue actualizado por recepción.");
            else _orderError = ex.Message;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.LogWarning(ex, "El portal no pudo confirmar un pedido.");
            _orderError = "No se pudo confirmar el pedido. Conservamos tu selección para que puedas reintentar.";
        }
        finally { _dbGate.Release(); _busy = false; }
    }
    private async Task SignOutAsync()
    {
        await _dbGate.WaitAsync(_lifetime.Token);
        try { await CloseAsync(null); }
        finally { _dbGate.Release(); }
    }
    private async Task CloseAsync(string? reason)
    {
        _subscription?.Dispose(); _subscription = null; _expiry?.Cancel();
        _session = null; _stay = null; _messages = []; _orders = []; _catalog = []; _venues = []; _tables = []; _invoice = null; _invoiceOpen = false;
        CloseTableForm();
        _cart.Clear(); _quickIds.Clear(); _text = _pin = ""; _pendingId = _orderCommand = null;
        _phonesOpen = _orderOpen = _unread = false; _notice = reason; _error = null;
        if (_unit is not null) { await Storage.DeleteAsync(StorageKey); _active = await Portal.HasActiveStayAsync(_unit, _lifetime.Token); }
    }
    public async ValueTask DisposeAsync()
    {
        _disposed = true; _subscription?.Dispose(); _lifetime.Cancel(); _expiry?.Cancel();
        if (_watchTask is not null) await _watchTask;
        if (_module is not null) { try { await _module.InvokeVoidAsync("unmount"); await _module.DisposeAsync(); } catch (JSDisconnectedException) { } }
        _reference?.Dispose(); _expiry?.Dispose(); _lifetime.Dispose();
    }
}
