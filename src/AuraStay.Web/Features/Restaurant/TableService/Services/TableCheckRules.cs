using System.Globalization;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.TableService.Models;

namespace AuraStay.Web.Features.Restaurant.TableService.Services;

/// <summary>Las reglas de las cuentas de la mesa, sin base de datos.</summary>
public static class TableCheckRules
{
    private const int MaxLabel = 40;
    private const string TableMark = " · ";
    private const string SeatPrefix = "Silla ";

    /// <summary>
    /// Las cuentas que salen de un reparto, con las sillas que paga cada una.
    /// Solo cuentan las sillas con algo por pagar; una cuenta sin sillas no se crea.
    /// </summary>
    public static IReadOnlyList<(string Label, IReadOnlyList<int> Seats)> Plan(SplitRequest request, IReadOnlyCollection<int> seats, TableView? table = null)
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

            case SplitMode.Tables:
            {
                if (table is not { Joined.Count: > 0 })
                    throw new InvalidOperationException("Esta mesa no se juntó con otra: no hay cuentas por mesa.");

                return [.. open.GroupBy(table.GroupOf).OrderBy(g => g.Key.FirstSeat).Select(g => (TableLabel(table, g.Key), (IReadOnlyList<int>)[.. g]))];
            }

            default:
                throw new InvalidOperationException("Esa forma de pagar no existe.");
        }
    }

    /// <summary>La cuenta de un grupo de unas mesas juntas: «Mesa B · Ana Torres».</summary>
    public static string TableLabel(TableView table, SeatedGroup group)
    {
        var first = TableLayout.Letter(TableLayout.TableOf(table.Tables, group.FirstSeat));
        var last = TableLayout.Letter(TableLayout.TableOf(table.Tables, group.FirstSeat + group.People - 1));
        var label = $"{(first == last ? $"Mesa {first}" : $"Mesas {first}–{last}")}{TableMark}{group.Name}";
        return label.Length <= MaxLabel ? label : $"{label[..(MaxLabel - 1)].TrimEnd()}…";
    }

    /// <summary>La cuenta se armó por mesa y no por silla, grupo o mesa completa.</summary>
    public static bool IsByTable(string label) => label.Contains(TableMark, StringComparison.Ordinal);

    /// <summary>El nombre de una cuenta ya cobrada cuando sus sillas cambian de número al juntarse la mesa.</summary>
    public static string MovedLabel(string label, int offset) =>
        label.StartsWith(SeatPrefix, StringComparison.Ordinal) && int.TryParse(label.AsSpan(SeatPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var seat)
            ? $"{SeatPrefix}{seat + offset}"
            : label;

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
    /// Propone el reparto: en partes iguales o según las cuentas que cobró
    /// cada quien. Siempre suma exactamente lo que hay, al centavo; los
    /// centavos que sobran van a quien más le tocaba.
    /// </summary>
    public static IReadOnlyList<TipShare> Suggest(TipPayoutMethod method, decimal pool, IReadOnlyList<StaffOption> people)
    {
        if (people.Count == 0 || pool <= 0) return [.. people.Select(p => new TipShare(p.Id, p.Name, 0m))];

        var weights = method == TipPayoutMethod.ByChecks && people.Any(p => p.Checks > 0)
            ? people.Select(p => (decimal)p.Checks).ToList()
            : people.Select(_ => 1m).ToList();

        var cents = (long)decimal.Round(pool * 100, 0, MidpointRounding.ToZero);
        var total = weights.Sum();
        var exact = weights.Select(w => cents * w / total).ToList();
        var floor = exact.Select(e => (long)decimal.Floor(e)).ToList();
        var left = cents - floor.Sum();

        foreach (var index in exact.Select((e, i) => (Fraction: e - floor[i], Index: i)).OrderByDescending(x => x.Fraction).ThenBy(x => x.Index).Take((int)left).Select(x => x.Index))
            floor[index]++;

        return [.. people.Select((p, i) => new TipShare(p.Id, p.Name, floor[i] / 100m))];
    }

    /// <summary>
    /// Revisa un reparto de propinas: alguien recibe, nadie dos veces, cada quien
    /// con más de cero y dos decimales y un total que no pasa de lo que queda.
    /// </summary>
    public static decimal Payout(IReadOnlyCollection<TipShare> shares, decimal remaining)
    {
        if (shares.Count == 0)
            throw new InvalidOperationException("Elige a quién se le reparte.");

        if (shares.GroupBy(s => s.UserId).Any(g => g.Count() > 1))
            throw new InvalidOperationException("Una persona aparece dos veces en el reparto.");

        if (shares.Any(s => s.Amount <= 0))
            throw new InvalidOperationException("Cada persona del reparto recibe más de cero. Quita a quien no recibe nada.");

        if (shares.Any(s => decimal.Round(s.Amount, 2) != s.Amount))
            throw new InvalidOperationException("Cada parte lleva hasta dos decimales.");

        var total = shares.Sum(s => s.Amount);

        if (total > remaining)
            throw new InvalidOperationException($"Solo quedan {remaining.ToString("C", CultureInfo.GetCultureInfo("es-MX"))} por repartir.");

        return total;
    }

    /// <summary>
    /// Lee el monto que el encargado escribió a mano para una persona. En blanco
    /// vale cero sin error; lo demás devuelve el aviso que va bajo el campo.
    /// </summary>
    public static (decimal Amount, string? Error) ManualTip(string? raw, decimal remaining)
    {
        var text = raw?.Trim() ?? "";

        if (text.Length == 0)
            return (0m, null);

        if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
            return (0m, "Escribe un monto válido.");

        if (value < 0)
            return (value, "Sin negativos.");

        if (decimal.Round(value, 2) != value)
            return (value, "Hasta dos decimales.");

        if (value > remaining)
            return (value, $"Pasa de los {remaining.ToString("C", CultureInfo.GetCultureInfo("es-MX"))} por repartir.");

        return (value, null);
    }
}
