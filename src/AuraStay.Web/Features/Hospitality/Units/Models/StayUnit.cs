using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Units.Models;

/// <summary>
/// Una unidad alojable tal y como la necesita la pantalla que la administra.
/// </summary>
/// <remarks>
/// <para>
/// <b>Se llama <c>StayUnit</c> y no <c>Unit</c> a propósito.</b> Ya hay dos
/// tipos con ese nombre: <c>Common.Persistence.Entities.Unit</c>, que es la
/// fila de <c>core.Units</c>, y <c>Bookings.Models.Unit</c>, el record de
/// cinco campos que consumen Disponibilidad, Reglas de tarifa, Bloqueos y el
/// motor de precios. Un tercero obligaría a aliasar en cada fichero que toque
/// dos de los tres, y ya hay precedentes de lo cara que sale esa colisión
/// —<c>BookingStatus</c> existe en el dominio y en el slice, y por eso el
/// modal de Cupones usa <c>D =</c>.
/// </para>
/// <para>
/// <b>No sustituye a <c>Bookings.Models.Unit</c>, y no debe.</b> Aquel es la
/// unidad vista desde la venta: nombre, categoría, tarifa y capacidad, lo
/// justo para cotizar. Este es la ficha de inventario, con galería,
/// amenidades, m², estado publicable e historial de reservas. Darle los dos
/// papeles a un solo tipo cargaría la rejilla del calendario con fotos que no
/// pinta.
/// </para>
/// </remarks>
public sealed record StayUnit
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    /// <summary>Identificador para la web pública. Único por propiedad.</summary>
    public required string Slug { get; init; }

    public string? Description { get; init; }

    public required Guid CategoryId { get; init; }

    public required string CategoryName { get; init; }

    /// <summary>Tarifa por noche cuando ninguna regla de tarifa la pisa.</summary>
    public required decimal BasePrice { get; init; }

    /// <summary>Tope de venta en adultos, no la ocupación de una reserva concreta.</summary>
    public required int MaxAdults { get; init; }

    /// <summary>Plazas extra para menores: sofá cama, cuna.</summary>
    public required int MaxChildren { get; init; }

    public int? AreaSqm { get; init; }

    public required UnitStatus Status { get; init; }

    public IReadOnlyList<UnitPhoto> Photos { get; init; } = [];

    public IReadOnlyList<UnitAmenityRef> Amenities { get; init; } = [];

    /// <summary>
    /// Reservas que la citan, de toda su historia.
    /// </summary>
    /// <remarks>
    /// Es lo que decide si se puede borrar, y por eso es el total y no el del
    /// mes: una unidad que se vendió la temporada pasada sigue citada por esas
    /// reservas aunque hoy esté vacía.
    /// </remarks>
    public int BookingsEver { get; init; }

    // ───────────────────────── Derivados ─────────────────────────

    /// <summary>Huéspedes que caben, adultos y menores juntos.</summary>
    public int Capacity => MaxAdults + MaxChildren;

    /// <summary>«2 ad · 1 ni», o «2 ad» cuando no admite menores.</summary>
    /// <remarks>
    /// Se abrevia porque va en una celda estrecha junto a los m². «2 adultos ·
    /// 1 niño» desbordaba la columna en pantallas de portátil y partía la
    /// línea justo entre el número y su unidad, que es donde peor se lee.
    /// </remarks>
    public string CapacityLabel => MaxChildren > 0
        ? $"{MaxAdults} ad · {MaxChildren} ni"
        : $"{MaxAdults} ad";

    public string AreaLabel => AreaSqm is { } sqm ? $"{sqm} m²" : "— m²";

    public string PriceLabel => Money.Format(BasePrice);

    public int PhotoCount => Photos.Count;

    public int AmenityCount => Amenities.Count;

    /// <summary>La foto marcada como portada, o la primera si ninguna lo está.</summary>
    /// <remarks>
    /// El respaldo a la primera no es cosmético: <c>IsCover</c> puede quedarse
    /// sin dueño si se borra la foto que lo era, y una unidad con seis fotos y
    /// el hueco de «Sin portada» se lee como que la galería está vacía.
    /// </remarks>
    public UnitPhoto? Cover =>
        Photos.FirstOrDefault(p => p.IsCover) ?? Photos.FirstOrDefault();

    public bool HasCover => Cover is not null;

    /// <summary>
    /// Está lista para publicarse en web.
    /// </summary>
    /// <remarks>
    /// Activa y con al menos una foto. Una unidad activa sin ninguna imagen se
    /// vende igual por recepción, pero en la web pública sale como un hueco
    /// gris, y eso no se ve desde este panel. Por eso la tabla lo señala en la
    /// columna de media en vez de dejarlo en un cero que se lee como adorno.
    /// </remarks>
    public bool IsPublishable => Status == UnitStatus.Active && HasCover;

    /// <summary>
    /// Se puede borrar.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Mismo criterio que en Cupones y en Extras: una unidad con reservas está
    /// citada por <c>core.Bookings.UnitId</c> en estancias que se cobraron.
    /// Para retirarla del inventario están los estados «Mantenimiento» e
    /// «Inactiva».
    /// </para>
    /// <para>
    /// <b>Aquí la base sí respalda la regla, al revés que en Extras.</b> La FK
    /// de <c>Bookings.UnitId</c> es <c>Restrict</c> y el borrado de esta
    /// pantalla es lógico, así que no la tocaría; pero también lo son las de
    /// <c>RateRules</c> y <c>ManualBlocks</c>, y el servicio las comprueba
    /// todas antes de marcar la fila. Lo que se evita es que reglas y bloqueos
    /// vivos apunten a una unidad que el filtro global esconde de golpe.
    /// </para>
    /// </remarks>
    public bool CanDelete => BookingsEver == 0;
}

/// <summary>Una foto de la galería de una unidad.</summary>
/// <remarks>
/// <c>AltText</c> no es un adorno de accesibilidad opcional: es lo que leen
/// los buscadores de las cuatro pieles públicas y lo que se enseña cuando la
/// imagen no carga. Se edita desde la pestaña de galería por eso.
/// </remarks>
public sealed record UnitPhoto
{
    public required Guid Id { get; init; }

    public required string Url { get; init; }

    public string? AltText { get; init; }

    public bool IsCover { get; init; }

    public int SortOrder { get; init; }
}

/// <summary>Una amenidad del catálogo, y si la unidad la tiene.</summary>
/// <remarks>
/// Se usa el mismo tipo para «las que tiene la unidad» y «las que hay en el
/// catálogo» porque la pestaña de amenidades pinta las dos cosas a la vez: la
/// rejilla entera, con las de la unidad encendidas. Dos tipos obligarían a
/// cruzarlos en la vista para saber qué chip va marcado.
/// </remarks>
public sealed record UnitAmenityRef
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    /// <summary>Clase del icono, ya resuelta. Ver <see cref="AmenityIcons"/>.</summary>
    public string? IconKey { get; init; }

    public string Icon => AmenityIcons.Resolve(IconKey, Name);
}

/// <summary>Cómo se lee cada estado de una unidad.</summary>
/// <remarks>
/// Los textos viven juntos y no repartidos entre la tabla, las tarjetas y el
/// modal: los tres sitios tienen que llamar igual a la misma cosa, y «Fuera de
/// servicio» en uno con «Mantenimiento» en otro se lee como dos estados.
/// </remarks>
public static class UnitStatusText
{
    public static string Label(this UnitStatus status) => status switch
    {
        UnitStatus.Active => "Activa",
        UnitStatus.Maintenance => "Mantenimiento",
        _ => "Inactiva"
    };

    /// <summary>Qué significa de verdad, para el subtexto del selector.</summary>
    /// <remarks>
    /// La diferencia entre mantenimiento e inactiva no se adivina del nombre,
    /// y es la que decide si la unidad sigue apareciendo en el calendario.
    /// </remarks>
    public static string Caption(this UnitStatus status) => status switch
    {
        UnitStatus.Active => "Se vende y se publica en la web",
        UnitStatus.Maintenance => "Fuera de venta temporalmente; sigue en el calendario",
        _ => "Retirada del inventario; no se publica ni se vende"
    };

    public static string BadgeClass(this UnitStatus status) => status switch
    {
        UnitStatus.Active => "bg-success-transparent",
        UnitStatus.Maintenance => "bg-warning-transparent",
        _ => "bg-light text-muted"
    };

    public static string Icon(this UnitStatus status) => status switch
    {
        UnitStatus.Active => "ti ti-circle-check",
        UnitStatus.Maintenance => "ti ti-tools",
        _ => "ti ti-circle-off"
    };
}

/// <summary>
/// El icono de una amenidad, a partir de su clave o de su nombre.
/// </summary>
/// <remarks>
/// <para>
/// <c>core.Amenities.IconKey</c> es texto libre de 50 caracteres y puede venir
/// vacío: el catálogo se amplía desde el propio modal, y pedir un icono al
/// crear una amenidad al vuelo convertiría un campo en dos. Cuando falta, se
/// adivina por el nombre, y si tampoco se reconoce queda un punto neutro.
/// </para>
/// <para>
/// <b>Nunca devuelve cadena vacía.</b> Un <c>&lt;i class=""&gt;</c> colapsa a
/// cero de ancho y el chip queda con el texto descentrado respecto a los
/// demás, que es más feo que un icono genérico.
/// </para>
/// </remarks>
public static class AmenityIcons
{
    /// <summary>El icono por defecto cuando no se reconoce nada.</summary>
    public const string Fallback = "ti ti-circle-dot";

    /// <summary>
    /// Palabras que delatan un icono, de la más específica a la más general.
    /// </summary>
    /// <remarks>
    /// Es una lista y no un diccionario porque <b>el orden importa</b>: «vista
    /// al mar» contiene «mar» y también «vista», y la primera que casa es la
    /// que gana. Con un diccionario el resultado dependería del orden de
    /// enumeración, que no está garantizado.
    /// </remarks>
    private static readonly (string Needle, string Icon)[] ByName =
    [
        ("wifi", "ti ti-wifi"),
        ("wi-fi", "ti ti-wifi"),
        ("internet", "ti ti-wifi"),
        ("aire", "ti ti-air-conditioning"),
        ("clima", "ti ti-air-conditioning"),
        ("alberca", "ti ti-pool"),
        ("piscina", "ti ti-pool"),
        ("jacuzzi", "ti ti-bath"),
        ("tina", "ti ti-bath"),
        ("vista", "ti ti-binoculars"),
        ("terraza", "ti ti-deer"),
        ("balcón", "ti ti-building-arch"),
        ("cocina", "ti ti-tools-kitchen-2"),
        ("mascota", "ti ti-paw"),
        ("pet", "ti ti-paw"),
        ("accesible", "ti ti-wheelchair"),
        ("estacionamiento", "ti ti-car"),
        ("parking", "ti ti-car"),
        ("desayuno", "ti ti-coffee"),
        ("caja", "ti ti-lock"),
        ("tv", "ti ti-device-tv"),
        ("televisión", "ti ti-device-tv"),
        ("escritorio", "ti ti-desk"),
        ("gimnasio", "ti ti-barbell"),
        ("chimenea", "ti ti-flame"),
        ("mar", "ti ti-beach"),
        ("playa", "ti ti-beach"),
        ("jardín", "ti ti-plant")
    ];

    public static string Resolve(string? iconKey, string name)
    {
        // Una clave guardada manda sobre la adivinanza: si alguien la escribió
        // es porque el nombre no bastaba.
        if (!string.IsNullOrWhiteSpace(iconKey))
        {
            return iconKey.StartsWith("ti ", StringComparison.Ordinal)
                ? iconKey
                : $"ti ti-{iconKey.Trim()}";
        }

        if (string.IsNullOrWhiteSpace(name))
            return Fallback;

        var haystack = name.ToLowerInvariant();

        foreach (var (needle, icon) in ByName)
        {
            if (haystack.Contains(needle, StringComparison.Ordinal))
                return icon;
        }

        return Fallback;
    }
}
