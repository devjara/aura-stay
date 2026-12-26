using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Services.GuestCare.Models;

namespace AuraStay.Web.Features.Services.GuestCare.Services;

/// <summary>
/// Lo que se puede pedir, lo que se puede mover y qué le pasa al folio.
/// </summary>
public static class ServiceOrderRules
{
    /// <summary>Servicios distintos en un pedido.</summary>
    public const int MaxItems = 30;

    /// <summary>Unidades de un mismo servicio.</summary>
    public const int MaxUnits = 20;

    public const int MaxNotes = 500;
    public const int MaxReason = 300;

    /// <summary>
    /// Las líneas del pedido, con nombre y precio copiados del catálogo.
    /// </summary>
    public static IReadOnlyList<CareOrderLine> Lines(IReadOnlyList<CareCatalogItem> catalog, CareOrderDraft draft)
    {
        if (draft.Quantities.Count is < 1 or > MaxItems)
            throw new InvalidOperationException($"Selecciona entre 1 y {MaxItems} servicios.");

        return [.. draft.Quantities.Select(pair =>
        {
            var item = catalog.FirstOrDefault(x => x.Key == pair.Key)
                ?? throw new InvalidOperationException("Un servicio ya no está disponible.");

            if (pair.Value is < 1 or > MaxUnits)
                throw new InvalidOperationException($"Cada servicio admite entre 1 y {MaxUnits} unidades.");

            return new CareOrderLine(item.Key, item.Name, item.Price, pair.Value, item.Category.Label, item.Area);
        })];
    }

    /// <summary>
    /// La hora de entrega pactada, si se pidió para más tarde.
    /// </summary>
    public static DateTimeOffset? Scheduled(CareOrderDraft draft, InHouseStay stay, DateTimeOffset now)
    {
        if (!draft.Scheduled) return null;

        if (draft.ScheduledAt is not { } date)
            throw new InvalidOperationException("Selecciona la hora de entrega.");

        var scheduled = new DateTimeOffset(DateTime.SpecifyKind(date, DateTimeKind.Local));

        if (scheduled <= now || scheduled >= stay.CheckoutAt)
            throw new InvalidOperationException("La entrega debe ser después de ahora y antes de tu salida.");

        return scheduled;
    }

    /// <summary>
    /// Si esta estancia puede pedir, y si el borrador es el suyo.
    /// </summary>
    public static void RequirePlaceable(InHouseStay stay, CareOrderDraft draft, Guid command, DateTimeOffset now)
    {
        if (command == Guid.Empty)
            throw new InvalidOperationException("Falta el identificador del envío. Vuelve a intentarlo.");

        if (draft.StayId != stay.Id)
            throw new InvalidOperationException("El pedido no corresponde a esta estancia.");

        if (!stay.HasAccess(now))
            throw new InvalidOperationException("La estancia ya no tiene acceso. Solicita apoyo en recepción.");
    }

    /// <summary>
    /// Cómo se paga el pedido.
    /// </summary>
    public static ServiceOrderBilling Billing(decimal total, CareBilling asked, ServiceOrderChannel channel) =>
        total <= 0m ? ServiceOrderBilling.Free
        : channel == ServiceOrderChannel.Portal ? ServiceOrderBilling.Room
        : asked switch
        {
            CareBilling.OnDelivery => ServiceOrderBilling.OnDelivery,
            CareBilling.Free => ServiceOrderBilling.Free,
            _ => ServiceOrderBilling.Room
        };

    /// <summary>
    /// A qué estado pasa un pedido, y si eso es una entrega.
    /// </summary>
    public static (ServiceOrderState Next, bool Delivering) Advance(
        CareOrderRow order, InHouseStay stay, CareState expected, bool confirmed, DateTimeOffset now)
    {
        if (order.StayId != stay.Id)
            throw new InvalidOperationException("El pedido no corresponde a esta estancia.");

        if (!stay.CheckedIn)
            throw new InvalidOperationException("La estancia ya hizo el check-out. El pedido solo se puede cancelar.");

        if (!order.Active || order.State != expected)
            throw new InvalidOperationException("El pedido cambió de estado. Revisa la bandeja.");

        var delivering = order.State == CareState.InProgress;

        if (delivering && order.Total > 0 && !confirmed)
            throw new InvalidOperationException("Confirma la entrega antes de continuar.");

        if (delivering && order.ScheduledAt > now)
            throw new InvalidOperationException("Aún no llega la hora programada.");

        return (delivering ? ServiceOrderState.Delivered : ServiceOrderState.InProgress, delivering);
    }

    /// <summary>El motivo de una cancelación, limpio y obligatorio.</summary>
    public static string Reason(string raw)
    {
        var reason = InputSanitizer.Text(raw, MaxReason);

        return string.IsNullOrWhiteSpace(reason)
            ? throw new InvalidOperationException("Indica un motivo de cancelación.")
            : reason;
    }

    /// <summary>Las indicaciones de quien pidió, limpias.</summary>
    public static string Notes(string raw) =>
        raw.Length > MaxNotes
            ? throw new InvalidOperationException($"Las indicaciones admiten hasta {MaxNotes} caracteres.")
            : InputSanitizer.Text(raw, MaxNotes) ?? "";

    /// <summary>
    /// Lo que la entrega suma al folio de la estancia.
    /// </summary>
    public static decimal FolioCharge(ServiceOrderBilling billing, decimal total) =>
        billing == ServiceOrderBilling.Free ? 0m : Math.Round(total, 2);

    /// <summary>
    /// El folio siguiente de la propiedad: <c>SRV-0001</c>.
    /// </summary>
    public static string NextCode(IEnumerable<string> existing)
    {
        var last = existing
            .Select(code => int.TryParse(code.AsSpan(Prefix.Length), out var number) ? number : 0)
            .DefaultIfEmpty(0)
            .Max();

        return $"{Prefix}{last + 1:0000}";
    }

    /// <summary>El prefijo del folio de los pedidos de servicio.</summary>
    public const string Prefix = "SRV-";
}
