using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.TableService.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Restaurant.TableService.Services;

/// <summary>Las mesas físicas de un grupo: en cuántas se sienta y cuáles se juntan ya con gente.</summary>
public sealed class TableJoinStore(IDbContextFactory<AppDbContext> factory, TimeProvider clock, ILogger<TableJoinStore> log)
{
    public const int MaxPeople = 40;
    private const int MaxDietaryNotes = 500;

    public const string PaidMessage = "Una de esas mesas ya pagó y quedó libre: no se puede juntar.";
    public const string JoinedMessage = "Estas mesas ya estaban sentadas cuando se juntaron: cada una sigue con las personas que tenía.";

    /// <summary>Las mesas de un grupo como se guardan, o el aviso si no caben así.</summary>
    internal static string SizesFor(int people, int tables)
    {
        var fewest = TableLayout.Fewest(people);
        var most = TableLayout.Most(people);

        if (tables < fewest || tables > most)
            throw new InvalidOperationException(fewest == most ? $"Para {people} usa {TableServiceText.Count(most, "mesa", "mesas")}." : $"Para {people} personas usa entre {fewest} y {most} mesas.");

        return TableLayout.Format(TableLayout.Split(people, tables));
    }

    /// <summary>Cambia en cuántas mesas físicas se sienta un grupo. Las sillas y la comanda no cambian.</summary>
    public async Task<TableView> ArrangeAsync(Guid propertyId, Guid reservationId, int tables, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await DbLocks.BeginAsync(db, DbLocks.Table(reservationId), ct);
        var table = await TableOrderStore.TableAsync(db, propertyId, reservationId, ct);

        if (await TableOrderStore.IsReleasedAsync(db, propertyId, table, ct))
            throw new InvalidOperationException(TableOrderStore.ReleasedMessage);

        if (await db.RestaurantReservations.AnyAsync(r => r.JoinedIntoId == reservationId, ct))
            throw new InvalidOperationException(JoinedMessage);

        table.TableSizes = SizesFor(table.PartySize, tables);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (await TableOrderStore.ReadAsync(db, propertyId, reservationId, ct))!;
    }

    /// <summary>
    /// Junta mesas ya sentadas en la primera: las sillas se numeran de corrido y cada platillo, alergia y cuenta cobrada sigue con
    /// su silla. Lo que falta por pagar queda en una cuenta por mesa o en una sola.
    /// </summary>
    public async Task<TableView> JoinAsync(Guid propertyId, IReadOnlyList<Guid> reservations, bool oneCheck, CancellationToken ct = default)
    {
        var ids = reservations.Distinct().ToList();

        if (ids.Count < 2)
            throw new InvalidOperationException("Elige al menos dos mesas para juntarlas.");

        for (var attempt = 1; ; attempt++)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            foreach (var id in ids.Order())
                await DbLocks.AcquireAsync(db, DbLocks.Table(id), ct);

            var tables = await TablesAsync(db, propertyId, ids, ct);
            var host = tables[0];

            try
            {
                await MoveAsync(db, propertyId, tables, ct);
                var view = (await TableOrderStore.ReadAsync(db, propertyId, host.Id, ct))!;

                if (view.Lines.Any(l => l.State != TableLineState.Cancelled && !view.Checks.Any(c => c.IsClosed && c.Id == l.CheckId)))
                    await TableCheckStore.RebuildAsync(db, propertyId, view, new(oneCheck ? SplitMode.One : SplitMode.Tables), clock.GetUtcNow().UtcDateTime, ct);

                await tx.CommitAsync(ct);
            }
            catch (DbUpdateException ex) when (attempt < TableCheckStore.CodeAttempts && TableCheckStore.IsDuplicate(ex))
            {
                log.LogWarning(ex, "Folio de cuenta tomado al juntar mesas; reintento {Attempt}.", attempt);
                continue;
            }

            log.LogInformation("Se juntaron {Tables} mesas en {ReservationId}: {People} personas.", tables.Count, host.Id, host.PartySize);
            return (await TableOrderStore.ReadAsync(db, propertyId, host.Id, ct))!;
        }
    }

    /// <summary>Las mesas elegidas, en su orden, si se pueden juntar.</summary>
    private static async Task<List<E.RestaurantReservation>> TablesAsync(AppDbContext db, Guid propertyId, IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        var tables = new List<E.RestaurantReservation>();

        foreach (var id in ids)
        {
            var table = await TableOrderStore.TableAsync(db, propertyId, id, ct);

            if (await TableOrderStore.IsReleasedAsync(db, propertyId, table, ct))
                throw new InvalidOperationException(PaidMessage);

            if (table.Status != TableStatus.Seated)
                throw new InvalidOperationException($"La mesa de {table.GuestName} todavía no está sentada.");

            tables.Add(table);
        }

        if (tables.Exists(t => t.RestaurantId != tables[0].RestaurantId || t.ReservationDate != tables[0].ReservationDate))
            throw new InvalidOperationException("Solo se juntan mesas del mismo restaurante y del mismo día.");

        if (tables.Sum(t => t.PartySize) > MaxPeople)
            throw new InvalidOperationException($"Juntas pasan de {MaxPeople} personas. Déjalas en dos grupos.");

        if (tables.Sum(t => TableLayout.Of(t.TableSizes, t.PartySize).Count) > TableLayout.MaxTables)
            throw new InvalidOperationException($"Se juntan hasta {TableLayout.MaxTables} mesas.");

        return tables;
    }

    private static async Task MoveAsync(AppDbContext db, Guid propertyId, List<E.RestaurantReservation> tables, CancellationToken ct)
    {
        var host = tables[0];
        var ids = tables.Select(t => t.Id).ToList();
        var flags = await db.ReservationDietFlags.AsNoTracking().Where(f => ids.Contains(f.RestaurantReservationId)).ToListAsync(ct);
        var allergies = new HashSet<(int Seat, DietFlag Flag)>();
        var sizes = new List<int>();
        var notes = tables.Where(t => !string.IsNullOrWhiteSpace(t.DietaryNotes)).Select(t => $"{t.GuestName}: {t.DietaryNotes!.Trim()}").ToList();
        var offset = 0;

        foreach (var table in tables)
        {
            var people = table.PartySize;

            foreach (var flag in flags.Where(f => f.RestaurantReservationId == table.Id))
                foreach (var seat in flag.Seat == 0 ? Enumerable.Range(1, people) : [flag.Seat])
                    allergies.Add((seat + offset, flag.Flag));

            sizes.AddRange(TableLayout.Of(table.TableSizes, people));

            if (table != host)
                await AbsorbAsync(db, propertyId, host.Id, table, offset, ct);

            offset += people;
        }

        await db.ReservationDietFlags.Where(f => ids.Contains(f.RestaurantReservationId)).ExecuteDeleteAsync(ct);
        db.ReservationDietFlags.AddRange(allergies.Select(a => new E.ReservationDietFlag { RestaurantReservationId = host.Id, Seat = a.Seat, Flag = a.Flag }));

        host.PartySize = offset;
        host.TableSizes = TableLayout.Format(sizes);
        host.DietaryNotes = notes.Count == 0 ? null : InputSanitizer.Text(string.Join(" · ", notes), MaxDietaryNotes);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Pasa una mesa a la que la recibe, con su comanda, sus cuentas cobradas y los grupos que ya se le habían juntado.</summary>
    private static async Task AbsorbAsync(AppDbContext db, Guid propertyId, Guid host, E.RestaurantReservation table, int offset, CancellationToken ct)
    {
        var earlier = await db.RestaurantReservations.Where(r => r.JoinedIntoId == table.Id).ToListAsync(ct);

        foreach (var group in earlier)
        {
            group.JoinedIntoId = host;
            group.JoinedFirstSeat += offset;
        }

        table.PartySize -= earlier.Sum(g => g.PartySize);
        table.TableSizes = null;
        table.Status = TableStatus.Released;
        table.JoinedIntoId = host;
        table.JoinedFirstSeat = offset + 1;

        var checks = await db.TableChecks.IgnoreQueryFilters().Where(c => c.RestaurantReservationId == table.Id && c.PropertyId == propertyId).ToListAsync(ct);

        foreach (var check in checks)
        {
            check.RestaurantReservationId = host;
            check.Label = TableCheckRules.MovedLabel(check.Label, offset);
        }

        await db.TableOrderLines.IgnoreQueryFilters().Where(l => l.RestaurantReservationId == table.Id && l.PropertyId == propertyId)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.RestaurantReservationId, host).SetProperty(l => l.Seat, l => l.Seat + offset), ct);
    }
}
