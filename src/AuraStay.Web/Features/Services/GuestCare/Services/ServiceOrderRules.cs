using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Services.GuestCare.Models;

namespace AuraStay.Web.Features.Services.GuestCare.Services;

/// <summary>
/// Lo que se puede pedir, lo que se puede mover y qué le pasa al folio.
/// </summary>
/// <remarks>
/// <para>
/// <b>Reglas puras, sin base y sin pantalla.</b> El almacén
/// (<see cref="GuestOrderStore"/>) lee, aplica esto y escribe; aquí no hay
/// consultas. Es lo que permite probar las decisiones del dinero sin un SQL
/// Server levantado, que es exactamente lo que el proyecto de pruebas no
/// tiene.
/// </para>
/// <para>
/// Lo que <b>no</b> está aquí, porque no se puede: que un reintento no cree
/// dos pedidos y que dos recepciones no cobren el mismo dos veces. Eso lo
/// sostienen el índice único de <c>CommandId</c> y el <c>RowVersion</c> de la
/// fila, no una comprobación en C# —que pierde la carrera justo cuando
/// importa—.
/// </para>
/// </remarks>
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
    /// <remarks>
    /// El precio sale del catálogo del servidor y no del formulario: si
    /// viniera del navegador, cualquiera podría pedirse un desayuno a cero.
    /// </remarks>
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

            return new CareOrderLine(item.Key, item.Name, item.Price, pair.Value, item.Category, item.Area);
        })];
    }

    /// <summary>
    /// La hora de entrega pactada, si se pidió para más tarde.
    /// </summary>
    /// <remarks>
    /// Tiene que caer después de ahora y antes de la salida: programar algo
    /// para cuando el huésped ya no esté es prometer lo que no se puede
    /// cumplir.
    /// </remarks>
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
    /// <remarks>
    /// Pasada la hora de salida ya no se piden servicios: el portal está
    /// cerrado y la conversación salió de la bandeja. Lo que ya estaba pedido
    /// sí se cierra; eso lo decide <see cref="Advance"/>.
    /// </remarks>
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
    /// <remarks>
    /// Sin importe no hay forma de pago: una petición de toallas no se «cobra
    /// al entregar». Y desde el portal el huésped no elige pagar en efectivo:
    /// lo que pide con precio va al folio, y en recepción se liquida con el
    /// resto de la estancia.
    /// </remarks>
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
    /// <remarks>
    /// <para>
    /// <paramref name="expected"/> es el estado que la pantalla tenía cuando se
    /// pulsó: si ya no es el de la fila, otro lo movió y el botón hablaba de
    /// algo que ya cambió.
    /// </para>
    /// <para>
    /// <b>La entrega con importe pide confirmación</b>, porque es lo que carga
    /// el folio, y no se llega a ella antes de la hora programada: entregar un
    /// desayuno de las 9:00 a las 7:30 es no haberlo entregado.
    /// </para>
    /// </remarks>
    public static (ServiceOrderState Next, bool Delivering) Advance(
        CareOrderRow order, InHouseStay stay, CareState expected, bool confirmed, DateTimeOffset now)
    {
        if (order.StayId != stay.Id)
            throw new InvalidOperationException("El pedido no corresponde a esta estancia.");

        // Quien hizo el check-out ya no recibe nada: lo que quedara a medias se
        // cancela, que es la única salida honesta.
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
    /// <remarks>
    /// Cero en las cortesías y en lo que se cobra aparte. <b>Lo que se paga al
    /// entregar también suma al folio</b>: el cargo entra y el cobro entra
    /// detrás, así que el saldo no se mueve y en el folio queda escrito qué se
    /// consumió. Si solo se escribiera el cobro, el folio diría que el huésped
    /// pagó algo que nunca se le cargó.
    /// </remarks>
    public static decimal FolioCharge(ServiceOrderBilling billing, decimal total) =>
        billing == ServiceOrderBilling.Free ? 0m : Math.Round(total, 2);

    /// <summary>
    /// El folio siguiente de la propiedad: <c>SRV-0001</c>.
    /// </summary>
    /// <remarks>
    /// Cuenta desde el mayor que ya existe y no desde cuántos hay: un pedido
    /// borrado a mano no debe hacer que el siguiente repita folio. El índice
    /// único es el que manda; si dos recepciones coinciden, la segunda
    /// reintenta.
    /// </remarks>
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
