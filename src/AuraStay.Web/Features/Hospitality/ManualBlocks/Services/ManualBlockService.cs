using AuraStay.Web.Features.Hospitality.Availability.Models;
using AuraStay.Web.Features.Hospitality.Availability.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.ManualBlocks.Models;

namespace AuraStay.Web.Features.Hospitality.ManualBlocks.Services;

/// <summary>
/// Lista, filtra y mide los bloqueos manuales para la pantalla de operación,
/// contra SQL Server.
/// </summary>
/// <remarks>
/// <b>No guarda bloqueos.</b> El dueño es <see cref="AvailabilityService"/>,
/// el mismo que pinta la cinta de Disponibilidad: liberar aquí se ve allí, y
/// la regla de todo-o-nada y los permisos son los mismos desde las dos
/// pantallas. Este servicio solo añade filtro, orden y KPIs.
/// </remarks>
public sealed class ManualBlockService(AvailabilityService availability)
{
    public DateOnly Today => availability.Today;

    public IReadOnlyList<Unit> Units => availability.Units;

    /// <summary>Unidades y bloqueos de la propiedad. Llamarlo al abrir la pantalla.</summary>
    public Task LoadAsync(CancellationToken ct = default) => availability.LoadAsync(ct);

    public Task<bool> CanEditAsync() => availability.CanEditAsync();

    /// <summary>
    /// Bloqueos que pasan el filtro: lo que está en curso primero, luego lo
    /// próximo por cercanía, y el historial al final del más reciente al más antiguo.
    /// </summary>
    public async Task<IReadOnlyList<ManualBlock>> QueryAsync(ManualBlockFilter filter, CancellationToken ct = default)
    {
        await availability.RefreshBlocksAsync(ct);
        return ManualBlockRules.Query(availability.Blocks, filter, Today);
    }

    /// <summary>Las cuatro cifras de la cabecera, siempre sobre el total y no sobre lo filtrado.</summary>
    public ManualBlockKpis CalculateKpis() => ManualBlockRules.Kpis(availability.Blocks, Today);

    public string MonthLabel => ManualBlockRules.MonthLabel(Today);

    public ManualBlock? FindBlock(Guid id) => availability.FindBlock(id);

    public Task<BlockBatchResult> CreateManyAsync(IReadOnlyList<string> unitNames, DateOnly from, DateOnly to,
        BlockKind kind, string? note, bool exportToIcal, string createdBy, CancellationToken ct = default) =>
        availability.CreateBlocksAsync(unitNames, from, to, kind, note, exportToIcal, createdBy, ct);

    public Task<BlockBatchResult> UpdateAsync(Guid id, DateOnly from, DateOnly to, BlockKind kind, string? note,
        bool exportToIcal, CancellationToken ct = default) =>
        availability.UpdateBlockAsync(id, from, to, kind, note, exportToIcal, ct);

    public Task<bool> ReleaseAsync(Guid id, CancellationToken ct = default) =>
        availability.ReleaseBlockAsync(id, ct);
}
