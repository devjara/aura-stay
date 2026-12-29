using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Opportunities.Services;
using AuraStay.Web.Features.Notifications.Center.Services;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Automation;

/// <summary>Una noche vacía con el precio que se propone. <c>To</c> es el día de salida.</summary>
public sealed record EmptyNightOffer(string Unit, DateOnly From, DateOnly To, int Nights, decimal CurrentPrice, decimal OfferPrice, decimal MinPrice, string Reason);

/// <summary>Noches libres de una fecha fuerte con el precio que se propone. <c>To</c> es el día de salida.</summary>
public sealed record StrongDateOffer(string Name, string Unit, DateOnly From, DateOnly To, int Nights, decimal CurrentPrice, decimal OfferPrice, decimal MaxPrice);

/// <summary>Emite por la mañana el resumen del día, las noches vacías, las fechas fuertes de la semana y los avisos con plazo.</summary>
public sealed class DailyEventPublisher(IDbContextFactory<AppDbContext> dbFactory, EventEmitter emitter, NotificationCenterService notifications,
    AutomationReader reader, OpportunityService opportunities, ReminderPublisher reminders, TimeProvider clock, ILogger<DailyEventPublisher> log)
{
    public const string Summary = "daily.summary";
    public const string EmptyNights = "nights.empty";
    public const string StrongDates = "local.events";

    /// <summary>La hora local desde la que salen.</summary>
    public const int FromHour = 8;

    /// <summary>La hora local en que ya no salen, si la aplicación estuvo detenida.</summary>
    public const int UntilHour = 14;

    /// <summary>Una pasada por todas las propiedades activas. Devuelve cuántos eventos emitió.</summary>
    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        if (!IsTime())
            return 0;

        List<Guid> properties;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
            properties = await db.Properties.IgnoreQueryFilters().AsNoTracking().Where(p => p.IsActive).Select(p => p.Id).ToListAsync(ct);

        var sent = 0;

        foreach (var id in properties)
        {
            try
            {
                sent += await RunAsync(id, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                log.LogError(ex, "No se pudieron emitir los avisos del día de la propiedad {PropertyId}.", id);
            }
        }

        return sent;
    }

    /// <summary>Una pasada por una propiedad. Fuera del horario no hace nada.</summary>
    public async Task<int> RunAsync(Guid propertyId, CancellationToken ct = default)
    {
        if (!IsTime())
            return 0;

        var now = clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var source = SourceOf(propertyId, today);
        var sent = 0;

        if (await emitter.OnceAsync(propertyId, Summary, source, now, () => SummaryAsync(propertyId, ct), ct))
            sent++;

        if (await emitter.OnceAsync(propertyId, EmptyNights, source, now, () => EmptyNightsAsync(propertyId, today, ct), ct))
            sent++;

        if (await emitter.OnceAsync(propertyId, StrongDates, SourceOf(propertyId, MondayOf(today)), now, () => StrongDatesAsync(propertyId, today, ct), ct))
            sent++;

        return sent + await reminders.RunAsync(propertyId, ct);
    }

    /// <summary>El lunes de la semana de un día.</summary>
    public static DateOnly MondayOf(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>El mismo identificador para la misma propiedad y el mismo día.</summary>
    public static Guid SourceOf(Guid propertyId, DateOnly day) =>
        EventEmitter.SourceOf(propertyId, $"{day:yyyy-MM-dd}");

    private bool IsTime() => clock.GetLocalNow().Hour is >= FromHour and < UntilHour;

    private async Task<bool> SummaryAsync(Guid propertyId, CancellationToken ct)
    {
        if (await reader.TodayAsync(propertyId, ct) is not { UnitsForSale: > 0 } day)
            return false;

        var message = $"{Count(day.Arrivals.Count, "llegada", "llegadas")}, {Count(day.Departures.Count, "salida", "salidas")}, "
            + $"{Count(day.FreeTonight.Count, "unidad libre", "unidades libres")} esta noche y {day.PendingAmount:N2} {day.Currency} por cobrar.";

        await notifications.PublishAsync(propertyId, Summary, $"Resumen del {day.Date:dd/MM/yyyy}", message, null, null, day, ct);
        return true;
    }

    private async Task<bool> EmptyNightsAsync(Guid propertyId, DateOnly today, CancellationToken ct)
    {
        var ideas = await opportunities.IdeasAsync(propertyId, PriceIdeaKind.Gap, ct);

        if (ideas.Count == 0)
            return false;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var property = await db.Properties.IgnoreQueryFilters().Where(p => p.Id == propertyId).Select(p => new { p.Name, p.DefaultCurrency }).FirstAsync(ct);
        var currency = property.DefaultCurrency.Trim();

        var offers = ideas.Select(i => new EmptyNightOffer(i.UnitName, i.Key.From, i.Key.To, i.Nights, i.CurrentPerNight, i.Price, i.Floor, i.Why)).ToList();
        var nights = offers.Sum(o => o.Nights);
        var amount = offers.Sum(o => o.Nights * o.OfferPrice);

        await notifications.PublishAsync(propertyId, EmptyNights, $"{Count(nights, "noche vacía", "noches vacías")} por ofrecer",
            $"Si se venden al precio propuesto entran {amount:N2} {currency}.", null, null,
            new { date = today, property = property.Name, currency, totalNights = nights, totalAmount = amount, offers }, ct);
        return true;
    }

    private async Task<bool> StrongDatesAsync(Guid propertyId, DateOnly today, CancellationToken ct)
    {
        var ideas = await opportunities.IdeasAsync(propertyId, PriceIdeaKind.Fair, ct);

        if (ideas.Count == 0)
            return false;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var property = await db.Properties.IgnoreQueryFilters().Where(p => p.Id == propertyId).Select(p => new { p.Name, p.DefaultCurrency }).FirstAsync(ct);
        var offers = ideas.Select(i => new StrongDateOffer(i.Title, i.UnitName, i.Key.From, i.Key.To, i.Nights, i.CurrentPerNight, i.Price, i.Ceiling)).ToList();
        var names = offers.Select(o => o.Name).Distinct().ToList();

        await notifications.PublishAsync(propertyId, StrongDates, $"{Count(names.Count, "fecha fuerte", "fechas fuertes")} con unidades libres",
            $"{string.Join(", ", names.Take(3))}{(names.Count > 3 ? $" y {names.Count - 3} más" : "")}. Revisa los precios propuestos en Oportunidades.", null, null,
            new { date = today, property = property.Name, currency = property.DefaultCurrency.Trim(), offers }, ct);
        return true;
    }

    private static string Count(int value, string one, string many) => $"{value} {(value == 1 ? one : many)}";
}
