using System.Globalization;
using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Events.Leads.Models;

/// <summary>Un invitado de un evento privado, tal y como lo pinta la ficha.</summary>
public sealed record EventGuest(
    Guid Id,
    Guid InquiryId,
    string Name,
    EventGuestKind Kind,
    string? Notes,
    int SortOrder)
{
    public static CultureInfo Culture { get; } = new("es-MX");

    /// <summary>Adultos que vienen con esta persona, sin contarla.</summary>
    public int ExtraAdults { get; init; }

    /// <summary>Menores que vienen con esta persona.</summary>
    public int ExtraMinors { get; init; }

    public int People => 1 + ExtraAdults + ExtraMinors;

    /// <summary>«viene con 1 adulto y 2 menores», o vacío si viene sola.</summary>
    public string CompanyLabel
    {
        get
        {
            var adults = ExtraAdults switch { 0 => "", 1 => "1 adulto", var n => $"{n} adultos" };
            var minors = ExtraMinors switch { 0 => "", 1 => "1 menor", var n => $"{n} menores" };
            var both = adults.Length > 0 && minors.Length > 0 ? $"{adults} y {minors}" : adults + minors;
            return both.Length == 0 ? "" : $"viene con {both}";
        }
    }

    /// <summary>«FC» para «Fernanda Caballero»; una sola letra si no hay apellido.</summary>
    public string Initials
    {
        get
        {
            var parts = Name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            return parts.Length switch
            {
                0 => "?",
                1 => parts[0][..1].ToUpper(Culture),
                _ => $"{parts[0][0]}{parts[^1][0]}".ToUpper(Culture)
            };
        }
    }

    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);
}

/// <summary>
/// Cómo se ve cada clase de invitado: icono, color y etiqueta.
/// </summary>
public static class GuestKindText
{
    /// <summary>
    /// El orden en que se enseñan: primero los adultos.
    /// </summary>
    public static readonly EventGuestKind[] All =
    [
        EventGuestKind.Adult,
        EventGuestKind.Minor
    ];

    public static string Label(EventGuestKind kind) => kind switch
    {
        EventGuestKind.Minor => "Menor",
        _ => "Adulto"
    };

    /// <summary>Plural para el resumen, donde va con un número.</summary>
    public static string Plural(EventGuestKind kind) => kind switch
    {
        EventGuestKind.Minor => "Menores",
        _ => "Adultos"
    };

    /// <summary>
    /// El icono de Tabler que le toca.
    /// </summary>
    public static string Icon(EventGuestKind kind) => kind switch
    {
        EventGuestKind.Minor => "ti ti-mood-smile",
        _ => "ti ti-user"
    };

    /// <summary>
    /// La clase de color del avatar.
    /// </summary>
    public static string AvatarClass(EventGuestKind kind) => kind switch
    {
        EventGuestKind.Minor => "bg-info-transparent text-info",
        _ => "bg-primary-transparent text-primary"
    };
}

/// <summary>
/// El recuento de una lista de invitados: cuántos hay de cada clase y cuánto
/// falta para la estimación.
/// </summary>
public sealed record GuestRoster(
    IReadOnlyList<EventGuest> Guests,
    int EstimatedGuests)
{
    public static GuestRoster Empty { get; } = new([], 0);

    /// <summary>Personas en la lista, con la compañía de cada quien.</summary>
    public int Captured => Guests.Sum(g => g.People);

    /// <summary>Los menores, que son el dato por el que se abre esta ficha.</summary>
    public int Minors => Guests.Sum(g => g.ExtraMinors + (g.Kind == EventGuestKind.Minor ? 1 : 0));

    public int Adults => Captured - Minors;

    /// <summary>Cuántos hay de cada clase, con cero incluido.</summary>
    public IReadOnlyList<(EventGuestKind Kind, int Count)> ByKind =>
    [
        .. GuestKindText.All.Select(kind => (kind, kind == EventGuestKind.Minor ? Minors : Adults))
    ];

    /// <summary>
    /// Lo que falta por capturar respecto de lo que el cliente estimó.
    /// </summary>
    public int Missing => EstimatedGuests - Captured;

    public bool IsComplete => Missing <= 0;

    public bool HasExtra => Missing < 0;

    /// <summary>«12 de 90 capturados».</summary>
    public string ProgressLabel => $"{Captured} de {EstimatedGuests} capturados";

    /// <summary>Porcentaje para la barra, recortado a 100.</summary>
    public int ProgressPercent => EstimatedGuests <= 0
        ? 0
        : Math.Min(100, (int)Math.Round(Captured * 100d / EstimatedGuests));
}
