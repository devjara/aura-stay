using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.Menus.Services;
using AuraStay.Web.Features.Restaurant.TableBookings.Services;
using AuraStay.Web.Features.Restaurant.TableService.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Restaurant.TableService.Services;

/// <summary>
/// La comanda por silla contra SQL Server: sentar, pedir, mandar a cocina y
/// servir. Recibe la propiedad y el mesero; los permisos los pone
/// <see cref="TableServiceDesk"/>.
/// </summary>
public sealed class TableOrderStore(IDbContextFactory<AppDbContext> factory, TimeProvider clock, ILogger<TableOrderStore> log)
{
    public const string ReleasedMessage = "Esa mesa ya se pagó y quedó libre. Para atender a alguien más, siéntalo como mesa nueva.";

    public const int MaxNotes = 200;
    public const int MaxQuantity = 20;

    /// <summary>
    /// La mesa con su comanda, sus alergias y sus cuentas; <c>null</c> si no es de la propiedad. Si se juntó con otra, responde la que lleva la comanda.
    /// </summary>
    public async Task<TableView?> GetAsync(Guid propertyId, Guid reservationId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var host = await db.RestaurantReservations.AsNoTracking().Where(r => r.Id == reservationId).Select(r => r.JoinedIntoId).FirstOrDefaultAsync(ct);
        return await ReadAsync(db, propertyId, host ?? reservationId, ct);
    }

    /// <summary>Los restaurantes abiertos de la propiedad, por nombre.</summary>
    public async Task<IReadOnlyList<VenueOption>> VenuesAsync(Guid propertyId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Restaurants.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.PropertyId == propertyId && !r.IsDeleted && r.IsActive)
            .OrderBy(r => r.Name)
            .Select(r => new VenueOption(r.Id, r.Name))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Las mesas de un restaurante en un día, sin las canceladas ni las que no
    /// llegaron, con lo que tienen por mandar, en cocina y servido, sus choques
    /// de alergia sin servir y la cabaña si la mesa es de un hospedado.
    /// </summary>
    public async Task<IReadOnlyList<TableSummary>> TablesAsync(Guid propertyId, Guid restaurantId, DateOnly day, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        var tables = await db.RestaurantReservations.AsNoTracking()
            .Where(r => r.RestaurantId == restaurantId && r.ReservationDate == day
                && r.Status != TableStatus.Cancelled && r.Status != TableStatus.NoShow && r.Status != TableStatus.Waiting && r.JoinedIntoId == null
                && db.Restaurants.IgnoreQueryFilters().Any(x => x.Id == r.RestaurantId && x.PropertyId == propertyId))
            .OrderBy(r => r.TimeSlot).ThenBy(r => r.GuestName)
            .Select(r => new
            {
                r.Id, r.GuestName, r.PartySize, r.TimeSlot, r.Status, r.TableSizes, InHouse = r.BookingId != null,
                Unit = db.Bookings.IgnoreQueryFilters().Where(b => b.Id == r.BookingId).Select(b => b.Unit!.Name).FirstOrDefault()
            })
            .ToListAsync(ct);

        var ids = tables.Select(t => t.Id).ToList();
        var lines = await db.TableOrderLines.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.PropertyId == propertyId && ids.Contains(l.RestaurantReservationId) && l.State != TableLineState.Cancelled)
            .Select(l => new { l.RestaurantReservationId, l.Seat, l.DishId, l.State, l.Quantity, l.SentAtUtc, l.ReadyAtUtc, Closed = l.Check != null && l.Check.ClosedAtUtc != null })
            .ToListAsync(ct);

        var flags = (await db.ReservationDietFlags.AsNoTracking().Where(f => ids.Contains(f.RestaurantReservationId)).ToListAsync(ct))
            .GroupBy(f => f.RestaurantReservationId)
            .ToDictionary(g => g.Key, g => g.GroupBy(f => f.Seat).ToDictionary(s => s.Key, s => (IReadOnlyList<DietFlag>)[.. s.Select(f => f.Flag)]));

        var dishIds = lines.Where(l => l.DishId != null && l.State is TableLineState.Pending or TableLineState.InKitchen).Select(l => l.DishId!.Value).Distinct().ToList();
        var tags = (await db.DishDietTags.AsNoTracking().Where(t => dishIds.Contains(t.DishId)).ToListAsync(ct))
            .GroupBy(t => t.DishId)
            .ToDictionary(g => g.Key, g => (IReadOnlyCollection<DietTag>)[.. g.Select(t => t.Tag)]);

        IReadOnlyDictionary<int, IReadOnlyList<DietFlag>> NoFlags() => new Dictionary<int, IReadOnlyList<DietFlag>>();

        return
        [
            .. tables.Select(t =>
            {
                var own = lines.Where(l => l.RestaurantReservationId == t.Id).ToList();
                var seats = flags.TryGetValue(t.Id, out var found) ? found : NoFlags();
                var dishes = own.Select(l => new SeatDish(l.Seat, l.State, l.ReadyAtUtc != null,
                    l.State is TableLineState.Pending or TableLineState.InKitchen && l.DishId is { } dish
                        && DietClash.Find(DietClash.ForSeat(seats, l.Seat), tags.TryGetValue(dish, out var dishTags) ? dishTags : []).Count > 0,
                    l.Quantity)).ToList();
                return new TableSummary(t.Id, t.GuestName, t.PartySize, t.TimeSlot, t.Status, t.InHouse,
                    own.Where(l => l.State == TableLineState.Pending).Sum(l => l.Quantity),
                    own.Where(l => l.State == TableLineState.InKitchen && l.ReadyAtUtc == null).Sum(l => l.Quantity),
                    own.Count > 0 && own.All(l => l.Closed),
                    own.Where(l => l.State == TableLineState.Served).Sum(l => l.Quantity),
                    dishes.Count(d => d.HasClash),
                    own.Where(l => l.State == TableLineState.InKitchen && l.ReadyAtUtc == null).Min(l => l.SentAtUtc),
                    t.Unit,
                    own.Where(l => l.State == TableLineState.InKitchen && l.ReadyAtUtc != null).Sum(l => l.Quantity))
                {
                    TableSizes = t.TableSizes,
                    Seats = SeatLook.All(t.PartySize, seats, dishes)
                };
            })
        ];
    }

    /// <summary>La carta del restaurante con sus etiquetas, lo agotado al final.</summary>
    public async Task<IReadOnlyList<DishOption>> MenuAsync(Guid propertyId, Guid restaurantId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var dishes = await db.Dishes.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.PropertyId == propertyId && d.RestaurantId == restaurantId)
            .OrderByDescending(d => d.IsAvailableToday).ThenBy(d => d.Category!.SortOrder).ThenBy(d => d.Subcategory!.SortOrder).ThenBy(d => d.Name)
            .Select(d => new { d.Id, d.Name, d.Price, d.IsAvailableToday, Tags = d.Tags.Select(t => t.Tag).ToList(), CustomTags = d.CustomTags.Select(t => t.Label).ToList() })
            .ToListAsync(ct);

        return [.. dishes.Select(d => new DishOption(d.Id, d.Name, d.Price, d.IsAvailableToday, d.Tags, d.CustomTags))];
    }

    /// <summary>Sienta una mesa reservada.</summary>
    public async Task<TableView> SeatAsync(Guid propertyId, Guid reservationId, CancellationToken ct = default)
    {
        var now = clock.GetLocalNow();
        await using var db = await factory.CreateDbContextAsync(ct);
        var restaurantId = (await TableAsync(db, propertyId, reservationId, ct)).RestaurantId;
        await using var tx = await DbLocks.BeginAsync(db, DbLocks.Seats(restaurantId, DateOnly.FromDateTime(now.DateTime)), ct);
        var table = await TableAsync(db, propertyId, reservationId, ct);
        await db.Entry(table).ReloadAsync(ct);

        if (table.Status is TableStatus.Cancelled or TableStatus.NoShow)
            throw new InvalidOperationException("Esa mesa está cancelada o no llegó: no se puede sentar.");

        if (table.Status == TableStatus.Released)
            throw new InvalidOperationException(ReleasedMessage);

        if (table.Status != TableStatus.Seated)
        {
            var room = await RoomAsync(db, propertyId, restaurantId, now.DateTime, ct);

            if (room.Closed is { } closed)
                throw new InvalidOperationException($"{closed} No se puede sentar.");

            if (table.Status == TableStatus.Waiting)
            {
                if (room.RefuseWaiting(table.PartySize) is { } refusal)
                    throw new InvalidOperationException(refusal);

                table.TimeSlot = new TimeOnly(now.Hour, now.Minute);
            }

            table.Status = TableStatus.Seated;
            await db.SaveChangesAsync(ct);
        }

        await tx.CommitAsync(ct);
        return (await ReadAsync(db, propertyId, reservationId, ct))!;
    }

    /// <summary>Los lugares que quedan ahora en un restaurante.</summary>
    public async Task<SeatingRoom> RoomAsync(Guid propertyId, Guid restaurantId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await RoomAsync(db, propertyId, restaurantId, clock.GetLocalNow().DateTime, ct);
    }

    private static async Task<SeatingRoom> RoomAsync(AppDbContext db, Guid propertyId, Guid restaurantId, DateTime now, CancellationToken ct)
    {
        var restaurant = await db.Restaurants.IgnoreQueryFilters().AsNoTracking()
            .Include(r => r.Schedules).ThenInclude(s => s.Category)
            .FirstOrDefaultAsync(r => r.Id == restaurantId && r.PropertyId == propertyId && !r.IsDeleted && r.IsActive, ct)
            ?? throw new InvalidOperationException("Ese restaurante no existe o está cerrado.");

        var today = DateOnly.FromDateTime(now);
        var day = await db.RestaurantReservations.AsNoTracking()
            .Where(r => r.RestaurantId == restaurantId && r.ReservationDate == today
                && (r.Status == TableStatus.Pending || r.Status == TableStatus.Confirmed || r.Status == TableStatus.Seated))
            .Select(r => new SeatedParty(r.TimeSlot, r.PartySize, r.Status))
            .ToListAsync(ct);

        var queue = await db.RestaurantReservations.AsNoTracking()
            .Where(r => r.RestaurantId == restaurantId && r.ReservationDate == today && r.Status == TableStatus.Waiting)
            .OrderBy(r => r.CreatedAtUtc).ThenBy(r => r.Id)
            .Select(r => new WaitingParty(r.Id, r.GuestName, r.PartySize, r.CreatedAtUtc))
            .ToListAsync(ct);

        return SeatingRoom.At(MenuService.ToModel(restaurant, true), now, day) with { Queue = queue };
    }

    /// <summary>
    /// Sienta a quien llega sin reserva, si está abierto, hay lugar y nadie espera antes: se le crea su reserva de mesa, ya
    /// sentada, para el turno de ahora.
    /// </summary>
    public async Task<TableView> WalkInAsync(Guid propertyId, Guid restaurantId, Arrival arrival, CancellationToken ct = default)
    {
        var partySize = arrival.People;

        if (partySize is < 1 or > 40)
            throw new InvalidOperationException("Indica cuántas personas llegan, entre 1 y 40.");

        var now = clock.GetLocalNow();
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await DbLocks.BeginAsync(db, DbLocks.Seats(restaurantId, DateOnly.FromDateTime(now.DateTime)), ct);

        if ((await RoomAsync(db, propertyId, restaurantId, now.DateTime, ct)).Refuse(partySize) is { } refusal)
            throw new InvalidOperationException(refusal);

        var guest = await GuestAsync(db, propertyId, arrival, ct);

        var table = new E.RestaurantReservation
        {
            Id = Guid.CreateVersion7(),
            RestaurantId = restaurantId,
            ReservationDate = DateOnly.FromDateTime(now.DateTime),
            TimeSlot = new TimeOnly(now.Hour, now.Minute),
            PartySize = partySize,
            GuestName = guest.Name,
            GuestPhone = guest.Phone,
            BookingId = arrival.BookingId,
            TableSizes = SizesFor(arrival),
            Status = TableStatus.Seated,
            CreatedAtUtc = now.UtcDateTime
        };

        db.RestaurantReservations.Add(table);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        log.LogInformation("Mesa sin reserva de {Party} sentada en el restaurante {RestaurantId}.", partySize, restaurantId);
        return (await ReadAsync(db, propertyId, table.Id, ct))!;
    }

    /// <summary>Apunta en la lista de espera a quien llega y todavía no se puede sentar.</summary>
    public async Task WaitAsync(Guid propertyId, Guid restaurantId, Arrival arrival, CancellationToken ct = default)
    {
        var partySize = arrival.People;

        if (partySize is < 1 or > 40)
            throw new InvalidOperationException("Indica cuántas personas llegan, entre 1 y 40.");

        var now = clock.GetLocalNow();
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await DbLocks.BeginAsync(db, DbLocks.Seats(restaurantId, DateOnly.FromDateTime(now.DateTime)), ct);
        var room = await RoomAsync(db, propertyId, restaurantId, now.DateTime, ct);

        if (!room.CanWait(partySize))
            throw new InvalidOperationException(partySize > room.Max ? $"En {room.Venue} caben {room.Max} personas por horario." : room.Refuse(partySize)!);

        var guest = await GuestAsync(db, propertyId, arrival, ct);

        db.RestaurantReservations.Add(new E.RestaurantReservation
        {
            Id = Guid.CreateVersion7(),
            RestaurantId = restaurantId,
            ReservationDate = DateOnly.FromDateTime(now.DateTime),
            TimeSlot = new TimeOnly(now.Hour, now.Minute),
            PartySize = partySize,
            GuestName = guest.Name,
            GuestPhone = guest.Phone,
            BookingId = arrival.BookingId,
            TableSizes = SizesFor(arrival),
            Status = TableStatus.Waiting,
            CreatedAtUtc = now.UtcDateTime
        });

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    /// <summary>
    /// Las estancias en casa, por cabaña: solo a ellas se les puede cargar el consumo. Cada una trae la mesa que ya reservó hoy en este restaurante, para no sentarla dos veces.
    /// </summary>
    public async Task<IReadOnlyList<InHouseGuest>> InHouseAsync(Guid propertyId, Guid restaurantId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var stays = await db.Bookings.IgnoreQueryFilters().AsNoTracking()
            .Where(b => b.PropertyId == propertyId && b.Status == BookingStatus.CheckedIn)
            .OrderBy(b => b.Unit!.Name)
            .Select(b => new { b.Id, b.BookingCode, Unit = b.Unit!.Name, First = b.Guest!.FirstName, Last = b.Guest.LastName, People = b.Adults + b.Children })
            .ToListAsync(ct);

        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var reserved = (await db.RestaurantReservations.AsNoTracking()
                .Where(r => r.RestaurantId == restaurantId && r.ReservationDate == today && r.BookingId != null
                    && (r.Status == TableStatus.Pending || r.Status == TableStatus.Confirmed)
                    && db.Restaurants.IgnoreQueryFilters().Any(x => x.Id == r.RestaurantId && x.PropertyId == propertyId))
                .OrderBy(r => r.TimeSlot)
                .Select(r => new { BookingId = r.BookingId!.Value, r.Id, r.TimeSlot, r.PartySize })
                .ToListAsync(ct))
            .ToLookup(r => r.BookingId, r => new ReservedTable(r.Id, r.TimeSlot, r.PartySize));

        return [.. stays.Select(s => new InHouseGuest(s.Id, $"{s.First} {s.Last}".Trim() is { Length: > 0 } name ? name : s.BookingCode, s.Unit, s.BookingCode, s.People,
            reserved[s.Id].FirstOrDefault()))];
    }

    /// <summary>
    /// A nombre de quién queda la mesa. De fuera, el nombre es obligatorio porque es su único historial; de una estancia, sale de su reserva.
    /// </summary>
    private static async Task<(string Name, string? Phone)> GuestAsync(AppDbContext db, Guid propertyId, Arrival arrival, CancellationToken ct)
    {
        if (arrival.BookingId is { } stay)
        {
            var guest = await db.Bookings.IgnoreQueryFilters().AsNoTracking()
                .Where(b => b.Id == stay && b.PropertyId == propertyId && b.Status == BookingStatus.CheckedIn)
                .Select(b => new { b.BookingCode, First = b.Guest!.FirstName, Last = b.Guest.LastName, Phone = b.Guest.PhoneNational })
                .FirstOrDefaultAsync(ct)
                ?? throw new InvalidOperationException("Esa estancia ya no está en casa. Elige otra o siéntalo como externo.");

            return ($"{guest.First} {guest.Last}".Trim() is { Length: > 0 } holder ? holder : guest.BookingCode, guest.Phone);
        }

        if (InputSanitizer.Text(arrival.Name, 150) is not { Length: > 0 } name)
            throw new InvalidOperationException(TableHistoryStore.NameMessage);

        if (TableBookingRules.ValidatePhone(arrival.Phone) is { } wrong)
            throw new InvalidOperationException(wrong);

        return (name, TableHistoryStore.Phone(arrival.Phone));
    }

    /// <summary>Las mesas que se juntan para quien llega, si el mesero las dijo.</summary>
    private static string? SizesFor(Arrival arrival) => arrival.Tables is { } tables ? TableJoinStore.SizesFor(arrival.People, tables) : null;

    /// <summary>Saca de la lista de espera a quien ya no quiso esperar.</summary>
    public async Task LeaveAsync(Guid propertyId, Guid reservationId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        await TableAsync(db, propertyId, reservationId, ct);

        var left = await db.RestaurantReservations
            .Where(r => r.Id == reservationId && r.Status == TableStatus.Waiting)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, TableStatus.Cancelled), ct);

        if (left == 0)
            throw new InvalidOperationException("Ese grupo ya no está en la lista de espera.");
    }

    /// <summary>Cambia las alergias de una silla; la silla 0 es toda la mesa.</summary>
    public async Task<TableView> SetFlagsAsync(Guid propertyId, Guid reservationId, int seat, IReadOnlyCollection<DietFlag> flags, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var table = await TableAsync(db, propertyId, reservationId, ct);

        if (await IsReleasedAsync(db, propertyId, table, ct))
            throw new InvalidOperationException(ReleasedMessage);

        if (seat < 0 || seat > table.PartySize)
            throw new InvalidOperationException($"La mesa tiene {table.PartySize} sillas.");

        await db.ReservationDietFlags.Where(f => f.RestaurantReservationId == reservationId && f.Seat == seat).ExecuteDeleteAsync(ct);
        db.ReservationDietFlags.AddRange(flags.Distinct().Select(f => new E.ReservationDietFlag { RestaurantReservationId = reservationId, Seat = seat, Flag = f }));
        await db.SaveChangesAsync(ct);

        return (await ReadAsync(db, propertyId, reservationId, ct))!;
    }

    /// <summary>
    /// Anota un platillo en una silla, por mandar. Si choca con su alergia no
    /// se impide: la pantalla avisa y el mesero confirma con el comensal. El mismo
    /// platillo repetido para la misma silla suma en su renglón.
    /// </summary>
    public async Task<TableView> AddLineAsync(Guid propertyId, Guid reservationId, int seat, Guid dishId, int quantity, string? notes,
        Guid? waiterId, CancellationToken ct = default)
    {
        if (quantity is < 1 or > MaxQuantity)
            throw new InvalidOperationException($"La cantidad va de 1 a {MaxQuantity}.");

        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await DbLocks.BeginAsync(db, DbLocks.Table(reservationId), ct);
        var table = await TableAsync(db, propertyId, reservationId, ct);

        if (await IsReleasedAsync(db, propertyId, table, ct))
            throw new InvalidOperationException(ReleasedMessage);

        if (table.Status != TableStatus.Seated)
            throw new InvalidOperationException("Primero sienta la mesa.");

        if (seat < 1 || seat > table.PartySize)
            throw new InvalidOperationException($"La mesa tiene {table.PartySize} sillas.");

        var dish = await db.Dishes.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == dishId && d.PropertyId == propertyId && d.RestaurantId == table.RestaurantId, ct)
            ?? throw new InvalidOperationException("Ese platillo no es de la carta de este restaurante.");

        if (!dish.IsAvailableToday)
            throw new InvalidOperationException($"{dish.Name} está agotado hoy.");

        var check = await db.TableOrderLines.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.RestaurantReservationId == reservationId && l.Seat == seat && l.TableCheckId != null && l.Check!.ClosedAtUtc == null)
            .Select(l => l.TableCheckId)
            .FirstOrDefaultAsync(ct)
            ?? await GroupCheckAsync(db, propertyId, reservationId, seat, ct);

        var note = InputSanitizer.Text(notes, MaxNotes) is { Length: > 0 } clean ? clean : null;
        var repeated = await db.TableOrderLines.IgnoreQueryFilters()
            .Where(l => l.RestaurantReservationId == reservationId && l.PropertyId == propertyId && l.State == TableLineState.Pending
                && l.Seat == seat && l.DishId == dish.Id && l.UnitPrice == dish.Price && l.Notes == note && l.TableCheckId == check
                && l.CreatedByUserId == waiterId && l.Quantity + quantity <= MaxQuantity)
            .OrderBy(l => l.CreatedAtUtc)
            .Select(l => (Guid?)l.Id)
            .FirstOrDefaultAsync(ct);

        if (repeated is { } same && await db.TableOrderLines.IgnoreQueryFilters()
                .Where(l => l.Id == same && l.State == TableLineState.Pending && l.Quantity + quantity <= MaxQuantity)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.Quantity, l => l.Quantity + quantity), ct) > 0)
        {
            await tx.CommitAsync(ct);
            return (await ReadAsync(db, propertyId, reservationId, ct))!;
        }

        db.TableOrderLines.Add(new E.TableOrderLine
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            RestaurantReservationId = reservationId,
            Seat = seat,
            DishId = dish.Id,
            Name = dish.Name,
            UnitPrice = dish.Price,
            Quantity = quantity,
            State = TableLineState.Pending,
            Notes = note,
            TableCheckId = check,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
            CreatedByUserId = waiterId
        });

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (await ReadAsync(db, propertyId, reservationId, ct))!;
    }

    /// <summary>Quita un platillo que todavía no se mandó a cocina; si hay varios iguales, uno a la vez.</summary>
    public async Task<TableView> RemoveLineAsync(Guid propertyId, Guid lineId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var line = await LineAsync(db, propertyId, lineId, ct);

        if (line.State != TableLineState.Pending)
            throw new InvalidOperationException("Solo se quita lo que no se ha mandado a cocina.");

        var reduced = await db.TableOrderLines.IgnoreQueryFilters()
            .Where(l => l.Id == lineId && l.State == TableLineState.Pending && l.Quantity > 1)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.Quantity, l => l.Quantity - 1), ct);

        if (reduced == 0)
        {
            db.TableOrderLines.Remove(line);
            await db.SaveChangesAsync(ct);
        }

        return (await ReadAsync(db, propertyId, line.RestaurantReservationId, ct))!;
    }

    /// <summary>Manda a cocina todo lo anotado en la mesa.</summary>
    public async Task<TableView> SendToKitchenAsync(Guid propertyId, Guid reservationId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await DbLocks.BeginAsync(db, DbLocks.Table(reservationId), ct);
        await TableAsync(db, propertyId, reservationId, ct);

        var pending = await db.TableOrderLines.IgnoreQueryFilters()
            .Where(l => l.RestaurantReservationId == reservationId && l.PropertyId == propertyId && l.State == TableLineState.Pending)
            .Select(l => l.Id).ToListAsync(ct);

        if (pending.Count == 0)
            throw new InvalidOperationException("No hay nada por mandar a cocina.");

        var now = clock.GetUtcNow().UtcDateTime;
        await db.TableOrderLines.IgnoreQueryFilters().Where(l => pending.Contains(l.Id) && l.State == TableLineState.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.State, TableLineState.InKitchen).SetProperty(l => l.SentAtUtc, now), ct);

        var view = (await ReadAsync(db, propertyId, reservationId, ct))!;
        await tx.CommitAsync(ct);
        return view with { Moved = [.. view.Lines.Where(l => pending.Contains(l.Id) && l.State == TableLineState.InKitchen)] };
    }

    /// <summary>Cocina dice que un platillo ya está, o todos los de la mesa si no dice cuál.</summary>
    public async Task<TableView> ReadyAsync(Guid propertyId, Guid reservationId, Guid? lineId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await DbLocks.BeginAsync(db, DbLocks.Table(reservationId), ct);

        var cooking = await db.TableOrderLines.IgnoreQueryFilters()
            .Where(l => l.RestaurantReservationId == reservationId && l.PropertyId == propertyId && l.State == TableLineState.InKitchen
                && l.ReadyAtUtc == null && (lineId == null || l.Id == lineId))
            .Select(l => l.Id).ToListAsync(ct);

        if (cooking.Count == 0)
            throw new InvalidOperationException("Eso ya estaba listo o ya se sirvió.");

        var now = clock.GetUtcNow().UtcDateTime;
        await db.TableOrderLines.IgnoreQueryFilters().Where(l => cooking.Contains(l.Id) && l.State == TableLineState.InKitchen)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.ReadyAtUtc, now), ct);

        var view = (await ReadAsync(db, propertyId, reservationId, ct))!;
        await tx.CommitAsync(ct);
        return view with { Moved = [.. view.Lines.Where(l => cooking.Contains(l.Id) && l.IsReady)] };
    }

    /// <summary>
    /// Marca servido un platillo de cocina. Si choca con la alergia de su silla
    /// hace falta <paramref name="confirmClash"/>: se sirve uno por uno y confirmando.
    /// </summary>
    public async Task<TableView> ServeAsync(Guid propertyId, Guid lineId, bool confirmClash, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var line = await LineAsync(db, propertyId, lineId, ct);

        if (line.State != TableLineState.InKitchen)
            throw new InvalidOperationException("Solo se sirve lo que está en cocina.");

        var view = (await ReadAsync(db, propertyId, line.RestaurantReservationId, ct))!;
        var clashes = view.Lines.Single(l => l.Id == lineId).Clashes;

        if (clashes.Count > 0 && !confirmClash)
            throw new InvalidOperationException($"{line.Name} choca con: {string.Join(", ", clashes.Select(DietClash.Label))}. Confirma con el comensal antes de servirlo.");

        line.State = TableLineState.Served;
        line.ServedAtUtc = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);

        return (await ReadAsync(db, propertyId, line.RestaurantReservationId, ct))!;
    }

    /// <summary>Sirve de golpe lo de <see cref="TableView.Servable"/>.</summary>
    public async Task<TableView> ServeKitchenAsync(Guid propertyId, Guid reservationId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var view = await ReadAsync(db, propertyId, reservationId, ct)
            ?? throw new InvalidOperationException("Esa mesa no existe.");

        var ready = view.Servable.Select(l => l.Id).ToList();

        if (ready.Count == 0)
            throw new InvalidOperationException("No hay nada en cocina que se pueda servir de golpe.");

        var now = clock.GetUtcNow().UtcDateTime;
        await db.TableOrderLines.IgnoreQueryFilters().Where(l => ready.Contains(l.Id) && l.PropertyId == propertyId)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.State, TableLineState.Served).SetProperty(l => l.ServedAtUtc, now), ct);

        return (await ReadAsync(db, propertyId, reservationId, ct))!;
    }

    /// <summary>La cuenta abierta del grupo de una silla que aún no pedía, cuando unas mesas juntas pagan cada una lo suyo.</summary>
    private static async Task<Guid?> GroupCheckAsync(AppDbContext db, Guid propertyId, Guid reservationId, int seat, CancellationToken ct)
    {
        if (!await db.RestaurantReservations.AnyAsync(r => r.JoinedIntoId == reservationId, ct)) return null;

        var view = (await ReadAsync(db, propertyId, reservationId, ct))!;
        var group = view.GroupOf(seat);
        return view.Checks.FirstOrDefault(c => !c.IsClosed && TableCheckRules.IsByTable(c.Label) && c.Seats.Any(s => view.GroupOf(s) == group))?.Id;
    }

    internal static async Task<E.RestaurantReservation> TableAsync(AppDbContext db, Guid propertyId, Guid reservationId, CancellationToken ct) =>
        await db.RestaurantReservations
            .Where(r => r.Id == reservationId && db.Restaurants.IgnoreQueryFilters().Any(x => x.Id == r.RestaurantId && x.PropertyId == propertyId))
            .FirstOrDefaultAsync(ct)
        ?? throw new InvalidOperationException("Esa mesa no existe.");

    /// <summary>Ya se cobró todo lo pedido, también en mesas pagadas antes de que existiera el estado.</summary>
    internal static async Task<bool> IsReleasedAsync(AppDbContext db, Guid propertyId, E.RestaurantReservation table, CancellationToken ct)
    {
        if (table.Status == TableStatus.Released) return true;

        var closed = await db.TableOrderLines.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.RestaurantReservationId == table.Id && l.PropertyId == propertyId && l.State != TableLineState.Cancelled)
            .Select(l => l.Check != null && l.Check.ClosedAtUtc != null)
            .ToListAsync(ct);

        return closed.Count > 0 && closed.TrueForAll(paid => paid);
    }

    private static async Task<E.TableOrderLine> LineAsync(AppDbContext db, Guid propertyId, Guid lineId, CancellationToken ct) =>
        await db.TableOrderLines.IgnoreQueryFilters().FirstOrDefaultAsync(l => l.Id == lineId && l.PropertyId == propertyId, ct)
        ?? throw new InvalidOperationException("Ese platillo ya no está en la comanda.");

    /// <summary>
    /// Lee la mesa entera. La comparten Servicio y Cuentas para que las dos
    /// pantallas calculen choques, totales y sillas igual.
    /// </summary>
    internal static async Task<TableView?> ReadAsync(AppDbContext db, Guid propertyId, Guid reservationId, CancellationToken ct)
    {
        var table = await db.RestaurantReservations.AsNoTracking()
            .Where(r => r.Id == reservationId && db.Restaurants.IgnoreQueryFilters().Any(x => x.Id == r.RestaurantId && x.PropertyId == propertyId))
            .FirstOrDefaultAsync(ct);

        if (table is null) return null;

        var flags = (await db.ReservationDietFlags.AsNoTracking().Where(f => f.RestaurantReservationId == reservationId).ToListAsync(ct))
            .GroupBy(f => f.Seat)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<DietFlag>)[.. g.Select(f => f.Flag).Order()]);

        var lines = await db.TableOrderLines.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.RestaurantReservationId == reservationId && l.PropertyId == propertyId)
            .OrderBy(l => l.Seat).ThenBy(l => l.CreatedAtUtc)
            .ToListAsync(ct);

        var dishIds = lines.Where(l => l.DishId != null).Select(l => l.DishId!.Value).Distinct().ToList();
        var tags = (await db.DishDietTags.AsNoTracking().Where(t => dishIds.Contains(t.DishId)).ToListAsync(ct))
            .GroupBy(t => t.DishId)
            .ToDictionary(g => g.Key, g => g.Select(t => t.Tag).ToList());

        IReadOnlyCollection<DietTag>? TagsOf(Guid? dishId) =>
            dishId is { } id ? (tags.TryGetValue(id, out var found) ? found : []) : null;

        var views = lines.Select(l => new TableLineView(
            l.Id, l.Seat, l.DishId, l.Name, l.UnitPrice, l.Quantity, l.State, l.Notes, l.TableCheckId,
            l.State == TableLineState.Cancelled ? [] : DietClash.Find(DietClash.ForSeat(flags, l.Seat), TagsOf(l.DishId)),
            l.CreatedAtUtc, l.SentAtUtc, l.ServedAtUtc, l.ReadyAtUtc, l.CreatedByUserId)).ToList();

        var checks = await db.TableChecks.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.RestaurantReservationId == reservationId && c.PropertyId == propertyId)
            .OrderBy(c => c.CreatedAtUtc).ThenBy(c => c.Code)
            .ToListAsync(ct);

        var checkViews = checks.Select(c =>
        {
            var own = views.Where(l => l.CheckId == c.Id && l.State != TableLineState.Cancelled).ToList();
            return new TableCheckView(c.Id, c.Code, c.Label, [.. own.Select(l => l.Seat).Distinct().Order()],
                c.ClosedAtUtc is null ? own.Sum(l => l.LineTotal) : c.Total, c.TipCard, c.TipCash, c.Billing, c.ChargeReference, c.ClosedAtUtc);
        }).ToList();

        var restaurant = await db.Restaurants.IgnoreQueryFilters().AsNoTracking().Where(x => x.Id == table.RestaurantId).Select(x => x.Name).FirstAsync(ct);
        var unit = table.BookingId is { } stay
            ? await db.Bookings.IgnoreQueryFilters().AsNoTracking().Where(b => b.Id == stay).Select(b => b.Unit!.Name).FirstOrDefaultAsync(ct)
            : null;

        var joined = await db.RestaurantReservations.AsNoTracking()
            .Where(r => r.JoinedIntoId == reservationId)
            .OrderBy(r => r.JoinedFirstSeat)
            .Select(r => new SeatedGroup(r.JoinedFirstSeat!.Value, r.PartySize, r.GuestName, r.BookingId,
                db.Bookings.IgnoreQueryFilters().Where(b => b.Id == r.BookingId).Select(b => b.Unit!.Name).FirstOrDefault()))
            .ToListAsync(ct);

        return new TableView(table.Id, table.RestaurantId, restaurant, table.TimeSlot, unit, table.GuestName, table.PartySize, table.Status, table.BookingId, flags, views, checkViews)
        {
            TableSizes = table.TableSizes,
            Joined = joined
        };
    }
}
