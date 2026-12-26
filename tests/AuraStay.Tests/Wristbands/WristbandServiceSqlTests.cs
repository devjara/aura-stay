using System.Security.Claims;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Dashboard.Models;
using AuraStay.Web.Features.Dashboard.Services;
using AuraStay.Web.Features.Hospitality.Wristbands.Services;
using AuraStay.Web.Features.Luggage.Storage.Models;
using AuraStay.Web.Features.Luggage.Storage.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Wristbands;

/// <summary>
/// Las pulseras contra SQL Server: poner, devolver, los choques con otra
/// estancia o con Equipaje, y lo que el panel cuenta de ellas. Cada prueba
/// crea sus pulseras y reservas en un día lejano y las borra al terminar.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class WristbandServiceSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private static readonly DateOnly Day = DateOnly.FromDateTime(DateTime.Now).AddDays(330);
    private static readonly string Edit = ModuleAccess.Policy(ModuleAccess.Bookings, AccessLevel.Edit);

    private readonly List<Guid> _bookings = [];
    private readonly List<Guid> _tags = [];
    private readonly List<Guid> _tickets = [];
    private readonly List<Guid> _racks = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.WristbandAssignments.Where(a => _bookings.Contains(a.BookingId) || _tags.Contains(a.LuggageTagId)).ExecuteDeleteAsync();
        await db.LuggageTickets.Where(t => _tickets.Contains(t.Id)).ExecuteDeleteAsync();
        await db.StorageRacks.Where(r => _racks.Contains(r.Id)).ExecuteDeleteAsync();
        await db.LuggageTags.Where(t => _tags.Contains(t.Id)).ExecuteDeleteAsync();
        await db.BookingGuests.Where(g => _bookings.Contains(g.BookingId)).ExecuteDeleteAsync();
        await db.Bookings.Where(b => _bookings.Contains(b.Id)).ExecuteDeleteAsync();
    }

    /// <summary>
    /// El lector teclea el UID sin los dos puntos y aun así encuentra la
    /// pulsera; queda puesta al acompañante elegido y deja de estar libre.
    /// </summary>
    [Fact]
    public async Task A_read_uid_puts_the_wristband_on_the_chosen_person()
    {
        var booking = await BookAsync(BookingStatus.CheckedIn, adults: 2);
        var carla = await CompanionAsync(booking, "Carla Ríos");
        var (_, code, uid) = await TagAsync(TagKind.Wristband);
        var before = (await Service().GetAsync(booking))!.Free;

        var result = await Service().AssignAsync(booking, uid.Replace(":", "").ToLowerInvariant(), carla);

        Assert.True(result.Ok, result.Message);
        var worn = Assert.Single(result.State!.Worn);
        Assert.Equal((code, "Carla Ríos", (Guid?)carla), (worn.Code, worn.Wearer, worn.BookingGuestId));
        Assert.Equal(before - 1, result.State.Free);
        Assert.Equal(1, result.State.Missing);
    }

    /// <summary>
    /// No se pone un tag de equipaje, una pulsera dañada, una que ya lleva
    /// otra estancia ni una que sostiene un folio de Equipaje.
    /// </summary>
    [Fact]
    public async Task Tags_that_cannot_be_worn_are_refused_with_the_reason()
    {
        var booking = await BookAsync(BookingStatus.Confirmed);
        var other = await BookAsync(BookingStatus.CheckedIn);
        var (_, luggage, _) = await TagAsync(TagKind.Luggage);
        var (_, damaged, _) = await TagAsync(TagKind.Wristband, TagCondition.Damaged);
        var (_, elsewhere, _) = await TagAsync(TagKind.Wristband);
        var (_, held, _) = await TagAsync(TagKind.Wristband);
        Assert.True((await Service().AssignAsync(other, elsewhere)).Ok);
        await TicketAsync(held);

        Assert.Contains("tag de equipaje", (await Service().AssignAsync(booking, luggage)).Message);
        Assert.Contains("dañada", (await Service().AssignAsync(booking, damaged)).Message);
        Assert.Contains("ya está puesta en la reserva", (await Service().AssignAsync(booking, elsewhere)).Message);
        Assert.Contains("folio de equipaje", (await Service().AssignAsync(booking, held)).Message);
        Assert.Contains("No hay una pulsera", (await Service().AssignAsync(booking, "NO-EXISTE-999")).Message);
        Assert.Empty((await Service().GetAsync(booking))!.Worn);
    }

    /// <summary>
    /// La pulsera que lleva una estancia identifica al huésped en Guardaequipaje:
    /// el folio se vincula a esa reserva, se lea por UID o por código. Si el
    /// folio dice otra reserva, no entra.
    /// </summary>
    [Fact]
    public async Task Luggage_links_a_worn_wristband_to_its_stay_and_refuses_another_booking()
    {
        var booking = await BookAsync(BookingStatus.CheckedIn);
        var other = await BookAsync(BookingStatus.CheckedIn);
        var (_, worn, uid) = await TagAsync(TagKind.Wristband);
        Assert.True((await Service().AssignAsync(booking, worn)).Ok);
        var rack = await RackAsync();
        string otherCode;
        await using (var read = database.CreateContext())
            otherCode = await read.Bookings.Where(b => b.Id == other).Select(b => b.BookingCode).SingleAsync();

        await using var db = database.CreateContext();
        var luggage = new LuggageService(new SqlContextFactory(database), new Tenant(SeedIds.Property), AuraStay.Tests.Support.TestSession.For(null), AuraStay.Tests.Support.TestGuard.Allow, NullLogger<LuggageService>.Instance);

        (Guid Id, StorageTicket Ticket) Draft(string band, string? bookingCode = null)
        {
            var id = Guid.NewGuid();
            _tickets.Add(id);
            return (id, new StorageTicket(id, "", "Huésped de equipaje", rack, StorageMoment.PostCheckOut, DateTime.Now,
                [new StoragePiece(Guid.NewGuid(), $"WT-{Guid.NewGuid():N}"[..12], LuggagePieceKind.Bag, false, null)])
            {
                WristbandId = band,
                BookingCode = bookingCode
            });
        }

        var refused = await luggage.CreateAsync(Draft(worn.ToLowerInvariant(), otherCode).Ticket);
        var (linkedId, linked) = Draft(uid.Replace(":", ""));

        Assert.Contains("la lleva la reserva", refused);
        Assert.Null(await luggage.CreateAsync(linked));
        Assert.Equal(booking, await db.LuggageTickets.Where(t => t.Id == linkedId).Select(t => t.BookingId).SingleAsync());
    }

    /// <summary>
    /// Una reserva por confirmar no recibe pulseras, una persona no lleva dos
    /// y un perfil sin edición en Reservas no pone ninguna.
    /// </summary>
    [Fact]
    public async Task Status_person_and_permission_rules_hold()
    {
        var pending = await BookAsync(BookingStatus.Pending);
        var booking = await BookAsync(BookingStatus.CheckedIn);
        var carla = await CompanionAsync(booking, "Carla Ríos");
        var (_, first, _) = await TagAsync(TagKind.Wristband);
        var (_, second, _) = await TagAsync(TagKind.Wristband);

        Assert.Contains("confirmadas o en casa", (await Service().AssignAsync(pending, first)).Message);
        Assert.True((await Service().AssignAsync(booking, first, carla)).Ok);
        Assert.Contains("ya lleva la pulsera", (await Service().AssignAsync(booking, second, carla)).Message);

        var denied = await Service(allowed: []).AssignAsync(booking, second);
        Assert.Equal(WristbandService.NoEditMessage, denied.Message);
        Assert.False((await Service(allowed: []).GetAsync(booking))!.CanEdit);
    }

    /// <summary>
    /// Al salir, las que regresan quedan libres y las que no se cierran y el
    /// tag queda extraviado. Una devuelta suelta también la libera.
    /// </summary>
    [Fact]
    public async Task Returning_frees_wristbands_and_marks_the_missing_ones_lost()
    {
        var booking = await BookAsync(BookingStatus.CheckedIn, adults: 3);
        var (_, a, _) = await TagAsync(TagKind.Wristband);
        var (lostId, b, _) = await TagAsync(TagKind.Wristband);
        var (_, c, _) = await TagAsync(TagKind.Wristband);
        await Service().AssignAsync(booking, a);
        await Service().AssignAsync(booking, b);
        var last = await Service().AssignAsync(booking, c);

        var single = await Service().ReturnAsync(booking, last.State!.Worn.Single(w => w.Code == c).AssignmentId);
        Assert.True(single.Ok);
        Assert.Equal(2, single.State!.Worn.Count);
        Assert.True(await Service().NeedsStepAsync(booking, checkingOut: true));

        var lostAssignment = single.State.Worn.Single(w => w.Code == b).AssignmentId;
        var closed = await Service().ReturnAllAsync(booking, [lostAssignment]);

        Assert.True(closed.Ok, closed.Message);
        Assert.Empty(closed.State!.Worn);
        Assert.False(await Service().NeedsStepAsync(booking, checkingOut: true));
        await using var db = database.CreateContext();
        Assert.Equal(TagCondition.Lost, await db.LuggageTags.Where(t => t.Id == lostId).Select(t => t.Condition).SingleAsync());
        Assert.True(await db.WristbandAssignments.Where(x => x.BookingId == booking).AllAsync(x => x.ReturnedAtUtc != null));
    }

    /// <summary>
    /// El panel cuenta las pulseras de cada puerta, las libres y las puestas, y
    /// mide si quien llegó hoy ya tiene una por persona.
    /// </summary>
    [Fact]
    public async Task The_dashboard_counts_wristbands_per_door_and_on_arrival()
    {
        var units = await UnitsAsync();
        var complete = await BookAsync(BookingStatus.CheckedIn, adults: 1, unitId: units[0], checkIn: Day);
        var partial = await BookAsync(BookingStatus.CheckedIn, adults: 2, unitId: units[1], checkIn: Day);
        var (_, one, _) = await TagAsync(TagKind.Wristband);
        var (_, two, _) = await TagAsync(TagKind.Wristband);
        await Service().AssignAsync(complete, one);
        await Service().AssignAsync(partial, two);

        var board = (await new ReceptionBoardService(new Factory(database), new Tenant(SeedIds.Property), TimeProvider.System).GetAsync(Day))!;
        var stays = board.Doors.Units.Select(u => u.Days[0].Stay).OfType<DoorStay>().ToDictionary(s => s.BookingId);

        Assert.True(board.Doors.UsesWristbands);
        Assert.Equal((1, true), (stays[complete].Wristbands, stays[complete].WristbandsComplete));
        Assert.Equal((1, false), (stays[partial].Wristbands, stays[partial].WristbandsComplete));
        Assert.True(board.Access.WristbandsWorn >= 2);
        var kpi = board.Kpis.Single(k => k.Key == "wristbands_on_arrival");
        Assert.Equal(50m, kpi.Actual);
    }

    private WristbandService Service() => Service([Edit]);

    private WristbandService Service(string[] allowed)
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString())], "test");
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
        var principal = new PrincipalAccessor(http, new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);
        return new WristbandService(new Factory(database), new Tenant(SeedIds.Property), new SessionUser(principal), principal,
            new Authorization(allowed), NullLogger<WristbandService>.Instance);
    }

    private async Task<List<Guid>> UnitsAsync()
    {
        await using var db = database.CreateContext();
        return await db.Units
            .Where(u => u.PropertyId == SeedIds.Property && !u.IsDeleted && u.Status == UnitStatus.Active)
            .OrderBy(u => u.Name)
            .Select(u => u.Id)
            .ToListAsync();
    }

    private async Task<Guid> BookAsync(BookingStatus status, int adults = 2, Guid? unitId = null, DateOnly? checkIn = null)
    {
        await using var db = database.CreateContext();
        var unit = unitId ?? (await UnitsAsync())[0];
        var now = DateTime.UtcNow;
        var start = checkIn ?? Day.AddDays(-1);
        var booking = new E.Booking
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            UnitId = unit,
            BookingCode = $"WRB-{Guid.NewGuid():N}"[..20],
            Source = BookingSource.Manual,
            CheckIn = start,
            CheckOut = start.AddDays(3),
            Adults = adults,
            Status = status,
            Currency = "MXN",
            SubtotalAmount = 2000m,
            TotalAmount = 2000m,
            PaidAmount = 0m,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        _bookings.Add(booking.Id);
        return booking.Id;
    }

    private async Task<Guid> CompanionAsync(Guid bookingId, string name)
    {
        await using var db = database.CreateContext();
        var guest = new E.BookingGuest { Id = Guid.CreateVersion7(), BookingId = bookingId, Name = name, SortOrder = 1 };
        db.BookingGuests.Add(guest);
        await db.SaveChangesAsync();
        return guest.Id;
    }

    private async Task<(Guid Id, string Code, string Uid)> TagAsync(TagKind kind, TagCondition condition = TagCondition.Ok)
    {
        await using var db = database.CreateContext();
        var bytes = Guid.NewGuid().ToByteArray()[..7];
        var tag = new E.LuggageTag
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            Code = $"PT-{Guid.NewGuid():N}"[..12].ToUpperInvariant(),
            Kind = kind,
            Uid = string.Join(":", bytes.Select(b => b.ToString("X2"))),
            Material = "Silicón",
            Condition = condition
        };

        db.LuggageTags.Add(tag);
        await db.SaveChangesAsync();
        _tags.Add(tag.Id);
        return (tag.Id, tag.Code, tag.Uid!);
    }

    private async Task<Guid> RackAsync()
    {
        await using var db = database.CreateContext();
        var rack = new E.StorageRack { Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, Area = "Prueba", Name = "Rack de prueba", Capacity = 4 };
        db.StorageRacks.Add(rack);
        await db.SaveChangesAsync();
        _racks.Add(rack.Id);
        return rack.Id;
    }

    private async Task TicketAsync(string wristbandCode)
    {
        await using var db = database.CreateContext();
        var rack = new E.StorageRack { Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, Area = "Prueba", Name = "Rack de prueba", Capacity = 4 };
        db.StorageRacks.Add(rack);
        var ticket = new E.LuggageTicket
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            Code = $"LG{Guid.NewGuid():N}"[..14],
            GuestName = "Huésped de equipaje",
            WristbandId = wristbandCode,
            StorageRackId = rack.Id,
            Moment = StorageMoment.PreCheckIn,
            ReceivedAtUtc = DateTime.UtcNow
        };
        db.LuggageTickets.Add(ticket);
        await db.SaveChangesAsync();
        _racks.Add(rack.Id);
        _tickets.Add(ticket.Id);
    }

    private sealed class Tenant(Guid? propertyId) : ITenantContext
    {
        public Guid? PropertyId => propertyId;
        public bool IsSuperAdmin => false;
    }

    private sealed class Factory(SqlTestDatabase database) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => database.CreateContext();
    }

    private sealed class Authorization(string[] allowed) : IAuthorizationService
    {
        public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, IEnumerable<IAuthorizationRequirement> requirements) =>
            Task.FromResult(AuthorizationResult.Failed());

        public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, string policyName) =>
            Task.FromResult(allowed.Contains(policyName) ? AuthorizationResult.Success() : AuthorizationResult.Failed());
    }
}
