using System.Security.Claims;
using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Events.Leads.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.Payments.Models;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;
using M = AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Tests.Payments;

/// <summary>
/// Cobros y reembolsos simultáneos o repetidos contra SQL Server: el dinero se registra una vez y el saldo cuadra con sus filas.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class PaymentIdempotencySqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private const string OwnPin = "1234";
    private const string ApproverPin = "9876";

    private static readonly PasswordHasher<E.User> Hasher = new();
    private readonly Guid _cashier = Guid.CreateVersion7();
    private readonly Guid _approver = Guid.CreateVersion7();
    private readonly Guid _event = Guid.CreateVersion7();
    private Guid _booking;

    public async Task InitializeAsync()
    {
        await using (var db = database.CreateContext())
        {
            db.Users.AddRange(Person(_cashier, OwnPin), Person(_approver, ApproverPin));
            await db.SaveChangesAsync();
        }

        _booking = (await TestStays.CheckedInAsync(database)).Id;
    }

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.Payments.IgnoreQueryFilters().Where(p => p.InquiryId == _event && p.RefundsPaymentId != null).ExecuteDeleteAsync();
        await db.Payments.IgnoreQueryFilters().Where(p => p.InquiryId == _event).ExecuteDeleteAsync();
        await db.PrivateEventInquiries.IgnoreQueryFilters().Where(i => i.Id == _event).ExecuteDeleteAsync();
        await db.AuditEntries.IgnoreQueryFilters().Where(a => a.ActorUserId == _cashier).ExecuteDeleteAsync();
        await db.Payments.IgnoreQueryFilters().Where(p => p.BookingId == _booking && p.RefundsPaymentId != null).ExecuteDeleteAsync();
        await db.Payments.IgnoreQueryFilters().Where(p => p.BookingId == _booking).ExecuteDeleteAsync();
        await db.CashShifts.IgnoreQueryFilters().Where(s => s.OpenedByUserId == _cashier).ExecuteDeleteAsync();
        await db.Users.IgnoreQueryFilters().Where(u => u.Id == _cashier || u.Id == _approver).ExecuteDeleteAsync();
        await TestStays.RetireAsync(database);
    }

    /// <summary>
    /// Ocho cobros del saldo completo a la vez: entra uno y la reserva no queda pagada de más.
    /// </summary>
    [Fact]
    public async Task Simultaneous_payments_never_collect_more_than_the_balance()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => Payments().RegisterAsync(Charge(TestStays.StayTotal)))));

        Assert.Single(results, r => r.Ok);
        await AssertBalanceAsync(TestStays.StayTotal, rows: 1);
    }

    /// <summary>
    /// Ocho cobros a la vez desde el detalle de la reserva: tampoco se cobra dos veces.
    /// </summary>
    [Fact]
    public async Task Simultaneous_payments_from_the_booking_panel_never_overpay()
    {
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => Record.ExceptionAsync(() =>
            Bookings().RegisterPaymentAsync(_booking, TestStays.StayTotal, M.PaymentMethod.Transfer, null)))));

        await AssertBalanceAsync(TestStays.StayTotal, rows: 1);
    }

    /// <summary>
    /// Ocho reembolsos completos del mismo cobro a la vez: sale uno.
    /// </summary>
    [Fact]
    public async Task Simultaneous_refunds_return_the_money_once()
    {
        var paid = (await Payments().RegisterAsync(Charge(1000m))).Movement!;

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => Payments().RefundAsync(Refund(paid.Id, 1000m)))));

        Assert.Single(results, r => r.Ok);
        await AssertBalanceAsync(0m, rows: 2);
    }

    /// <summary>
    /// Devolver un cobro entero deja la reserva con lo que sí se quedó cobrado, no en negativo.
    /// </summary>
    [Fact]
    public async Task A_full_refund_leaves_the_other_payments_counted()
    {
        var first = (await Payments().RegisterAsync(Charge(1000m))).Movement!;
        await Payments().RegisterAsync(Charge(500m));

        Assert.True((await Payments().RefundAsync(Refund(first.Id, 1000m))).Ok);

        await AssertBalanceAsync(500m, rows: 3);
    }

    /// <summary>
    /// La misma operación enviada otra vez devuelve el cobro ya hecho, aunque el saldo ya no lo admita.
    /// </summary>
    [Fact]
    public async Task Repeating_a_payment_returns_the_one_already_saved()
    {
        var draft = Charge(TestStays.StayTotal);

        var first = await Payments().RegisterAsync(draft);
        var again = await Payments().RegisterAsync(draft);

        Assert.True(again.Ok);
        Assert.Equal(first.Movement!.Id, again.Movement!.Id);
        await AssertBalanceAsync(TestStays.StayTotal, rows: 1);
    }

    /// <summary>
    /// La misma operación con otro importe no se da por hecha: se dice qué quedó registrado.
    /// </summary>
    [Fact]
    public async Task Repeating_a_payment_with_another_amount_is_refused()
    {
        var draft = Charge(300m);
        await Payments().RegisterAsync(draft);

        var changed = await Payments().RegisterAsync(draft with { Amount = 400m });

        Assert.False(changed.Ok);
        Assert.Contains("ya se registró", changed.Error);
        await AssertBalanceAsync(300m, rows: 1);
    }

    /// <summary>
    /// El mismo reembolso enviado otra vez no devuelve el dinero dos veces.
    /// </summary>
    [Fact]
    public async Task Repeating_a_refund_returns_the_one_already_saved()
    {
        var paid = (await Payments().RegisterAsync(Charge(1000m))).Movement!;
        var draft = Refund(paid.Id, 400m);

        var first = await Payments().RefundAsync(draft);
        var again = await Payments().RefundAsync(draft);

        Assert.True(again.Ok);
        Assert.Equal(first.Movement!.Id, again.Movement!.Id);
        await AssertBalanceAsync(600m, rows: 2);
    }

    /// <summary>
    /// Desde el detalle de la reserva, la misma operación cobra una vez y no se pasa del saldo.
    /// </summary>
    [Fact]
    public async Task The_booking_panel_charges_once_per_command_and_never_above_the_balance()
    {
        var command = Guid.CreateVersion7();

        await Bookings().RegisterPaymentAsync(_booking, 1500m, M.PaymentMethod.Transfer, null, command);
        await Bookings().RegisterPaymentAsync(_booking, 1500m, M.PaymentMethod.Transfer, null, command);
        var tooMuch = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Bookings().RegisterPaymentAsync(_booking, 2500.01m, M.PaymentMethod.Transfer, null, Guid.CreateVersion7()));

        Assert.Contains("supera el saldo", tooMuch.Message);
        await AssertBalanceAsync(1500m, rows: 1);
    }

    /// <summary>
    /// Si la caja se cierra mientras se guarda un cobro en efectivo, el cobro no entra en un corte ya hecho.
    /// </summary>
    [Fact]
    public async Task Cash_does_not_land_in_a_box_that_closes_meanwhile()
    {
        var shift = await TestCashBoxes.EnsureOpenAsync(database, _cashier);
        var closesFirst = new BeforeSaveInterceptor(async () =>
        {
            await using var db = database.CreateContext();
            await db.CashShifts.IgnoreQueryFilters().Where(s => s.Id == shift)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, CashShiftStatus.Closed).SetProperty(x => x.ClosedAtUtc, DateTime.UtcNow));
        });

        var result = await Payments(closesFirst).RegisterAsync(Charge(200m) with { Provider = PaymentProvider.Cash });

        Assert.Equal(PaymentCommands.RaceMessage, result.Error);
        await AssertBalanceAsync(0m, rows: 0);
    }


    private PaymentDraft Charge(decimal amount) => new()
    {
        BookingId = _booking,
        Provider = PaymentProvider.Transfer,
        Concept = PaymentType.Balance,
        Amount = amount,
        PaidOn = DateOnly.FromDateTime(DateTime.Now)
    };

    private RefundDraft Refund(Guid payment, decimal amount) => new()
    {
        PaymentId = payment,
        Amount = amount,
        Reason = "Prueba de reembolso",
        RequesterPin = OwnPin,
        ApproverId = _approver,
        ApproverPin = ApproverPin
    };

    private async Task AssertBalanceAsync(decimal paid, int rows)
    {
        await using var db = database.CreateContext();
        Assert.Equal(rows, await db.Payments.IgnoreQueryFilters().CountAsync(p => p.BookingId == _booking));
        Assert.Equal(paid, await db.Bookings.IgnoreQueryFilters().Where(b => b.Id == _booking).Select(b => b.PaidAmount).SingleAsync());
    }

    /// <summary>
    /// Ocho devoluciones a la vez del mismo pago de un evento: sale una. Lo devuelto se vuelve a deber.
    /// </summary>
    [Fact]
    public async Task Event_money_goes_back_once_and_is_owed_again()
    {
        var full = Guid.CreateVersion7();
        var part = Guid.CreateVersion7();
        await using (var db = database.CreateContext())
        {
            db.PrivateEventInquiries.Add(new E.PrivateEventInquiry
            {
                Id = _event, PropertyId = SeedIds.Property, EventType = PrivateEventType.Birthday, Title = "Cumpleaños con devolución",
                DesiredDate = new DateOnly(2033, 3, 5), EstimatedGuests = 10, ClientName = "Jorge Luna", ClientEmail = "jorge@events.test",
                Status = InquiryStatus.Confirmed, VenueFee = 10000m, CreatedAtUtc = DateTime.UtcNow
            });
            db.Payments.AddRange(Deposit(full, 4000m), Deposit(part, 1000m));
            await db.SaveChangesAsync();
        }

        var payments = Payments();
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => payments.RefundEventAsync(Refund(full, 4000m)))));
        Assert.Single(results, r => r is null);

        var repeated = Refund(part, 400m);
        Assert.Null(await payments.RefundEventAsync(repeated));
        Assert.Null(await payments.RefundEventAsync(repeated));
        Assert.Contains("600", await payments.RefundEventAsync(Refund(part, 700m)));
        Assert.NotNull(await payments.RefundEventAsync(Refund(part, 100m) with { ApproverPin = "0000" }));

        var row = (await new LeadService(new SqlContextFactory(database), new Tenant(), TestGuard.Allow, NullLogger<LeadService>.Instance).AllAsync())
            .Single(r => r.Id == _event);
        Assert.Equal((600m, 9400m), (row.Paid, row.Owed));

        var listed = (await payments.AllAsync()).Single(m => m.Id == part);
        Assert.Equal((PaymentSource.Event, false), (listed.Source, listed.CanRefund));

        var plan = (await new EventPlanService(new SqlContextFactory(database), TestGuard.Allow, new SessionUser(Principal()),
            NullLogger<EventPlanService>.Instance).LoadAsync(_event))!;
        Assert.Equal(4, plan.Payments.Count);
        Assert.Equal((0m, 600m), (plan.Payments.Single(p => p.Id == full).Refundable, plan.Payments.Single(p => p.Id == part).Refundable));
    }

    /// <summary>
    /// El cobro de una mesa se devuelve una sola vez aunque se pida a la vez, nunca más de lo cobrado, y la propina no se devuelve.
    /// </summary>
    [Fact]
    public async Task Table_money_goes_back_once_and_never_the_tip()
    {
        var (table, check, paid, tip) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        await using var db = database.CreateContext();
        var restaurant = new E.Restaurant { Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, Name = "Devoluciones", CuisineType = "Mexicana", MaxCapacityPerSlot = 10 };
        db.Restaurants.Add(restaurant);
        db.RestaurantReservations.Add(new E.RestaurantReservation { Id = table, RestaurantId = restaurant.Id, ReservationDate = DateOnly.FromDateTime(DateTime.Today), TimeSlot = new(20, 0), PartySize = 2, GuestName = "Laura Soto", Status = TableStatus.Released, CreatedAtUtc = DateTime.UtcNow });
        db.TableChecks.Add(new E.TableCheck { Id = check, PropertyId = SeedIds.Property, RestaurantReservationId = table, Code = $"CHK-{table.ToString()[^6..]}", Label = "Mesa completa", Total = 900m, TipCard = 90m, Billing = TableCheckBilling.Pos, CreatedAtUtc = DateTime.UtcNow, ClosedAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync();
        db.Payments.AddRange(Charge(paid, 900m, PaymentType.Full), Charge(tip, 90m, PaymentType.Tip));
        await db.SaveChangesAsync();

        try
        {
            var payments = Payments();
            Assert.Equal(PaymentService.TipRefundMessage, (await payments.RefundTableAsync(Refund(tip, 90m))).Error);
            Assert.False((await payments.RefundTableAsync(Refund(paid, 100m) with { ApproverPin = "0000" })).Ok);

            var together = Refund(paid, 300m);
            await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Payments().RefundTableAsync(together)));
            Assert.Contains("600", (await payments.RefundTableAsync(Refund(paid, 700m))).Error);

            var rest = await payments.RefundTableAsync(Refund(paid, 600m));
            Assert.True(rest.Ok, rest.Error);
            Assert.Equal((PaymentSource.RestaurantExternal, "Laura Soto"), (rest.Movement!.Source, rest.Movement.GuestName));
            var rows = (await payments.AllAsync()).Where(m => m.TableId == table).ToList();
            Assert.Equal(4, rows.Count);
            Assert.Equal(0m, PaymentKpis.From(rows, 0m).NetCollected);
        }
        finally
        {
            await db.Payments.IgnoreQueryFilters().Where(p => p.TableCheckId == check && p.RefundsPaymentId != null).ExecuteDeleteAsync();
            await db.Payments.IgnoreQueryFilters().Where(p => p.TableCheckId == check).ExecuteDeleteAsync();
            await db.TableChecks.IgnoreQueryFilters().Where(c => c.Id == check).ExecuteDeleteAsync();
            await db.RestaurantReservations.Where(r => r.Id == table).ExecuteDeleteAsync();
            await db.Restaurants.IgnoreQueryFilters().Where(r => r.Id == restaurant.Id).ExecuteDeleteAsync();
        }

        E.Payment Charge(Guid id, decimal amount, PaymentType type) => new()
        {
            Id = id, PropertyId = SeedIds.Property, TableCheckId = check, Provider = PaymentProvider.PosTerminal, PaymentType = type,
            Amount = amount, Currency = "MXN", Status = PaymentStatus.Succeeded, RecordedByUserId = _cashier, PaidAtUtc = DateTime.UtcNow
        };
    }

    private E.Payment Deposit(Guid id, decimal amount) => new()
    {
        Id = id, PropertyId = SeedIds.Property, InquiryId = _event, Provider = PaymentProvider.Transfer, PaymentType = PaymentType.Deposit,
        Amount = amount, Currency = "MXN", Status = PaymentStatus.Succeeded, RecordedByUserId = _cashier, PaidAtUtc = DateTime.UtcNow
    };

    private PaymentService Payments(params IInterceptor[] interceptors)
    {
        var factory = new SqlContextFactory(database, interceptors);
        var provider = new ServiceCollection().AddScoped(_ => database.CreateContext()).BuildServiceProvider();
        var grants = new AccessGrantCache(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<AccessGrantCache>.Instance);
        var principal = Principal();

        return new PaymentService(factory, new Tenant(), new SessionUser(principal), principal, grants,
            new TwoPinVerifier(new SqlContextFactory(database), grants, Hasher, TimeProvider.System, NullLogger<TwoPinVerifier>.Instance));
    }

    private BookingService Bookings() => new(new SqlContextFactory(database), new Tenant(), new SessionUser(Principal()), TestGuard.Allow,
        NullLogger<BookingService>.Instance);

    private PrincipalAccessor Principal()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, _cashier.ToString()),
            new Claim(ClaimTypes.Role, nameof(UserRole.Admin)),
            new Claim(AuthClaims.PropertyId, SeedIds.Property.ToString())
        ], "test"));

        return new PrincipalAccessor(new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } },
            new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);
    }

    private static E.User Person(Guid id, string pin)
    {
        var name = $"cobro-{id:N}@test.local";
        var user = new E.User
        {
            Id = id,
            PropertyId = SeedIds.Property,
            FullName = $"Cobro {id.ToString()[..8]}",
            Role = UserRole.Admin,
            UserName = name,
            NormalizedUserName = name.ToUpperInvariant(),
            Email = name,
            NormalizedEmail = name.ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString(),
            IsActive = true
        };

        user.PinHash = Hasher.HashPassword(user, pin);
        return user;
    }

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
