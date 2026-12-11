namespace AuraStay.Web.Features.Hospitality.Wristbands.Models;

/// <summary>Alguien de la estancia que puede llevar pulsera; el titular va sin acompañante.</summary>
public sealed record WristbandPerson(Guid? BookingGuestId, string Name, bool IsChild);

/// <summary>Una pulsera puesta, con quién la lleva.</summary>
public sealed record WristbandWorn(Guid AssignmentId, Guid TagId, string Code, string? Uid, Guid? BookingGuestId, string Wearer, DateTime AssignedAtUtc);

/// <summary>
/// Las pulseras de una estancia: quiénes son, cuáles llevan puestas y
/// cuántas quedan libres en el inventario.
/// </summary>
public sealed record StayWristbands(
    Guid BookingId,
    string BookingCode,
    bool Used,
    bool CanEdit,
    int Free,
    IReadOnlyList<WristbandPerson> People,
    IReadOnlyList<WristbandWorn> Worn)
{
    /// <summary>Una por persona, menores incluidos.</summary>
    public int Expected => People.Count;

    public int Missing => Math.Max(0, Expected - Worn.Count);
}

/// <summary>El resultado de poner o devolver una pulsera: el mensaje para la pantalla y cómo quedó.</summary>
public sealed record WristbandResult(bool Ok, string Message, StayWristbands? State);
