using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Restaurant.TableService.Models;

/// <summary>Quien llega sin reserva: alguien de fuera, con su nombre y teléfono, o una estancia en casa.</summary>
public sealed record Arrival(int People, string? Name, string? Phone = null, Guid? BookingId = null, int? Tables = null);

/// <summary>La mesa que una estancia ya reservó para hoy y todavía no se sienta.</summary>
public sealed record ReservedTable(Guid Id, TimeOnly Time, int People);

/// <summary>Una estancia en casa, para sentar a su huésped y poder cargarle el consumo.</summary>
public sealed record InHouseGuest(Guid BookingId, string Name, string Unit, string Code, int People, ReservedTable? Reserved = null)
{
    public string Label => $"{Unit} · {Name} · {TableServiceText.Count(People, "persona", "personas")}";
}

/// <summary>A quién se atendió.</summary>
public enum HistoryOrigin
{
    All,
    External,
    InHouse
}

/// <summary>Una mesa ya pagada: quién vino, qué pagó y quién cobró.</summary>
public sealed record TableHistoryRow(
    Guid Id,
    DateOnly Day,
    TimeOnly Time,
    string GuestName,
    string? Phone,
    bool InHouse,
    string? Unit,
    int People,
    IReadOnlyList<string> Codes,
    IReadOnlyList<TableCheckBilling> Billings,
    decimal Total,
    decimal Tip,
    decimal Refunded,
    string? ClosedBy)
{
    public string Origin => !InHouse ? "Externo" : Unit is { } unit ? $"Hospedado · {unit}" : "Hospedado";

    public string BillingLabel => string.Join(" y ", Billings.Select(TableServiceText.Billing));

    public bool Matches(HistoryOrigin origin) =>
        origin == HistoryOrigin.All || InHouse == (origin == HistoryOrigin.InHouse);
}
