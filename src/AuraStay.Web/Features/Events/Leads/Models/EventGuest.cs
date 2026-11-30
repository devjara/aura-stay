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

    /// <summary>«FC» para «Fernanda Caballero»; una sola letra si no hay apellido.</summary>
    /// <remarks>
    /// Es el respaldo del avatar: si el icono no carga, el hueco sigue
    /// diciendo de quién es.
    /// </remarks>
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
/// <remarks>
/// <para>
/// <b>Un solo sitio para las tres cosas.</b> El icono, el color y el texto de
/// una categoría se usan en la cuadrícula del resumen, en cada fila de la
/// lista y en el selector del formulario. Repartirlos por los componentes
/// garantizaba que un día el resumen y la lista pintaran distinto al mismo
/// invitado, que es la forma de fallo que esta solución lleva encontrándose
/// una y otra vez.
/// </para>
/// <para>
/// <b>Los iconos están comprobados contra el tema.</b> Un <c>ti-*</c> que no
/// existe no da error ni warning: mide 0 px y deja un hueco en blanco. La
/// bitácora lo anotó como regla después de que pasara, así que los siete de
/// aquí se miraron en la pantalla antes de darlos por buenos.
/// </para>
/// </remarks>
public static class GuestKindText
{
    /// <summary>
    /// El orden en que se enseñan: adultos, mayores y menores.
    /// </summary>
    /// <remarks>
    /// No es el orden de la enumeración. La cuadrícula del resumen se lee
    /// mejor agrupando por generación, y el neutro va al final porque es el
    /// cajón de «todavía no se sabe», no una categoría más.
    /// </remarks>
    public static readonly EventGuestKind[] All =
    [
        EventGuestKind.Woman,
        EventGuestKind.Man,
        EventGuestKind.SeniorWoman,
        EventGuestKind.SeniorMan,
        EventGuestKind.Girl,
        EventGuestKind.Boy,
        EventGuestKind.Unspecified
    ];

    /// <summary>Las que cuentan como menor, para el dato de menús infantiles.</summary>
    public static bool IsChild(EventGuestKind kind) =>
        kind is EventGuestKind.Girl or EventGuestKind.Boy;

    /// <summary>Las que cuentan como persona mayor, para accesibilidad y asientos.</summary>
    public static bool IsSenior(EventGuestKind kind) =>
        kind is EventGuestKind.SeniorWoman or EventGuestKind.SeniorMan;

    public static string Label(EventGuestKind kind) => kind switch
    {
        EventGuestKind.Girl => "Niña",
        EventGuestKind.Boy => "Niño",
        EventGuestKind.Woman => "Mujer",
        EventGuestKind.Man => "Hombre",
        EventGuestKind.SeniorWoman => "Abuela",
        EventGuestKind.SeniorMan => "Abuelo",
        _ => "Sin especificar"
    };

    /// <summary>Plural para la cuadrícula del resumen, donde va con un número.</summary>
    public static string Plural(EventGuestKind kind) => kind switch
    {
        EventGuestKind.Girl => "Niñas",
        EventGuestKind.Boy => "Niños",
        EventGuestKind.Woman => "Mujeres",
        EventGuestKind.Man => "Hombres",
        EventGuestKind.SeniorWoman => "Abuelas",
        EventGuestKind.SeniorMan => "Abuelos",
        _ => "Sin especificar"
    };

    /// <summary>
    /// El icono de Tabler que le toca.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Las seis clases con persona detrás llevan seis siluetas distintas,
    /// no la misma en seis colores.</b> El primer intento daba
    /// <c>ti-user</c> a mujeres y hombres y los separaba solo por el color, y
    /// en pantalla se veía lo que era: dos círculos iguales. Un color no es
    /// una categoría para quien no distingue ese par de tonos, y la
    /// cuadrícula del resumen no tiene otro trabajo que dejar contar de un
    /// vistazo.
    /// </para>
    /// <para>
    /// <b>La familia <c>mood-*</c> para los menores y las siluetas para el
    /// resto</b>, que es la distinción que de verdad importa en la operación:
    /// una cara redonda frente a una figura de cuerpo entero. Menús
    /// infantiles y tronas se cuentan mirando las caras.
    /// </para>
    /// <para>
    /// Las personas mayores no tienen icono propio en Tabler, así que llevan
    /// <c>ti-user-heart</c> y <c>ti-user-star</c>. <b>A propósito no se les
    /// dibuja encorvados ni con bastón</b>: la vejez como postura es la clase
    /// de icono que envejece mal, nunca mejor dicho, y lo que la ficha
    /// necesita saber es a quién sentar cerca y por dónde entra, no cómo
    /// camina.
    /// </para>
    /// </remarks>
    public static string Icon(EventGuestKind kind) => kind switch
    {
        EventGuestKind.Girl => "ti ti-mood-smile",
        EventGuestKind.Boy => "ti ti-mood-boy",
        EventGuestKind.Woman => "ti ti-woman",
        EventGuestKind.Man => "ti ti-man",
        EventGuestKind.SeniorWoman => "ti ti-user-heart",
        EventGuestKind.SeniorMan => "ti ti-user-star",
        _ => "ti ti-user-question"
    };

    /// <summary>
    /// La clase de color del avatar.
    /// </summary>
    /// <remarks>
    /// <b><c>bg-secondary</c> no aparece aquí.</b> Suena neutro y en este tema
    /// es naranja; la bitácora lo tiene anotado. El neutro de verdad es
    /// <c>bg-light</c> con texto apagado, que es lo que dice «aquí no hay
    /// dato» en vez de parecer una categoría con color propio.
    /// </remarks>
    public static string AvatarClass(EventGuestKind kind) => kind switch
    {
        EventGuestKind.Girl => "bg-pink-transparent text-pink",
        EventGuestKind.Boy => "bg-info-transparent text-info",
        EventGuestKind.Woman => "bg-primary-transparent text-primary",
        EventGuestKind.Man => "bg-success-transparent text-success",
        EventGuestKind.SeniorWoman => "bg-purple-transparent text-purple",
        EventGuestKind.SeniorMan => "bg-warning-transparent text-warning",
        _ => "bg-light text-muted"
    };
}

/// <summary>
/// El recuento de una lista de invitados: cuántos hay de cada clase y cuánto
/// falta para la estimación.
/// </summary>
/// <remarks>
/// <b>Se deriva de la lista, no se guarda.</b> Un contador guardado aparte es
/// justo el fallo que tuvo <c>CurrentUses</c> de los cupones: setenta y cuatro
/// reservas apuntando a un contador en cero porque la semilla lo escribió a
/// mano. Mientras se pueda contar, se cuenta.
/// </remarks>
public sealed record GuestRoster(
    IReadOnlyList<EventGuest> Guests,
    int EstimatedGuests)
{
    public static GuestRoster Empty { get; } = new([], 0);

    public int Captured => Guests.Count;

    public int Children => Guests.Count(g => GuestKindText.IsChild(g.Kind));

    public int Seniors => Guests.Count(g => GuestKindText.IsSenior(g.Kind));

    public int Unspecified => Guests.Count(g => g.Kind == EventGuestKind.Unspecified);

    /// <summary>Cuántos hay de cada clase, con cero incluido.</summary>
    /// <remarks>
    /// Devuelve las siete siempre, también las que están a cero: la cuadrícula
    /// del resumen tiene que mantener su forma al añadir el primer invitado de
    /// una categoría, y una rejilla que cambia de tamaño mientras se escribe
    /// es más molesta que seis ceros.
    /// </remarks>
    public IReadOnlyList<(EventGuestKind Kind, int Count)> ByKind =>
    [
        .. GuestKindText.All.Select(kind => (kind, Guests.Count(g => g.Kind == kind)))
    ];

    /// <summary>
    /// Lo que falta por capturar respecto de lo que el cliente estimó.
    /// </summary>
    /// <remarks>
    /// Puede ser negativo —han llegado más nombres de los estimados— y
    /// entonces no es un error: la estimación era del primer correo y la lista
    /// es la realidad. La ficha lo dice de las dos maneras.
    /// </remarks>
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

/// <summary>Enlaces para enviar la invitación al titular y al WhatsApp del hotel.</summary>
public sealed record RsvpShare(string Code, string? GuestLink, string? SendToClientLink)
{
    public bool IsReady => GuestLink is { Length: > 0 };
}
