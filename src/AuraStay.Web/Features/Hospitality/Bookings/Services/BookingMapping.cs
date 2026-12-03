using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using D = AuraStay.Web.Common.Domain;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>Cupón tal y como estaba cuando se aplicó, para poder mostrarlo.</summary>
public sealed record PromoSnapshot(string Code, D.DiscountType Type, decimal Value);

/// <summary>
/// Traducción entre las filas de la base y el modelo de la pantalla.
/// </summary>
/// <remarks>
/// <para>
/// <b>Estática y pura a propósito.</b> Es la pieza con más reglas del slice y
/// la que más fácil es equivocar, así que no depende de <c>DbContext</c>, de
/// una sesión ni de la hora: se le dan filas y devuelve modelos, y por eso se
/// puede probar entera sin base de datos.
/// </para>
/// <para>
/// Los enums del slice y los del dominio son <b>listas distintas que
/// coinciden</b>, no la misma lista con dos nombres. Se traducen con un
/// <c>switch</c> exhaustivo que lanza en el caso que falta, igual que hace la
/// semilla: una conversión por nombre acertaría hoy y fallaría en silencio el
/// día que una de las dos crezca.
/// </para>
/// </remarks>
public static class BookingMapping
{
    /// <summary>Un céntimo: el margen por debajo del cual dos importes son el mismo.</summary>
    public const decimal Cent = 0.01m;

    // ───────────────────────── Enums ─────────────────────────

    public static BookingStatus ToModel(D.BookingStatus status) => status switch
    {
        D.BookingStatus.Pending => BookingStatus.Pending,
        D.BookingStatus.Confirmed => BookingStatus.Confirmed,
        D.BookingStatus.CheckedIn => BookingStatus.CheckedIn,
        D.BookingStatus.CheckedOut => BookingStatus.CheckedOut,
        D.BookingStatus.Cancelled => BookingStatus.Cancelled,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Estado de reserva sin equivalente.")
    };

    public static D.BookingStatus ToEntity(BookingStatus status) => status switch
    {
        BookingStatus.Pending => D.BookingStatus.Pending,
        BookingStatus.Confirmed => D.BookingStatus.Confirmed,
        BookingStatus.CheckedIn => D.BookingStatus.CheckedIn,
        BookingStatus.CheckedOut => D.BookingStatus.CheckedOut,
        BookingStatus.Cancelled => D.BookingStatus.Cancelled,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Estado de reserva sin equivalente.")
    };

    public static BookingSource ToModel(D.BookingSource source) => source switch
    {
        D.BookingSource.WebDirect => BookingSource.WebDirect,
        D.BookingSource.BookingIcal => BookingSource.BookingIcal,
        D.BookingSource.AirbnbIcal => BookingSource.AirbnbIcal,
        D.BookingSource.Manual => BookingSource.Manual,
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, "Canal sin equivalente.")
    };

    public static D.BookingSource ToEntity(BookingSource source) => source switch
    {
        BookingSource.WebDirect => D.BookingSource.WebDirect,
        BookingSource.BookingIcal => D.BookingSource.BookingIcal,
        BookingSource.AirbnbIcal => D.BookingSource.AirbnbIcal,
        BookingSource.Manual => D.BookingSource.Manual,
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, "Canal sin equivalente.")
    };

    /// <summary>
    /// <c>PaymentMethod</c> dice <i>cómo</i> se cobró; <c>Provider</c> dice
    /// <i>con quién</i>.
    /// </summary>
    public static D.PaymentProvider ToEntity(PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => D.PaymentProvider.Cash,
        PaymentMethod.Transfer => D.PaymentProvider.Transfer,
        PaymentMethod.CardTerminal => D.PaymentProvider.PosTerminal,

        // La pasarela de la demo es Stripe; el día que haya dos, esto sale del
        // propio movimiento y no de una suposición.
        PaymentMethod.OnlineGateway => D.PaymentProvider.Stripe,

        _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Método de pago sin equivalente.")
    };

    /// <summary>
    /// Vuelta del proveedor al método.
    /// </summary>
    /// <remarks>
    /// <b>Esta dirección pierde información</b>, y no hay forma de que no la
    /// pierda: hay cinco proveedores y cuatro métodos, así que Stripe y
    /// Mercado Pago caen los dos en «pasarela en línea». El folio de la
    /// pantalla dice cómo se cobró, que es lo que recepción necesita; con qué
    /// pasarela se cobró sigue estando en la fila, que es donde lo buscará
    /// contabilidad.
    /// </remarks>
    public static PaymentMethod ToModel(D.PaymentProvider provider) => provider switch
    {
        D.PaymentProvider.Cash => PaymentMethod.Cash,
        D.PaymentProvider.Transfer => PaymentMethod.Transfer,
        D.PaymentProvider.PosTerminal => PaymentMethod.CardTerminal,
        D.PaymentProvider.Stripe => PaymentMethod.OnlineGateway,
        D.PaymentProvider.MercadoPago => PaymentMethod.OnlineGateway,
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, "Proveedor de cobro sin equivalente.")
    };

    // ───────────────────────── Inventario ─────────────────────────

    /// <exception cref="InvalidOperationException">Si no se cargó la categoría.</exception>
    public static Unit ToModel(E.Unit unit) => new(
        unit.Name,
        unit.Category?.Name ?? throw new InvalidOperationException(
            $"La unidad {unit.Name} llegó sin su categoría: falta el Include."),
        unit.BasePrice,
        unit.MaxAdults,
        unit.MaxChildren);

    /// <summary>El catálogo, con cantidad 1 como plantilla para el modal.</summary>
    public static BookingAddon ToModel(E.Addon addon) => new(addon.Name, addon.Price, 1);

    // ───────────────────────── Reservas ─────────────────────────

    /// <summary>
    /// Una fila de reserva, con sus hijas ya cargadas, al modelo de la vista.
    /// </summary>
    /// <param name="row">La fila, con <c>Unit</c>, <c>Guest</c> y colecciones incluidas.</param>
    /// <param name="promo">
    /// El cupón que se aplicó, o <c>null</c>. No es una navegación de
    /// <c>Booking</c>, así que lo resuelve quien consulta.
    /// </param>
    /// <param name="taxRate">
    /// Impuesto de la propiedad en tanto por uno (<c>0.16m</c>), no en
    /// porcentaje.
    /// </param>
    /// <param name="houseTimes">
    /// Horario estándar de la propiedad, para resolver las reservas que no
    /// pactaron hora. Opcional solo para las pruebas: quien lee de la base lo
    /// pasa siempre, y omitirlo cae en <see cref="StayTimes.Fallback"/>.
    /// </param>
    public static Booking ToModel(
        E.Booking row,
        PromoSnapshot? promo,
        decimal taxRate,
        StayTimes? houseTimes = null)
    {
        var nights = Math.Max(0, row.CheckOut.DayNumber - row.CheckIn.DayNumber);

        return new Booking
        {
            Id = row.Id,
            Code = row.BookingCode,
            Status = ToModel(row.Status),
            Source = ToModel(row.Source),

            // Una reserva sin huésped es legítima: entró por iCal sin datos.
            // La pantalla tiene que poder pintarla igual.
            GuestName = FullName(row.Guest),
            GuestEmail = row.Guest?.Email ?? "",
            GuestPhone = row.Guest?.PhoneNational ?? "",
            GuestPhoneCountry = row.Guest?.PhoneCountryCode ?? PhoneCountries.DefaultIso,

            // La nota de la reserva, no la del huésped: la primera es de esta
            // estancia y la segunda es del historial de la persona.
            GuestNotes = row.SpecialRequests,

            Adults = row.Adults,
            Children = row.Children,

            Companions = [.. row.Companions
                .OrderBy(c => c.SortOrder)
                .Select(c => new BookingGuest(c.Name, c.IsChild))],

            UnitName = row.Unit?.Name ?? throw new InvalidOperationException(
                $"La reserva {row.BookingCode} llegó sin unidad: falta el Include."),
            UnitCategory = row.Unit.Category?.Name ?? throw new InvalidOperationException(
                $"La reserva {row.BookingCode} llegó sin categoría de unidad: falta el ThenInclude."),

            CheckIn = row.CheckIn,
            CheckOut = row.CheckOut,
            CheckInTime = row.CheckInTime,
            CheckOutTime = row.CheckOutTime,
            HouseTimes = houseTimes ?? StayTimes.Fallback,

            // El alojamiento es el que está escrito, y la tarifa por noche es
            // el promedio que se enseña al lado. No al revés: derivar el
            // subtotal de la tarifa redondeada pierde céntimos cuando las
            // noches no valen lo mismo -una regla de tarifa que solo pega el
            // sábado-, y el folio dejaría de sumar lo que dice la fila.
            RatePerNight = nights > 0 ? Math.Round(row.SubtotalAmount / nights, 2) : 0m,
            RoomSubtotal = row.SubtotalAmount,

            // Lo que se pidió durante la estancia. Va en el total porque está
            // en el total de la fila: lo escribió la entrega del pedido.
            ServicesTotal = row.ServicesAmount,

            Addons = [.. row.Addons
                .OrderBy(a => a.AddonNameSnapshot, StringComparer.Ordinal)
                .Select(a => new BookingAddon(a.AddonNameSnapshot, a.UnitPriceSnapshot, a.Quantity))],

            CouponCode = promo?.Code,
            CouponPercent = CouponPercent(promo, row),
            LongStayPercent = OtherDiscountPercent(promo, row),

            TaxRate = taxRate,

            Payments = [.. row.Payments
                // Solo lo cobrado y no devuelto. Un reembolso es una fila con
                // importe positivo y tipo `refund`: sumarlo como cobro diría
                // que la reserva está pagada justo cuando se devolvió el
                // dinero.
                .Where(p => p.Status == D.PaymentStatus.Succeeded && p.PaymentType != D.PaymentType.Refund)
                .OrderBy(p => p.PaidAtUtc)
                .Select(p => new BookingPayment(
                    p.Id,
                    DateOnly.FromDateTime(p.PaidAtUtc),
                    p.Amount,
                    ToModel(p.Provider),
                    p.ProviderPaymentRef))],

            CreatedOn = DateOnly.FromDateTime(row.CreatedAtUtc)
        };
    }

    /// <summary>
    /// Qué porcentaje de cupón hay que darle al modelo para que su descuento
    /// coincida con el que está escrito en la fila.
    /// </summary>
    /// <remarks>
    /// Con un cupón de porcentaje es el porcentaje del cupón, y sale limpio
    /// para la etiqueta «−10 %». Con uno de importe fijo no hay porcentaje que
    /// mostrar, así que se deduce de los importes: el modelo no sabe de
    /// descuentos fijos, y lo que no puede pasar es que la pantalla se coma un
    /// descuento que el huésped sí tuvo.
    /// </remarks>
    private static decimal CouponPercent(PromoSnapshot? promo, E.Booking row) => promo switch
    {
        { Type: D.DiscountType.Percentage } => promo.Value,

        // Cupón de importe fijo: el descuento sí viene del cupón, así que va
        // en su cubo aunque el porcentaje haya que deducirlo.
        { Type: D.DiscountType.Fixed } => DerivedPercent(row),

        // Sin cupón, lo que haya descontado NO es del cupón.
        _ => 0m
    };

    /// <summary>
    /// El descuento que no viene del cupón: estancia larga y lo que venga mañana.
    /// </summary>
    /// <remarks>
    /// La fila guarda un único <c>DiscountAmount</c> y no su desglose, así que
    /// con cupón de porcentaje lo que sobra por encima del cupón es todo lo
    /// demás. Se devuelve aparte para que el total de la vista cuadre con el
    /// guardado aunque la etiqueta del cupón solo pueda nombrar su parte.
    /// </remarks>
    private static decimal OtherDiscountPercent(PromoSnapshot? promo, E.Booking row)
    {
        // Con cupón de importe fijo, todo el descuento ya se le atribuyó al
        // cupón: no queda resto que repartir.
        if (promo is { Type: D.DiscountType.Fixed })
        {
            return 0m;
        }

        // Sin cupón, el descuento entero es de aquí. Con cupón de porcentaje,
        // solo lo que sobre por encima del suyo.
        var resto = DerivedPercent(row) - (promo?.Value ?? 0m);

        return resto > 0m ? resto : 0m;
    }

    private static decimal DerivedPercent(E.Booking row) =>
        row.SubtotalAmount > 0m && row.DiscountAmount > 0m
            ? row.DiscountAmount / row.SubtotalAmount * 100m
            : 0m;

    private static string FullName(E.Guest? guest)
    {
        if (guest is null)
        {
            return "Sin huésped";
        }

        var name = $"{guest.FirstName} {guest.LastName}".Trim();

        return name.Length > 0 ? name : "Sin huésped";
    }

    // ───────────────────────── Conciliación ─────────────────────────

    /// <summary>
    /// Comprueba que lo que la vista va a pintar es lo que está escrito.
    /// </summary>
    /// <returns>
    /// <c>null</c> si cuadra al céntimo; la lista de diferencias si no.
    /// </returns>
    /// <remarks>
    /// <para>
    /// El modelo de la pantalla <b>recalcula</b> el folio a partir de tarifa,
    /// noches, extras, descuento e impuesto; la fila lo tiene ya sumado, y es
    /// la fila la que vale. Mientras las dos cuentas coincidan da igual cuál se
    /// mire. Esto existe para saber <i>cuándo dejan de coincidir</i>, que es el
    /// día que una regla de tarifa cobre distinto cada noche o entre un
    /// descuento que el modelo no sepa representar.
    /// </para>
    /// <para>
    /// Avisa y no lanza: una diferencia de un céntimo no es motivo para dejar a
    /// recepción sin pantalla, pero sí para que quede escrito en el log con el
    /// código de la reserva.
    /// </para>
    /// </remarks>
    public static string? Reconcile(Booking model, E.Booking row)
    {
        var diffs = new List<string>();

        Check("alojamiento", model.RoomSubtotal, row.SubtotalAmount);
        Check("extras", model.AddonsTotal, row.AddonsAmount);
        Check("descuento", model.DiscountAmount, row.DiscountAmount);
        Check("impuesto", model.Taxes, row.TaxAmount);
        Check("total", model.Total, row.TotalAmount);
        Check("cobrado", model.Paid, row.PaidAmount);

        return diffs.Count == 0 ? null : string.Join("; ", diffs);

        void Check(string concept, decimal calculated, decimal stored)
        {
            if (Math.Abs(calculated - stored) > Cent)
            {
                diffs.Add($"{concept} calculado {calculated:0.00} contra guardado {stored:0.00}");
            }
        }
    }

    // ───────────────────────── Altas ─────────────────────────

    /// <summary>
    /// Parte un nombre completo en nombre y apellidos.
    /// </summary>
    /// <remarks>
    /// Misma regla que usa la semilla, y por eso vive aquí y no duplicada en
    /// las dos: un huésped dado de alta desde el panel tiene que quedar
    /// partido igual que uno sembrado, o el mismo correo produciría dos filas
    /// distintas según por dónde entró.
    /// </remarks>
    public static (string First, string Last) SplitPersonName(string? fullName)
    {
        var parts = (fullName ?? "").Split(
            ' ',
            2,
            StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        return parts.Length switch
        {
            0 => ("—", "—"),
            1 => (parts[0], "—"),
            _ => (parts[0], parts[1])
        };
    }

    /// <summary>Prefijo de los códigos de un año: <c>AUR-2026-</c>.</summary>
    public static string CodePrefix(int year) => $"AUR-{year}-";

    /// <summary>
    /// El siguiente código libre del año, visto el mayor que ya existe.
    /// </summary>
    /// <remarks>
    /// Un código que no termine en número cuenta como 0, que es lo que hacía el
    /// mock: así una fila importada con otro formato no bloquea el alta
    /// siguiente.
    /// </remarks>
    public static string NextCode(int year, IEnumerable<string> existing)
    {
        var prefix = CodePrefix(year);

        var last = existing
            .Where(code => code.StartsWith(prefix, StringComparison.Ordinal))
            .Select(code => int.TryParse(code[prefix.Length..], out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        return $"{prefix}{last + 1:0000}";
    }
}
