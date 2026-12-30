using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Live;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Payments.Models;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Restaurant.TableService.Models;

namespace AuraStay.Web.Features.Restaurant.TableService.Services;

/// <summary>
/// Servicio, Cuentas y Propinas para las pantallas: sesión, propiedad y
/// permisos. Ver la mesa pide ver el restaurante; tomar la comanda y cobrar
/// piden editarlo; repartir propinas pide el nivel crítico, que es del encargado.
/// </summary>
public sealed class TableServiceDesk(
    TableOrderStore orders,
    TableCheckStore checks,
    TableJoinStore joins,
    TipPayoutStore tips,
    TableHistoryStore history,
    CashShiftStore cash,
    ITenantContext tenant,
    SessionUser session,
    PrincipalAccessor principal,
    AccessGrantCache grants,
    IStaffAlerts alerts,
    LiveFeed live,
    TimeProvider clock)
{
    public const string NoViewMessage = "Tu perfil no permite ver el servicio del restaurante.";
    public const string NoEditMessage = "Tu perfil puede ver las mesas, pero no tomar comandas ni cobrar.";
    public const string NoKitchenMessage = "Marcar un platillo como listo pide el permiso de Cocina.";
    public const string NoPayoutMessage = "Repartir las propinas le toca al encargado.";

    /// <summary>El día de la propiedad, en su hora local.</summary>
    public DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    /// <summary>La hora de la propiedad.</summary>
    public TimeOnly Now => TimeOnly.FromDateTime(clock.GetLocalNow().DateTime);

    /// <summary>El instante en UTC, para medir cuánto lleva un platillo en cocina.</summary>
    public DateTime UtcNow => clock.GetUtcNow().UtcDateTime;

    /// <summary>Lo que la sesión puede hacer aquí: ver, comandar y cobrar, repartir.</summary>
    public async Task<(bool View, bool Edit, bool Payout)> AccessAsync()
    {
        if (principal.Current is not { } user) return (false, false, false);
        var mine = await grants.ForAsync(user);
        return (mine.Allows(ModuleAccess.Restaurant, AccessLevel.View),
            mine.Allows(ModuleAccess.Restaurant, AccessLevel.Edit),
            mine.Allows(ModuleAccess.Restaurant, AccessLevel.Critical));
    }

    /// <summary>Si la sesión puede marcar lo que sale de cocina.</summary>
    public async Task<bool> CanCookAsync() =>
        principal.Current is { } user && (await grants.ForAsync(user)).Allows(ModuleAccess.Kitchen, AccessLevel.Edit);

    /// <summary>Escucha los cambios de comanda que hagan otras sesiones de la propiedad.</summary>
    public IDisposable Listen(Func<Task> handler) => live.Subscribe(PropertyId, LiveFeed.Tables, this, handler);

    public async Task<IReadOnlyList<VenueOption>> VenuesAsync(CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.View, NoViewMessage);
        return await orders.VenuesAsync(PropertyId, ct);
    }

    public async Task<IReadOnlyList<TableSummary>> TablesAsync(Guid restaurantId, DateOnly day, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.View, NoViewMessage);
        return await orders.TablesAsync(PropertyId, restaurantId, day, ct);
    }

    public async Task<IReadOnlyList<DishOption>> MenuAsync(Guid restaurantId, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.View, NoViewMessage);
        return await orders.MenuAsync(PropertyId, restaurantId, ct);
    }

    public async Task<IReadOnlyList<StaffOption>> StaffAsync(TipDay day, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.View, NoViewMessage);
        return await tips.StaffAsync(PropertyId, day, ct);
    }

    public async Task<TableView?> GetAsync(Guid reservationId, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.View, NoViewMessage);
        return await orders.GetAsync(PropertyId, reservationId, ct);
    }

    public async Task<TableView> SeatAsync(Guid reservationId, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit, NoEditMessage);
        return await orders.SeatAsync(PropertyId, reservationId, ct);
    }

    /// <summary>Los lugares que quedan ahora, para sentar sin reserva.</summary>
    public async Task<SeatingRoom> RoomAsync(Guid restaurantId, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.View, NoViewMessage);
        return await orders.RoomAsync(PropertyId, restaurantId, ct);
    }

    public async Task<TableView> WalkInAsync(Guid restaurantId, Arrival arrival, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit, NoEditMessage);
        return await orders.WalkInAsync(PropertyId, restaurantId, arrival, ct);
    }

    public async Task WaitAsync(Guid restaurantId, Arrival arrival, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit, NoEditMessage);
        await orders.WaitAsync(PropertyId, restaurantId, arrival, ct);
    }

    public async Task<IReadOnlyList<InHouseGuest>> InHouseAsync(Guid restaurantId, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit, NoEditMessage);
        return await orders.InHouseAsync(PropertyId, restaurantId, ct);
    }

    public async Task<IReadOnlyList<TableHistoryRow>> HistoryAsync(Guid restaurantId, DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.View, NoViewMessage);
        return await history.ListAsync(PropertyId, restaurantId, from, to, ct);
    }

    public async Task RenameAsync(Guid reservationId, string? name, string? phone, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit, NoEditMessage);
        await history.RenameAsync(PropertyId, reservationId, name, phone, ct);
    }

    public async Task LeaveAsync(Guid reservationId, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit, NoEditMessage);
        await orders.LeaveAsync(PropertyId, reservationId, ct);
    }

    /// <summary>Junta mesas ya sentadas; la primera lleva la comanda de todas.</summary>
    public async Task<TableView> JoinAsync(IReadOnlyList<Guid> reservations, bool oneCheck, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit, NoEditMessage);
        return Changed(await joins.JoinAsync(PropertyId, reservations, oneCheck, ct));
    }

    /// <summary>Cambia en cuántas mesas físicas se sienta un grupo.</summary>
    public async Task<TableView> ArrangeAsync(Guid reservationId, int tables, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit, NoEditMessage);
        return Changed(await joins.ArrangeAsync(PropertyId, reservationId, tables, ct));
    }

    public async Task<TableView> SetFlagsAsync(Guid reservationId, int seat, IReadOnlyCollection<DietFlag> flags, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit, NoEditMessage);
        return await orders.SetFlagsAsync(PropertyId, reservationId, seat, flags, ct);
    }

    public async Task<TableView> AddLineAsync(Guid reservationId, int seat, Guid dishId, int quantity, string? notes, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit, NoEditMessage);
        return await orders.AddLineAsync(PropertyId, reservationId, seat, dishId, quantity, notes, session.Id, ct);
    }

    public async Task<TableView> RemoveLineAsync(Guid lineId, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit, NoEditMessage);
        return await orders.RemoveLineAsync(PropertyId, lineId, ct);
    }

    public async Task<TableView> SendToKitchenAsync(Guid reservationId, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit, NoEditMessage);
        var view = Changed(await orders.SendToKitchenAsync(PropertyId, reservationId, ct));
        await alerts.RaiseAsync(PropertyId, TableAlerts.Sent(view, view.Moved), ct);
        return view;
    }

    /// <summary>Marca listo un platillo, o todo lo de la mesa, y avisa a quien lo pidió.</summary>
    public async Task<TableView> ReadyAsync(Guid reservationId, Guid? lineId = null, CancellationToken ct = default)
    {
        if (!await CanCookAsync())
            throw new InvalidOperationException(NoKitchenMessage);

        var view = Changed(await orders.ReadyAsync(PropertyId, reservationId, lineId, ct));

        foreach (var alert in TableAlerts.Ready(view, view.Moved, session.Id))
            await alerts.RaiseAsync(PropertyId, alert, ct);

        return view;
    }

    public async Task<TableView> ServeAsync(Guid lineId, bool confirmClash, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit, NoEditMessage);
        return Changed(await orders.ServeAsync(PropertyId, lineId, confirmClash, ct));
    }

    public async Task<TableView> ServeKitchenAsync(Guid reservationId, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit, NoEditMessage);
        return Changed(await orders.ServeKitchenAsync(PropertyId, reservationId, ct));
    }

    public async Task<TableView> SplitAsync(Guid reservationId, SplitRequest request, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit, NoEditMessage);
        return await checks.SplitAsync(PropertyId, reservationId, request, ct);
    }

    public async Task<TableView> PayAsync(Guid checkId, CheckPayment payment, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit, NoEditMessage);
        return await checks.PayAsync(PropertyId, checkId, payment, session.Id, ct);
    }

    public async Task<TipDay> TipDayAsync(DateOnly day, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.View, NoViewMessage);
        return await tips.DayAsync(PropertyId, day, ct);
    }

    public async Task<TipRange> TipRangeAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.View, NoViewMessage);
        return await tips.RangeAsync(PropertyId, from, to, ct);
    }

    /// <summary>
    /// El efectivo que hay en la caja abierta de quien reparte, para avisar antes
    /// de registrar; <c>null</c> si no tiene caja abierta. La pantalla no lo muestra.
    /// </summary>
    public async Task<decimal?> CashOnHandAsync(CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Critical, NoPayoutMessage);
        if (session.Id is not { } holder) return null;
        return (await cash.GetSnapshotAsync(PropertyId, holder, ct)).Active?.ExpectedCash;
    }

    public async Task<TipPayoutView> PayoutAsync(DateOnly day, TipPayoutMethod method, IReadOnlyCollection<TipShare> shares, Guid command,
        CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Critical, NoPayoutMessage);
        var staff = new CashStaffCard(session.Id?.ToString() ?? "", string.IsNullOrWhiteSpace(session.FullName) ? "Usuario actual" : session.FullName);
        return await tips.PayoutAsync(PropertyId, day, method, shares, command, staff, ct);
    }

    private TableView Changed(TableView view)
    {
        live.Publish(PropertyId, LiveFeed.Tables, except: this);
        return view;
    }

    private Guid PropertyId => tenant.PropertyId ?? throw new InvalidOperationException("No hay una propiedad activa.");

    private async Task RequireAsync(AccessLevel level, string message)
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Restaurant, level))
            throw new InvalidOperationException(message);
    }
}
