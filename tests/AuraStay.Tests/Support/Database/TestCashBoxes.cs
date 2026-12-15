using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Support.Database;

/// <summary>
/// Cajitas abiertas para las pruebas que cobran o devuelven en efectivo: sin la suya abierta, nadie mueve efectivo.
/// </summary>
public static class TestCashBoxes
{
    /// <summary>La cajita abierta de esa persona; si no tiene, le abre una.</summary>
    public static async Task<Guid> EnsureOpenAsync(SqlTestDatabase database, Guid holder, decimal openingFloat = 500m)
    {
        await using var db = database.CreateContext();

        if (await db.CashShifts.IgnoreQueryFilters()
                .Where(s => s.PropertyId == SeedIds.Property && s.Status == CashShiftStatus.Open && s.OpenedByUserId == holder)
                .Select(s => (Guid?)s.Id)
                .FirstOrDefaultAsync() is { } open)
            return open;

        var name = await db.Users.IgnoreQueryFilters().Where(u => u.Id == holder).Select(u => u.FullName).FirstAsync();
        var now = DateTime.UtcNow;

        var shift = new E.CashShift
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            Code = $"T-{Guid.NewGuid():N}"[..20],
            CommandId = Guid.NewGuid(),
            Status = CashShiftStatus.Open,
            OpeningFloat = openingFloat,
            OpenedByUserId = holder,
            OpenedByName = name,
            OpenedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.CashShifts.Add(shift);
        await db.SaveChangesAsync();
        return shift.Id;
    }

    /// <summary>Cierra a mano todas las cajitas abiertas que dejaran otras pruebas.</summary>
    public static async Task CloseAllAsync(SqlTestDatabase database)
    {
        await using var db = database.CreateContext();
        var now = DateTime.UtcNow;

        await db.CashShifts.IgnoreQueryFilters()
            .Where(s => s.PropertyId == SeedIds.Property && s.Status == CashShiftStatus.Open)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, CashShiftStatus.Closed).SetProperty(x => x.ClosedAtUtc, now));
    }
}
