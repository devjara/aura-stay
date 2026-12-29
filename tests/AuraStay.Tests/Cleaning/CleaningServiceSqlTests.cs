using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Modules;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Dashboard.Models;
using AuraStay.Web.Features.Dashboard.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.Cleaning.Models;
using AuraStay.Web.Features.Hospitality.Cleaning.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;
using ModelStatus = AuraStay.Web.Features.Hospitality.Bookings.Models.BookingStatus;

namespace AuraStay.Tests.Cleaning;

/// <summary>
/// Limpieza contra SQL Server, en un día lejano sin reservas sembradas. Borra lo que creó.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class CleaningServiceSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private static readonly DateOnly Day = DateOnly.FromDateTime(DateTime.Now).AddDays(330);

    private readonly List<Guid> _bookings = [];
    private Guid _unit;

    public async Task InitializeAsync()
    {
        await using var db = database.CreateContext();
        _unit = await db.Units.Where(u => u.PropertyId == SeedIds.Property && !u.IsDeleted && u.Status == UnitStatus.Active)
            .OrderBy(u => u.Name).Select(u => u.Id).FirstAsync();
        await db.UnitCleanings.Where(c => c.UnitId == _unit).ExecuteDeleteAsync();
    }

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.UnitCleanings.Where(c => c.UnitId == _unit).ExecuteDeleteAsync();
        await db.PropertyModules.Where(m => m.PropertyId == SeedIds.Property && m.ModuleKey == ModulesInUse.KeyFor(ModuleAccess.Cleaning)).ExecuteDeleteAsync();
        await db.BookingStatusHistory.Where(h => _bookings.Contains(h.BookingId)).ExecuteDeleteAsync();
        await db.Bookings.Where(b => _bookings.Contains(b.Id)).ExecuteDeleteAsync();
    }

    /// <summary>La salida deja la unidad «Por limpiar» y Reservas lo enseña; al terminar, las dos pestañas la dan por lista.</summary>
    [Fact]
    public async Task A_check_out_asks_for_cleaning_until_someone_finishes()
    {
        var stay = await BookAsync(Day.AddDays(-2), Day, BookingStatus.CheckedIn);
        Assert.Equal(CleaningState.None, (await UnitAsync()).State);

        Assert.Equal(ModelStatus.CheckedOut, (await Bookings().TransitionAsync(stay, ModelStatus.CheckedOut))!.Status);
        Assert.Equal(CleaningState.Dirty, (await UnitAsync()).State);
        Assert.StartsWith("Salieron", (await UnitAsync()).Since);
        Assert.Equal(CleaningState.Dirty, await ReceptionAsync());

        await Service().StartAsync(_unit);
        Assert.Equal(CleaningState.InProgress, await ReceptionAsync());

        await Service().FinishAsync(_unit);
        Assert.Equal(CleaningState.Ready, (await UnitAsync()).State);
        Assert.Equal(CleaningState.Ready, await ReceptionAsync());

        await using var db = database.CreateContext();
        var row = await db.UnitCleanings.SingleAsync(c => c.UnitId == _unit);
        Assert.Equal((stay, SeedIds.Management, SeedIds.Management), (row.BookingId!.Value, row.StartedByUserId!.Value, row.ReadyByUserId!.Value));
    }

    /// <summary>La pestaña dice cuántas personas llegan, a qué hora y qué preparar, sin nombre ni folio.</summary>
    [Fact]
    public async Task The_board_tells_what_to_prepare()
    {
        await BookAsync(Day, Day.AddDays(2), BookingStatus.Confirmed, "  Cuna  ");

        var unit = await UnitAsync();

        Assert.Equal((DoorState.Arriving, 3, "Cuna", new TimeOnly(13, 30)), (unit.Door, unit.People!.Value, unit.Prepare, unit.Arrival!.Value));
    }

    /// <summary>Antes de registrar la llegada se sabe si la unidad sigue pendiente.</summary>
    [Fact]
    public async Task An_arrival_knows_whether_its_unit_is_pending()
    {
        var arrival = await BookAsync(Day, Day.AddDays(2), BookingStatus.Confirmed);
        Assert.Equal(CleaningState.None, await Service().PendingAsync(arrival));

        await Service().ReopenAsync(_unit);
        Assert.Equal(CleaningState.Dirty, await Service().PendingAsync(arrival));

        await Service().StartAsync(_unit);
        Assert.Equal(CleaningState.InProgress, await Service().PendingAsync(arrival));

        await Service().FinishAsync(_unit);
        Assert.Equal(CleaningState.None, await Service().PendingAsync(arrival));
    }

    /// <summary>Deshacer devuelve cada paso al anterior.</summary>
    [Fact]
    public async Task Undo_returns_to_the_previous_step()
    {
        var reopened = await Service().ReopenAsync(_unit);
        await Service().UndoAsync(reopened);
        Assert.Equal(CleaningState.Ready, (await UnitAsync()).State);

        await Service().ReopenAsync(_unit);
        await Service().UndoAsync(await Service().StartAsync(_unit));
        Assert.Equal(CleaningState.Dirty, (await UnitAsync()).State);

        await Service().StartAsync(_unit);
        await Service().UndoAsync(await Service().FinishAsync(_unit));
        Assert.Equal(CleaningState.InProgress, (await UnitAsync()).State);
    }

    /// <summary>Si otra persona siguió, Deshacer no pisa su cambio.</summary>
    [Fact]
    public async Task Undo_does_not_step_on_someone_else()
    {
        await Service().ReopenAsync(_unit);
        var started = await Service().StartAsync(_unit);
        await Service().FinishAsync(_unit);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().UndoAsync(started));
        Assert.Equal(CleaningState.Ready, (await UnitAsync()).State);
    }

    /// <summary>Dos personas que tocan a la vez no dejan dos limpiezas abiertas.</summary>
    [Fact]
    public async Task Two_people_at_once_leave_one_open_cleaning()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            try
            {
                await Service().ReopenAsync(_unit);
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }));

        Assert.Single(results, ok => ok);
        await using var db = database.CreateContext();
        Assert.Equal(1, await db.UnitCleanings.CountAsync(c => c.UnitId == _unit));
    }

    /// <summary>Una salida con la limpieza anterior a medias vuelve a empezarla.</summary>
    [Fact]
    public async Task A_new_check_out_restarts_an_unfinished_cleaning()
    {
        var stay = await BookAsync(Day.AddDays(-1), Day, BookingStatus.CheckedIn);
        await Service().ReopenAsync(_unit);
        await Service().StartAsync(_unit);

        await Bookings().TransitionAsync(stay, ModelStatus.CheckedOut);

        Assert.Equal(CleaningState.Dirty, (await UnitAsync()).State);
    }

    /// <summary>Quien marcó Limpieza como «No se usa» no acumula pendientes ni recibe avisos al registrar llegadas.</summary>
    [Fact]
    public async Task Turned_off_it_stays_out_of_the_way()
    {
        await using (var db = database.CreateContext())
        {
            db.PropertyModules.Add(new E.PropertyModule { PropertyId = SeedIds.Property, ModuleKey = ModulesInUse.KeyFor(ModuleAccess.Cleaning), IsEnabled = false });
            await db.SaveChangesAsync();
        }

        var stay = await BookAsync(Day.AddDays(-1), Day, BookingStatus.CheckedIn);
        await Bookings().TransitionAsync(stay, ModelStatus.CheckedOut);

        Assert.Equal(CleaningState.None, await ReceptionAsync());
        Assert.Equal(CleaningState.None, await Service().PendingAsync(stay));
        await using var check = database.CreateContext();
        Assert.False(await check.UnitCleanings.AnyAsync(c => c.UnitId == _unit));
    }

    /// <summary>Otra propiedad no ve ni marca esta unidad.</summary>
    [Fact]
    public async Task Another_property_cannot_touch_the_unit()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service(Guid.NewGuid()).ReopenAsync(_unit));
        Assert.Empty((await Service(Guid.NewGuid()).GetAsync(Day))!.Units);
        Assert.Null(await Service(null).GetAsync(Day));
    }

    private async Task<CleaningUnit> UnitAsync() => (await Service().GetAsync(Day))!.Units.Single(u => u.Id == _unit);

    private async Task<CleaningState> ReceptionAsync() =>
        (await new ReceptionBoardService(new Factory(database), new Tenant(SeedIds.Property), TimeProvider.System).GetAsync(Day))!
            .Doors.Units.Single(u => u.Id == _unit).Cleaning;

    private CleaningService Service() => Service(SeedIds.Property);

    private CleaningService Service(Guid? property) =>
        new(new Factory(database), new Tenant(property), StaffMailFixture.Session(SeedIds.Management), TestGuard.Allow, TimeProvider.System);

    private BookingService Bookings() =>
        new(new Factory(database), new Tenant(SeedIds.Property), StaffMailFixture.Session(SeedIds.Management), TestGuard.Allow, NullLogger<BookingService>.Instance);

    private async Task<Guid> BookAsync(DateOnly checkIn, DateOnly checkOut, BookingStatus status, string? requests = null)
    {
        await using var db = database.CreateContext();
        var now = DateTime.UtcNow;
        var booking = new E.Booking
        {
            Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, UnitId = _unit, BookingCode = $"CLN-{Guid.NewGuid():N}"[..20],
            Source = BookingSource.Manual, CheckIn = checkIn, CheckOut = checkOut, CheckInTime = new TimeOnly(13, 30), Adults = 2, Children = 1, Status = status,
            Currency = "MXN", SubtotalAmount = 2000m, TotalAmount = 2000m, PaidAmount = 2000m, SpecialRequests = requests, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        _bookings.Add(booking.Id);
        return booking.Id;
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
}
