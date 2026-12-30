using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Events.Leads.Models;
using AuraStay.Web.Features.Events.Leads.Services;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Events;

/// <summary>
/// La ficha de un evento privado contra SQL Server: apartar, soltar y cobrar. Las fechas son de 2033 para no cruzarse con lo sembrado.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class EventPlanSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private static readonly DateOnly Date = new(2033, 2, 5);

    private readonly List<Guid> _inquiries = [];
    private readonly List<Guid> _units = [];
    private readonly List<Guid> _shifts = [];

    public async Task InitializeAsync()
    {
        await using var db = database.CreateContext();
        var category = await db.Units.IgnoreQueryFilters().Where(u => u.PropertyId == SeedIds.Property).Select(u => u.UnitCategoryId).FirstAsync();

        foreach (var number in Enumerable.Range(1, 2))
        {
            var id = Guid.CreateVersion7();
            _units.Add(id);
            db.Units.Add(new E.Unit
            {
                Id = id, PropertyId = SeedIds.Property, UnitCategoryId = category, Name = $"Cabaña de evento {number} {id:N}", Slug = $"evento-{id:N}",
                BasePrice = 1000m * number, MaxAdults = 3, MaxChildren = 1, Status = UnitStatus.Active
            });
        }

        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.Payments.IgnoreQueryFilters().Where(p => p.InquiryId != null && _inquiries.Contains(p.InquiryId.Value)).ExecuteDeleteAsync();
        await db.CashShifts.IgnoreQueryFilters().Where(s => _shifts.Contains(s.Id)).ExecuteDeleteAsync();
        await db.PrivateEventInquiries.IgnoreQueryFilters().Where(i => _inquiries.Contains(i.Id)).ExecuteDeleteAsync();
        await db.EventTypeRules.IgnoreQueryFilters().ExecuteDeleteAsync();
        await db.ManualBlocks.IgnoreQueryFilters().Where(b => _units.Contains(b.UnitId)).ExecuteDeleteAsync();
        await db.RateRules.IgnoreQueryFilters().Where(b => _units.Contains(b.UnitId)).ExecuteDeleteAsync();
        await db.Units.IgnoreQueryFilters().Where(u => _units.Contains(u.Id)).ExecuteDeleteAsync();
    }

    /// <summary>Elegir no aparta; confirmar aparta todas, y quitar la confirmación las devuelve.</summary>
    [Fact]
    public async Task Confirming_holds_every_unit_and_going_back_frees_them()
    {
        var id = await InquiryAsync();
        Assert.Null(await Plans().SetUnitAsync(id, _units[0], true));
        Assert.Null(await Plans().SetUnitAsync(id, _units[1], true));
        Assert.Empty(await BlocksAsync());

        Assert.Null(await Plans().SetStatusAsync(id, InquiryStatus.Confirmed));

        var blocks = await BlocksAsync();
        Assert.Equal(2, blocks.Count);
        Assert.All(blocks, b => Assert.Equal((Date, Date.AddDays(2), BlockKind.PrivateEvent), (b.StartDate, b.EndDate, b.Reason)));
        Assert.All((await Plans().LoadAsync(id))!.Units.Where(u => _units.Contains(u.UnitId)), u => Assert.True(u is { IsHeld: true, IsTaken: false }));

        Assert.Null(await Plans().SetStatusAsync(id, InquiryStatus.InReview));
        Assert.Empty(await BlocksAsync());
        Assert.Equal(2, (await Plans().LoadAsync(id))!.PickedCount);
    }

    /// <summary>Dos eventos quieren la misma unidad: el segundo no se confirma ni aparta la otra.</summary>
    [Fact]
    public async Task Two_events_cannot_hold_the_same_unit()
    {
        var first = await InquiryAsync();
        var second = await InquiryAsync();
        await Plans().SetUnitAsync(first, _units[0], true);
        await Plans().SetUnitAsync(second, _units[0], true);
        await Plans().SetUnitAsync(second, _units[1], true);

        var plans = Plans();
        var results = await Task.WhenAll(plans.SetStatusAsync(first, InquiryStatus.Confirmed), plans.SetStatusAsync(second, InquiryStatus.Confirmed));

        Assert.Single(results, r => r is null);
        Assert.StartsWith("No se confirmó", Assert.Single(results, r => r is not null));
        Assert.Single(await BlocksAsync(), b => b.UnitId == _units[0]);
    }

    /// <summary>En un evento confirmado, elegir aparta al momento y quitar suelta solo esa.</summary>
    [Fact]
    public async Task Changing_a_confirmed_event_moves_its_blocks()
    {
        var id = await InquiryAsync();
        await Plans().SetUnitAsync(id, _units[0], true);
        await Plans().SetStatusAsync(id, InquiryStatus.Confirmed);

        Assert.Null(await Plans().SetUnitAsync(id, _units[1], true));
        Assert.Null(await Plans().SetUnitAsync(id, _units[0], false));

        Assert.Equal(_units[1], Assert.Single(await BlocksAsync()).UnitId);
    }

    /// <summary>El hospedaje usa las reglas de tarifa, se recalcula al cambiar las noches y se protege una vez confirmado.</summary>
    [Fact]
    public async Task Lodging_follows_the_rates_until_it_is_confirmed()
    {
        await using (var db = database.CreateContext())
        {
            db.RateRules.Add(new E.RateRule
            {
                Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, UnitId = _units[0], Name = "Puente", StartDate = Date, ThroughDate = Date,
                PriceOverride = 1800m, CreatedByUserId = SeedIds.Reception, CreatedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        var id = await InquiryAsync();
        await Plans().SetUnitAsync(id, _units[0], true);
        Assert.Equal(2800m, (await RowAsync(id)).Lodging);

        Assert.Null(await Leads().SaveAsync(Draft(id, nights: 3)));
        Assert.Equal(3800m, (await RowAsync(id)).Lodging);

        await Plans().SetStatusAsync(id, InquiryStatus.Confirmed);
        Assert.Equal(LeadService.HeldUnitsMessage, await Leads().SaveAsync(Draft(id, nights: 1)));
        Assert.Null(await Leads().SaveAsync(Draft(id, nights: 3)));
    }

    /// <summary>El anticipo cuenta una vez, saca la solicitud de Nuevas y no deja cobrar de más.</summary>
    [Fact]
    public async Task A_deposit_is_counted_once_and_never_exceeds_what_is_owed()
    {
        var id = await InquiryAsync(venue: 10000m);
        var draft = new EventPaymentDraft(Guid.CreateVersion7(), id, PaymentProvider.Transfer, 4000m, "SPEI 1");

        var plans = Plans();
        var twice = await Task.WhenAll(plans.RegisterPaymentAsync(draft), plans.RegisterPaymentAsync(draft));
        Assert.All(twice, Assert.Null);

        var row = await RowAsync(id);
        Assert.Equal((4000m, 6000m, InquiryStatus.InReview), (row.Paid, row.Owed, row.Status));

        Assert.Contains("supera", await Plans().RegisterPaymentAsync(draft with { Command = Guid.CreateVersion7(), Amount = 6000.01m }));
        Assert.Null(await Plans().RegisterPaymentAsync(draft with { Command = Guid.CreateVersion7(), Amount = 6000m }));
        Assert.Equal("Este evento ya está pagado.", await Plans().RegisterPaymentAsync(draft with { Command = Guid.CreateVersion7(), Amount = 1m }));
    }

    /// <summary>El efectivo sin caja abierta no entra; con caja, queda sellado con ella y sale en el corte.</summary>
    [Fact]
    public async Task Cash_goes_into_the_open_box()
    {
        var actor = await CashierAsync();
        var id = await InquiryAsync(venue: 1000m);
        var draft = new EventPaymentDraft(Guid.CreateVersion7(), id, PaymentProvider.Cash, 500m, null);

        Assert.Equal(CashShiftStamp.NoOpenBoxMessage, await Plans(actor).RegisterPaymentAsync(draft));

        var shift = Guid.CreateVersion7();
        _shifts.Add(shift);
        await using (var db = database.CreateContext())
        {
            db.CashShifts.Add(new E.CashShift
            {
                Id = shift, CommandId = shift, PropertyId = SeedIds.Property, Code = $"T-{shift.ToString("N")[^10..]}", OpenedByUserId = actor, OpenedByName = "Caja de prueba",
                OpenedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow, Status = CashShiftStatus.Open
            });
            await db.SaveChangesAsync();
        }

        Assert.Null(await Plans(actor).RegisterPaymentAsync(draft));
        await using var check = database.CreateContext();
        Assert.Equal(shift, await check.Payments.IgnoreQueryFilters().Where(p => p.InquiryId == id).Select(p => p.CashShiftId).SingleAsync());
    }

    /// <summary>Un pago tiene un solo origen: la base rechaza uno sin dueño.</summary>
    [Fact]
    public async Task A_payment_needs_exactly_one_owner()
    {
        await using var db = database.CreateContext();
        db.Payments.Add(new E.Payment
        {
            Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, Provider = PaymentProvider.Transfer, PaymentType = PaymentType.Deposit,
            Amount = 1m, Status = PaymentStatus.Succeeded, PaidAtUtc = DateTime.UtcNow
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    /// <summary>Un evento nuevo trae sus pendientes, y las reglas de su tipo valen para el siguiente.</summary>
    [Fact]
    public async Task Tasks_come_ready_and_rules_belong_to_the_type()
    {
        var first = await InquiryAsync();
        var second = await InquiryAsync();
        var plan = (await Plans().LoadAsync(first))!;
        Assert.Equal(EventPlanService.DefaultTasks, plan.Tasks.Select(t => t.Name));

        Assert.Null(await Plans().SetTaskAsync(plan.Tasks[0].Id, true));
        Assert.Null(await Plans().AddTaskAsync(first, " Mariachi "));
        Assert.Equal(4, (await RowAsync(first)).PendingTasks);

        Assert.Null(await Plans().SaveRuleAsync(first, new EventRule(PrivateEventType.Birthday, 24, new TimeOnly(23, 0), 2000m)));
        var rule = (await Plans().LoadAsync(second))!.Rule;
        Assert.Equal(["Máximo 24 personas", "Música hasta las 23:00", "Depósito de $2,000"], rule.Lines);
        Assert.True(rule.Exceeds(25));
    }

    /// <summary>La compañía cuenta como gente, una lista entra completa o no entra, y un menor no trae compañía.</summary>
    [Fact]
    public async Task Guests_come_with_their_company()
    {
        var id = await InquiryAsync();
        Assert.Null(await Leads().AddGuestsAsync(id, [new("Ana", ExtraAdults: 1, ExtraMinors: 2), new("Leo", EventGuestKind.Minor)]));
        Assert.NotNull(await Leads().AddGuestsAsync(id, [new("Eva"), new("Teo", EventGuestKind.Minor, ExtraAdults: 1)]));

        var roster = await Leads().GuestsAsync(id);
        Assert.Equal(["Ana", "Leo"], roster.Guests.Select(g => g.Name));
        Assert.Equal((5, 2, 3), (roster.Captured, roster.Adults, roster.Minors));
        Assert.Equal("viene con 1 adulto y 2 menores", roster.Guests[0].CompanyLabel);

        Assert.Null(await Leads().UpdateGuestAsync(roster.Guests[0].Id, new("Ana Ríos", Notes: "vegana")));
        Assert.Equal((2, "vegana"), ((await Leads().GuestsAsync(id)).Captured, (await Leads().GuestsAsync(id)).Guests[0].Notes));
    }

    /// <summary>Una solicitud nueva no puede pedir un día pasado, y el nombre de «Otro evento» se borra al cambiar de tipo.</summary>
    [Fact]
    public async Task Requests_keep_their_date_and_type_honest()
    {
        Assert.Equal(LeadRules.PastDateMessage, await Leads().SaveAsync(Draft(null) with { DesiredDate = Leads().Today.AddDays(-1) }));

        var id = await InquiryAsync();
        Assert.Null(await Leads().SaveAsync(Draft(id) with { EventType = PrivateEventType.Other, CustomTypeName = " Bautizo " }));
        Assert.Equal("Bautizo", (await RowAsync(id)).TypeLabel);
        Assert.Null(await Leads().SaveAsync(Draft(id) with { CustomTypeName = "Bautizo" }));
        Assert.Null((await RowAsync(id)).CustomTypeName);
    }

    private EventPlanService Plans(Guid? actor = null) =>
        new(new SqlContextFactory(database), TestGuard.Allow, TestSession.For(actor ?? SeedIds.Reception), NullLogger<EventPlanService>.Instance);

    private LeadService Leads() => new(new SqlContextFactory(database), new FixedProperty(), TestGuard.Allow, NullLogger<LeadService>.Instance);

    private async Task<InquiryRow> RowAsync(Guid id) => (await Leads().AllAsync()).Single(r => r.Id == id);

    private static InquiryDraft Draft(Guid? id, int nights = 2, decimal venue = 0m, string title = "Cumpleaños de Jorge") =>
        new(id, title, PrivateEventType.Birthday, Date, 7, "Jorge Luna", "jorge@events.test", null, null, false, null, nights, venue);

    private async Task<Guid> InquiryAsync(decimal venue = 0m)
    {
        var title = $"Evento {Guid.NewGuid():N}";
        Assert.Null(await Leads().SaveAsync(Draft(null, venue: venue, title: title)));
        var id = (await Leads().AllAsync()).Single(r => r.Title == title).Id;
        _inquiries.Add(id);
        return id;
    }

    /// <summary>Alguien sin caja abierta.</summary>
    private async Task<Guid> CashierAsync()
    {
        await using var db = database.CreateContext();
        return await db.Users.IgnoreQueryFilters()
            .Where(u => u.PropertyId == SeedIds.Property && !db.CashShifts.IgnoreQueryFilters().Any(s => s.OpenedByUserId == u.Id && s.Status == CashShiftStatus.Open))
            .Select(u => u.Id).FirstAsync();
    }

    private async Task<List<E.ManualBlock>> BlocksAsync()
    {
        await using var db = database.CreateContext();
        return await db.ManualBlocks.IgnoreQueryFilters().AsNoTracking().Where(b => _units.Contains(b.UnitId)).ToListAsync();
    }

    private sealed class FixedProperty : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
