using System.Security.Claims;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Dashboard.Models;
using AuraStay.Web.Features.Dashboard.Services;
using AuraStay.Web.Features.Hospitality.Reporting.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Dashboard;

/// <summary>
/// El panel de inicio contra SQL Server. Cada prueba trabaja en un día lejano,
/// sin reservas de los datos de prueba, y borra lo que creó.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class DashboardServiceSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private static readonly DateOnly Day = DateOnly.FromDateTime(DateTime.Now).AddDays(300);

    private readonly List<Guid> _bookings = [];
    private readonly List<Guid> _blocks = [];
    private readonly List<Guid> _payments = [];
    private readonly List<Guid> _restaurants = [];
    private readonly List<Guid> _activities = [];
    private readonly List<Guid> _inquiries = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.Payments.Where(p => _payments.Contains(p.Id) && p.RefundsPaymentId != null).ExecuteDeleteAsync();
        await db.Payments.Where(p => _payments.Contains(p.Id)).ExecuteDeleteAsync();
        await db.RestaurantReservations.Where(r => _restaurants.Contains(r.RestaurantId)).ExecuteDeleteAsync();
        await db.Restaurants.Where(r => _restaurants.Contains(r.Id)).ExecuteDeleteAsync();
        await db.ResortActivities.Where(a => _activities.Contains(a.Id)).ExecuteDeleteAsync();
        await db.PrivateEventInquiries.Where(i => _inquiries.Contains(i.Id)).ExecuteDeleteAsync();
        await db.BookingStatusHistory.Where(h => _bookings.Contains(h.BookingId)).ExecuteDeleteAsync();
        await db.Bookings.Where(b => _bookings.Contains(b.Id)).ExecuteDeleteAsync();
        await db.ManualBlocks.Where(b => _blocks.Contains(b.Id)).ExecuteDeleteAsync();
    }

    /// <summary>
    /// Recepción ve quién llega, quién ya llegó, quién se va y qué unidad está
    /// fuera de servicio. Una salida no ocupa la noche; una llegada sí.
    /// </summary>
    [Fact]
    public async Task The_front_desk_shows_today_arrivals_departures_and_occupancy()
    {
        var units = await UnitsAsync();
        var expected = await BookAsync(units[0], Day, Day.AddDays(2), BookingStatus.Confirmed, paid: 0m);
        var arrived = await BookAsync(units[1], Day, Day.AddDays(1), BookingStatus.CheckedIn, paid: 1000m);
        var leaving = await BookAsync(units[2], Day.AddDays(-2), Day, BookingStatus.CheckedIn, paid: 1000m);
        var staying = await BookAsync(units[3], Day.AddDays(-1), Day.AddDays(1), BookingStatus.Pending, paid: 1000m);
        await BlockAsync(units[4], Day, Day.AddDays(1));

        var desk = (await Service(ModuleAccess.ViewBookings).GetAsync(Day)).FrontDesk!;

        Assert.Equal([expected, arrived], desk.Arrivals.Select(a => a.BookingId).Order());
        Assert.Equal(expected, desk.Arrivals.First().BookingId);
        Assert.Equal((false, true), (desk.Arrivals.Single(a => a.BookingId == expected).Done, desk.Arrivals.Single(a => a.BookingId == arrived).Done));
        Assert.Equal(leaving, desk.Departures.Single().BookingId);
        Assert.False(desk.Departures.Single().Done);
        Assert.Equal(3, desk.OccupiedTonight);
        Assert.Equal(6, desk.GuestsInHouse);
        Assert.Equal(1 + await MaintenanceUnitsAsync(), desk.OutOfService);
        Assert.Equal(1, desk.ArrivalsPending);
        Assert.Equal(2000m + 1000m + 1000m, desk.BalanceDue);
        Assert.Equal(units.Count, desk.SellableUnits);
        Assert.DoesNotContain(staying, desk.Arrivals.Concat(desk.Departures).Select(s => s.BookingId));
    }

    /// <summary>
    /// La semana cuenta las noches ocupadas, descuenta lo bloqueado y marca
    /// cuántos llegan cada día.
    /// </summary>
    [Fact]
    public async Task The_week_counts_occupied_and_sellable_nights()
    {
        var units = await UnitsAsync();
        await BookAsync(units[0], Day, Day.AddDays(2), BookingStatus.Confirmed, paid: 0m);
        await BookAsync(units[1], Day.AddDays(1), Day.AddDays(3), BookingStatus.Confirmed, paid: 0m);
        await BlockAsync(units[2], Day, Day.AddDays(1));

        var week = (await Service(ModuleAccess.ViewBookings).GetAsync(Day)).Week!;

        Assert.Equal(DashboardService.WeekNights, week.Count);
        Assert.Equal((Day, 1, units.Count - 1, 1), (week[0].Date, week[0].Occupied, week[0].Available, week[0].Arrivals));
        Assert.Equal((2, units.Count, 1), (week[1].Occupied, week[1].Available, week[1].Arrivals));
        Assert.Equal((0, 0), (week[3].Occupied, week[3].Arrivals));
    }

    /// <summary>
    /// Sin permiso de ningún módulo no sale ningún bloque, pero sí el nombre de
    /// la propiedad: la pantalla explica por qué está vacía.
    /// </summary>
    [Fact]
    public async Task Without_permissions_no_block_is_returned()
    {
        var snapshot = await Service().GetAsync(Day);

        Assert.True(snapshot.HasProperty);
        Assert.True(snapshot.IsEmpty);
        Assert.Null(snapshot.Week);
    }

    /// <summary>Sin propiedad en la sesión, el panel no consulta nada.</summary>
    [Fact]
    public async Task Without_a_property_the_dashboard_is_empty()
    {
        var snapshot = await Service([ModuleAccess.ViewBookings], propertyId: null).GetAsync(Day);

        Assert.False(snapshot.HasProperty);
        Assert.Null(snapshot.FrontDesk);
    }

    /// <summary>
    /// Un módulo que falla no tumba el panel: su tarjeta no sale y las demás sí.
    /// </summary>
    [Fact]
    public async Task A_failing_block_does_not_take_the_dashboard_down()
    {
        var snapshot = await Service(ModuleAccess.ViewBookings, ModuleAccess.ViewLuggage).GetAsync(Day);

        Assert.NotNull(snapshot.FrontDesk);
        Assert.Null(snapshot.Luggage);
    }

    /// <summary>Objetos perdidos tiene su permiso: con él sale su bloque, y el de equipaje no.</summary>
    [Fact]
    public async Task Lost_property_does_not_need_the_luggage_permission()
    {
        var snapshot = await Service(ModuleAccess.ViewLostProperty).GetAsync(Day);

        Assert.NotNull(snapshot.LostProperty);
        Assert.Null(snapshot.Luggage);
        Assert.False(snapshot.IsEmpty);
    }

    /// <summary>Con permiso de Reportes, el mes en curso sale de los mismos números que Reportes.</summary>
    [Fact]
    public async Task Revenue_comes_from_the_reporting_service()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var snapshot = await Service(ModuleAccess.ViewReports).GetAsync(today);

        var report = await new ReportingService(new SqlContextFactory(database)).BuildAsync(new() { Period = AuraStay.Web.Features.Hospitality.Reporting.Models.ReportPeriod.ThisMonth }, today);

        Assert.NotNull(snapshot.Revenue);
        Assert.Equal(report.Kpis.Revenue, snapshot.Revenue.MonthToDate);
        Assert.Null(snapshot.FrontDesk);
    }

    /// <summary>
    /// Lo cobrado hoy es neto de devoluciones y por canal; un cobro fallido no
    /// suma, pero se cuenta para avisar. Ayer queda aparte para comparar.
    /// </summary>
    [Fact]
    public async Task Collections_are_net_of_refunds_per_channel_and_compared_with_yesterday()
    {
        var units = await UnitsAsync();
        var booking = await BookAsync(units[0], Day.AddDays(-1), Day.AddDays(2), BookingStatus.CheckedIn, paid: 0m);
        var cash = await PayAsync(booking, PaymentProvider.Cash, PaymentType.Full, 1000m, PaymentStatus.Succeeded, Day);
        await PayAsync(booking, PaymentProvider.Stripe, PaymentType.Deposit, 500m, PaymentStatus.Succeeded, Day);
        await PayAsync(booking, PaymentProvider.Cash, PaymentType.Refund, 200m, PaymentStatus.Succeeded, Day, refunds: cash);
        await PayAsync(booking, PaymentProvider.Stripe, PaymentType.Balance, 300m, PaymentStatus.Failed, Day);
        await PayAsync(booking, PaymentProvider.Transfer, PaymentType.Deposit, 400m, PaymentStatus.Succeeded, Day.AddDays(-1));

        var money = (await Service(ModuleAccess.ViewPayments).GetAsync(Day)).Collections!;

        Assert.Equal(1300m, money.Today);
        Assert.Equal(400m, money.Yesterday);
        Assert.Equal(225d, money.DeltaPct);
        Assert.Equal((800m, 1), money.ByMethod.Where(m => m.Provider == PaymentProvider.Cash).Select(m => (m.Net, m.Count)).Single());
        Assert.Equal(500m, money.ByMethod.Single(m => m.Provider == PaymentProvider.Stripe).Net);
        Assert.Equal(1, money.FailedToday);
        Assert.Equal(DashboardService.TrendDays, money.Trend!.Count);
        Assert.Equal((1300m, true), (money.Trend[^1].Value, money.Trend[^1].Current));
        Assert.Equal(400m, money.Trend[^2].Value);
    }

    /// <summary>
    /// La cartera reparte el saldo por la llegada de cada reserva y suma lo
    /// mismo que el saldo por cobrar; las pagadas y las canceladas no entran.
    /// </summary>
    [Fact]
    public async Task Receivables_split_the_outstanding_balance_by_arrival()
    {
        var before = (await Service(ModuleAccess.ViewPayments).GetAsync(Day)).Collections!;
        var units = await UnitsAsync();
        await BookAsync(units[0], Day.AddDays(-2), Day.AddDays(1), BookingStatus.CheckedIn, paid: 500m);
        await BookAsync(units[1], Day.AddDays(10), Day.AddDays(12), BookingStatus.Confirmed, paid: 0m);
        await BookAsync(units[0], Day.AddDays(3), Day.AddDays(4), BookingStatus.Confirmed, paid: 2000m);
        await BookAsync(units[1], Day.AddDays(4), Day.AddDays(5), BookingStatus.Cancelled, paid: 0m);

        var after = (await Service(ModuleAccess.ViewPayments).GetAsync(Day)).Collections!;
        (decimal Amount, int Bookings) Added(DashboardAgingSpan span)
        {
            var was = before.Aging!.Single(b => b.Span == span);
            var now = after.Aging!.Single(b => b.Span == span);
            return (now.Amount - was.Amount, now.Bookings - was.Bookings);
        }

        Assert.Equal(3500m, after.Outstanding - before.Outstanding);
        Assert.Equal(after.Outstanding, after.Aging!.Sum(b => b.Amount));
        Assert.Equal((1500m, 1), Added(DashboardAgingSpan.Overdue));
        Assert.Equal((2000m, 1), Added(DashboardAgingSpan.NextMonth));
        Assert.Equal((0m, 0), Added(DashboardAgingSpan.NextWeek));
    }

    /// <summary>
    /// La venta del día cuenta las reservas creadas hoy, aparta las canceladas
    /// y avisa de las que llegan esta semana sin confirmar.
    /// </summary>
    [Fact]
    public async Task Sales_count_todays_new_bookings_cancellations_and_unconfirmed_arrivals()
    {
        var units = await UnitsAsync();
        var createdAt = NoonUtc(Day);
        await BookAsync(units[0], Day.AddDays(3), Day.AddDays(5), BookingStatus.Pending, paid: 0m, createdAt);
        await BookAsync(units[1], Day.AddDays(5), Day.AddDays(6), BookingStatus.Confirmed, paid: 0m, createdAt);
        var cancelled = await BookAsync(units[2], Day.AddDays(40), Day.AddDays(42), BookingStatus.Cancelled, paid: 0m, createdAt.AddDays(-10));
        await HistoryAsync(cancelled, BookingStatus.Cancelled, createdAt);

        var sales = (await Service(ModuleAccess.ViewBookings).GetAsync(Day)).Sales!;

        Assert.Equal((2, 4000m, 1), (sales.NewBookings, sales.NewBookingsValue, sales.Cancellations));
        Assert.Equal((BookingSource.Manual, 2), (sales.BySource.Single().Source, sales.BySource.Single().Count));
        Assert.Equal(1, sales.UnconfirmedNextWeek);
        Assert.Equal(4000m, sales.OnTheBooksNextMonth);
        Assert.Equal(4000m, sales.Trend![^1].Value);
        Assert.Equal(0m, sales.Trend[^2].Value);
    }

    /// <summary>
    /// El restaurante cuenta reservas y comensales vivos: una cancelada o un
    /// «no llegó» no ocupan mesa, las sentadas ya no salen como próximas y las
    /// que faltan por confirmar van primero.
    /// </summary>
    [Fact]
    public async Task The_restaurant_counts_live_tables_and_lists_the_upcoming_ones()
    {
        var restaurant = await RestaurantAsync();
        await TableAsync(restaurant, new(14, 0), 2, TableStatus.Seated);
        var next = await TableAsync(restaurant, new(20, 0), 4, TableStatus.Pending);
        await TableAsync(restaurant, new(19, 0), 3, TableStatus.Confirmed);
        await TableAsync(restaurant, new(21, 0), 6, TableStatus.Cancelled);
        await TableAsync(restaurant, new(13, 0), 2, TableStatus.NoShow);

        var tables = (await Service(ModuleAccess.ViewRestaurant).GetAsync(Day)).Restaurant!;

        Assert.Equal((3, 9, 1, 1, 1, 1), (tables.Reservations, tables.Covers, tables.Seated, tables.Pending, tables.NoShows, tables.Cancelled));
        Assert.Equal([new TimeOnly(20, 0), new TimeOnly(19, 0)], tables.Upcoming.Select(t => t.Time));
        Assert.Contains(next, tables.Upcoming.Select(t => t.Id));
    }

    /// <summary>
    /// Eventos trae la agenda de hoy, las solicitudes por atender y los
    /// privados confirmados del próximo mes.
    /// </summary>
    [Fact]
    public async Task Events_bring_todays_agenda_open_inquiries_and_confirmed_private_events()
    {
        var activity = await ActivityAsync(Day);
        var confirmed = await InquiryAsync(InquiryStatus.Confirmed, Day.AddDays(10));
        await InquiryAsync(InquiryStatus.New, Day.AddDays(60));

        var events = (await Service(ModuleAccess.ViewEvents).GetAsync(Day)).Events!;

        await using var db = database.CreateContext();
        var open = await db.PrivateEventInquiries.CountAsync(i => i.PropertyId == SeedIds.Property && i.Status == InquiryStatus.New);

        Assert.Equal(activity, events.Today.Single().Id);
        Assert.Equal(open, events.NewInquiries);
        Assert.Contains(confirmed, events.Upcoming.Select(e => e.Id));
    }

    private DashboardService Service(params string[] allowed) => Service(allowed, SeedIds.Property);

    private DashboardService Service(string[] allowed, Guid? propertyId)
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString())], "test");
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
        var principal = new PrincipalAccessor(http, new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);

        var services = new ServiceCollection()
            .AddScoped<IDbContextFactory<AppDbContext>>(_ => new Factory(database))
            .AddScoped<ReportingService>()
            .BuildServiceProvider();

        return new DashboardService(new Factory(database), new Tenant(propertyId), principal,
            new Authorization(allowed), TimeProvider.System, services, NullLogger<DashboardService>.Instance);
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

    private async Task<int> MaintenanceUnitsAsync()
    {
        await using var db = database.CreateContext();
        return await db.Units.CountAsync(u => u.PropertyId == SeedIds.Property && !u.IsDeleted && u.Status == UnitStatus.Maintenance);
    }

    private async Task<Guid> BookAsync(Guid unitId, DateOnly checkIn, DateOnly checkOut, BookingStatus status, decimal paid, DateTime? createdAtUtc = null)
    {
        await using var db = database.CreateContext();
        var now = createdAtUtc ?? DateTime.UtcNow;
        var booking = new E.Booking
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            UnitId = unitId,
            BookingCode = $"DSH-{Guid.NewGuid():N}"[..20],
            Source = BookingSource.Manual,
            CheckIn = checkIn,
            CheckOut = checkOut,
            Adults = 2,
            Status = status,
            Currency = "MXN",
            SubtotalAmount = 2000m,
            TotalAmount = 2000m,
            PaidAmount = paid,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        _bookings.Add(booking.Id);
        return booking.Id;
    }

    private async Task BlockAsync(Guid unitId, DateOnly start, DateOnly end)
    {
        await using var db = database.CreateContext();
        var block = new E.ManualBlock
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            UnitId = unitId,
            StartDate = start,
            EndDate = end,
            Reason = BlockKind.Maintenance,
            CreatedByUserId = SeedIds.Management,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.ManualBlocks.Add(block);
        await db.SaveChangesAsync();
        _blocks.Add(block.Id);
    }

    /// <summary>El mediodía local de un día, en UTC: cae dentro del día en cualquier huso.</summary>
    private static DateTime NoonUtc(DateOnly day) =>
        TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(new TimeOnly(12, 0)), TimeZoneInfo.Local);

    private async Task<Guid> PayAsync(Guid bookingId, PaymentProvider provider, PaymentType type, decimal amount,
        PaymentStatus status, DateOnly day, Guid? refunds = null)
    {
        await using var db = database.CreateContext();
        var payment = new E.Payment
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            BookingId = bookingId,
            Provider = provider,
            PaymentType = type,
            Amount = amount,
            Currency = "MXN",
            Status = status,
            RefundsPaymentId = refunds,
            RefundReason = refunds is null ? null : "Prueba del panel",
            PaidAtUtc = NoonUtc(day)
        };

        db.Payments.Add(payment);
        await db.SaveChangesAsync();
        _payments.Add(payment.Id);
        return payment.Id;
    }

    private async Task HistoryAsync(Guid bookingId, BookingStatus to, DateTime atUtc)
    {
        await using var db = database.CreateContext();
        db.BookingStatusHistory.Add(new E.BookingStatusHistory
        {
            Id = Guid.CreateVersion7(),
            BookingId = bookingId,
            FromStatus = BookingStatus.Confirmed,
            ToStatus = to,
            ChangedAtUtc = atUtc
        });
        await db.SaveChangesAsync();
    }

    private async Task<Guid> RestaurantAsync()
    {
        await using var db = database.CreateContext();
        var restaurant = new E.Restaurant
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            Name = "Restaurante del panel",
            CuisineType = "Mexicana",
            MaxCapacityPerSlot = 40
        };

        db.Restaurants.Add(restaurant);
        await db.SaveChangesAsync();
        _restaurants.Add(restaurant.Id);
        return restaurant.Id;
    }

    private async Task<Guid> TableAsync(Guid restaurantId, TimeOnly time, int party, TableStatus status)
    {
        await using var db = database.CreateContext();
        var table = new E.RestaurantReservation
        {
            Id = Guid.CreateVersion7(),
            RestaurantId = restaurantId,
            ReservationDate = Day,
            TimeSlot = time,
            PartySize = party,
            GuestName = $"Mesa {time:HH:mm}",
            Status = status,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.RestaurantReservations.Add(table);
        await db.SaveChangesAsync();
        return table.Id;
    }

    private async Task<Guid> ActivityAsync(DateOnly day)
    {
        await using var db = database.CreateContext();
        var activity = new E.ResortActivity
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            Title = "Yoga del panel",
            ActivityDate = day,
            StartTime = new(8, 0),
            Location = "Terraza",
            IsPublished = true
        };

        db.ResortActivities.Add(activity);
        await db.SaveChangesAsync();
        _activities.Add(activity.Id);
        return activity.Id;
    }

    private async Task<Guid> InquiryAsync(InquiryStatus status, DateOnly date)
    {
        await using var db = database.CreateContext();
        var inquiry = new E.PrivateEventInquiry
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            EventType = PrivateEventType.Corporate,
            Title = "Evento del panel",
            DesiredDate = date,
            EstimatedGuests = 30,
            ClientName = "Cliente de prueba",
            ClientEmail = "cliente@example.test",
            Status = status,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.PrivateEventInquiries.Add(inquiry);
        await db.SaveChangesAsync();
        _inquiries.Add(inquiry.Id);
        return inquiry.Id;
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
