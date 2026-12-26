using System.Security.Claims;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Ui.Empty;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Availability.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;

namespace AuraStay.Web.Features.Hospitality.Availability.Services;

/// <summary>
/// Disponibilidad contra SQL Server: la cinta del calendario, los conflictos
/// y los bloqueos manuales, con la sesión y sus permisos.
/// </summary>
public sealed class AvailabilityService(
    IBookingStore bookings,
    ManualBlockStore store,
    ITenantContext tenant,
    SessionUser session,
    PrincipalAccessor principal,
    AccessGrantCache grants)
{
    private IReadOnlyList<Unit> _units = [];
    private IReadOnlyList<ManualBlock> _blocks = [];

    public DateOnly Today => bookings.Today;

    public IReadOnlyList<Unit> Units => _units;

    /// <summary>Familias presentes, para no ofrecer un filtro que no filtra nada.</summary>
    public IReadOnlyList<UnitFamily> Families => [.. _units.Select(u => u.Family()).Distinct().OrderBy(f => f)];

    /// <summary>Los bloqueos de la última carga.</summary>
    public IReadOnlyList<ManualBlock> Blocks => _blocks;

    public ManualBlock? FindBlock(Guid id) => _blocks.FirstOrDefault(b => b.Id == id);

    /// <summary>Si la sesión puede crear, editar o liberar bloqueos. Solo para la pantalla.</summary>
    public async Task<bool> CanEditAsync() =>
        principal.Current is { } user && (await grants.ForAsync(user)).Allows(ModuleAccess.Bookings, AccessLevel.Edit);

    /// <summary>Lee las unidades y todos los bloqueos de la propiedad.</summary>
    public async Task LoadAsync(CancellationToken ct = default)
    {
        await RequireViewAsync();
        _units = await bookings.GetUnitsAsync(ct);
        await RefreshBlocksAsync(ct);
    }

    public async Task RefreshBlocksAsync(CancellationToken ct = default)
    {
        await RequireViewAsync();
        _blocks = await store.BlocksAsync(PropertyId, ct: ct);
    }

    /// <summary>Ocupación real desde <paramref name="since"/> para el selector de bloqueos, independiente de los filtros de la vista.</summary>
    public async Task<IReadOnlyList<BlockCalendarPeriod>> BlockCalendarAsync(DateOnly since, CancellationToken ct = default)
    {
        await RequireViewAsync();
        var reservations = await bookings.QueryAsync(new BookingFilter
        {
            Preset = DateRangePreset.Custom, CustomFrom = since, CustomTo = DateOnly.MaxValue
        }, ct);
        var blocks = await store.BlocksAsync(PropertyId, since, ct: ct);
        var holds = await store.HoldsAsync(PropertyId, since, DateOnly.MaxValue, ct);
        return
        [
            .. reservations.Where(b => b.Status is BookingStatus.Pending or BookingStatus.Confirmed or BookingStatus.CheckedIn)
                .Select(b => new BlockCalendarPeriod(b.Id, b.UnitName, b.CheckIn, b.CheckOut, b.Status.ToString())),
            .. blocks.Select(b => new BlockCalendarPeriod(b.Id, b.UnitName, b.From, b.To, "Blocked")),
            .. holds.Select(h => new BlockCalendarPeriod(h.Id, h.UnitName, h.From, h.To, "Held"))
        ];
    }

    /// <summary>
    /// Todo lo que la vista pinta para una ventana: columnas de día con su
    /// ocupación, filas de unidad con sus barras, y el resumen.
    /// </summary>
    public async Task<TapeChartData> BuildChartAsync(AvailabilityFilter filter, CancellationToken ct = default)
    {
        await RequireViewAsync();
        if (_units.Count == 0) _units = await bookings.GetUnitsAsync(ct);

        var inWindow = await bookings.QueryAsync(new BookingFilter
        {
            Preset = DateRangePreset.Custom,
            CustomFrom = filter.Anchor,
            CustomTo = filter.LastDay
        }, ct);

        var live = inWindow.Where(b => b.Status is not BookingStatus.Cancelled).ToList();

        _blocks = await store.BlocksAsync(PropertyId, ct: ct);
        var holds = await store.HoldsAsync(PropertyId, filter.Anchor, filter.EndExclusive, ct);

        return TapeChartBuilder.Build(filter, _units, live, _blocks, holds, Today, DateTime.Now);
    }

    public async Task<IReadOnlyList<string>> FindConflictsAsync(string unitName, DateOnly from, DateOnly to,
        CancellationToken ct = default, Guid? ignoreBlockId = null)
    {
        await RequireViewAsync();
        return await store.ConflictsAsync(PropertyId, unitName, from, to, ignoreBlockId, ct);
    }

    /// <summary>El mismo bloqueo en una o varias unidades, todo o nada.</summary>
    public async Task<BlockBatchResult> CreateBlocksAsync(IReadOnlyList<string> unitNames, DateOnly from, DateOnly to,
        BlockKind kind, string? note, bool exportToIcal, string? createdBy = null, CancellationToken ct = default)
    {
        if (await EditorAsync() is not { } actor)
            return new BlockBatchResult([], [NoEditMessage]);

        var result = await store.CreateManyAsync(PropertyId, unitNames, from, to, kind, note, exportToIcal, actor, ct);
        if (result.Succeeded) await RefreshBlocksAsync(ct);
        return result;
    }

    public async Task<BlockBatchResult> UpdateBlockAsync(Guid id, DateOnly from, DateOnly to, BlockKind kind,
        string? note, bool exportToIcal, CancellationToken ct = default)
    {
        if (await EditorAsync() is not { } actor)
            return new BlockBatchResult([], [NoEditMessage]);

        var result = await store.UpdateAsync(PropertyId, id, from, to, kind, note, exportToIcal, actor, ct);
        if (result.Succeeded) await RefreshBlocksAsync(ct);
        return result;
    }

    /// <summary>Devuelve la unidad a la venta. <c>false</c> si no se pudo.</summary>
    public async Task<bool> ReleaseBlockAsync(Guid id, CancellationToken ct = default)
    {
        if (await EditorAsync() is not { } actor) return false;

        bool released;
        try { released = await store.ReleaseAsync(PropertyId, id, Today, actor, ct); }
        catch (InvalidOperationException ex) when (ex.IsExplained()) { return false; }

        if (released) await RefreshBlocksAsync(ct);
        return released;
    }

    public const string NoEditMessage = "Tu perfil permite ver la disponibilidad, pero no bloquear ni liberar fechas.";

    private Guid PropertyId => tenant.PropertyId ?? throw new InvalidOperationException("No hay una propiedad activa.");

    private async Task RequireViewAsync()
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Bookings, AccessLevel.View))
            throw new InvalidOperationException("Tu perfil no permite ver la disponibilidad.");
    }

    private async Task<BlockActor?> EditorAsync()
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Bookings, AccessLevel.Edit))
            return null;
        if (session.Id is not { } id) return null;
        return new BlockActor(id, string.IsNullOrWhiteSpace(session.FullName) ? "Usuario" : session.FullName!,
            user.FindFirstValue(ClaimTypes.Role) ?? "");
    }
}
