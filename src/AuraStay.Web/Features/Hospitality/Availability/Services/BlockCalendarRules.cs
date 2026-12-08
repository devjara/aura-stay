using AuraStay.Web.Features.Hospitality.Availability.Models;

namespace AuraStay.Web.Features.Hospitality.Availability.Services;

/// <summary>Filtra la ocupación de las unidades elegidas sin contar el bloqueo editado.</summary>
public static class BlockCalendarRules
{
    public static IReadOnlyList<BlockCalendarPeriod> ForUnits(IEnumerable<BlockCalendarPeriod> periods,
        IReadOnlyList<string> unitNames, Guid? editingId = null) =>
        [.. periods.Where(p => unitNames.Contains(p.UnitName, StringComparer.Ordinal) && p.Id != editingId)];
}
