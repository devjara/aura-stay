using System.Globalization;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.TableService.Models;

namespace AuraStay.Web.Features.Restaurant.TableService.Services;

/// <summary>Las reglas de las cuentas de la mesa, sin base de datos.</summary>
public static class TableCheckRules
{
    /// <summary>
    /// Las cuentas que salen de un reparto, con las sillas que paga cada una.
    /// Solo cuentan las sillas con algo por pagar; una cuenta sin sillas no se crea.
    /// </summary>
    public static IReadOnlyList<(string Label, IReadOnlyList<int> Seats)> Plan(SplitRequest request, IReadOnlyCollection<int> seats)
    {
        var open = seats.Distinct().Order().ToList();

        if (open.Count == 0)
            throw new InvalidOperationException("No queda nada por pagar en la mesa.");

        switch (request.Mode)
        {
            case SplitMode.One:
                return [("Mesa completa", open)];

            case SplitMode.Each:
                return [.. open.Select(s => ($"Silla {s}", (IReadOnlyList<int>)[s]))];

            case SplitMode.Groups:
            {
                var groups = request.Groups ?? throw new InvalidOperationException("Pon cada silla en un grupo.");
                var missing = open.Where(s => !groups.TryGetValue(s, out var g) || string.IsNullOrWhiteSpace(g)).ToList();

                if (missing.Count > 0)
                    throw new InvalidOperationException($"Falta poner en un grupo la silla {string.Join(", ", missing)}.");

                return
                [
                    .. open.GroupBy(s => groups[s].Trim(), StringComparer.OrdinalIgnoreCase)
                        .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
                        .Select(g => ($"Grupo {g.Key.ToUpperInvariant()}", (IReadOnlyList<int>)[.. g]))
                ];
            }

            case SplitMode.Partial:
            {
                var now = open.Intersect(request.PayNow ?? []).ToList();

                if (now.Count == 0)
                    throw new InvalidOperationException("Elige quién paga ahora.");

                var rest = open.Except(now).ToList();

                return rest.Count == 0
                    ? [("Mesa completa", now)]
                    : [("Paga ahora", now), ("Lo pendiente", rest)];
            }

            default:
                throw new InvalidOperationException("Esa forma de pagar no existe.");
        }
    }

    /// <summary>
    /// Revisa la propina contra la forma de pago. Al folio va solo el consumo,
    /// y en efectivo la propina también llega en efectivo.
    /// </summary>
    public static (decimal Card, decimal Cash) Tip(CheckPayment payment, decimal subtotal)
    {
        var tip = payment.Tip;

        if (tip < 0 || decimal.Round(tip, 2) != tip)
            throw new InvalidOperationException("La propina no puede ser negativa y lleva hasta dos decimales.");

        if (tip > subtotal)
            throw new InvalidOperationException("La propina no puede pasar del consumo de la cuenta.");

        if (tip == 0) return (0m, 0m);

        if (payment.TipByCard && payment.Billing != TableCheckBilling.Pos)
            throw new InvalidOperationException(payment.Billing == TableCheckBilling.Room
                ? "Al folio va solo el consumo: la propina de un hospedado se deja en efectivo."
                : "Si la cuenta se paga en efectivo, la propina también llega en efectivo.");

        return payment.TipByCard ? (tip, 0m) : (0m, tip);
    }

    /// <summary>El siguiente folio de cuenta: <c>CHK-0001</c>.</summary>
    public static string NextCode(IEnumerable<string> existing)
    {
        var last = existing
            .Where(c => c.StartsWith("CHK-", StringComparison.Ordinal))
            .Select(c => int.TryParse(c.AsSpan(4), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        return $"CHK-{last + 1:0000}";
    }

    /// <summary>
    /// Revisa un reparto de propinas: alguien recibe, nadie dos veces, montos
    /// con dos decimales y un total que no pasa de lo que queda.
    /// </summary>
    public static decimal Payout(IReadOnlyCollection<TipShare> shares, decimal remaining)
    {
        if (shares.Count == 0)
            throw new InvalidOperationException("Elige a quién se le reparte.");

        if (shares.GroupBy(s => s.UserId).Any(g => g.Count() > 1))
            throw new InvalidOperationException("Una persona aparece dos veces en el reparto.");

        if (shares.Any(s => s.Amount < 0 || decimal.Round(s.Amount, 2) != s.Amount))
            throw new InvalidOperationException("Cada parte es un monto sin negativos, con hasta dos decimales.");

        var total = shares.Sum(s => s.Amount);

        if (total <= 0)
            throw new InvalidOperationException("El reparto tiene que entregar algo.");

        if (total > remaining)
            throw new InvalidOperationException($"Solo quedan {remaining.ToString("C", CultureInfo.GetCultureInfo("es-MX"))} por repartir.");

        return total;
    }
}
