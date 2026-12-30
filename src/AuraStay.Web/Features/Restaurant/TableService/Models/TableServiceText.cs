using System.Globalization;
using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Restaurant.TableService.Models;

/// <summary>Cómo enseñan Servicio, Cuentas y Propinas los montos, los estados y las formas de pago.</summary>
public static class TableServiceText
{
    private static readonly CultureInfo Mx = CultureInfo.GetCultureInfo("es-MX");

    /// <summary>Sin centavos cuando no los hay: <c>$1,240</c>, <c>$12.50</c>.</summary>
    public static string Money(decimal value) =>
        value.ToString(decimal.Truncate(value) == value ? "C0" : "C2", Mx);

    public static string Time(TimeOnly time) => time.ToString("HH:mm", Mx);

    public static string Time(DateTime utc, TimeProvider clock) => Local(utc, clock).ToString("HH:mm", Mx);

    /// <summary>El día y la hora locales: <c>29 dic 2026 · 17:37</c>.</summary>
    public static string Moment(DateTime utc, TimeProvider clock) => Local(utc, clock).ToString("dd MMM yyyy · HH:mm", Mx);

    public static string Day(DateOnly day) => day.ToString("dd MMM yyyy", Mx);

    public static DateTime Local(DateTime utc, TimeProvider clock) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), clock.LocalTimeZone);

    /// <summary>Quién recibió y cuánto, en una línea.</summary>
    public static string Shares(TipPayoutView payout) =>
        string.Join(" · ", payout.Shares.Where(s => s.Amount > 0).Select(s => $"{s.Name} {Money(s.Amount)}"));

    public static string Count(int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";

    /// <summary>La etiqueta y los colores pastel de cada estado del platillo, como en la maqueta.</summary>
    public static (string Label, string Chip, string Ink) State(TableLineState state) => state switch
    {
        TableLineState.Pending => ("Por mandar", "#eef2f6", "#334155"),
        TableLineState.InKitchen => ("En cocina", "#fdf0c4", "#7a4d00"),
        TableLineState.Served => ("Servido", "#d5f2ea", "#0f5e57"),
        _ => ("Cancelado", "#fde2e2", "#9b2c2c")
    };

    public static string Billing(TableCheckBilling billing) => billing switch
    {
        TableCheckBilling.Room => "Cargo al folio",
        TableCheckBilling.Pos => "Terminal",
        _ => "Efectivo"
    };

    public static string Mode(SplitMode mode) => mode switch
    {
        SplitMode.One => "Uno paga todo",
        SplitMode.Each => "Cada quien lo suyo",
        SplitMode.Groups => "Por grupos",
        SplitMode.Tables => "Por mesa",
        _ => "Pago parcial"
    };

    public static string ModeHint(SplitMode mode) => mode switch
    {
        SplitMode.One => "Una sola cuenta con todas las sillas.",
        SplitMode.Each => "Una cuenta por silla.",
        SplitMode.Groups => "Se reparten las sillas en dos o tres cuentas.",
        SplitMode.Tables => "Cada grupo de las mesas juntas paga lo suyo.",
        _ => "Paga una parte ahora; las demás sillas siguen pendientes."
    };

    public static string Method(TipPayoutMethod method) => method switch
    {
        TipPayoutMethod.Equal => "Partes iguales",
        TipPayoutMethod.ByChecks => "Por cuentas atendidas",
        _ => "A mano"
    };

    /// <summary>Los colores de avatar de la maqueta, uno por silla.</summary>
    public static (string Bg, string Ink) Avatar(int seat) => (seat % 5) switch
    {
        1 => ("#dbeafe", "#1e4f8f"),
        2 => ("#fde8d9", "#9a4a17"),
        3 => ("#e9e3fb", "#5b3fa8"),
        4 => ("#d5f2ea", "#0f5e57"),
        _ => ("#fdf0c4", "#7a4d00")
    };

    public static string Initials(string name) =>
        string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0])));
}
