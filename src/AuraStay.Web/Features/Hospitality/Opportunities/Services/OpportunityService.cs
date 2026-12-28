using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Automation;
using AuraStay.Web.Features.Events.Leads.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.Opportunities.Models;
using AuraStay.Web.Features.Hospitality.RateRules.Services;
using Microsoft.EntityFrameworkCore;
using BookingStatus = AuraStay.Web.Common.Domain.BookingStatus;
using E = AuraStay.Web.Common.Persistence.Entities;
using UnitStatus = AuraStay.Web.Common.Domain.UnitStatus;

namespace AuraStay.Web.Features.Hospitality.Opportunities.Services;

/// <summary>
/// Propone precios, guarda lo que el dueño decide y lo convierte en reglas de tarifa. Los métodos que escriben devuelven el motivo si algo no se pudo, o <c>null</c>.
/// </summary>
public sealed class OpportunityService(IDbContextFactory<AppDbContext> dbFactory, ITenantContext tenant, IEditGuard guard, SessionUser session,
    TimeProvider clock)
{
    public const string NoPropertyMessage = "No hay propiedad activa en la sesión.";
    public const string StaleMessage = "Esta idea ya cambió: puede que esas noches se vendieran o que el precio sea otro. Revisa la lista.";
    public const string OtherRuleMessage = "Otra regla de tarifa con prioridad 10 manda en esas noches. Cámbiala en Reglas de tarifa y vuelve a aprobar.";
    public const int MaxCompetitors = 8;

    /// <summary>Un precio de la zona más viejo que esto ya no cuenta.</summary>
    public const int FreshDays = 30;

    /// <summary>La prioridad más alta de las reglas de tarifa.</summary>
    private const int TopPriority = 10;

    private const decimal MaxAmount = 9_999_999m;

    private DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    /// <summary>Todo lo de la pantalla. <c>null</c> si no hay propiedad en la sesión.</summary>
    public async Task<OpportunityBoard?> LoadAsync(CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId)
            return null;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var (input, competitors) = await InputAsync(db, propertyId, ct);
        var (earned, nights) = await EarnedAsync(db, propertyId, ct);

        return new OpportunityBoard(input.Today, input.Units, OpportunityRules.Build(input), input.Decided, input.Dates,
            MarketOf(input, competitors), earned, nights);
    }

    /// <summary>Solo los precios de la zona frente al propio. <c>null</c> si no hay propiedad en la sesión.</summary>
    public async Task<MarketView?> LoadMarketAsync(CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId)
            return null;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var (input, competitors) = await InputAsync(db, propertyId, ct);
        return MarketOf(input, competitors);
    }

    /// <summary>Las noches vacías por ofrecer de una propiedad, sin sesión: lo usa el aviso diario.</summary>
    public async Task<IReadOnlyList<PriceIdea>> EmptyNightsAsync(Guid propertyId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var (input, _) = await InputAsync(db, propertyId, ct);
        return [.. OpportunityRules.Build(input).Where(i => i.Key.Kind == PriceIdeaKind.Gap)];
    }

    private static MarketView MarketOf(OpportunityInput input, IReadOnlyList<CompetitorPrice> competitors)
    {
        var friday = OpportunityRules.NextWeekend(input.Today);
        var sunday = friday.AddDays(2);
        decimal? own = input.Units.Count == 0
            ? null
            : Math.Round(input.Units.Average(u => BookingQuoteEngine.NightsFor(input.Rules, u.Name, u.BasePrice, friday, sunday).Average(n => n.Rate)), 0);
        return new MarketView(competitors, input.MarketPrice, own, friday, sunday, OpportunityRules.Occupancy(input, friday, sunday));
    }

    /// <summary>
    /// Aprueba o descarta una idea. Aprobar crea la regla de tarifa; antes se vuelve a calcular, por si esas noches ya se vendieron.
    /// </summary>
    public async Task<string?> SetDecisionAsync(IdeaKey key, decimal price, bool approve, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Pricing);

        if (tenant.PropertyId is not { } propertyId)
            return NoPropertyMessage;

        if (session.Id is not { } actor)
            return EditDeniedException.Text;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await DbLocks.BeginAsync(db, DbLocks.Nights(propertyId), ct);
        var (input, _) = await InputAsync(db, propertyId, ct);

        if (OpportunityRules.Build(input).FirstOrDefault(i => i.Key == key) is not { } idea)
            return StaleMessage;

        price = Math.Round(price, 2);

        if (price < idea.Floor || price > idea.Ceiling)
            return $"El precio va de {Money.Format(idea.Floor)} a {Money.Format(idea.Ceiling)} por noche.";

        var now = clock.GetUtcNow().UtcDateTime;
        Guid? ruleId = null;

        if (approve)
        {
            var rule = new E.RateRule
            {
                Id = Guid.CreateVersion7(),
                PropertyId = propertyId,
                UnitId = key.UnitId,
                Name = idea.Title,
                StartDate = key.From,
                ThroughDate = key.To.AddDays(-1),
                PriceOverride = price,
                MinNights = 1,
                Priority = TopPriority,
                IsActive = true,
                CreatedByUserId = actor,
                CreatedAtUtc = now
            };
            var unit = input.Units.First(u => u.Id == key.UnitId);
            var rules = input.Rules.Append(RateRuleService.ToModel(rule, unit.Name, null)).ToList();

            if (BookingQuoteEngine.NightsFor(rules, unit.Name, unit.BasePrice, key.From, key.To).Any(n => n.Rate != price))
                return OtherRuleMessage;

            db.RateRules.Add(rule);
            ruleId = rule.Id;
        }

        db.PriceDecisions.Add(new E.PriceDecision
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            UnitId = key.UnitId,
            Kind = key.Kind,
            StartDate = key.From,
            EndDate = key.To,
            PreviousAmount = idea.CurrentAmount,
            PricePerNight = price,
            IsApproved = approve,
            RateRuleId = ruleId,
            DecidedByUserId = actor,
            DecidedAtUtc = now
        });

        if (approve)
            Audit(db, propertyId, actor, now, $"Aprobó {Money.Format(price)} por noche en {idea.UnitName}, {OpportunityText.Span(key.From, key.To)}");

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return null;
    }

    /// <summary>Deshace una decisión y quita su regla. Lo que ya se reservó conserva su precio.</summary>
    public async Task<string?> RemoveDecisionAsync(Guid decisionId, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Pricing);

        if (tenant.PropertyId is not { } propertyId)
            return NoPropertyMessage;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await DbLocks.BeginAsync(db, DbLocks.Nights(propertyId), ct);
        var decision = await db.PriceDecisions.FirstOrDefaultAsync(d => d.Id == decisionId && d.PropertyId == propertyId, ct);

        if (decision is null)
            return null;

        if (decision.RateRuleId is { } ruleId && await db.RateRules.FirstOrDefaultAsync(r => r.Id == ruleId, ct) is { } rule)
            db.RateRules.Remove(rule);

        db.PriceDecisions.Remove(decision);

        if (decision.IsApproved && session.Id is { } actor)
            Audit(db, propertyId, actor, clock.GetUtcNow().UtcDateTime,
                $"Deshizo el precio de {Money.Format(decision.PricePerNight)}, {OpportunityText.Span(decision.StartDate, decision.EndDate)}");

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return null;
    }

    /// <summary>Guarda el precio mínimo y máximo de cada unidad.</summary>
    public async Task<string?> SaveLimitsAsync(IReadOnlyList<UnitLimits> limits, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Pricing);

        if (tenant.PropertyId is not { } propertyId)
            return NoPropertyMessage;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var ids = limits.Select(l => l.Id).ToArray();
        var units = await db.Units.Where(u => u.PropertyId == propertyId && ids.Contains(u.Id)).ToListAsync(ct);

        foreach (var unit in units)
        {
            var wanted = limits.First(l => l.Id == unit.Id);

            if (wanted.MinPrice is <= 0m || wanted.MinPrice > unit.BasePrice)
                return $"El mínimo de {unit.Name} va de $1 a su tarifa base, {Money.Format(unit.BasePrice)}.";

            if (wanted.MaxPrice is > MaxAmount || wanted.MaxPrice < unit.BasePrice)
                return $"El máximo de {unit.Name} no puede ser menor que su tarifa base, {Money.Format(unit.BasePrice)}.";

            unit.MinPrice = wanted.MinPrice;
            unit.MaxPrice = wanted.MaxPrice;
        }

        try
        {
            await db.SaveChangesAsync(ct);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            return "Otra persona acaba de cambiar una de estas unidades. Vuelve a abrir la ventana.";
        }
    }

    /// <summary>Guarda la lista completa de competidores. Quien sigue en la lista conserva su registro, y con él sus publicaciones.</summary>
    public async Task<string?> SaveCompetitorsAsync(IReadOnlyList<CompetitorDraft> drafts, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Pricing);

        if (tenant.PropertyId is not { } propertyId)
            return NoPropertyMessage;

        var clean = drafts.Select(d => new CompetitorDraft(InputSanitizer.Text(d.Name ?? "", 80) ?? "", Math.Round(d.WeekendPrice, 2), d.SourceToken))
            .Where(d => d.Name.Length > 0 || d.WeekendPrice > 0m).ToList();

        if (clean.Count > MaxCompetitors)
            return $"Elige hasta {MaxCompetitors} competidores.";

        if (clean.Any(d => d.Name.Length == 0 || d.WeekendPrice is <= 0m or > MaxAmount))
            return "Cada competidor lleva nombre y precio.";

        if (clean.DistinctBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).Count() != clean.Count
            || clean.Where(d => d.SourceToken is not null).GroupBy(d => d.SourceToken).Any(g => g.Count() > 1))
            return "Hay un competidor repetido.";

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var before = await db.Competitors.Where(c => c.PropertyId == propertyId).ToListAsync(ct);

        foreach (var draft in clean.OrderBy(d => d.SourceToken is null))
        {
            var row = before.FirstOrDefault(b => draft.SourceToken is not null && b.SourceToken == draft.SourceToken)
                ?? before.FirstOrDefault(b => string.Equals(b.Name, draft.Name, StringComparison.CurrentCultureIgnoreCase)
                    && !clean.Any(d => d.SourceToken is not null && d.SourceToken == b.SourceToken));

            if (row is null)
                db.Competitors.Add(row = new E.Competitor { Id = Guid.CreateVersion7(), PropertyId = propertyId });
            else
                before.Remove(row);

            if (row.Name != draft.Name || row.WeekendPrice != draft.WeekendPrice || !IsFresh(row.PriceSeenAtUtc, now))
                row.PriceSeenAtUtc = now;

            if (draft.SourceToken is null)
                row.CheckedAtUtc = null;
            else if (row.SourceToken != draft.SourceToken)
                row.CheckedAtUtc = now;

            (row.Name, row.WeekendPrice, row.SourceToken) = (draft.Name, draft.WeekendPrice, draft.SourceToken);
        }

        db.Competitors.RemoveRange(before);

        try
        {
            await db.SaveChangesAsync(ct);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            return "Otra persona acaba de cambiar la lista. Vuelve a abrirla.";
        }
    }

    /// <summary>Lo más que dura una feria, contado desde su primer día.</summary>
    public const int MaxFairDays = 31;

    public const string BadSourceMessage = "El enlace del anuncio empieza con https://.";

    /// <summary>Si el enlace se puede abrir. Vacío vale: es opcional.</summary>
    public static bool IsWebLink(string? link) => string.IsNullOrWhiteSpace(link)
        || (link.Trim() is { Length: <= 400 } url && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http");

    public Task<string?> AddLocalEventAsync(LocalEventDraft draft, CancellationToken ct = default) => SaveLocalEventAsync(null, draft, ct);

    /// <summary>Anota una feria, o corrige la que ya estaba. Su plan de publicaciones se mueve con ella.</summary>
    public async Task<string?> SaveLocalEventAsync(Guid? id, LocalEventDraft draft, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Pricing);

        if (tenant.PropertyId is not { } propertyId)
            return NoPropertyMessage;

        var name = InputSanitizer.Text(draft.Name ?? "", 80) ?? "";

        if (name.Length == 0)
            return "Escribe cómo se llama.";

        if (draft.Through < draft.From)
            return "El último día no puede ser antes del primero.";

        if (draft.Through < Today || draft.From > Today.AddYears(2))
            return "Elige fechas de hoy a dos años.";

        if (draft.Through.DayNumber - draft.From.DayNumber > MaxFairDays)
            return "Una fecha fuerte dura hasta un mes. Para una temporada, usa Reglas de tarifa.";

        var source = draft.SourceUrl?.Trim();

        if (!IsWebLink(source))
            return BadSourceMessage;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = id is null ? null : await db.LocalEvents.FirstOrDefaultAsync(e => e.Id == id && e.PropertyId == propertyId, ct);

        if (id is not null && row is null)
            return "Esa fecha ya no está en tu lista.";

        if (await db.LocalEvents.AnyAsync(e => e.PropertyId == propertyId && e.Id != id && e.Name == name && e.StartDate == draft.From, ct))
            return "Esa fecha ya está anotada.";

        if (row is null)
            db.LocalEvents.Add(row = new E.LocalEvent { Id = Guid.CreateVersion7(), PropertyId = propertyId });

        (row.Name, row.StartDate, row.ThroughDate, row.Demand) = (name, draft.From, draft.Through, draft.Demand);
        (row.Place, row.Details, row.SourceUrl) = (InputSanitizer.Text(draft.Place, 120), InputSanitizer.Text(draft.Details, 200), string.IsNullOrEmpty(source) ? null : source);

        foreach (var mark in await db.PostPlanMarks.Where(m => m.LocalEventId == row.Id).ToListAsync(ct))
            (mark.SeasonName, mark.SeasonStart) = (name, draft.From);

        await db.SaveChangesAsync(ct);
        return null;
    }

    public async Task<string?> RemoveLocalEventAsync(Guid id, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Pricing);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.LocalEvents.Where(e => e.Id == id && e.PropertyId == tenant.PropertyId).ExecuteDeleteAsync(ct);
        return null;
    }

    private static bool IsFresh(DateTime seenAtUtc, DateTime now) => seenAtUtc >= now.AddDays(-FreshDays);

    private async Task<(OpportunityInput Input, IReadOnlyList<CompetitorPrice> Competitors)> InputAsync(AppDbContext db, Guid propertyId, CancellationToken ct)
    {
        var today = Today;
        var until = today.AddDays(OpportunityRules.HorizonDays + 32);
        var now = clock.GetUtcNow().UtcDateTime;

        var units = await db.Units.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.PropertyId == propertyId && !u.IsDeleted && u.Status == UnitStatus.Active && u.BasePrice > 0m)
            .OrderBy(u => u.Name)
            .Select(u => new UnitLimits(u.Id, u.Name, u.BasePrice, u.MinPrice, u.MaxPrice))
            .ToListAsync(ct);
        var rules = await EventQuote.RulesAsync(db, propertyId, today, until.DayNumber - today.DayNumber, ct);
        var busy = await AutomationReader.BusyAsync(db, propertyId, today, until, ct);

        var local = await db.LocalEvents.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.PropertyId == propertyId && e.ThroughDate >= today && e.StartDate < until)
            .ToListAsync(ct);
        var currency = await db.Properties.IgnoreQueryFilters().Where(p => p.Id == propertyId).Select(p => p.DefaultCurrency).FirstOrDefaultAsync(ct);
        IEnumerable<StrongDate> dates = local.Select(e => new StrongDate(e.Name, e.StartDate,
            e.ThroughDate > e.StartDate ? e.ThroughDate : e.StartDate.AddDays(1), e.Demand, e.Id));

        if (currency?.Trim() == "MXN")
            dates = dates.Concat(MexicanHolidays.Between(today, until));

        var competitors = await db.Competitors.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.PropertyId == propertyId)
            .OrderByDescending(c => c.WeekendPrice)
            .Select(c => new CompetitorPrice(c.Name, c.WeekendPrice, c.PriceSeenAtUtc, c.SourceToken, c.Id))
            .ToListAsync(ct);

        var decided = await (
            from d in db.PriceDecisions.IgnoreQueryFilters().AsNoTracking()
            join u in db.Units.AsNoTracking() on d.UnitId equals u.Id
            where d.PropertyId == propertyId && !u.IsDeleted && d.EndDate > today
                && (!d.IsApproved || db.RateRules.Any(r => r.Id == d.RateRuleId && r.IsActive))
            orderby d.DecidedAtUtc descending
            select new { Decision = d, u.Name }).ToListAsync(ct);

        var input = new OpportunityInput(today, units, rules, busy.ToLookup(b => b.UnitId, b => (b.From, b.To)), [.. dates.OrderBy(d => d.From)],
            OpportunityRules.Typical([.. competitors.Where(c => IsFresh(c.SeenAtUtc, now)).Select(c => c.Price)]),
            [.. decided.Select(x => new DecidedIdea(x.Decision.Id,
                new IdeaKey(x.Decision.UnitId, x.Decision.Kind, x.Decision.StartDate, x.Decision.EndDate), x.Name, x.Decision.IsApproved,
                x.Decision.PricePerNight, x.Decision.PreviousAmount, LocalDay(x.Decision.DecidedAtUtc)))]);

        return (input, competitors);
    }

    /// <summary>Lo ganado con reservas que entraron este mes sobre noches con una idea aprobada antes.</summary>
    private async Task<(decimal Amount, int Nights)> EarnedAsync(AppDbContext db, Guid propertyId, CancellationToken ct)
    {
        var today = Today;
        var monthStart = TimeZoneInfo.ConvertTimeToUtc(new DateTime(today.Year, today.Month, 1), clock.LocalTimeZone);
        var rows = await (
            from d in db.PriceDecisions.AsNoTracking()
            join b in db.Bookings.AsNoTracking() on d.UnitId equals b.UnitId
            where d.PropertyId == propertyId && d.IsApproved && b.Status != BookingStatus.Cancelled
                && b.CreatedAtUtc >= monthStart && b.CreatedAtUtc >= d.DecidedAtUtc && b.CheckIn < d.EndDate && b.CheckOut > d.StartDate
            select new { d.Kind, d.StartDate, d.EndDate, d.PricePerNight, d.PreviousAmount, b.CheckIn, b.CheckOut }).ToListAsync(ct);

        decimal amount = 0m;
        var nights = 0;

        foreach (var row in rows)
        {
            var sold = Math.Min(row.EndDate.DayNumber, row.CheckOut.DayNumber) - Math.Max(row.StartDate.DayNumber, row.CheckIn.DayNumber);
            var total = row.EndDate.DayNumber - row.StartDate.DayNumber;
            nights += sold;
            amount += OpportunityText.Gain(row.Kind, row.PricePerNight, total, row.PreviousAmount) / total * sold;
        }

        return (Math.Round(amount, 2), nights);
    }

    private DateOnly LocalDay(DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), clock.LocalTimeZone));

    private void Audit(AppDbContext db, Guid propertyId, Guid actor, DateTime now, string action) => db.AuditEntries.Add(new E.AuditEntry
    {
        Id = Guid.CreateVersion7(),
        PropertyId = propertyId,
        ActorUserId = actor,
        ActorName = session.FullName ?? "Usuario",
        ActorRole = "",
        Module = "pricing",
        Action = action.Length > 500 ? action[..500] : action,
        AtUtc = now
    });
}
