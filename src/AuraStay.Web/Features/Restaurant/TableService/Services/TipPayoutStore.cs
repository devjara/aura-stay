using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Payments.Models;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using AuraStay.Web.Features.Restaurant.TableService.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Restaurant.TableService.Services;

/// <summary>
/// Las propinas de un día y el reparto del encargado. El efectivo sale de la
/// caja por <see cref="CashShiftStore.RegisterOutflowAsync"/>, así que el
/// reparto respeta sus reglas: caja abierta y efectivo suficiente.
/// </summary>
public sealed class TipPayoutStore(IDbContextFactory<AppDbContext> factory, CashShiftStore cash, TimeProvider clock, ILogger<TipPayoutStore> log)
{
    public const string Concept = "Reparto de propinas";

    /// <summary>Lo que dejó cada cuenta cerrada del día y lo ya repartido.</summary>
    public async Task<TipDay> DayAsync(Guid propertyId, DateOnly day, CancellationToken ct = default)
    {
        var (lines, payouts) = await ReadAsync(propertyId, day, day, ct);
        return new TipDay(day, lines, payouts);
    }

    /// <summary>Lo mismo entre dos días, dentro de los últimos <see cref="TipRange.MaxDays"/>.</summary>
    public async Task<TipRange> RangeAsync(Guid propertyId, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        if (TipRange.Problem(from, to, DateOnly.FromDateTime(clock.GetLocalNow().DateTime)) is { } problem)
            throw new InvalidOperationException(problem);

        var (lines, payouts) = await ReadAsync(propertyId, from, to, ct);
        return new TipRange(from, to, [.. lines.Reverse()], [.. payouts.Reverse()]);
    }

    private async Task<(IReadOnlyList<TipLine> Lines, IReadOnlyList<TipPayoutView> Payouts)> ReadAsync(Guid propertyId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        var start = TimeZoneInfo.ConvertTimeToUtc(from.ToDateTime(TimeOnly.MinValue), clock.LocalTimeZone);
        var end = TimeZoneInfo.ConvertTimeToUtc(to.AddDays(1).ToDateTime(TimeOnly.MinValue), clock.LocalTimeZone);

        var lines = await (
            from c in db.TableChecks.IgnoreQueryFilters().AsNoTracking()
            join r in db.RestaurantReservations.AsNoTracking() on c.RestaurantReservationId equals r.Id
            join u in db.Users.IgnoreQueryFilters().AsNoTracking() on c.ClosedByUserId equals u.Id into staff
            from u in staff.DefaultIfEmpty()
            where c.PropertyId == propertyId && c.ClosedAtUtc >= start && c.ClosedAtUtc < end && (c.TipCard > 0 || c.TipCash > 0)
            orderby c.ClosedAtUtc
            select new TipLine(c.Id, c.Code, r.GuestName + (c.Label == "Mesa completa" ? "" : " · " + c.Label), c.ClosedAtUtc!.Value,
                c.ClosedByUserId, u != null ? u.FullName : "Sin registrar", c.TipCard, c.TipCash))
            .ToListAsync(ct);

        var payouts = await db.TipPayouts.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.PropertyId == propertyId && p.ServiceDate >= from && p.ServiceDate <= to)
            .OrderBy(p => p.CreatedAtUtc)
            .Select(p => new TipPayoutView(p.Id, p.CreatedAtUtc, p.Method, p.Total, p.CashOutflowId,
                p.Shares.OrderBy(s => s.Name).Select(s => new TipShare(s.UserId, s.Name, s.Amount)).ToList()))
            .ToListAsync(ct);

        return (lines, payouts);
    }

    /// <summary>
    /// El equipo activo de la propiedad, con las cuentas que cerró ese día y
    /// la propina que dejaron; primero quien más cerró.
    /// </summary>
    public async Task<IReadOnlyList<StaffOption>> StaffAsync(Guid propertyId, TipDay day, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var users = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.PropertyId == propertyId && u.IsActive)
            .Select(u => new { u.Id, u.FullName, u.Role })
            .ToListAsync(ct);

        return
        [
            .. users.Select(u =>
                {
                    var own = day.Lines.Where(l => l.ServedBy == u.Id).ToList();
                    return new StaffOption(u.Id, string.IsNullOrWhiteSpace(u.FullName) ? "Sin nombre" : u.FullName,
                        own.Count > 0 ? $"{own.Count} {(own.Count == 1 ? "cuenta" : "cuentas")} cobradas" : "Sin cuentas hoy",
                        own.Count, own.Sum(l => l.Card + l.Cash));
                })
                .OrderByDescending(s => s.Checks).ThenBy(s => s.Name)
        ];
    }

    /// <summary>
    /// Registra un reparto. El mismo comando devuelve el reparto ya hecho en
    /// vez de repartir otra vez.
    /// </summary>
    public async Task<TipPayoutView> PayoutAsync(Guid propertyId, DateOnly day, TipPayoutMethod method, IReadOnlyCollection<TipShare> shares,
        Guid command, CashStaffCard registeredBy, CancellationToken ct = default)
    {
        if (await RepeatedAsync(propertyId, command, ct) is { } repeated)
            return repeated;

        if (day != DateOnly.FromDateTime(clock.GetLocalNow().DateTime))
            throw new InvalidOperationException("Solo se reparten las propinas de hoy. Actualiza la vista.");

        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await DbLocks.BeginAsync(db, DbLocks.Tips(propertyId), ct);

        if (await RepeatedAsync(propertyId, command, ct) is { } finished)
            return finished;

        var today = await DayAsync(propertyId, day, ct);
        var total = TableCheckRules.Payout(shares, today.Remaining);

        var ids = shares.Select(s => s.UserId).ToList();
        var names = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => ids.Contains(u.Id) && u.PropertyId == propertyId && u.IsActive)
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        if (names.Count != ids.Count)
            throw new InvalidOperationException("Alguien del reparto ya no está activo en la propiedad. Actualiza la vista.");

        var payer = Guid.Parse(registeredBy.Id);

        var shift = await db.CashShifts.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.PropertyId == propertyId && s.Status == CashShiftStatus.Open && s.OpenedByUserId == payer)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("No tienes tu caja abierta. Ábrela en Pagos para entregar las propinas.");

        var outflow = await cash.RegisterOutflowAsync(propertyId, shift, command, Concept, total, registeredBy,
            ct: ct, computedByServer: true);

        var payout = new E.TipPayout
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            CommandId = command,
            ServiceDate = day,
            Method = method,
            Total = total,
            CashOutflowId = outflow.Id,
            RegisteredByUserId = Guid.Parse(registeredBy.Id),
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
            Shares = [.. shares.Select(s => new E.TipPayoutShare { UserId = s.UserId, Name = names[s.UserId], Amount = s.Amount })]
        };

        db.TipPayouts.Add(payout);

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            log.LogWarning(ex, "Reparto de propinas repetido con el comando {Command}.", command);
            return await RepeatedAsync(propertyId, command, ct) ?? throw new InvalidOperationException("No se pudo registrar el reparto. Actualiza la vista.");
        }

        log.LogInformation("Reparto de propinas de {Total} del {Day}, salida de caja {Outflow}.", total, day, outflow.Id);
        return new TipPayoutView(payout.Id, payout.CreatedAtUtc, method, total, outflow.Id,
            [.. payout.Shares.OrderBy(s => s.Name).Select(s => new TipShare(s.UserId, s.Name, s.Amount))]);
    }

    private async Task<TipPayoutView?> RepeatedAsync(Guid propertyId, Guid command, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.TipPayouts.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.PropertyId == propertyId && p.CommandId == command)
            .Select(p => new TipPayoutView(p.Id, p.CreatedAtUtc, p.Method, p.Total, p.CashOutflowId,
                p.Shares.OrderBy(s => s.Name).Select(s => new TipShare(s.UserId, s.Name, s.Amount)).ToList()))
            .FirstOrDefaultAsync(ct);
    }
}
