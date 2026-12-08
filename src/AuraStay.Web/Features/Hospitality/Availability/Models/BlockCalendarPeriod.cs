namespace AuraStay.Web.Features.Hospitality.Availability.Models;

/// <summary>Periodo ocupado que se muestra al elegir las noches de un bloqueo.</summary>
public sealed record BlockCalendarPeriod(Guid Id, string UnitName, DateOnly From, DateOnly To, string Kind)
{
    public bool Overlaps(DateOnly from, DateOnly to) => from < to && From < to && from < To;

    public string Label => Kind switch
    {
        "Pending" => "Reserva pendiente",
        "Confirmed" => "Reserva confirmada",
        "CheckedIn" => "Huésped en casa",
        "Held" => "Retención web",
        _ => "Bloqueo existente"
    };
}
