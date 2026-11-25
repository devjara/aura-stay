using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Availability.Models;

/// <summary>Por qué una unidad está fuera de venta sin haber una reserva.</summary>
public enum BlockKind
{
    /// <summary>Mantenimiento: pintura, fumigación, reparaciones.</summary>
    Maintenance = 0,

    /// <summary>El dueño o la familia usan la unidad.</summary>
    OwnerUse = 1,

    /// <summary>Cortesía, staff, inventario: interno y no vendible.</summary>
    Internal = 2
}

/// <summary>
/// Bloqueo manual de una unidad. No es una reserva: no tiene huésped, ni
/// folio, ni tarifa, y por eso vive aquí y no en el slice de Reservaciones.
/// </summary>
/// <remarks>
/// <see cref="To"/> es exclusivo, igual que el check-out de una reserva: un
/// bloqueo del 10 al 12 ocupa las noches del 10 y del 11, y el 12 la unidad
/// ya se puede vender. Mantener el mismo convenio en los dos evita tener que
/// recordar cuál es cuál al dibujarlos en la misma fila.
/// </remarks>
public sealed record ManualBlock
{
    public required Guid Id { get; init; }
    public required string UnitName { get; init; }
    public required DateOnly From { get; init; }
    public required DateOnly To { get; init; }
    public required BlockKind Kind { get; init; }
    public string? Note { get; init; }
    public DateOnly CreatedOn { get; init; }

    public int Nights => Math.Max(0, To.DayNumber - From.DayNumber);

    /// <summary>True si el bloqueo solapa el rango [from, to].</summary>
    public bool OverlapsRange(DateOnly from, DateOnly to) => From <= to && from <= To;

    /// <summary>La unidad está bloqueada esa noche.</summary>
    public bool CoversNight(DateOnly night) => From <= night && night < To;
}

/// <summary>
/// Retención temporal del motor de reservas directas: alguien está pagando en
/// la web ahora mismo y la unidad le queda apartada 15 minutos.
/// </summary>
/// <remarks>
/// En producción esto lo sostiene <c>sp_getapplock</c> en SQL Server; aquí es
/// un registro en memoria con su hora de caducidad. Recepción necesita verlo
/// en el calendario para no vender por teléfono lo que la web está cobrando.
/// </remarks>
public sealed record AvailabilityHold
{
    public required Guid Id { get; init; }
    public required string UnitName { get; init; }
    public required DateOnly From { get; init; }
    public required DateOnly To { get; init; }

    /// <summary>Cuándo se suelta la retención si no se completa el pago.</summary>
    public required DateTime ExpiresAt { get; init; }

    /// <summary>Lo poco que se sabe del cliente: "A. R." o el correo a medias.</summary>
    public string? GuestHint { get; init; }

    public int Nights => Math.Max(0, To.DayNumber - From.DayNumber);

    public bool OverlapsRange(DateOnly from, DateOnly to) => From <= to && from <= To;

    public bool CoversNight(DateOnly night) => From <= night && night < To;

    public bool IsExpired(DateTime now) => ExpiresAt <= now;

    /// <summary>Minutos que quedan, redondeados hacia arriba y nunca negativos.</summary>
    public int MinutesLeft(DateTime now) =>
        Math.Max(0, (int)Math.Ceiling((ExpiresAt - now).TotalMinutes));
}

/// <summary>
/// Familia de unidad para el filtro de la cabecera.
///
/// Las unidades tienen categorías finas ("Cabaña frente al mar", "Cabaña
/// jardín") y el filtro trabaja con las gruesas que usa recepción al hablar.
/// </summary>
public enum UnitFamily
{
    Cabin = 0,
    Suite = 1,
    Villa = 2,
    Other = 3
}

/// <summary>Traducción a etiquetas y clases del tema para lo propio de esta vista.</summary>
public static class AvailabilityDisplay
{
    public static string Label(this BlockKind kind) => kind switch
    {
        BlockKind.Maintenance => "Mantenimiento",
        BlockKind.OwnerUse => "Uso del dueño",
        BlockKind.Internal => "Interno",
        _ => kind.ToString()
    };

    public static string Icon(this BlockKind kind) => kind switch
    {
        BlockKind.Maintenance => "ti ti-tool",
        BlockKind.OwnerUse => "ti ti-home-heart",
        BlockKind.Internal => "ti ti-lock",
        _ => "ti ti-point"
    };

    public static string Label(this UnitFamily family) => family switch
    {
        UnitFamily.Cabin => "Cabañas",
        UnitFamily.Suite => "Suites",
        UnitFamily.Villa => "Villas",
        _ => "Otras"
    };

    /// <summary>
    /// Familia a partir de la categoría de la unidad. Se deduce en vez de
    /// guardarse para que añadir una unidad nueva no obligue a tocar dos sitios.
    /// </summary>
    public static UnitFamily Family(this Unit unit)
    {
        var text = $"{unit.Category} {unit.Name}";

        if (text.Contains("Cabaña", StringComparison.OrdinalIgnoreCase))
            return UnitFamily.Cabin;

        if (text.Contains("Suite", StringComparison.OrdinalIgnoreCase))
            return UnitFamily.Suite;

        if (text.Contains("Villa", StringComparison.OrdinalIgnoreCase))
            return UnitFamily.Villa;

        return UnitFamily.Other;
    }
}
