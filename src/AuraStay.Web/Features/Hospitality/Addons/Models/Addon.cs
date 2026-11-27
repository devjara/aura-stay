using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Addons.Models;

/// <summary>
/// Un servicio premium tal y como lo necesita la pantalla que lo administra.
/// </summary>
/// <remarks>
/// <para>
/// No se reutiliza <c>Bookings.Models.BookingAddon</c> y es deliberado: aquel
/// es un <b>extra ya contratado</b> —nombre, precio unitario y cantidad, con
/// el importe ya resuelto— y por eso ni siquiera tiene interruptor. Esto es la
/// ficha del catálogo: lo que se vende, a cuánto, cómo se multiplica y si
/// sigue ofreciéndose.
/// </para>
/// <para>
/// La diferencia que importa está en el tiempo. El extra contratado guarda un
/// <i>snapshot</i> del momento de la compra (<c>AddonNameSnapshot</c>,
/// <c>UnitPriceSnapshot</c>), así que subir el precio aquí no reescribe lo que
/// ya se cobró. Darle los dos papeles a un solo tipo haría que editar el
/// catálogo cambiara facturas pasadas.
/// </para>
/// </remarks>
public sealed record Addon
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    /// <summary>Precio unitario. Cómo se multiplica lo dice <see cref="PricingType"/>.</summary>
    public required decimal Price { get; init; }

    public required AddonPricingType PricingType { get; init; }

    public bool IsActive { get; init; } = true;

    // ───────────────────── Ventas (no viven en core.Addons) ─────────────────────
    //
    // Las dos cifras salen de core.BookingAddons, que es donde el extra se
    // vendió de verdad. Viajan dentro del modelo y no se piden por fila: con
    // una consulta por servicio, una tabla de veinte extras serían veinte
    // viajes a la base para pintar una columna.

    /// <summary>Veces que se contrató este mes.</summary>
    public int SalesThisMonth { get; init; }

    /// <summary>Dinero que generó este mes.</summary>
    public decimal RevenueThisMonth { get; init; }

    /// <summary>
    /// Veces que se ha contratado en toda su historia.
    /// </summary>
    /// <remarks>
    /// Es lo que decide si se puede borrar, y por eso es el total y no el del
    /// mes: un extra que se vendió el año pasado sigue citado por esas
    /// reservas aunque este mes no se haya vendido ninguno.
    /// </remarks>
    public int SalesEver { get; init; }

    // ───────────────────────── Derivados ─────────────────────────

    /// <summary>«$1,200» o «Gratis», que es como se lee una cortesía.</summary>
    /// <remarks>
    /// Un extra de precio cero es legítimo —la cuna del bebé es el caso real
    /// en el catálogo— y tiene que seguir apareciendo en el checkout. Pintar
    /// «$0» dejaría dudando si es gratis o si falta el dato.
    /// </remarks>
    public bool IsComplimentary => Price <= 0m;

    public string PriceLabel => IsComplimentary ? "Gratis" : Money.Format(Price);

    public string PricingLabel => PricingType.Label();

    public string PricingCaption => PricingType.Caption();

    /// <summary>Dinero generado por venta, para leer la columna de un vistazo.</summary>
    public decimal AverageTicket => SalesThisMonth > 0
        ? Math.Round(RevenueThisMonth / SalesThisMonth, 2)
        : 0m;

    /// <summary>
    /// Se puede borrar.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Mismo criterio que en Cupones, y por el mismo motivo: un extra ya
    /// contratado está citado por <c>core.BookingAddons.AddonId</c> en
    /// reservas que se cobraron. Para retirarlo de la venta está el
    /// interruptor.
    /// </para>
    /// <para>
    /// <b>Aquí la base no respalda la regla, y conviene saberlo.</b> El
    /// <c>DeleteBehavior.Restrict</c> de la FK solo muerde en un borrado
    /// físico, y el de esta pantalla es lógico: poner <c>IsDeleted</c> no
    /// viola ninguna restricción. Lo que se evita es que 48 filas de venta
    /// apunten a una ficha que ninguna consulta vuelve a ver, porque el filtro
    /// global la esconde de todas a la vez.
    /// </para>
    /// </remarks>
    public bool CanDelete => SalesEver == 0;
}

/// <summary>Cómo se multiplica el precio de un servicio premium, en palabras.</summary>
/// <remarks>
/// Los textos viven juntos y no repartidos por la tabla y el modal: los dos
/// sitios tienen que llamar igual a la misma cosa, y «por noche» en un sitio
/// con «cada noche» en el otro se lee como si fueran dos reglas.
/// </remarks>
public static class AddonPricingText
{
    public static string Label(this AddonPricingType type) => type switch
    {
        AddonPricingType.PerNight => "Por noche",
        AddonPricingType.PerGuest => "Por huésped",
        _ => "Por estancia"
    };

    /// <summary>El subtexto de la pill: qué multiplica, dicho en voz alta.</summary>
    public static string Caption(this AddonPricingType type) => type switch
    {
        AddonPricingType.PerNight => "Multiplicado por noches",
        AddonPricingType.PerGuest => "Multiplicado por personas",
        _ => "Cargo único"
    };

    public static string BadgeClass(this AddonPricingType type) => type switch
    {
        AddonPricingType.PerNight => "bg-info-transparent",
        AddonPricingType.PerGuest => "bg-purple-transparent",
        _ => "bg-primary-transparent"
    };

    public static string Icon(this AddonPricingType type) => type switch
    {
        AddonPricingType.PerNight => "ti ti-moon",
        AddonPricingType.PerGuest => "ti ti-users",
        _ => "ti ti-package"
    };

    /// <summary>
    /// Lo que costará el extra en una estancia concreta.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Esta es la regla de dinero del slice</b> y es la misma que aplica
    /// <c>Pricing.Models.PremiumAddon.TotalFor</c>: por noche multiplica por
    /// noches, por huésped multiplica por personas —no por personas y
    /// noches— y por estancia no multiplica nada.
    /// </para>
    /// <para>
    /// Que haya dos copias es una deuda declarada, no un descuido: el motor de
    /// precios nació con su propio <c>AddonCharge</c> porque se creyó que
    /// <c>core.Addons</c> no guardaba el tipo de cobro, y sí lo guarda. Hasta
    /// que el motor lea el catálogo de la base, <b>un test ata las dos
    /// funciones</b> para los tres tipos: el día que una cambie, la otra
    /// rompe la prueba en vez de cobrar distinto en silencio.
    /// </para>
    /// </remarks>
    public static decimal TotalFor(this AddonPricingType type, decimal price, int nights, int guests) =>
        type switch
        {
            AddonPricingType.PerNight => price * Math.Max(0, nights),
            AddonPricingType.PerGuest => price * Math.Max(0, guests),
            _ => price
        };
}
