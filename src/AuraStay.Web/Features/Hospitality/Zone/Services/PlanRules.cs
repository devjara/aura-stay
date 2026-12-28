using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Opportunities.Models;
using AuraStay.Web.Features.Hospitality.Zone.Models;

namespace AuraStay.Web.Features.Hospitality.Zone.Services;

/// <summary>Cuándo y qué publicar antes de cada fecha fuerte, sin base de datos.</summary>
public static class PlanRules
{
    /// <summary>Hasta dónde se mira hacia adelante.</summary>
    public const int HorizonDays = 120;

    /// <summary>Con menos reservas que estas, la anticipación no dice nada.</summary>
    public const int NeededBookings = 5;

    public const int DefaultLead = 21;

    /// <summary>La anticipación de la misma fecha; si falta historia, la de las otras fechas fuertes.</summary>
    public static BookingLead Lead(string name, IReadOnlyCollection<StrongDate> past, IReadOnlyCollection<PastStay> stays)
    {
        var same = Leads(past.Where(d => string.Equals(d.Name, name, StringComparison.CurrentCultureIgnoreCase)), stays);

        if (same.Count >= NeededBookings)
            return new(Median(same), LeadSource.SameDate, same.Count);

        var all = Leads(past, stays);
        return all.Count >= NeededBookings ? new(Median(all), LeadSource.OtherDates, all.Count) : new(DefaultLead, LeadSource.Default, 0);
    }

    /// <summary>
    /// Las publicaciones que tocan. Lo atrasado se resume en una sola para hoy, y sin lugares libres solo queda ayudar a quien llega.
    /// </summary>
    public static IReadOnlyList<PlanStep> Steps(StrongDate date, DateOnly today, int leadDays, int freeUnits, decimal? priceFrom, string? topic,
        IReadOnlySet<PostStep> done)
    {
        var lead = Math.Clamp(leadDays, 10, 90);
        (PostStep Step, int Before)[] plan =
            [(PostStep.Announce, lead + 21), (PostStep.Show, lead + 9), (PostStep.Price, lead), (PostStep.LastCall, 7), (PostStep.Arrive, 1)];
        var open = plan.Where(p => done.Contains(p.Step) || freeUnits > 0 || p.Step == PostStep.Arrive).ToList();
        var late = open.Where(p => !done.Contains(p.Step) && date.From.AddDays(-p.Before) < today).Select(p => (PostStep?)p.Step).LastOrDefault();

        return
        [
            .. open.Where(p => done.Contains(p.Step) || p.Step == late || date.From.AddDays(-p.Before) >= today)
                .Select(p => Describe(p.Step, p.Step == late ? today : date.From.AddDays(-p.Before), done.Contains(p.Step), date, freeUnits, priceFrom, topic))
        ];
    }

    private static PlanStep Describe(PostStep step, DateOnly on, bool isDone, StrongDate date, int free, decimal? priceFrom, string? topic)
    {
        var when = $"del {OpportunityText.Span(date.From, date.To)}";
        var places = free == 1 ? "Nos queda 1 lugar" : $"Nos quedan {free} lugares";
        var price = priceFrom is { } amount ? $", desde {Money.Format(amount)} por noche" : "";

        return step switch
        {
            PostStep.Announce => new(step, on, isDone, "Avisa que hay lugar", "Quien pregunta primero, reserva primero.", "Foto · Facebook e Instagram",
                $"Ya hay fechas para {date.Name}: {when}. {places}. Escríbenos y aparta el tuyo."),
            PostStep.Show => new(step, on, isDone, "Enseña cómo se vive",
                topic is null ? "Un video corto muestra el lugar mejor que una foto." : $"Lo que más has guardado de tu zona es «{topic}». Prueba con eso.",
                "Video de 15 segundos · Instagram y TikTok", $"Así se vive {date.Name} con nosotros. ¿Con quién vienes?"),
            PostStep.Price => new(step, on, isDone, "Pon el precio y qué incluye", "Es cuando empiezan a reservar. Sin precio, preguntan en otro lado.",
                "Foto con precio · Facebook e Instagram", $"{date.Name}, {when}{price}. Escríbenos y te decimos qué incluye y cómo apartar."),
            PostStep.LastCall => new(step, on, isDone, "Últimos lugares", "Solo si todavía te quedan libres.", "Historia · Facebook e Instagram",
                $"{places} para {date.Name}, {when}. Si lo estabas pensando, es ahora."),
            _ => new(step, on, isDone, "Cómo llegar y qué traer", "Ayuda a quien ya reservó.", "Historia · Facebook e Instagram",
                $"Ya casi es {date.Name}. Si vienes con nosotros, escríbenos y te pasamos cómo llegar y qué traer.")
        };
    }

    private static List<int> Leads(IEnumerable<StrongDate> dates, IReadOnlyCollection<PastStay> stays)
    {
        var spans = dates.ToList();
        return [.. stays.Where(s => spans.Any(d => s.From < d.To && s.To > d.From)).Select(s => s.From.DayNumber - s.BookedOn.DayNumber).Where(d => d >= 0)];
    }

    private static int Median(List<int> days)
    {
        days.Sort();
        return days[days.Count / 2];
    }
}
