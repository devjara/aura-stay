using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Opportunities.Models;

namespace AuraStay.Web.Features.Hospitality.Zone.Models;

/// <summary>De dónde salen los días de anticipación.</summary>
public enum LeadSource
{
    SameDate,
    OtherDates,
    Default
}

/// <summary>Con cuántos días de anticipación reserva la mitad de la gente.</summary>
public sealed record BookingLead(int Days, LeadSource Source, int Bookings);

/// <summary>Una reserva pasada: cuándo entró y qué noches ocupó.</summary>
public sealed record PastStay(DateOnly BookedOn, DateOnly From, DateOnly To);

/// <summary>Una publicación del plan.</summary>
public sealed record PlanStep(PostStep Step, DateOnly On, bool IsDone, string Title, string Why, string Format, string Text);

/// <summary>Una fecha fuerte que viene, con su plan. <c>To</c> es el día de salida.</summary>
public sealed record Season(string Name, DateOnly From, DateOnly To, LocalEventDraft? Event, Guid? LocalEventId, BookingLead Lead, int FreeUnits,
    IReadOnlyList<PlanStep> Steps)
{
    /// <summary>Cuándo empieza a reservar la gente.</summary>
    public DateOnly BooksFrom => From.AddDays(-Lead.Days);

    public PlanStep? Next => Steps.FirstOrDefault(s => !s.IsDone);
}

/// <summary>Dos noches seguidas y cuántas unidades siguen libres en ambas. <c>To</c> es el día de salida.</summary>
public sealed record OpenNights(DateOnly From, DateOnly To, int FreeUnits);

/// <summary>Todo lo de «Lo que viene».</summary>
public sealed record PlanBoard(DateOnly Today, int Units, IReadOnlyList<Season> Seasons, IReadOnlyList<OpenNights> Openings);

/// <summary>De qué trata una sugerencia de la semana. Decide su dibujo.</summary>
public enum WeekTipKind
{
    Season,
    Price,
    OpenNights
}

/// <summary>Algo que conviene hacer esta semana.</summary>
public sealed record WeekTip(WeekTipKind Kind, string Tag, string Title, string Text, string Advice, string Action, string Href);
