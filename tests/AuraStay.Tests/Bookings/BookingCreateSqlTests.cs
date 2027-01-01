using AuraStay.Tests.Support.Fixtures;
using System.Security.Claims;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Availability.Models;
using AuraStay.Web.Features.Hospitality.Availability.Services;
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
    /// <summary>
    /// Ocho personas reservan la misma unidad y las mismas noches a la vez: se guarda una.
    /// </summary>
    [Fact]
    public async Task Simultaneous_bookings_of_the_same_nights_leave_only_one()
    {
        var from = FarAway(2100);
        var (unit, _) = await RuleAsync(from, from.AddDays(2), 2_000m);
        var drafts = new List<Booking>();

        await using (var db = database.CreateContext())
            for (var i = 0; i < 8; i++)
                drafts.Add(await DraftAsync(Service(db), db, unit, from, from.AddDays(2)));

        var errors = await Task.WhenAll(drafts.Select(d => Task.Run(() => Record.ExceptionAsync(async () =>
        {
            await using var db = database.CreateContext();
            await Service(db).CreateAsync(d);
        }))));

        Assert.Single(errors, e => e is null);
        Assert.All(errors.Where(e => e is not null), e => Assert.IsType<InvalidOperationException>(e));

        await using var check = database.CreateContext();
        Assert.Equal(1, await check.Bookings.IgnoreQueryFilters().CountAsync(b => b.CheckIn == from && b.Unit!.Name == unit.Name));
    }

    /// <summary>
    /// Ocho altas a la vez en fechas distintas: entran todas, cada una con su folio.
    /// </summary>
    [Fact]
    public async Task Simultaneous_bookings_of_different_nights_all_get_their_own_code()
    {
        var from = FarAway(2150);
        var (unit, _) = await RuleAsync(from, from.AddDays(20), 2_000m);
        var drafts = new List<Booking>();

        await using (var db = database.CreateContext())
            for (var i = 0; i < 8; i++)
                drafts.Add(await DraftAsync(Service(db), db, unit, from.AddDays(i * 2), from.AddDays(i * 2 + 2)));

        var codes = await Task.WhenAll(drafts.Select(d => Task.Run(async () =>
        {
            await using var db = database.CreateContext();
            return (await Service(db).CreateAsync(d)).Code;
        })));

        Assert.Equal(8, codes.Distinct().Count());
    }

    /// <summary>
    /// Reservar y bloquear las mismas noches a la vez: gana uno de los dos.
    /// </summary>
    [Fact]
    public async Task A_booking_and_a_block_never_share_the_same_nights()
    {
        for (var round = 0; round < 6; round++)
        {
            var from = FarAway(2200 + round * 3);
            var (unit, _) = await RuleAsync(from, from.AddDays(2), 2_000m);
            Booking draft;
            await using (var db = database.CreateContext())
                draft = await DraftAsync(Service(db), db, unit, from, from.AddDays(2));

            var booking = Task.Run(() => Record.ExceptionAsync(async () =>
            {
                await using var db = database.CreateContext();
                await Service(db).CreateAsync(draft);
            }));
            var block = Task.Run(() => new ManualBlockStore(new SqlContextFactory(database)).CreateManyAsync(SeedIds.Property, [unit.Name],
                from, from.AddDays(2), BlockKind.Maintenance, null, true, new BlockActor(SeedIds.Management, "Prueba", "Admin")));

            Assert.NotEqual(await booking is null, (await block).Succeeded);
        }
    }

    /// <summary>
    /// La misma alta enviada otra vez devuelve la reserva ya creada.
    /// </summary>
    [Fact]
    public async Task Repeating_a_creation_returns_the_same_booking()
    {
        var from = FarAway(2300);
        var (unit, _) = await RuleAsync(from, from.AddDays(2), 2_000m);
        await using var db = database.CreateContext();
        var service = Service(db);
        var draft = await DraftAsync(service, db, unit, from, from.AddDays(2)) with { Id = Guid.CreateVersion7() };

        var first = await service.CreateAsync(draft);
        var again = await service.CreateAsync(draft);

        Assert.Equal(first.Code, again.Code);
        Assert.Equal(1, await db.Bookings.IgnoreQueryFilters().CountAsync(b => b.CheckIn == from && b.Unit!.Name == unit.Name));

        var changed = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(draft with { CheckOut = from.AddDays(1) }));
        Assert.Contains(first.Code, changed.Message);
    }

    /// <summary>
    /// Si el anticipo no entró, repetir el alta con los mismos identificadores solo cobra el anticipo.
    /// </summary>
    [Fact]
    public async Task Repeating_a_creation_with_deposit_completes_only_what_was_missing()
    {
        var from = FarAway(2320);
        var (unit, _) = await RuleAsync(from, from.AddDays(2), 2_000m);
        await using var db = database.CreateContext();
        var service = Service(db);
        var draft = await DraftAsync(service, db, unit, from, from.AddDays(2)) with { Id = Guid.CreateVersion7() };
        var tooMuch = new BookingDeposit(draft.Total + 1m, PaymentMethod.Transfer, Guid.CreateVersion7());
        var deposit = tooMuch with { Amount = 500m };

        var failed = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateWithDepositAsync(draft, tooMuch));
        Assert.Contains("falta el anticipo", failed.Message);

        await service.CreateWithDepositAsync(draft, deposit);
        var created = await service.CreateWithDepositAsync(draft, deposit);

        Assert.Equal(500m, created.Paid);
        Assert.Equal(1, await db.Payments.IgnoreQueryFilters().CountAsync(p => p.BookingId == draft.Id));
    }

    /// <summary>
    /// Las llegadas de hoy se cuentan por estado en una sola consulta, y cuadran con
    /// el conteo directo de la base.
    /// </summary>
    [Fact]
    public async Task Todays_arrivals_are_split_by_status_in_sql()
    {
        await using var db = database.CreateContext();
        var service = Service(db);
        var today = service.Today;
        var expected = await db.Bookings.AsNoTracking().CountAsync(b => b.CheckIn == today
            && (b.Status == Web.Common.Domain.BookingStatus.Confirmed || b.Status == Web.Common.Domain.BookingStatus.CheckedIn));
        var arrived = await db.Bookings.AsNoTracking().CountAsync(b => b.CheckIn == today
            && b.Status == Web.Common.Domain.BookingStatus.CheckedIn);

        var kpis = await service.CalculateKpisAsync([]);

        Assert.Equal(expected, kpis.CheckInsToday);
        Assert.Equal(arrived, kpis.ArrivedToday);
        Assert.Equal(expected - arrived, kpis.ExpectedToday);
    }

    [Fact]
    public async Task Past_stays_are_rejected_before_any_booking_is_written()
    {
        await using var db = database.CreateContext();
        var service = Service(db);
        var from = FarAway(2000);
        var (unit, _) = await RuleAsync(from, from.AddDays(2), 2500m);
        var draft = await DraftAsync(service, db, unit, from, from.AddDays(2));
        var count = await db.Bookings.IgnoreQueryFilters().CountAsync();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(draft with
        {
            CheckIn = service.Today.AddDays(-1), CheckOut = service.Today.AddDays(1)
        }));
        Assert.Contains("fechas pasadas", error.Message);
        Assert.Equal(count, await db.Bookings.IgnoreQueryFilters().CountAsync());
    }

    /// <summary>
    /// La entrada pide el día y el cobro completo. La estancia se mueve a hoy para poder darla y vuelve a sus fechas, para no ocupar la unidad en otras pruebas.
    /// </summary>
    [Fact]
    public async Task Arrival_requires_full_payment_and_departure_rechecks_new_charges_across_sessions()
    {
        var checkIn = FarAway(1900);
        var (unit, _) = await RuleAsync(checkIn, checkIn.AddDays(2), 2_500m);
        await using var db = database.CreateContext();
        var service = Service(db);
        var booking = await service.CreateAsync(await DraftAsync(service, db, unit, checkIn, checkIn.AddDays(2)));

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.TransitionAsync(booking.Id, BookingStatus.CheckedIn));
        Assert.Equal(BookingStatus.Confirmed, (await service.FindByIdAsync(booking.Id))!.Status);
        await using (var other = database.CreateContext())
            await Service(other).RegisterPaymentAsync(booking.Id, 100m, PaymentMethod.Transfer, null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.TransitionAsync(booking.Id, BookingStatus.CheckedIn));
        Assert.Equal(BookingStatus.Confirmed, (await service.FindByIdAsync(booking.Id))!.Status);
        await using (var other = database.CreateContext())
            await Service(other).RegisterPaymentAsync(booking.Id, booking.Total - 100m, PaymentMethod.Transfer, null);

        var early = await Assert.ThrowsAsync<InvalidOperationException>(() => service.TransitionAsync(booking.Id, BookingStatus.CheckedIn));
        Assert.Contains("a partir de ese día", early.Message);
        Assert.Equal(BookingStatus.Confirmed, (await service.FindByIdAsync(booking.Id))!.Status);
        await ArriveOnAsync(service.Today);
        Assert.Equal(BookingStatus.CheckedIn, (await service.TransitionAsync(booking.Id, BookingStatus.CheckedIn))!.Status);
        await ArriveOnAsync(checkIn);

        await using (var other = database.CreateContext())
        {
            var row = await other.Bookings.IgnoreQueryFilters().SingleAsync(b => b.Id == booking.Id);
            row.ServicesAmount += 75m;
            row.TotalAmount += 75m;
            await other.SaveChangesAsync();
        }
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.TransitionAsync(booking.Id, BookingStatus.CheckedOut));
        Assert.Contains("$75.00", error.Message);
        Assert.Equal(BookingStatus.CheckedIn, (await service.FindByIdAsync(booking.Id))!.Status);
        await using (var other = database.CreateContext())
            await Service(other).RegisterPaymentAsync(booking.Id, 75m, PaymentMethod.Transfer, null);
        Assert.Equal(BookingStatus.CheckedOut, (await service.TransitionAsync(booking.Id, BookingStatus.CheckedOut))!.Status);

        await using var check = database.CreateContext();
        Assert.Equal(1, await check.BookingStatusHistory.IgnoreQueryFilters().CountAsync(h =>
            h.BookingId == booking.Id && h.ToStatus == AuraStay.Web.Common.Domain.BookingStatus.CheckedIn));
        Assert.Equal(1, await check.BookingStatusHistory.IgnoreQueryFilters().CountAsync(h =>
            h.BookingId == booking.Id && h.ToStatus == AuraStay.Web.Common.Domain.BookingStatus.CheckedOut));

        async Task ArriveOnAsync(DateOnly day)
        {
            await using var other = database.CreateContext();
            await other.Bookings.IgnoreQueryFilters().Where(b => b.Id == booking.Id).ExecuteUpdateAsync(b => b.SetProperty(x => x.CheckIn, day));
        }
    }

    [Fact]
    public async Task Cancellation_requires_a_reason_and_saves_it_in_status_history()
    {
        var checkIn = FarAway(1800);
        var (unit, _) = await RuleAsync(checkIn, checkIn.AddDays(2), 2_500m);
        await using var db = database.CreateContext();
        var service = Service(db);
        var created = await service.CreateAsync(await DraftAsync(service, db, unit, checkIn, checkIn.AddDays(2)));

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.TransitionAsync(created.Id, BookingStatus.Cancelled));
        Assert.Equal(BookingStatus.Confirmed, (await service.FindByIdAsync(created.Id))!.Status);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.TransitionAsync(created.Id, BookingStatus.Cancelled, reason: new string('x', 301)));
        var cancelled = await service.TransitionAsync(created.Id, BookingStatus.Cancelled, reason: "  Cambio de planes del huésped.  ");
        Assert.Equal(BookingStatus.Cancelled, cancelled!.Status);

        await using var check = database.CreateContext();
        var entry = await check.BookingStatusHistory.IgnoreQueryFilters().SingleAsync(h =>
            h.BookingId == created.Id && h.ToStatus == AuraStay.Web.Common.Domain.BookingStatus.Cancelled);
        Assert.Equal("Cambio de planes del huésped.", entry.Reason);
        Assert.Equal(SeedIds.Management, entry.ChangedByUserId);
    }

    /// <summary>Lejos de la semilla, cuyas reglas llegan hasta el final del año que viene: a partir de 131.</summary>
    private static DateOnly FarAway(int offset) => DateOnly.FromDateTime(DateTime.Today).AddDays(600 + offset);

    /// <summary>
    /// Al cambiar las letras, la vista previa anuncia el código que sale de verdad, aunque el servicio ya hubiera
    /// leído la propiedad, y las reservas anteriores conservan el suyo.
    /// </summary>
    [Fact]
    public async Task A_new_nomenclature_applies_to_the_next_booking_only()
    {
        var from = FarAway(2900);
        var (unit, _) = await RuleAsync(from, from.AddDays(4), 2_000m);
        await using var db = database.CreateContext();
        var service = Service(db);
        var first = await service.CreateAsync(await DraftAsync(service, db, unit, from, from.AddDays(2)));

        try
        {
            await SetCodesAsync("ZQ7", false);
            var preview = await service.PreviewCodesAsync(new("ZQ7", false));
            var second = await service.CreateAsync(await DraftAsync(service, db, unit, from.AddDays(2), from.AddDays(4)));

            Assert.Equal("ZQ7-0001", preview.Next);
            Assert.Equal("ZQ7-0002", preview.After);
            Assert.Equal(2, preview.Recent.Count);
            Assert.Equal(preview.Next, second.Code);
            Assert.StartsWith("AUR-", first.Code);
            await using var check = database.CreateContext();
            Assert.Equal(first.Code, (await check.Bookings.IgnoreQueryFilters().SingleAsync(b => b.Id == first.Id)).BookingCode);
        }
        finally
        {
            await SetCodesAsync("AUR", true);
        }
    }

    private async Task SetCodesAsync(string letters, bool withYear)
    {
        await using var db = database.CreateContext();
        await db.Properties.Where(p => p.Id == SeedIds.Property).ExecuteUpdateAsync(set => set
            .SetProperty(p => p.BookingCodeLetters, letters)
            .SetProperty(p => p.BookingCodeWithYear, withYear));
    }

    /// <summary>
    /// Cada noche guarda su tarifa y el nombre de la regla que la fijó, no la
    /// tarifa promedio con «Tarifa Base» en todas.
    /// </summary>
    [Fact]
    public async Task Each_night_is_stored_with_its_rate_and_rule()
    {
        var checkIn = FarAway(1600);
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
        var checkIn = FarAway(1620);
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

        var error = await Assert.ThrowsAsync<QuoteOutdatedException>(() => service.CreateAsync(draft));
        Assert.Equal(QuoteChange.NightRates, error.Changes);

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
        var checkIn = FarAway(1640);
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
            var error = await Assert.ThrowsAsync<QuoteOutdatedException>(() => service.CreateAsync(draft));
            Assert.Equal(QuoteChange.LongStay, error.Changes);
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

    /// <summary>
    /// El impuesto también mueve el importe: si la propiedad lo cambia entre
    /// cotizar y guardar, el alta se niega igual que con una tarifa.
    /// </summary>
    [Fact]
    public async Task A_tax_rate_changed_after_quoting_refuses_the_booking()
    {
        var checkIn = FarAway(1660);
        var (unit, _) = await RuleAsync(checkIn, checkIn.AddDays(1), 2_400m);

        await using var db = database.CreateContext();
        var service = Service(db);
        var draft = await DraftAsync(service, db, unit, checkIn, checkIn.AddDays(2));

        await WithPropertyAsync(p => p.TaxRatePercent += 1m, async () =>
        {
            var error = await Assert.ThrowsAsync<QuoteOutdatedException>(() => service.CreateAsync(draft));
            Assert.Equal(QuoteChange.TaxRate, error.Changes);
        });
    }

    /// <summary>
    /// Si cambian dos cosas, la negativa nombra las dos: parar en la primera
    /// dejaría al usuario aceptando un importe nuevo sin saber todo el porqué.
    /// </summary>
    [Fact]
    public async Task Every_change_is_reported_at_once()
    {
        var checkIn = FarAway(1680);
        var (unit, rule) = await RuleAsync(checkIn, checkIn.AddDays(1), 2_600m);

        await using var db = database.CreateContext();
        var service = Service(db);
        var draft = await DraftAsync(service, db, unit, checkIn, checkIn.AddDays(8));

        await using (var other = database.CreateContext())
        {
            var row = await other.RateRules.IgnoreQueryFilters().SingleAsync(r => r.Name == rule);
            row.PriceOverride = 2_700m;
            await other.SaveChangesAsync();
        }

        await WithPropertyAsync(p => p.LongStayPercent += 2m, async () =>
        {
            var error = await Assert.ThrowsAsync<QuoteOutdatedException>(() => service.CreateAsync(draft));
            Assert.Equal(QuoteChange.NightRates | QuoteChange.LongStay, error.Changes);
            Assert.Contains("tarifas", error.Message);
            Assert.Contains("estancia larga", error.Message);
        });
    }

    /// <summary>
    /// La recuperación que hará el modal: tras la negativa, volver a cotizar
    /// con lo que da <see cref="BookingService.GetQuoteInputsAsync"/> y
    /// guardar. Entra una sola reserva, con la tarifa nueva.
    /// </summary>
    [Fact]
    public async Task Requoting_with_fresh_inputs_lets_the_booking_through()
    {
        var checkIn = FarAway(1700);
        var (unit, rule) = await RuleAsync(checkIn, checkIn.AddDays(2), 2_800m);

        await using var db = database.CreateContext();
        var service = Service(db);
        var stale = await DraftAsync(service, db, unit, checkIn, checkIn.AddDays(2));

        await using (var other = database.CreateContext())
        {
            var row = await other.RateRules.IgnoreQueryFilters().SingleAsync(r => r.Name == rule);
            row.PriceOverride = 3_000m;
            await other.SaveChangesAsync();
        }

        await Assert.ThrowsAsync<QuoteOutdatedException>(() => service.CreateAsync(stale));

        var inputs = await service.GetQuoteInputsAsync();
        var quote = BookingQuoteEngine.Quote(inputs.Rules, unit, checkIn, checkIn.AddDays(2), [], 0m,
            inputs.TaxRate, inputs.LongStay);
        var created = await service.CreateAsync(stale.WithQuote(quote, null, inputs.TaxRate));

        await using var check = database.CreateContext();
        var bookings = await check.Bookings.IgnoreQueryFilters()
            .Where(b => b.Unit!.Name == unit.Name && b.CheckIn == checkIn)
            .ToListAsync();

        var only = Assert.Single(bookings);
        Assert.Equal(created.Id, only.Id);
        Assert.Equal(6_000m, only.SubtotalAmount);
    }

    /// <summary>
    /// Con el impuesto de hospedaje encima del precio, una cotización vieja no se guarda y la nueva lo deja escrito.
    /// </summary>
    [Fact]
    public async Task An_added_lodging_tax_is_quoted_and_saved()
    {
        var checkIn = FarAway(140);
        var (unit, _) = await RuleAsync(checkIn, checkIn.AddDays(2), 1_800m);

        await using var db = database.CreateContext();
        var service = Service(db);
        var stale = await DraftAsync(service, db, unit, checkIn, checkIn.AddDays(2));

        await WithPropertyAsync(p => (p.LodgingTaxMode, p.LodgingTaxPercent) = (AuraStay.Web.Common.Domain.LodgingTaxMode.Added, 3m), async () =>
        {
            var error = await Assert.ThrowsAsync<QuoteOutdatedException>(() => service.CreateAsync(stale));
            Assert.Equal(QuoteChange.TaxRate, error.Changes);

            var inputs = await service.GetQuoteInputsAsync();
            var quote = BookingQuoteEngine.Quote(inputs.Rules, unit, checkIn, checkIn.AddDays(2), [], 0m,
                inputs.TaxRate, inputs.LongStay, inputs.LodgingTaxRate);
            var created = await service.CreateAsync(stale.WithQuote(quote, null, inputs.TaxRate, inputs.LodgingTaxRate));

            await using var check = database.CreateContext();
            var row = await check.Bookings.IgnoreQueryFilters().SingleAsync(b => b.Id == created.Id);
            Assert.Equal((3_600m, 576m, 108m, 4_284m), (row.SubtotalAmount, row.TaxAmount, row.LodgingTaxAmount, row.TotalAmount));
            Assert.Equal((16m, 3m), (row.TaxRatePercent, row.LodgingTaxPercent));
        });
    }

    /// <summary>Si la plataforma paga el impuesto de hospedaje, la reserva que llega por ella no lo suma.</summary>
    [Fact]
    public async Task A_platform_that_pays_the_lodging_tax_keeps_it_out_of_the_quote()
    {
        await using var db = database.CreateContext();
        var service = Service(db);
        await WithPropertyAsync(p => (p.LodgingTaxMode, p.LodgingTaxPercent) = (AuraStay.Web.Common.Domain.LodgingTaxMode.Added, 3m), async () =>
        {
            db.PropertyPlatforms.Add(new E.PropertyPlatform
            {
                PropertyId = SeedIds.Property, Source = AuraStay.Web.Common.Domain.BookingSource.AirbnbIcal,
                Collection = AuraStay.Web.Common.Domain.PlatformCollection.Platform, PaysLodgingTax = true
            });
            await db.SaveChangesAsync();
            try
            {
                var inputs = await service.GetQuoteInputsAsync();
                Assert.Equal((0m, 0.03m), (inputs.LodgingTaxRateFor(BookingSource.AirbnbIcal), inputs.LodgingTaxRateFor(BookingSource.Manual)));
            }
            finally { await db.PropertyPlatforms.IgnoreQueryFilters().Where(p => p.PropertyId == SeedIds.Property).ExecuteDeleteAsync(); }
        });
    }

    /// <summary>Los alimentos incluidos bajan la base del impuesto de hospedaje, no lo que cuesta la noche.</summary>
    [Fact]
    public async Task Included_meals_are_quoted_out_of_the_lodging_tax_and_saved()
    {
        var checkIn = FarAway(150);
        var (unit, _) = await RuleAsync(checkIn, checkIn.AddDays(2), 1_800m);
        await using var db = database.CreateContext();
        var service = Service(db);
        var stale = await DraftAsync(service, db, unit, checkIn, checkIn.AddDays(2));

        await WithPropertyAsync(p => (p.LodgingTaxMode, p.LodgingTaxPercent, p.MealsPerGuestNight) = (AuraStay.Web.Common.Domain.LodgingTaxMode.Added, 3m, 150m), async () =>
        {
            var inputs = await service.GetQuoteInputsAsync();
            var quote = BookingQuoteEngine.Quote(inputs.Rules, unit, checkIn, checkIn.AddDays(2), [], 0m, inputs.TaxRate, inputs.LongStay, inputs.LodgingTaxRate,
                BookingQuoteEngine.MealsFor(inputs.MealsPerGuestNight, stale.GuestCount, 2));
            var created = await service.CreateAsync(stale.WithQuote(quote, null, inputs.TaxRate, inputs.LodgingTaxRate));

            await using var check = database.CreateContext();
            var row = await check.Bookings.IgnoreQueryFilters().SingleAsync(b => b.Id == created.Id);
            Assert.Equal((3_600m, 600m, 90m, 4_266m), (row.SubtotalAmount, row.MealsAmount, row.LodgingTaxAmount, row.TotalAmount));
            Assert.Equal(row.TotalAmount, created.Total);
        });
    }

    /// <summary>Cambia la propiedad sembrada mientras dura la prueba, y la deja como estaba.</summary>
    private async Task WithPropertyAsync(Action<E.Property> change, Func<Task> body)
    {
        decimal tax, longStay;
        await using (var db = database.CreateContext())
        {
            var property = await db.Properties.SingleAsync(p => p.Id == SeedIds.Property);
            (tax, longStay) = (property.TaxRatePercent, property.LongStayPercent);
            change(property);
            await db.SaveChangesAsync();
        }

        try
        {
            await body();
        }
        finally
        {
            await using var restore = database.CreateContext();
            var property = await restore.Properties.SingleAsync(p => p.Id == SeedIds.Property);
            property.TaxRatePercent = tax;
            property.LongStayPercent = longStay;
            (property.LodgingTaxMode, property.LodgingTaxPercent) = (AuraStay.Web.Common.Domain.LodgingTaxMode.None, 0m);
            property.MealsPerGuestNight = null;
            await restore.SaveChangesAsync();
        }
    }

    private BookingService Service(AppDbContext db)
    {
        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString())], "test");
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
        var principal = new PrincipalAccessor(http, new ServiceCollection().BuildServiceProvider(),
            NullLogger<PrincipalAccessor>.Instance);

        return new BookingService(new SqlContextFactory(database), new FixedProperty(), new SessionUser(principal),
            AuraStay.Tests.Support.TestGuard.Allow, NullLogger<BookingService>.Instance);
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
