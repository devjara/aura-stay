using System.Security.Claims;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Bookings;

/// <summary>
/// El alta de reservas contra SQL Server: lo que el motor cotizó con las reglas
/// es lo que queda escrito, noche a noche.
/// </summary>
[Collection("SQL Server")]
public class BookingCreateSqlTests(SqlTestDatabase database)
{
    /// <summary>Lejos de la semilla, que se calcula relativa a hoy.</summary>
    private static DateOnly FarAway(int offset) => DateOnly.FromDateTime(DateTime.Today).AddDays(600 + offset);

    /// <summary>
    /// Cada noche guarda su tarifa y el nombre de la regla que la fijó, no la
    /// tarifa promedio con «Tarifa Base» en todas.
    /// </summary>
    [Fact]
    public async Task Each_night_is_stored_with_its_rate_and_rule()
    {
        var checkIn = FarAway(0);
        // La regla cubre las dos primeras noches; la tercera queda a tarifa base.
        var (unit, rule) = await RuleAsync(checkIn, checkIn.AddDays(2), 3_333m);

        await using var db = database.CreateContext();
        var service = Service(db);

        var draft = await DraftAsync(service, db, unit, checkIn, checkIn.AddDays(3));
        var created = await service.CreateAsync(draft);

        await using var check = database.CreateContext();
        var nights = await check.BookingNightlyRates.IgnoreQueryFilters()
            .Where(n => n.BookingId == created.Id)
            .OrderBy(n => n.StayDate)
            .ToListAsync();

        Assert.Equal(3, nights.Count);
        Assert.Equal([rule, rule, BookingQuoteEngine.BaseRateName], nights.Select(n => n.AppliedRuleName));
        Assert.Equal(3_333m, nights[0].RateAmount);
        Assert.Equal(unit.BaseRate, nights[2].RateAmount);

        var row = await check.Bookings.IgnoreQueryFilters().SingleAsync(b => b.Id == created.Id);
        Assert.Equal(nights.Sum(n => n.RateAmount), row.SubtotalAmount);
    }

    /// <summary>
    /// Si la regla cambia entre cotizar y guardar, el alta se niega en vez de
    /// guardar un precio que ya no dice ninguna regla.
    /// </summary>
    [Fact]
    public async Task A_rule_changed_after_quoting_refuses_the_booking()
    {
        var checkIn = FarAway(20);
        var (unit, rule) = await RuleAsync(checkIn, checkIn.AddDays(2), 2_900m);

        await using var db = database.CreateContext();
        var service = Service(db);
        var draft = await DraftAsync(service, db, unit, checkIn, checkIn.AddDays(2));

        await using (var other = database.CreateContext())
        {
            var row = await other.RateRules.IgnoreQueryFilters().SingleAsync(r => r.Name == rule);
            row.PriceOverride = 3_100m;
            await other.SaveChangesAsync();
        }

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(draft));
        Assert.Contains("cambiaron", error.Message);

        await using var check = database.CreateContext();
        Assert.False(await check.Bookings.IgnoreQueryFilters()
            .AnyAsync(b => b.Unit!.Name == unit.Name && b.CheckIn == checkIn));
    }

    /// <summary>
    /// Si quien opera cambia el descuento por estancia larga entre cotizar y
    /// guardar, el alta se niega en vez de guardar un descuento que ya no existe.
    /// </summary>
    [Fact]
    public async Task A_long_stay_discount_changed_after_quoting_refuses_the_booking()
    {
        var checkIn = FarAway(40);
        var (unit, _) = await RuleAsync(checkIn, checkIn.AddDays(1), 2_500m);

        await using var db = database.CreateContext();
        var service = Service(db);
        var draft = await DraftAsync(service, db, unit, checkIn, checkIn.AddDays(8));
        Assert.True(draft.LongStayPercent > 0m);

        decimal original;
        await using (var other = database.CreateContext())
        {
            var property = await other.Properties.SingleAsync(p => p.Id == SeedIds.Property);
            original = property.LongStayPercent;
            property.LongStayPercent = original + 2m;
            await other.SaveChangesAsync();
        }

        try
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(draft));
            Assert.Contains("estancia larga", error.Message);
        }
        finally
        {
            await using var restore = database.CreateContext();
            var property = await restore.Properties.SingleAsync(p => p.Id == SeedIds.Property);
            property.LongStayPercent = original;
            await restore.SaveChangesAsync();
        }
    }

    // ─────────────────────────────── ayudas ───────────────────────────────

    private static BookingService Service(AppDbContext db)
    {
        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString())], "test");
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
        var principal = new PrincipalAccessor(http, new ServiceCollection().BuildServiceProvider(),
            NullLogger<PrincipalAccessor>.Instance);

        return new BookingService(db, new FixedProperty(), new SessionUser(principal),
            NullLogger<BookingService>.Instance);
    }

    /// <summary>Una regla de una sola prueba sobre la primera unidad sembrada.</summary>
    private async Task<(Unit Unit, string RuleName)> RuleAsync(DateOnly from, DateOnly through, decimal rate)
    {
        await using var db = database.CreateContext();

        var unit = await db.Units.IgnoreQueryFilters().Include(u => u.Category)
            .Where(u => u.PropertyId == SeedIds.Property)
            .OrderBy(u => u.Name)
            .FirstAsync();

        var name = $"Prueba {Guid.NewGuid():N}"[..20];
        db.RateRules.Add(new E.RateRule
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            UnitId = unit.Id,
            Name = name,
            StartDate = from,

            // Inclusivo: cubre las noches de `from` hasta `through` menos uno.
            ThroughDate = through.AddDays(-1),
            DaysOfWeekMask = AuraStay.Web.Common.Domain.RuleDaysMask.All,
            PriceOverride = rate,
            MinNights = 1,
            Priority = 50,
            IsActive = true,
            CreatedByUserId = SeedIds.Management,
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        return (BookingMapping.ToModel(unit), name);
    }

    /// <summary>El borrador como lo arma el modal: cotizado con las reglas de la base.</summary>
    private static async Task<Booking> DraftAsync(BookingService service, AppDbContext db, Unit unit,
        DateOnly checkIn, DateOnly checkOut)
    {
        var tax = await service.GetTaxRateAsync();
        var quote = BookingQuoteEngine.Quote(await service.GetRateRulesAsync(), unit, checkIn, checkOut, [], 0m, tax,
            await service.GetLongStayPolicyAsync());

        return new Booking
        {
            Id = Guid.Empty,
            Code = "",
            Status = BookingStatus.Confirmed,
            Source = BookingSource.Manual,
            GuestName = "Prueba Tarifas",
            GuestEmail = $"tarifas.{Guid.NewGuid():N}@example.test",
            GuestPhone = "5512345678",
            Adults = 2,
            UnitName = unit.Name,
            UnitCategory = unit.Category,
            CheckIn = checkIn,
            CheckOut = checkOut
        }
        .WithQuote(quote, null, tax);
    }

    private sealed class FixedProperty : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
