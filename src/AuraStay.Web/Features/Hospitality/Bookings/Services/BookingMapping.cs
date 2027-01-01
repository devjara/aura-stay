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
public static class BookingMapping
{
    /// <summary>Un céntimo: el margen por debajo del cual dos importes son el mismo.</summary>
    public const decimal Cent = 0.01m;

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
        D.BookingSource.Expedia => BookingSource.Expedia,
        D.BookingSource.Manual => BookingSource.Manual,
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, "Canal sin equivalente.")
    };

    public static D.BookingSource ToEntity(BookingSource source) => source switch
    {
        BookingSource.WebDirect => D.BookingSource.WebDirect,
        BookingSource.BookingIcal => D.BookingSource.BookingIcal,
        BookingSource.AirbnbIcal => D.BookingSource.AirbnbIcal,
        BookingSource.Expedia => D.BookingSource.Expedia,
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

        PaymentMethod.OnlineGateway => D.PaymentProvider.Stripe,

        _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Método de pago sin equivalente.")
    };

    /// <summary>
    /// Vuelta del proveedor al método.
    /// </summary>
    public static PaymentMethod ToModel(D.PaymentProvider provider) => provider switch
    {
        D.PaymentProvider.Cash => PaymentMethod.Cash,
        D.PaymentProvider.Transfer => PaymentMethod.Transfer,
        D.PaymentProvider.PosTerminal => PaymentMethod.CardTerminal,
        D.PaymentProvider.Stripe => PaymentMethod.OnlineGateway,
        D.PaymentProvider.MercadoPago => PaymentMethod.OnlineGateway,
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, "Proveedor de cobro sin equivalente.")
    };

    public static Unit ToModel(E.Unit unit) => new(
        unit.Name,
        unit.Category?.Name ?? throw new InvalidOperationException(
            $"La unidad {unit.Name} llegó sin su categoría: falta el Include."),
        unit.BasePrice,
        unit.MaxAdults,
        unit.MaxChildren);

    /// <summary>El catálogo, con cantidad 1 como plantilla para el modal.</summary>
    public static BookingAddon ToModel(E.Addon addon) => new(addon.Name, addon.Price, 1);

    /// <summary>
    /// Una fila de reserva, con sus hijas ya cargadas, al modelo de la vista.
    /// </summary>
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

            GuestName = FullName(row.Guest),
            GuestEmail = row.Guest?.Email ?? "",
            GuestPhone = row.Guest?.PhoneNational ?? "",
            GuestPhoneCountry = row.Guest?.PhoneCountryCode ?? PhoneCountries.DefaultIso,

            GuestNotes = row.SpecialRequests,
            GuestLanguage = row.LanguageCode?.Trim(),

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

            RatePerNight = nights > 0 ? Math.Round(row.SubtotalAmount / nights, 2) : 0m,
            RoomSubtotal = row.SubtotalAmount,

            ServicesTotal = row.ServicesAmount,

            Addons = [.. row.Addons
                .OrderBy(a => a.AddonNameSnapshot, StringComparer.Ordinal)
                .Select(a => new BookingAddon(a.AddonNameSnapshot, a.UnitPriceSnapshot, a.Quantity))],

            CouponCode = promo?.Code,
            CouponPercent = CouponPercent(promo, row),
            LongStayPercent = OtherDiscountPercent(promo, row),

            MealsAmount = row.MealsAmount,
            TaxRate = row.TaxRatePercent / 100m ?? StoredRate(row.TaxAmount, row.SubtotalAmount - row.DiscountAmount + row.AddonsAmount, taxRate),
            LodgingTaxRate = row.LodgingTaxPercent / 100m ?? StoredRate(row.LodgingTaxAmount, row.SubtotalAmount - row.DiscountAmount, 0m),

            Payments = [.. row.Payments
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
    private static decimal CouponPercent(PromoSnapshot? promo, E.Booking row) => promo switch
    {
        { Type: D.DiscountType.Percentage } => promo.Value,

        { Type: D.DiscountType.Fixed } => DerivedPercent(row),

        _ => 0m
    };

    /// <summary>
    /// El descuento que no viene del cupón: estancia larga y lo que venga mañana.
    /// </summary>
    private static decimal OtherDiscountPercent(PromoSnapshot? promo, E.Booking row)
    {
        if (promo is { Type: D.DiscountType.Fixed })
        {
            return 0m;
        }

        var resto = DerivedPercent(row) - (promo?.Value ?? 0m);

        return resto > 0m ? resto : 0m;
    }

    /// <summary>
    /// La tasa de una reserva vieja que no la guardó, deducida de sus importes.
    /// </summary>
    private static decimal StoredRate(decimal amount, decimal taxed, decimal current) =>
        taxed > 0m ? amount / taxed : current;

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

    /// <summary>
    /// Comprueba que lo que la vista va a pintar es lo que está escrito.
    /// </summary>
    public static string? Reconcile(Booking model, E.Booking row)
    {
        var diffs = new List<string>();

        Check("alojamiento", model.RoomSubtotal, row.SubtotalAmount);
        Check("extras", model.AddonsTotal, row.AddonsAmount);
        Check("descuento", model.DiscountAmount, row.DiscountAmount);
        Check("impuesto", model.Taxes, row.TaxAmount);
        Check("impuesto de hospedaje", model.LodgingTax, row.LodgingTaxAmount);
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

    /// <summary>
    /// Parte un nombre completo en nombre y apellidos.
    /// </summary>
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
}
