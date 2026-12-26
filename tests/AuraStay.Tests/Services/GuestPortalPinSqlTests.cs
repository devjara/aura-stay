using AuraStay.Tests.Support.Fixtures;
using System.Security.Claims;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;
using ModelStatus = AuraStay.Web.Features.Hospitality.Bookings.Models.BookingStatus;

namespace AuraStay.Tests.Services;

/// <summary>
/// El PIN del portal contra SQL Server: quién entra, cuándo deja de entrar y
/// qué lo bloquea. Cada prueba usa una sola estancia propia.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class GuestPortalPinSqlTests(SqlTestDatabase database)
{
    private readonly IDataProtectionProvider _protection = new EphemeralDataProtectionProvider();

    /// <summary>
    /// Regenerar el PIN deja fuera el anterior y expulsa a quien ya estaba dentro con él.
    /// </summary>
    [Fact]
    public async Task A_new_pin_locks_out_the_old_one_and_ends_open_sessions()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await WithStayAsync(async stay =>
        {
            var oldPin = await Chat(clock).RegeneratePinAsync(stay.Id);
            var oldSession = await Portal(clock).SignInAsync(stay.Unit, oldPin);

            clock.Advance(TimeSpan.FromMinutes(1));
            var newPin = await Chat(clock).RegeneratePinAsync(stay.Id);

            Assert.Null(await Portal(clock).ResumeAsync(oldSession.Token));
            if (newPin != oldPin)
                await Assert.ThrowsAsync<InvalidOperationException>(() => Portal(clock).SignInAsync(stay.Unit, oldPin));
            Assert.Equal(stay.Id, (await Portal(clock).SignInAsync(stay.Unit, newPin)).BookingId);
        });
    }

    /// <summary>
    /// Una estancia anterior a la que no se le dio salida no estorba a quien está ahora en la unidad.
    /// </summary>
    [Fact]
    public async Task An_expired_stay_without_checkout_does_not_block_the_current_guest()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await WithStayAsync(async stay =>
        {
            var expired = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
            await using (var db = database.CreateContext())
            {
                var row = (E.Booking)db.Entry(await db.Bookings.IgnoreQueryFilters().SingleAsync(b => b.Id == stay.Id)).CurrentValues.ToObject();
                row.Id = expired;
                row.RowVersion = null;
                row.BookingCode = $"OLD-{Guid.NewGuid():N}"[..20];
                row.CheckIn = row.CheckIn.AddDays(-9);
                row.CheckOut = row.CheckIn.AddDays(3);
                db.Bookings.Add(row);
                await db.SaveChangesAsync();
            }

            try
            {
                var pin = await Chat(clock).RegeneratePinAsync(stay.Id);
                Assert.Equal(stay.Id, (await Portal(clock).SignInAsync(stay.Unit, pin)).BookingId);
            }
            finally
            {
                await using var db = database.CreateContext();
                await db.Bookings.IgnoreQueryFilters().Where(b => b.Id == expired).ExecuteDeleteAsync();
            }
        });
    }

    /// <summary>
    /// A la hora de salida el portal se cierra solo, aunque recepción aún no haga el check-out.
    /// </summary>
    [Fact]
    public async Task The_portal_closes_at_checkout_time_even_without_a_checkout()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await WithStayAsync(async stay =>
        {
            var pin = await Chat(clock).RegeneratePinAsync(stay.Id);
            var session = await Portal(clock).SignInAsync(stay.Unit, pin);

            clock.SetUtcNow(stay.CheckoutUtc.AddMinutes(1));

            Assert.Null(await Portal(clock).ResumeAsync(session.Token));
            await Assert.ThrowsAsync<InvalidOperationException>(() => Portal(clock).SignInAsync(stay.Unit, pin));
        });
    }

    /// <summary>
    /// El check-out borra el acceso de la base, no solo lo esconde.
    /// </summary>
    [Fact]
    public async Task Checking_out_deletes_the_portal_access()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await WithStayAsync(async stay =>
        {
            var pin = await Chat(clock).RegeneratePinAsync(stay.Id);
            var session = await Portal(clock).SignInAsync(stay.Unit, pin);

            await using (var db = database.CreateContext())
                await Bookings(db).TransitionAsync(stay.Id, ModelStatus.CheckedOut);

            await using var check = database.CreateContext();
            Assert.False(await check.GuestPortalAccess.AnyAsync(a => a.BookingId == stay.Id));
            Assert.Null(await Portal(clock).ResumeAsync(session.Token));
        });
    }

    /// <summary>
    /// Cinco PIN equivocados bloquean el portal, incluso para el PIN correcto,
    /// hasta que pasa el tiempo de bloqueo.
    /// </summary>
    [Fact]
    public async Task Five_wrong_pins_lock_the_portal_until_the_lockout_ends()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await WithStayAsync(async stay =>
        {
            var pin = await Chat(clock).RegeneratePinAsync(stay.Id);
            var wrong = pin == "1000" ? "1001" : "1000";

            for (var i = 0; i < ChatRules.MaxPinAttempts; i++)
                await Assert.ThrowsAsync<InvalidOperationException>(() => Portal(clock).SignInAsync(stay.Unit, wrong));

            await Assert.ThrowsAsync<InvalidOperationException>(() => Portal(clock).SignInAsync(stay.Unit, pin));

            clock.Advance(ChatRules.PinLockout + TimeSpan.FromSeconds(1));
            Assert.Equal(stay.Id, (await Portal(clock).SignInAsync(stay.Unit, pin)).BookingId);
        });
    }

    private sealed record Stay(Guid Id, PortalUnit Unit, DateTime CheckoutUtc);

    /// <summary>
    /// Una estancia en casa, sin saldo, en una unidad sin otra estancia en
    /// casa: el portal entra por la unidad y no debe encontrar la de otra prueba.
    /// </summary>
    private async Task WithStayAsync(Func<Stay, Task> body)
    {
        var id = Guid.CreateVersion7();
        Stay stay;

        await using (var db = database.CreateContext())
        {
            var unit = await db.Units.IgnoreQueryFilters()
                .Where(u => u.PropertyId == SeedIds.Property && !u.IsDeleted)
                .Where(u => !db.Bookings.IgnoreQueryFilters().Any(b => b.UnitId == u.Id && b.Status == BookingStatus.CheckedIn))
                .OrderBy(u => u.Name)
                .FirstOrDefaultAsync()
                ?? throw new InvalidOperationException("No queda ninguna unidad sembrada sin estancia en casa.");
            var property = await db.Properties.IgnoreQueryFilters().SingleAsync(p => p.Id == SeedIds.Property);

            var today = DateOnly.FromDateTime(DateTime.Now);
            var now = DateTime.UtcNow;
            db.Bookings.Add(new E.Booking
            {
                Id = id,
                PropertyId = SeedIds.Property,
                UnitId = unit.Id,
                BookingCode = $"PIN-{Guid.NewGuid():N}"[..20],
                Source = BookingSource.Manual,
                CheckIn = today.AddDays(-1),
                CheckOut = today.AddDays(2),
                Adults = 1,
                Status = BookingStatus.CheckedIn,
                Currency = "MXN",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            });
            await db.SaveChangesAsync();

            stay = new Stay(id, new PortalUnit(SeedIds.Property, unit.Id, unit.Name, property.Name),
                ChatRules.CheckoutUtc(today.AddDays(2), null, property.CheckOutTime));
        }

        try
        {
            await body(stay);
        }
        finally
        {
            await using var cleanup = database.CreateContext();
            await cleanup.GuestPortalAccess.Where(a => a.BookingId == id).ExecuteDeleteAsync();
            await cleanup.Bookings.IgnoreQueryFilters().Where(b => b.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, BookingStatus.Cancelled));
        }
    }

    private GuestPortalService Portal(TimeProvider clock)
    {
        var factory = new SqlContextFactory(database);
        return new GuestPortalService(factory, new SqlChatMessageStore(factory, NullLogger<SqlChatMessageStore>.Instance),
            new InMemoryChatBroadcaster(NullLogger<InMemoryChatBroadcaster>.Instance), null!, _protection,
            new ChatThrottle(clock), clock, NullLogger<GuestPortalService>.Instance);
    }

    private GuestCareChatService Chat(TimeProvider clock)
    {
        var factory = new SqlContextFactory(database);
        var principal = Reception();
        return new GuestCareChatService(factory, new SqlChatMessageStore(factory, NullLogger<SqlChatMessageStore>.Instance),
            new InMemoryChatBroadcaster(NullLogger<InMemoryChatBroadcaster>.Instance), new FixedProperty(),
            new SessionUser(principal), principal,
            new AccessGrantCache(new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), NullLogger<AccessGrantCache>.Instance),
            clock, NullLogger<GuestCareChatService>.Instance);
    }

    private BookingService Bookings(AppDbContext db)
    {
        var principal = Reception();
        return new BookingService(new SqlContextFactory(database), new FixedProperty(), new SessionUser(principal), AuraStay.Tests.Support.TestGuard.Allow, NullLogger<BookingService>.Instance);
    }

    private static PrincipalAccessor Reception()
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString()),
            new Claim(ClaimTypes.Role, nameof(UserRole.Admin))
        ], "test");
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
        return new PrincipalAccessor(http, new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);
    }

    private sealed class FixedProperty : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
