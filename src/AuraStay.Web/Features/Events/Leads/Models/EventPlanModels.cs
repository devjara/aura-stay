using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Events.Leads.Models;

/// <summary>Una unidad vista desde un evento: si está elegida, si ya está apartada y qué la ocupa.</summary>
public sealed record EventUnitOption(Guid UnitId, string Name, int Places, decimal StayAmount, bool IsPicked, bool IsHeld, string? TakenBy)
{
    /// <summary>La ocupa otra cosa en esas noches.</summary>
    public bool IsTaken => TakenBy is not null;
}

/// <summary>Algo que hay que tener listo antes de la fecha.</summary>
public sealed record EventTask(Guid Id, string Name, bool IsDone);

/// <summary>Un cobro del evento o su devolución.</summary>
public sealed record EventPayment(Guid Id, DateTime PaidAt, PaymentProvider Provider, decimal Amount, string? RecordedBy)
{
    public string Currency { get; init; } = "MXN";

    public bool IsRefund { get; init; }

    /// <summary>Lo que todavía se puede devolver de este cobro.</summary>
    public decimal Refundable { get; init; }
}

/// <summary>Lo que la propiedad permite en un tipo de evento.</summary>
public sealed record EventRule(PrivateEventType Type, int? MaxGuests = null, TimeOnly? MusicUntil = null, decimal? DamageDeposit = null)
{
    public bool IsEmpty => MaxGuests is null && MusicUntil is null && DamageDeposit is null;

    /// <summary>Las reglas escritas como se le dicen al cliente.</summary>
    public IReadOnlyList<string> Lines
    {
        get
        {
            var lines = new List<string>(3);
            if (MaxGuests is { } max) lines.Add($"Máximo {max} personas");
            if (MusicUntil is { } until) lines.Add($"Música hasta las {until:HH:mm}");
            if (DamageDeposit is { } deposit) lines.Add($"Depósito de {Money.Format(deposit)}");
            return lines;
        }
    }

    /// <summary>El grupo no cabe según la regla.</summary>
    public bool Exceeds(int guests) => MaxGuests is { } max && guests > max;
}

/// <summary>La ficha de un evento, aparte de lo que ya trae su fila.</summary>
public sealed record EventPlan(Guid InquiryId, IReadOnlyList<EventUnitOption> Units, IReadOnlyList<EventTask> Tasks, EventRule Rule,
    IReadOnlyList<EventPayment> Payments)
{
    public int PickedCount => Units.Count(u => u.IsPicked);

    public int Places => Units.Where(u => u.IsPicked).Sum(u => u.Places);

    /// <summary>Si el grupo cabe en las unidades elegidas.</summary>
    public bool Fits(int guests) => Places >= guests;

    /// <summary>«16 lugares: caben todos».</summary>
    public string PlacesLabel(int guests) => PickedCount == 0
        ? "Elige las unidades del grupo"
        : Fits(guests)
            ? $"{Places} lugares: caben todos"
            : $"{Places} lugares: {guests - Places} {(guests - Places == 1 ? "se va" : "se van")} a dormir a otro lado";
}

/// <summary>Lo que se teclea para registrar un cobro del evento.</summary>
public sealed record EventPaymentDraft(Guid Command, Guid InquiryId, PaymentProvider Provider, decimal Amount, string? Reference);
