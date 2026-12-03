using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Services.GuestCare.Models;
using AuraStay.Web.Features.Services.GuestCare.Services;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace AuraStay.Tests.Services;

/// <summary>
/// Qué se puede pedir, qué se puede mover y qué le pasa al folio.
/// </summary>
/// <remarks>
/// <para>
/// Sustituye a <c>GuestPortalOrdersTests</c>, que probaba el almacén en
/// memoria. Los pedidos viven ahora en <c>ops.ServiceOrders</c>, y el proyecto
/// de pruebas no levanta base: lo que se prueba aquí son las reglas puras
/// (<see cref="ServiceOrderRules"/>), que es donde están las decisiones.
/// </para>
/// <para>
/// <b>Lo que estas pruebas no cubren, y hay que saberlo:</b> que un reintento
/// no cree dos pedidos y que dos recepciones no cobren el mismo dos veces. Eso
/// lo sostienen el índice único de <c>CommandId</c>, el del folio y el
/// <c>RowVersion</c> de la fila; se comprobó contra SQL a mano y queda
/// anotado en la bitácora. Mientras no haya una base en las pruebas, no hay
/// forma de automatizarlo.
/// </para>
/// </remarks>
public sealed class ServiceOrderRulesTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero));

    public ServiceOrderRulesTests() => _clock.SetLocalTimeZone(TimeZoneInfo.Local);

    private static readonly CareCatalogItem[] Catalog =
    [
        new("food:1", "Desayuno continental", 120, CareCategory.Food, "Cocina", "Carta"),
        new("assist:1", "Toallas extra", 0, CareCategory.Assistance, "Limpieza", "Asistencia")
    ];

    private InHouseStay Stay => new(Guid.NewGuid(), "Unidad 04", "Huésped", "AUR-REAL-123",
        new(2026, 12, 1), new(2026, 12, 4), _clock.GetUtcNow().AddDays(2), "");

    private static CareOrderDraft Draft(InHouseStay stay) =>
        new() { StayId = stay.Id, Quantities = new() { ["food:1"] = 2 } };

    private static CareOrderRow Order(InHouseStay stay, IReadOnlyList<CareOrderLine> lines,
        CareState state = CareState.Received, DateTimeOffset? scheduled = null) =>
        new(Guid.NewGuid(), "SRV-0001", stay.Id, DateTimeOffset.Now, CareChannel.Portal,
            CareBilling.Room, lines, "", scheduled, state);

    private static IReadOnlyList<CareOrderLine> Lines(CareOrderDraft draft) => ServiceOrderRules.Lines(Catalog, draft);

    /// <summary>
    /// El precio sale del catálogo del servidor, no del formulario.
    /// </summary>
    /// <remarks>
    /// Si viniera del navegador, cualquiera se pediría un desayuno a cero. Y el
    /// nombre se copia porque el pedido de ayer siguió costando lo que costó
    /// aunque la carta cambie hoy.
    /// </remarks>
    [Fact]
    public void An_order_copies_the_name_and_the_price_from_the_server_catalog()
    {
        var line = Assert.Single(Lines(Draft(Stay)));

        Assert.Equal("food:1", line.CatalogKey);
        Assert.Equal("Desayuno continental", line.Name);
        Assert.Equal(120m, line.UnitPrice);
        Assert.Equal(2, line.Quantity);
        Assert.Equal(240m, line.Total);
        Assert.Equal("Cocina", line.Area);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(21)]
    public void Invalid_quantities_are_rejected(int quantity)
    {
        var draft = Draft(Stay);
        draft.Quantities["food:1"] = quantity;

        Assert.Throws<InvalidOperationException>(() => Lines(draft));
    }

    [Fact]
    public void An_empty_or_oversized_basket_is_rejected()
    {
        var draft = Draft(Stay);
        draft.Quantities = [];
        Assert.Throws<InvalidOperationException>(() => Lines(draft));

        draft.Quantities = Enumerable.Range(0, ServiceOrderRules.MaxItems + 1).ToDictionary(i => $"food:{i}", _ => 1);
        Assert.Throws<InvalidOperationException>(() => Lines(draft));
    }

    [Fact]
    public void A_service_that_is_no_longer_in_the_catalog_is_rejected()
    {
        var draft = Draft(Stay);
        draft.Quantities = new() { ["unknown"] = 1 };

        Assert.Throws<InvalidOperationException>(() => Lines(draft));
    }

    /// <summary>
    /// El pedido tiene que ser de la estancia que lo manda, y traer su id de envío.
    /// </summary>
    /// <remarks>
    /// La estancia la resuelve el servidor desde el PIN o desde la sesión; que
    /// el borrador diga otra es un intento de pedir a nombre de un vecino.
    /// </remarks>
    [Fact]
    public void An_order_must_belong_to_the_stay_that_sends_it()
    {
        var stay = Stay;
        var draft = Draft(stay);
        draft.StayId = Guid.NewGuid();

        Assert.Throws<InvalidOperationException>(() =>
            ServiceOrderRules.RequirePlaceable(stay, draft, Guid.NewGuid(), _clock.GetUtcNow()));

        Assert.Throws<InvalidOperationException>(() =>
            ServiceOrderRules.RequirePlaceable(stay, Draft(stay), Guid.Empty, _clock.GetUtcNow()));
    }

    /// <summary>Pasada la hora, o hecho el check-out, el portal no admite pedidos.</summary>
    [Fact]
    public void Expired_or_closed_stays_cannot_submit_orders()
    {
        var now = _clock.GetUtcNow();

        var overdue = Stay with { CheckoutAt = now };
        Assert.Throws<InvalidOperationException>(() =>
            ServiceOrderRules.RequirePlaceable(overdue, Draft(overdue), Guid.NewGuid(), now));

        var closed = Stay with { CheckedIn = false };
        Assert.Throws<InvalidOperationException>(() =>
            ServiceOrderRules.RequirePlaceable(closed, Draft(closed), Guid.NewGuid(), now));
    }

    /// <summary>
    /// La hora pactada cae después de ahora y antes de la salida.
    /// </summary>
    /// <remarks>
    /// Programar una entrega para cuando el huésped ya no esté es prometer lo
    /// que no se puede cumplir.
    /// </remarks>
    [Fact]
    public void Scheduling_must_be_in_the_future_and_before_the_checkout()
    {
        var stay = Stay;
        var draft = Draft(stay);
        draft.Scheduled = true;

        draft.ScheduledAt = _clock.GetLocalNow().DateTime.AddMinutes(-1);
        Assert.Throws<InvalidOperationException>(() => ServiceOrderRules.Scheduled(draft, stay, _clock.GetUtcNow()));

        draft.ScheduledAt = stay.CheckoutAt.LocalDateTime;
        Assert.Throws<InvalidOperationException>(() => ServiceOrderRules.Scheduled(draft, stay, _clock.GetUtcNow()));

        draft.ScheduledAt = null;
        Assert.Throws<InvalidOperationException>(() => ServiceOrderRules.Scheduled(draft, stay, _clock.GetUtcNow()));

        draft.ScheduledAt = _clock.GetLocalNow().DateTime.AddHours(1);
        Assert.NotNull(ServiceOrderRules.Scheduled(draft, stay, _clock.GetUtcNow()));

        // Sin programar no hay hora, aunque el campo traiga valor.
        draft.Scheduled = false;
        Assert.Null(ServiceOrderRules.Scheduled(draft, stay, _clock.GetUtcNow()));
    }

    [Fact]
    public void Notes_longer_than_the_limit_are_rejected()
    {
        Assert.Throws<InvalidOperationException>(() => ServiceOrderRules.Notes(new string('x', ServiceOrderRules.MaxNotes + 1)));
        Assert.Equal("Sin cebolla", ServiceOrderRules.Notes("Sin cebolla"));
    }

    /// <summary>
    /// Sin importe no hay forma de pago, y el portal no elige pagar en efectivo.
    /// </summary>
    /// <remarks>
    /// Una petición de toallas no se «cobra al entregar». Y lo que el huésped
    /// pide desde su móvil va al folio: cobrar en el pasillo lo decide
    /// recepción, no la pantalla del huésped.
    /// </remarks>
    [Fact]
    public void A_free_request_has_no_billing_and_the_portal_cannot_choose_to_pay_on_delivery()
    {
        Assert.Equal(ServiceOrderBilling.Free, ServiceOrderRules.Billing(0m, CareBilling.Room, ServiceOrderChannel.Portal));
        Assert.Equal(ServiceOrderBilling.Free, ServiceOrderRules.Billing(0m, CareBilling.OnDelivery, ServiceOrderChannel.Phone));

        Assert.Equal(ServiceOrderBilling.Room, ServiceOrderRules.Billing(240m, CareBilling.OnDelivery, ServiceOrderChannel.Portal));

        // Por teléfono recepción sí elige, y la cortesía es suya.
        Assert.Equal(ServiceOrderBilling.OnDelivery, ServiceOrderRules.Billing(240m, CareBilling.OnDelivery, ServiceOrderChannel.Phone));
        Assert.Equal(ServiceOrderBilling.Free, ServiceOrderRules.Billing(240m, CareBilling.Free, ServiceOrderChannel.Phone));
        Assert.Equal(ServiceOrderBilling.Room, ServiceOrderRules.Billing(240m, CareBilling.Room, ServiceOrderChannel.Phone));
    }

    /// <summary>
    /// <b>Lo que la entrega escribe en el folio.</b>
    /// </summary>
    /// <remarks>
    /// Lo que se cobra al entregar también se carga: el cargo entra y el cobro
    /// entra detrás, así que el saldo no se mueve y el folio dice qué se
    /// consumió. Si solo se escribiera el cobro, el folio diría que el huésped
    /// pagó algo que nunca se le cargó.
    /// </remarks>
    [Fact]
    public void A_delivery_charges_the_folio_unless_it_is_a_courtesy()
    {
        Assert.Equal(240m, ServiceOrderRules.FolioCharge(ServiceOrderBilling.Room, 240m));
        Assert.Equal(240m, ServiceOrderRules.FolioCharge(ServiceOrderBilling.OnDelivery, 240m));
        Assert.Equal(0m, ServiceOrderRules.FolioCharge(ServiceOrderBilling.Free, 240m));
        Assert.Equal(0m, ServiceOrderRules.FolioCharge(ServiceOrderBilling.Room, 0m));
    }

    /// <summary>
    /// El botón habla del estado que la pantalla tenía; si ya cambió, no vale.
    /// </summary>
    [Fact]
    public void Advancing_requires_the_state_the_screen_showed()
    {
        var stay = Stay;
        var lines = Lines(Draft(stay));
        var received = Order(stay, lines);

        Assert.Throws<InvalidOperationException>(() =>
            ServiceOrderRules.Advance(received, stay, CareState.InProgress, false, _clock.GetUtcNow()));

        var (next, delivering) = ServiceOrderRules.Advance(received, stay, CareState.Received, false, _clock.GetUtcNow());
        Assert.Equal(ServiceOrderState.InProgress, next);
        Assert.False(delivering);

        // Lo terminal no se mueve: entregado y cancelado se quedan.
        foreach (var closed in new[] { CareState.Delivered, CareState.Cancelled })
        {
            var done = Order(stay, lines, closed);
            Assert.Throws<InvalidOperationException>(() =>
                ServiceOrderRules.Advance(done, stay, closed, true, _clock.GetUtcNow()));
        }
    }

    /// <summary>Una entrega con importe se confirma antes, porque carga el folio.</summary>
    [Fact]
    public void A_delivery_with_money_is_confirmed_first()
    {
        var stay = Stay;
        var order = Order(stay, Lines(Draft(stay)), CareState.InProgress);

        Assert.Throws<InvalidOperationException>(() =>
            ServiceOrderRules.Advance(order, stay, CareState.InProgress, false, _clock.GetUtcNow()));

        var (next, delivering) = ServiceOrderRules.Advance(order, stay, CareState.InProgress, true, _clock.GetUtcNow());
        Assert.Equal(ServiceOrderState.Delivered, next);
        Assert.True(delivering);
    }

    /// <summary>Lo gratis se entrega sin confirmar: no hay cargo que aprobar.</summary>
    [Fact]
    public void A_free_delivery_needs_no_confirmation()
    {
        var stay = Stay;
        var draft = Draft(stay);
        draft.Quantities = new() { ["assist:1"] = 2 };

        var order = Order(stay, Lines(draft), CareState.InProgress) with { Billing = CareBilling.Free };

        var (next, delivering) = ServiceOrderRules.Advance(order, stay, CareState.InProgress, false, _clock.GetUtcNow());
        Assert.Equal(ServiceOrderState.Delivered, next);
        Assert.True(delivering);
        Assert.Equal(0m, ServiceOrderRules.FolioCharge(ServiceOrderBilling.Free, order.Total));
    }

    /// <summary>Un pedido programado no se entrega antes de su hora.</summary>
    /// <remarks>Entregar un desayuno de las 9:00 a las 7:30 es no haberlo entregado.</remarks>
    [Fact]
    public void A_scheduled_order_is_not_delivered_before_its_hour()
    {
        var stay = Stay;
        var later = _clock.GetUtcNow().AddHours(1);
        var order = Order(stay, Lines(Draft(stay)), CareState.InProgress, later);

        Assert.Throws<InvalidOperationException>(() =>
            ServiceOrderRules.Advance(order, stay, CareState.InProgress, true, _clock.GetUtcNow()));

        _clock.Advance(TimeSpan.FromHours(1));
        var (next, _) = ServiceOrderRules.Advance(order, stay, CareState.InProgress, true, _clock.GetUtcNow());
        Assert.Equal(ServiceOrderState.Delivered, next);
    }

    /// <summary>
    /// Pasada la hora de salida no se piden servicios, pero el que quedó a
    /// medias sí se cierra.
    /// </summary>
    /// <remarks>
    /// Es el desayuno pedido a las 11:50 con salida a las 12:00: la
    /// conversación se va de la bandeja, el pedido no. Si también se fuera, la
    /// cocina lo estaría preparando sin que nadie pueda marcarlo entregado.
    /// </remarks>
    [Fact]
    public void A_departed_stay_takes_no_new_orders_but_its_pending_one_still_closes()
    {
        var stay = Stay;
        var order = Order(stay, Lines(Draft(stay)), CareState.InProgress);

        _clock.Advance(TimeSpan.FromDays(3));
        var now = _clock.GetUtcNow();

        Assert.False(stay.HasAccess(now));
        Assert.True(stay.IsOverdue(now));

        Assert.Throws<InvalidOperationException>(() =>
            ServiceOrderRules.RequirePlaceable(stay, Draft(stay), Guid.NewGuid(), now));

        var (next, delivering) = ServiceOrderRules.Advance(order, stay, CareState.InProgress, true, now);
        Assert.Equal(ServiceOrderState.Delivered, next);
        Assert.True(delivering);
    }

    /// <summary>Hecho el check-out ya no se entrega nada: solo se puede cancelar.</summary>
    [Fact]
    public void A_checked_out_stay_cannot_advance_an_order()
    {
        var stay = Stay;
        var order = Order(stay, Lines(Draft(stay)));
        var closed = stay with { CheckedIn = false };

        Assert.Throws<InvalidOperationException>(() =>
            ServiceOrderRules.Advance(order, closed, CareState.Received, false, _clock.GetUtcNow()));
    }

    /// <summary>Un pedido no se mueve con la estancia de otro.</summary>
    [Fact]
    public void An_order_is_not_moved_with_someone_elses_stay()
    {
        var stay = Stay;
        var order = Order(stay, Lines(Draft(stay)));

        Assert.Throws<InvalidOperationException>(() =>
            ServiceOrderRules.Advance(order, Stay, CareState.Received, false, _clock.GetUtcNow()));
    }

    [Fact]
    public void Cancellation_requires_a_reason()
    {
        Assert.Throws<InvalidOperationException>(() => ServiceOrderRules.Reason(" "));
        Assert.Throws<InvalidOperationException>(() => ServiceOrderRules.Reason(""));
        Assert.Equal("Ya no es necesario", ServiceOrderRules.Reason("Ya no es necesario"));
    }

    /// <summary>
    /// El folio siguiente cuenta desde el mayor, no desde cuántos hay.
    /// </summary>
    /// <remarks>
    /// Un pedido borrado a mano no debe hacer que el siguiente repita folio: en
    /// la base hay un índice único, y repetirlo sería un error en pantalla.
    /// </remarks>
    [Fact]
    public void The_next_code_counts_from_the_highest_one()
    {
        Assert.Equal("SRV-0001", ServiceOrderRules.NextCode([]));
        Assert.Equal("SRV-0008", ServiceOrderRules.NextCode(["SRV-0001", "SRV-0007", "SRV-0003"]));

        // Un folio que no se puede leer no arrastra la cuenta al vacío.
        Assert.Equal("SRV-0005", ServiceOrderRules.NextCode(["SRV-0004", "SRV-raro"]));
    }
}
