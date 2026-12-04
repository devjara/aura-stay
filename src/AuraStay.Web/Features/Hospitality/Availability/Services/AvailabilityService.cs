using System.Security.Claims;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Availability.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;

namespace AuraStay.Web.Features.Hospitality.Availability.Services;

/// <summary>
/// Disponibilidad contra SQL Server: la cinta del calendario, los conflictos
/// y los bloqueos manuales, con la sesión y sus permisos.
/// </summary>
/// <remarks>
/// <para>
/// Sustituye a <see cref="AvailabilityMockService"/> en las pantallas, que
/// queda solo para la semilla y sus pruebas. Las reservas se piden a
/// <see cref="IBookingStore"/> (SQL), los bloqueos y retenciones a
/// <see cref="ManualBlockStore"/>: ninguna vista guarda su propia copia.
/// </para>
/// <para>
/// <b>Permisos en el servidor</b>: ver pide <c>Reservas · ver</c>; crear,
/// editar o liberar un bloqueo pide <c>Reservas · editar</c>, porque quita
/// o devuelve inventario a la venta.
/// </para>
/// <para>
/// <see cref="Units"/>, <see cref="Blocks"/> y <see cref="FindBlock"/> leen
/// lo último cargado (<see cref="LoadAsync"/>, <see cref="BuildChartAsync"/> o
/// <see cref="RefreshBlocksAsync"/>), para que las vistas los usen sin await.
/// </para>
/// </remarks>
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

        // Una cancelada no ocupa la unidad: en el calendario no existe.
        var live = inWindow.Where(b => b.Status is not BookingStatus.Cancelled).ToList();

        // Los bloqueos se releen enteros: «Libres hoy» y el punto de
        // mantenimiento miran hoy aunque la ventana sea otra.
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
    /// <param name="createdBy">Se ignora: firma el usuario de la sesión.</param>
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
        catch (InvalidOperationException) { return false; }

        if (released) await RefreshBlocksAsync(ct);
        return released;
    }

    // ──────────────────────────────── interno ────────────────────────────────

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
