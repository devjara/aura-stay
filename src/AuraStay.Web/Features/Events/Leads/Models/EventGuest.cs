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
/// <b>Dos clases: adulto y menor.</b> Antes había siete, repartidas por sexo
/// y por edad —mujer, hombre, abuela, abuelo, niña, niño y sin especificar—.
/// Se retiraron porque el hotel no tiene por qué clasificar a los invitados
/// de nadie por su sexo: mucha gente es susceptible a cómo se la etiqueta, y
/// una lista de bodas es justo donde más incomoda. Preguntarlo no aportaba
/// nada que la operación necesite.
/// </para>
/// <para>
/// <b>Y lo que la operación necesita es el menor.</b> Los menús infantiles,
/// las tronas y los asientos salen de cuántos menores hay; el resto del
/// desglose no decidía nada. Dos clases es todo lo que hace falta para eso, y
/// la que importa de las dos se cuenta sola.
/// </para>
/// <para>
/// <b>Un solo sitio para las tres cosas.</b> El icono, el color y el texto de
/// una categoría se usan en el resumen, en cada fila de la lista y en el
/// selector del formulario. Repartirlos por los componentes garantizaba que
/// un día el resumen y la lista pintaran distinto al mismo invitado, que es
/// la forma de fallo que esta solución lleva encontrándose una y otra vez.
/// </para>
/// <para>
/// <b>Los iconos están comprobados contra el tema.</b> Un <c>ti-*</c> que no
/// existe no da error ni warning: mide 0 px y deja un hueco en blanco. La
/// bitácora lo anotó como regla después de que pasara.
/// </para>
/// </remarks>
public static class GuestKindText
{
    /// <summary>
    /// El orden en que se enseñan: primero los adultos.
    /// </summary>
    /// <remarks>
    /// No por jerarquía, sino porque son la mayoría de cualquier lista y el
    /// número grande va primero. El dato que se busca —los menores— se lee
    /// igual de bien en el segundo hueco de dos.
    /// </remarks>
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
    /// <remarks>
    /// <b>Dos siluetas distintas, no la misma en dos colores.</b> Una cara
    /// redonda de la familia <c>mood-*</c> para el menor y una figura de
    /// cuerpo entero para el adulto. Un intento anterior separaba categorías
    /// solo por el color y en pantalla se veían círculos iguales: un color no
    /// es una categoría para quien no distingue ese par de tonos.
    /// </remarks>
    public static string Icon(EventGuestKind kind) => kind switch
    {
        EventGuestKind.Minor => "ti ti-mood-smile",
        _ => "ti ti-user"
    };

    /// <summary>
    /// La clase de color del avatar.
    /// </summary>
    /// <remarks>
    /// <b><c>bg-secondary</c> no aparece aquí.</b> Suena neutro y en este tema
    /// es naranja; la bitácora lo tiene anotado.
    /// </remarks>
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

    /// <summary>Los menores, que son el dato por el que se abre esta ficha.</summary>
    /// <remarks>
    /// Menús infantiles y tronas se cuentan aquí. Es la única de las dos
    /// cuentas que cambia una decisión.
    /// </remarks>
    public int Minors => Guests.Count(g => g.Kind == EventGuestKind.Minor);

    public int Adults => Guests.Count(g => g.Kind == EventGuestKind.Adult);

    /// <summary>Cuántos hay de cada clase, con cero incluido.</summary>
    /// <remarks>
    /// Devuelve las dos siempre, también la que está a cero: el resumen tiene
    /// que mantener su forma al añadir el primer invitado de una clase, y un
    /// bloque que cambia de tamaño mientras se escribe es más molesto que un
    /// cero.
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
