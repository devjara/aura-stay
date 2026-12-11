using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Restaurant;

/// <summary>
/// Las tablas de la comanda, las cuentas y las propinas contra SQL Server:
/// lo que la base sostiene sola, sin pasar por un servicio. Cada prueba crea
/// su restaurante y su mesa y borra todo al terminar.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class TableOrderSchemaSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private readonly List<Guid> _restaurants = [];
    private readonly List<Guid> _shifts = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        var tables = db.RestaurantReservations.Where(r => _restaurants.Contains(r.RestaurantId)).Select(r => r.Id);
        await db.TableOrderLines.Where(l => tables.Contains(l.RestaurantReservationId)).ExecuteDeleteAsync();
        await db.TableChecks.Where(c => tables.Contains(c.RestaurantReservationId)).ExecuteUpdateAsync(s => s.SetProperty(c => c.PaymentId, (Guid?)null).SetProperty(c => c.TipPaymentId, (Guid?)null));
        await db.Payments.Where(p => p.TableCheckId != null && db.TableChecks.Any(c => c.Id == p.TableCheckId && tables.Contains(c.RestaurantReservationId))).ExecuteDeleteAsync();
        await db.TableChecks.Where(c => tables.Contains(c.RestaurantReservationId)).ExecuteDeleteAsync();
        await db.ReservationDietFlags.Where(f => tables.Contains(f.RestaurantReservationId)).ExecuteDeleteAsync();
        await db.RestaurantReservations.Where(r => _restaurants.Contains(r.RestaurantId)).ExecuteDeleteAsync();
        await db.Restaurants.Where(r => _restaurants.Contains(r.Id)).ExecuteDeleteAsync();
        var outflows = db.CashOutflows.Where(o => _shifts.Contains(o.CashShiftId)).Select(o => o.Id);
        await db.TipPayouts.Where(p => outflows.Contains(p.CashOutflowId)).ExecuteDeleteAsync();
        await db.CashOutflows.Where(o => _shifts.Contains(o.CashShiftId)).ExecuteDeleteAsync();
        await db.CashShifts.Where(s => _shifts.Contains(s.Id)).ExecuteDeleteAsync();
    }

    /// <summary>
    /// Una mesa de cinco se parte en dos cuentas; el cobro de la cuenta
    /// externa vive sin reserva de hospedaje, con su propina aparte.
    /// </summary>
    [Fact]
    public async Task A_table_takes_several_checks_and_a_payment_without_a_booking()
    {
        var table = await TableAsync(party: 5);
        await using var db = database.CreateContext();
        var first = Check(table, "Paga ahora", TableCheckBilling.Pos);
        var rest = Check(table, "Lo pendiente", TableCheckBilling.Cash);
        db.TableChecks.AddRange(first, rest);
        db.TableOrderLines.AddRange(Line(table, 2, 380m, first.Id), Line(table, 1, 410m, rest.Id), Line(table, 3, 290m, null));
        db.ReservationDietFlags.AddRange(
            new E.ReservationDietFlag { RestaurantReservationId = table, Seat = 3, Flag = DietFlag.Shellfish },
            new E.ReservationDietFlag { RestaurantReservationId = table, Seat = 0, Flag = DietFlag.Gluten });
        await db.SaveChangesAsync();

        var paid = Payment(first.Id, PaymentType.Balance, PaymentProvider.PosTerminal, 380m);
        var tip = Payment(first.Id, PaymentType.Tip, PaymentProvider.PosTerminal, 38m);
        db.Payments.AddRange(paid, tip);
        first.PaymentId = paid.Id;
        first.TipPaymentId = tip.Id;
        first.TipCard = 38m;
        await db.SaveChangesAsync();

        await using var read = database.CreateContext();
        Assert.Equal(2, await read.TableChecks.CountAsync(c => c.RestaurantReservationId == table));
        Assert.Equal(PaymentType.Tip, await read.Payments.Where(p => p.Id == tip.Id).Select(p => p.PaymentType).SingleAsync());
        Assert.Null(await read.Payments.Where(p => p.Id == paid.Id).Select(p => p.BookingId).SingleAsync());
        Assert.Equal(2, await read.ReservationDietFlags.CountAsync(f => f.RestaurantReservationId == table));
    }

    /// <summary>
    /// Un cobro tiene un solo dueño: la estancia o la cuenta de mesa. Sin
    /// ninguno no entra, y con los dos tampoco, porque sumaría al folio lo
    /// que se pagó en el restaurante.
    /// </summary>
    [Fact]
    public async Task A_payment_belongs_to_a_stay_or_to_a_check_but_not_both()
    {
        var table = await TableAsync(party: 2);
        var check = Check(table, "Mesa completa", TableCheckBilling.Pos);
        await using (var setup = database.CreateContext())
        {
            setup.TableChecks.Add(check);
            await setup.SaveChangesAsync();
        }

        Guid booking;
        await using (var read = database.CreateContext())
            booking = await read.Bookings.Select(b => b.Id).FirstAsync();
        var orphan = Payment(null, PaymentType.Balance, PaymentProvider.Cash, 100m);
        orphan.TableCheckId = null;
        var both = Payment(check.Id, PaymentType.Balance, PaymentProvider.Cash, 100m);
        both.BookingId = booking;

        await RefusedAsync(db => db.Payments.Add(orphan), "CK_Payments_Owner");
        await RefusedAsync(db => db.Payments.Add(both), "CK_Payments_Owner");
    }

    /// <summary>
    /// Lo que va al folio o se paga en efectivo no lleva propina de terminal,
    /// una silla empieza en 1 y nadie pide veintiún platillos de una vez.
    /// </summary>
    [Fact]
    public async Task Checks_and_lines_refuse_impossible_values()
    {
        var table = await TableAsync(party: 4);

        var room = Check(table, "Al folio", TableCheckBilling.Room);
        room.TipCard = 50m;
        var cash = Check(table, "Efectivo", TableCheckBilling.Cash);
        cash.TipCard = 20m;
        var line = Line(table, 0, 100m, null);
        var many = Line(table, 1, 100m, null);
        many.Quantity = 21;

        await RefusedAsync(db => db.TableChecks.Add(room), "CK_TableChecks_RoomTip");
        await RefusedAsync(db => db.TableChecks.Add(cash), "CK_TableChecks_CashTip");
        await RefusedAsync(db => db.TableOrderLines.Add(line), "CK_TableOrderLines_Seat");
        await RefusedAsync(db => db.TableOrderLines.Add(many), "CK_TableOrderLines_Quantity");
    }

    /// <summary>
    /// Un reparto de propinas sale de una salida de caja, y el mismo comando
    /// no reparte dos veces.
    /// </summary>
    [Fact]
    public async Task A_tip_payout_hangs_from_a_cash_outflow_once()
    {
        var outflow = await OutflowAsync(600m);
        var command = Guid.NewGuid();

        await using (var db = database.CreateContext())
        {
            db.TipPayouts.Add(Payout(outflow, command, 600m,
                (SeedIds.Reception, "Recepción", 350m), (SeedIds.Management, "Gerencia", 250m)));
            await db.SaveChangesAsync();
        }

        await using var read = database.CreateContext();
        var stored = await read.TipPayouts.Include(p => p.Shares).SingleAsync(p => p.CommandId == command);
        Assert.Equal(600m, stored.Shares.Sum(s => s.Amount));

        var again = await OutflowAsync(100m);
        await RefusedAsync(db => db.TipPayouts.Add(Payout(again, command, 100m)), "IX_TipPayouts_PropertyId_CommandId");
    }

    private async Task RefusedAsync(Action<Web.Common.Persistence.AppDbContext> add, string constraint)
    {
        await using var db = database.CreateContext();
        add(db);
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Contains(constraint, error.InnerException?.Message ?? error.Message);
    }

    private static E.TableCheck Check(Guid table, string label, TableCheckBilling billing) => new()
    {
        Id = Guid.CreateVersion7(),
        PropertyId = SeedIds.Property,
        RestaurantReservationId = table,
        Code = $"CHK-{Guid.NewGuid():N}"[..16],
        Label = label,
        Billing = billing
    };

    private static E.TableOrderLine Line(Guid table, int seat, decimal price, Guid? check) => new()
    {
        Id = Guid.CreateVersion7(),
        PropertyId = SeedIds.Property,
        RestaurantReservationId = table,
        Seat = seat,
        Name = "Platillo de prueba",
        UnitPrice = price,
        Quantity = 1,
        State = TableLineState.Served,
        TableCheckId = check
    };

    private static E.Payment Payment(Guid? check, PaymentType type, PaymentProvider provider, decimal amount) => new()
    {
        Id = Guid.CreateVersion7(),
        PropertyId = SeedIds.Property,
        TableCheckId = check,
        Provider = provider,
        PaymentType = type,
        Amount = amount,
        Currency = "MXN",
        Status = PaymentStatus.Succeeded,
        PaidAtUtc = DateTime.UtcNow
    };

    private static E.TipPayout Payout(Guid outflow, Guid command, decimal total, params (Guid User, string Name, decimal Amount)[] shares) => new()
    {
        Id = Guid.CreateVersion7(),
        PropertyId = SeedIds.Property,
        CommandId = command,
        ServiceDate = DateOnly.FromDateTime(DateTime.Now),
        Method = TipPayoutMethod.Manual,
        Total = total,
        CashOutflowId = outflow,
        RegisteredByUserId = SeedIds.Management,
        Shares = [.. shares.Select(s => new E.TipPayoutShare { UserId = s.User, Name = s.Name, Amount = s.Amount })]
    };

    private async Task<Guid> TableAsync(int party)
    {
        await using var db = database.CreateContext();
        var restaurant = new E.Restaurant
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            Name = $"Salón {Guid.NewGuid():N}"[..20],
            CuisineType = "Mexicana",
            MaxCapacityPerSlot = 40
        };
        var table = new E.RestaurantReservation
        {
            Id = Guid.CreateVersion7(),
            RestaurantId = restaurant.Id,
            ReservationDate = DateOnly.FromDateTime(DateTime.Now).AddDays(310),
            TimeSlot = new TimeOnly(20, 30),
            PartySize = party,
            GuestName = "Mesa de prueba",
            Status = TableStatus.Seated,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.Restaurants.Add(restaurant);
        db.RestaurantReservations.Add(table);
        await db.SaveChangesAsync();
        _restaurants.Add(restaurant.Id);
        return table.Id;
    }

    private async Task<Guid> OutflowAsync(decimal amount)
    {
        await using var db = database.CreateContext();
        var now = DateTime.UtcNow;
        var shift = new E.CashShift
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            Code = $"T-{Guid.NewGuid():N}"[..20],
            CommandId = Guid.NewGuid(),
            Status = CashShiftStatus.Closed,
            OpeningFloat = 0m,
            OpenedByUserId = SeedIds.Management,
            OpenedByName = "Gerencia",
            OpenedAtUtc = now,
            ClosedAtUtc = now,
            UpdatedAtUtc = now
        };
        var outflow = new E.CashOutflow
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            CashShiftId = shift.Id,
            CommandId = Guid.NewGuid(),
            Concept = "Reparto de propinas",
            Amount = amount,
            RegisteredByUserId = SeedIds.Management,
            RegisteredByName = "Gerencia",
            AtUtc = now
        };

        db.CashShifts.Add(shift);
        db.CashOutflows.Add(outflow);
        await db.SaveChangesAsync();
        _shifts.Add(shift.Id);
        return outflow.Id;
    }
}
