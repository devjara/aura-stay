using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Admin.Roles.Models;

namespace AuraStay.Web.Features.Admin.Roles.Services;

/// <summary>
/// Las reglas puras de la ficha de acceso: cómo queda cada módulo, cómo se lee un cobro y qué fondo se acepta.
/// </summary>
public static class StaffCardRules
{
    public const decimal MaxFloat = 1_000_000m;

    public const string FloatMessage = "El fondo debe ser cero o más, hasta un millón y con hasta dos decimales.";

    /// <summary>
    /// Cada módulo con lo que dice el perfil y cómo queda con las excepciones vigentes encima.
    /// </summary>
    public static IReadOnlyList<StaffCardModule> Modules(
        IReadOnlyDictionary<string, (bool View, bool Edit, bool Critical)> profile,
        IReadOnlyList<AccessExceptionRow> exceptions, DateTime nowUtc)
    {
        var active = exceptions.Where(x => x.ExpiresAtUtc is null || x.ExpiresAtUtc > nowUtc).ToList();
        var effective = AccessExceptions.Apply(profile,
            active.Select(x => new AccessException(x.Module, x.View, x.Edit, x.Critical, x.ExpiresAtUtc)), nowUtc);

        return
        [
            .. AccessCatalog.Modules.Select(m =>
            {
                var before = profile.TryGetValue(m.Key, out var p) ? p : default;
                var after = effective.TryGetValue(m.Key, out var e) ? e : default;
                return new StaffCardModule(m.Key, m.ShortName, m.Group,
                    Level(before), Level(after), after.View, active.Any(x => x.Module == m.Key));
            })
        ];
    }

    /// <summary>El nivel de un módulo como lo lee alguien de gerencia.</summary>
    public static string Level((bool View, bool Edit, bool Critical) grant) =>
        !grant.View ? "Sin acceso" : grant.Critical ? "Además, acciones críticas" : grant.Edit ? "Ver y editar" : "Ver";

    /// <summary>Un pago como renglón de «Lo que registró hoy».</summary>
    public static string PaymentText(PaymentType type, PaymentProvider provider, PaymentStatus status, string? bookingCode)
    {
        var what = type switch
        {
            PaymentType.Deposit => "Anticipo",
            PaymentType.Full => "Pago completo",
            PaymentType.Balance => "Saldo",
            PaymentType.Refund => "Reembolso",
            _ => "Propina"
        };

        var how = provider switch
        {
            PaymentProvider.Cash => "efectivo",
            PaymentProvider.PosTerminal => "terminal",
            PaymentProvider.Transfer => "transferencia",
            PaymentProvider.Stripe => "Stripe",
            _ => "Mercado Pago"
        };

        var booking = string.IsNullOrWhiteSpace(bookingCode) ? "" : $" · {bookingCode}";
        var failed = status == PaymentStatus.Failed ? " · no pasó" : "";
        return $"{what}{booking} · {how}{failed}";
    }

    /// <summary>
    /// El fondo propio de una persona. Vacío quiere decir que recibe el del hotel.
    /// </summary>
    public static decimal? NormalizeFloat(decimal? amount)
    {
        if (amount is not { } value)
            return null;

        if (value < 0 || value > MaxFloat || decimal.Round(value, 2) != value)
            throw new InvalidOperationException(FloatMessage);

        return value;
    }
}
