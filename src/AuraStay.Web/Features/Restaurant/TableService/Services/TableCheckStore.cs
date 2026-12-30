using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using AuraStay.Web.Features.Restaurant.TableService.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Restaurant.TableService.Services;

/// <summary>
/// Las cuentas de la mesa contra SQL Server: repartirla y cobrar cada cuenta,
/// al folio o en la caja abierta en recepción.
/// </summary>
public sealed class TableCheckStore(IDbContextFactory<AppDbContext> factory, TimeProvider clock, ILogger<TableCheckStore> log)
{
    internal const int CodeAttempts = 4;

    public const string SeveralStaysMessage = "En esta cuenta hay más de una estancia: repártela por mesa para cargar cada parte a su folio.";

    public const string RaceMessage = "Alguien más cobró o cambió esta cuenta hace un instante. Actualiza la mesa.";

    /// <summary>
    /// Reparte lo que queda por pagar. Las cuentas abiertas se rehacen; las
    /// cobradas no se tocan.
    /// </summary>
    public async Task<TableView> SplitAsync(Guid propertyId, Guid reservationId, SplitRequest request, CancellationToken ct = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            await using var tx = await DbLocks.BeginAsync(db, DbLocks.Table(reservationId), ct);
            var view = await TableOrderStore.ReadAsync(db, propertyId, reservationId, ct)
                ?? throw new InvalidOperationException("Esa mesa no existe.");

            try
            {
                await RebuildAsync(db, propertyId, view, request, clock.GetUtcNow().UtcDateTime, ct);
                await tx.CommitAsync(ct);
            }
            catch (DbUpdateException ex) when (attempt < CodeAttempts && IsDuplicate(ex))
            {
                log.LogWarning(ex, "Folio de cuenta tomado por otra mesa; reintento {Attempt}.", attempt);
                continue;
            }

            return (await TableOrderStore.ReadAsync(db, propertyId, reservationId, ct))!;
        }
    }

    /// <summary>
    /// Rehace las cuentas abiertas de una mesa según el reparto, dentro de la transacción que ya tiene el turno de la mesa.
    /// </summary>
    internal static async Task RebuildAsync(AppDbContext db, Guid propertyId, TableView view, SplitRequest request, DateTime now, CancellationToken ct)
    {
        var closed = view.Checks.Where(c => c.IsClosed).Select(c => c.Id).ToHashSet();
        var open = view.Lines.Where(l => l.State != TableLineState.Cancelled && (l.CheckId is null || !closed.Contains(l.CheckId.Value))).ToList();
        var plan = TableCheckRules.Plan(request, [.. open.Select(l => l.Seat)], view);

        var stale = view.Checks.Where(c => !c.IsClosed).Select(c => c.Id).ToList();
        await db.TableOrderLines.IgnoreQueryFilters()
            .Where(l => l.RestaurantReservationId == view.ReservationId && l.TableCheckId != null && stale.Contains(l.TableCheckId.Value))
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.TableCheckId, (Guid?)null), ct);
        await db.TableChecks.IgnoreQueryFilters().Where(c => stale.Contains(c.Id)).ExecuteDeleteAsync(ct);

        var codes = await db.TableChecks.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.PropertyId == propertyId).Select(c => c.Code).ToListAsync(ct);

        foreach (var (label, seats) in plan)
        {
            var code = TableCheckRules.NextCode(codes);
            codes.Add(code);

            var check = new E.TableCheck
            {
                Id = Guid.CreateVersion7(),
                PropertyId = propertyId,
                RestaurantReservationId = view.ReservationId,
                Code = code,
                Label = label,
                Billing = view.FolioOf(seats) is null ? TableCheckBilling.Pos : TableCheckBilling.Room,
                CreatedAtUtc = now
            };

            db.TableChecks.Add(check);
            await db.SaveChangesAsync(ct);

            var ids = open.Where(l => seats.Contains(l.Seat)).Select(l => l.Id).ToList();
            await db.TableOrderLines.IgnoreQueryFilters().Where(l => ids.Contains(l.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.TableCheckId, check.Id), ct);
        }
    }

    /// <summary>
    /// Cobra una cuenta. Al folio suma el consumo a la estancia; en terminal o
    /// en efectivo deja el cobro y la propina en la caja abierta en recepción.
    /// </summary>
    public async Task<TableView> PayAsync(Guid propertyId, Guid checkId, CheckPayment payment, Guid? staffUserId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        var table = await db.TableChecks.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.Id == checkId && c.PropertyId == propertyId)
            .Select(c => (Guid?)c.RestaurantReservationId)
            .FirstOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("Esa cuenta ya no existe.");

        await using var tx = await DbLocks.BeginAsync(db, DbLocks.Table(table), ct);

        var check = await db.TableChecks.IgnoreQueryFilters()
            .Include(c => c.Reservation)
            .FirstOrDefaultAsync(c => c.Id == checkId && c.PropertyId == propertyId, ct)
            ?? throw new InvalidOperationException("Esa cuenta ya no existe.");

        if (check.ClosedAtUtc is not null)
            throw new InvalidOperationException($"La cuenta {check.Code} ya se cobró.");

        var lines = await db.TableOrderLines.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.TableCheckId == checkId && l.State != TableLineState.Cancelled)
            .ToListAsync(ct);

        if (lines.Count == 0)
            throw new InvalidOperationException("La cuenta no tiene nada que cobrar.");

        if (lines.Any(l => l.State != TableLineState.Served))
            throw new InvalidOperationException("Se cobra cuando todo lo de la cuenta esté servido.");

        var subtotal = lines.Sum(l => l.UnitPrice * l.Quantity);
        var (tipCard, tipCash) = TableCheckRules.Tip(payment, subtotal);
        var now = clock.GetUtcNow().UtcDateTime;
        var reference = InputSanitizer.Text(payment.Reference, 150);
        var currency = await db.Properties.AsNoTracking().Where(p => p.Id == propertyId).Select(p => p.DefaultCurrency).FirstOrDefaultAsync(ct) ?? "MXN";

        var shift = await CashShiftStamp.ForAsync(db, propertyId, staffUserId, PaymentProvider.Cash, ct);
        var needsDesk = payment.Billing != TableCheckBilling.Room || tipCash > 0;

        if (needsDesk && shift is null)
            throw new InvalidOperationException("No tienes tu caja abierta. Ábrela en Pagos para cobrar en la mesa.");

        E.Payment Movement(PaymentType type, PaymentProvider provider, decimal amount) => new()
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            TableCheckId = check.Id,
            Provider = provider,
            ProviderPaymentRef = reference,
            PaymentType = type,
            Amount = amount,
            Currency = currency,
            Status = PaymentStatus.Succeeded,
            RecordedByUserId = staffUserId,
            PaidAtUtc = now,
            CashShiftId = shift
        };

        if (payment.Billing == TableCheckBilling.Room)
        {
            var view = (await TableOrderStore.ReadAsync(db, propertyId, table, ct))!;
            var seats = lines.Select(l => l.Seat).ToList();

            if (view.FolioOf(seats) is null && seats.Exists(s => view.GroupOf(s).BookingId is not null))
                throw new InvalidOperationException(SeveralStaysMessage);

            var booking = view.FolioOf(seats)?.BookingId is { } bookingId
                ? await db.Bookings.IgnoreQueryFilters().FirstOrDefaultAsync(b => b.Id == bookingId && b.PropertyId == propertyId, ct)
                : null;

            if (booking is null)
                throw new InvalidOperationException("Solo se carga al folio la mesa de un hospedado.");

            if (booking.Status != BookingStatus.CheckedIn)
                throw new InvalidOperationException($"La reserva {booking.BookingCode} no está en casa: cobra la cuenta en la mesa.");

            booking.ServicesAmount = Math.Round(booking.ServicesAmount + subtotal, 2);
            booking.TotalAmount = Math.Round(booking.TotalAmount + subtotal, 2);
            booking.UpdatedAtUtc = now;
            check.ChargeReference = check.Code;
        }
        else
        {
            var paid = Movement(PaymentType.Full, payment.Billing == TableCheckBilling.Pos ? PaymentProvider.PosTerminal : PaymentProvider.Cash, subtotal);
            db.Payments.Add(paid);
            check.PaymentId = paid.Id;
        }

        if (tipCard + tipCash > 0)
        {
            var tip = Movement(PaymentType.Tip, tipCard > 0 ? PaymentProvider.PosTerminal : PaymentProvider.Cash, tipCard + tipCash);
            db.Payments.Add(tip);
            check.TipPaymentId = tip.Id;
        }

        check.Billing = payment.Billing;
        check.Total = subtotal;
        check.TipCard = tipCard;
        check.TipCash = tipCash;
        check.ClosedAtUtc = now;
        check.ClosedByUserId = staffUserId;

        var owed = await db.TableOrderLines.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(l => l.RestaurantReservationId == table && l.State != TableLineState.Cancelled && l.TableCheckId != checkId
                && (l.Check == null || l.Check.ClosedAtUtc == null), ct);

        if (!owed && check.Reservation is { Status: TableStatus.Seated } reservation)
            reservation.Status = TableStatus.Released;

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            log.LogWarning(ex, "Cobro de la cuenta {Code} cruzado con otro.", check.Code);
            throw new InvalidOperationException(RaceMessage);
        }

        log.LogInformation("Cuenta {Code} cobrada: {Billing}, consumo {Subtotal}, propina {Tip}.", check.Code, payment.Billing, subtotal, tipCard + tipCash);
        return (await TableOrderStore.ReadAsync(db, propertyId, check.RestaurantReservationId, ct))!;
    }

    internal static bool IsDuplicate(DbUpdateException ex) =>
        ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 };
}
