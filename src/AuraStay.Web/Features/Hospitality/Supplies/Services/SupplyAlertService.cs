using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Supplies.Models;
using AuraStay.Web.Features.Notifications.Center.Services;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Hospitality.Supplies.Services;

/// <summary>
/// Avisa cuando un insumo cae a su mínimo o se agota.
/// </summary>
public sealed class SupplyAlertService(IDbContextFactory<AppDbContext> dbFactory, IStaffAlerts alerts, ILogger<SupplyAlertService> log)
{
    public const string Event = "ops.supply_low";

    /// <summary>
    /// Compara lo que había con lo que quedó guardado y avisa de los insumos que cruzaron el límite.
    /// </summary>
    public async Task CheckAsync(IReadOnlyCollection<(Guid ItemId, decimal Before)> changes, CancellationToken ct = default)
    {
        if (changes.Count == 0) return;

        try
        {
            var ids = changes.Select(c => c.ItemId).ToArray();
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            var items = await db.SupplyItems.AsNoTracking()
                .Where(x => ids.Contains(x.Id) && x.IsActive)
                .ToDictionaryAsync(x => x.Id, ct);

            foreach (var (itemId, before) in changes)
            {
                if (!items.TryGetValue(itemId, out var item)) continue;
                if (AlertFor(item.Id, item.Name, item.Sku, SupplyLabels.Unit(SupplyRules.ToView(item.Measure)), before, item.Stock, item.Minimum) is { } alert)
                    await alerts.RaiseAsync(item.PropertyId, alert, ct);
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.LogError(ex, "No se pudo revisar si {Count} insumos quedaron en mínimo.", changes.Count);
        }
    }

    /// <summary>
    /// El aviso de un insumo, solo si esta vez cruzó el límite: seguir bajo no avisa otra vez.
    /// </summary>
    public static StaffAlert? AlertFor(Guid id, string name, string sku, string unit, decimal before, decimal after, decimal minimum)
    {
        var exhausted = after == 0 && before > 0;
        var low = after <= minimum && before > minimum;
        if (!exhausted && !low) return null;

        return new StaffAlert(Event,
            exhausted ? $"Insumo agotado · {name}" : $"Insumo en mínimo · {name}",
            exhausted ? $"Ya no queda {name}. El mínimo es {SupplyLabels.Quantity(minimum)} {unit}."
                : $"Quedan {SupplyLabels.Quantity(after)} {unit} de {name}. El mínimo es {SupplyLabels.Quantity(minimum)}.",
            sku, id, new { sku, name, stock = after, minimum, unit });
    }
}
