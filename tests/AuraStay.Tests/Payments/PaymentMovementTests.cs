using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Payments.Models;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using Xunit;

namespace AuraStay.Tests.Payments;

/// <summary>
/// Los derivados de un movimiento de dinero.
/// </summary>
/// <remarks>
/// De estas cuentas cuelgan el signo del importe en la tabla, el botón de
/// reembolsar, la columna que distingue un webhook de un cobro en mostrador y
/// el reparto pasarela/recepción de la tira de KPIs.
/// </remarks>
public class PaymentMovementTests
{
    internal static PaymentMovement Make(
        decimal amount = 2400m,
        PaymentProvider provider = PaymentProvider.Cash,
        PaymentType concept = PaymentType.Balance,
        PaymentStatus status = PaymentStatus.Succeeded,
        string? recordedBy = "Ana Recepción",
        string? reference = "TRF-8841",
        string? eventId = null,
        string code = "AUR-2026-0087",
        string guest = "Lucía Medina",
        string unit = "Cabaña Marea",
        DateTime? paidAtLocal = null) => new()
        {
            Id = Guid.NewGuid(),
            BookingId = Guid.NewGuid(),
            BookingCode = code,
            GuestName = guest,
            UnitName = unit,
            Provider = provider,
            Concept = concept,
            Status = status,
            Amount = amount,
            Reference = reference,
            ProviderEventId = eventId,
            RecordedByName = recordedBy,
            PaidAtUtc = (paidAtLocal ?? new DateTime(2026, 11, 20, 12, 0, 0)).ToUniversalTime(),
            PaidAtLocal = paidAtLocal ?? new DateTime(2026, 11, 20, 12, 0, 0)
        };

    // ───────────────────── Signo del importe ─────────────────────

    /// <summary>
    /// El importe se guarda positivo; el signo lo pone el concepto.
    /// </summary>
    /// <remarks>
    /// Guardar el negativo en la columna daría dos fuentes para lo mismo —el
    /// signo y <c>PaymentType</c>— que podrían discrepar, y una fila con
    /// concepto «Anticipo» e importe negativo no significaría nada.
    /// </remarks>
    [Fact]
    public void A_refund_keeps_a_positive_amount_and_the_sign_outside()
    {
        var refund = Make(amount: 500m, concept: PaymentType.Refund);

        Assert.True(refund.Amount > 0m);
        Assert.Equal(-500m, refund.SignedAmount);
        Assert.StartsWith("-", refund.AmountLabel);
        Assert.True(refund.IsRefund);
    }

    [Theory]
    [InlineData(PaymentType.Deposit)]
    [InlineData(PaymentType.Balance)]
    [InlineData(PaymentType.Full)]
    public void A_payment_adds_up_positive(PaymentType concept)
    {
        var charge = Make(amount: 500m, concept: concept);

        Assert.Equal(500m, charge.SignedAmount);
        Assert.DoesNotContain("-", charge.AmountLabel);
        Assert.False(charge.IsRefund);
    }

    // ───────────────────── Dinero de verdad ─────────────────────

    /// <summary>
    /// Solo lo exitoso cuenta como dinero.
    /// </summary>
    /// <remarks>
    /// Un fallido no llegó y un pendiente aún no: sumarlos cuadraría la
    /// pantalla con una caja que no tiene ese efectivo dentro.
    /// </remarks>
    [Theory]
    [InlineData(PaymentStatus.Succeeded, true)]
    [InlineData(PaymentStatus.Pending, false)]
    [InlineData(PaymentStatus.Failed, false)]
    [InlineData(PaymentStatus.Refunded, false)]
    public void Only_a_succeeded_payment_is_money_moved(PaymentStatus status, bool expected)
    {
        Assert.Equal(expected, Make(status: status).IsSettled);
    }

    // ───────────────────── Quién puede devolverse ─────────────────────

    /// <summary>
    /// Se reembolsa un cobro exitoso que no sea ya un reembolso.
    /// </summary>
    /// <remarks>
    /// <c>Refunded</c> queda fuera porque ya se devolvió entero. Los parciales
    /// siguen en <c>Succeeded</c> a propósito: todavía les queda saldo, y
    /// cuánto exactamente lo sabe el servicio, que es quien ve las filas
    /// enlazadas por <c>RefundsPaymentId</c>.
    /// </remarks>
    [Theory]
    [InlineData(PaymentStatus.Succeeded, PaymentType.Balance, true)]
    [InlineData(PaymentStatus.Succeeded, PaymentType.Deposit, true)]
    [InlineData(PaymentStatus.Succeeded, PaymentType.Full, true)]
    [InlineData(PaymentStatus.Succeeded, PaymentType.Refund, false)]
    [InlineData(PaymentStatus.Refunded, PaymentType.Balance, false)]
    [InlineData(PaymentStatus.Pending, PaymentType.Balance, false)]
    [InlineData(PaymentStatus.Failed, PaymentType.Balance, false)]
    public void Only_a_succeeded_payment_can_be_refunded(
        PaymentStatus status, PaymentType concept, bool expected)
    {
        Assert.Equal(expected, Make(status: status, concept: concept).CanRefund);
    }

    // ───────────────────── Automático o de mostrador ─────────────────────

    /// <summary>
    /// Sin persona detrás, fue un webhook.
    /// </summary>
    /// <remarks>
    /// Es el significado que <c>Payment.RecordedByUserId</c> declara en su
    /// propia documentación: <c>null</c> quiere decir «no fue una persona».
    /// La columna de la tabla lo traduce a «Automático».
    /// </remarks>
    [Fact]
    public void With_no_name_the_movement_is_automatic()
    {
        var webhook = Make(recordedBy: null);
        var desk = Make(recordedBy: "Ana Recepción");

        Assert.True(webhook.IsAutomatic);
        Assert.Equal("Automático (webhook)", webhook.RecordedByLabel);

        Assert.False(desk.IsAutomatic);
        Assert.Equal("Ana Recepción", desk.RecordedByLabel);
    }

    // ───────────────────── Referencia ─────────────────────

    /// <summary>
    /// Sin referencia se dice, no se deja el hueco.
    /// </summary>
    /// <remarks>
    /// Una celda vacía en la columna que sirve para cuadrar con el extracto
    /// se lee como un fallo de carga. Un cobro en efectivo legítimamente no
    /// tiene folio.
    /// </remarks>
    [Theory]
    [InlineData("pi_3Qx8", "pi_3Qx8")]
    [InlineData(null, "Sin referencia")]
    [InlineData("", "Sin referencia")]
    [InlineData("   ", "Sin referencia")]
    public void An_empty_reference_is_named(string? reference, string expected)
    {
        Assert.Equal(expected, Make(reference: reference).ReferenceLabel);
    }

    // ───────────────────── Pasarela vs. recepción ─────────────────────

    /// <summary>
    /// La partición la decide el proveedor, no quién la tecleó.
    /// </summary>
    /// <remarks>
    /// <b>Esta prueba existe por los reembolsos.</b> Un reembolso de Stripe lo
    /// dispara una persona desde la pantalla, así que tiene nombre en
    /// <c>RecordedByName</c>; si la mezcla se midiera por ahí, ese dinero
    /// restaría del lado de recepción, donde nunca estuvo, y los dos cortes
    /// quedarían descuadrados a la vez.
    /// </remarks>
    [Theory]
    [InlineData(PaymentProvider.Stripe, true)]
    [InlineData(PaymentProvider.MercadoPago, true)]
    [InlineData(PaymentProvider.Transfer, false)]
    [InlineData(PaymentProvider.Cash, false)]
    [InlineData(PaymentProvider.PosTerminal, false)]
    public void The_side_of_the_cut_is_decided_by_the_provider(
        PaymentProvider provider, bool expected)
    {
        Assert.Equal(expected, provider.IsGateway());

        // Y no cambia aunque el movimiento lleve nombre de persona.
        var withName = Make(provider: provider, recordedBy: "Ana Recepción");
        Assert.Equal(expected, withName.Provider.IsGateway());
    }

    // ───────────────────── Catálogos de recepción ─────────────────────

    /// <summary>
    /// Recepción no cobra por pasarela.
    /// </summary>
    /// <remarks>
    /// Un cobro de Stripe tecleado a mano entraría sin
    /// <c>ProviderEventId</c>, y el índice único filtrado por
    /// <c>IS NOT NULL</c> no impediría que el webhook lo insertara otra vez al
    /// llegar su evento: la reserva quedaría cobrada dos veces.
    /// </remarks>
    [Fact]
    public void Manual_entry_offers_only_the_three_desk_channels()
    {
        Assert.Equal(3, PaymentText.DeskProviders.Length);
        Assert.DoesNotContain(PaymentProvider.Stripe, PaymentText.DeskProviders);
        Assert.DoesNotContain(PaymentProvider.MercadoPago, PaymentText.DeskProviders);

        Assert.All(PaymentText.DeskProviders, p => Assert.False(p.IsGateway()));
    }

    /// <summary>«Reembolso» no se teclea como cobro: tiene su propio flujo.</summary>
    [Fact]
    public void Manual_entry_does_not_offer_the_refund_concept()
    {
        Assert.Equal(3, PaymentText.DeskConcepts.Length);
        Assert.DoesNotContain(PaymentType.Refund, PaymentText.DeskConcepts);
    }

    // ───────────────────── Etiquetas ─────────────────────

    [Fact]
    public void All_five_methods_differ_in_label_icon_and_colour()
    {
        var providers = Enum.GetValues<PaymentProvider>();

        Assert.Equal(5, providers.Length);
        Assert.Equal(5, providers.Select(PaymentText.Label).Distinct().Count());
        Assert.Equal(5, providers.Select(PaymentText.Icon).Distinct().Count());
        Assert.Equal(5, providers.Select(PaymentText.BadgeClass).Distinct().Count());
    }

    [Fact]
    public void All_four_statuses_differ_in_label_icon_and_colour()
    {
        var statuses = Enum.GetValues<PaymentStatus>();

        Assert.Equal(4, statuses.Length);
        Assert.Equal(4, statuses.Select(PaymentText.Label).Distinct().Count());
        Assert.Equal(4, statuses.Select(PaymentText.Icon).Distinct().Count());
        Assert.Equal(4, statuses.Select(PaymentText.BadgeClass).Distinct().Count());
    }

    [Fact]
    public void All_four_concepts_have_their_own_name()
    {
        var concepts = Enum.GetValues<PaymentType>();

        Assert.Equal(4, concepts.Length);
        Assert.Equal(4, concepts.Select(PaymentText.Label).Distinct().Count());
        Assert.Equal("Reembolso", PaymentType.Refund.Label());
    }

    // ───────────────────── Búsqueda ─────────────────────

    /// <summary>
    /// El buscador mira las cinco cosas con las que alguien llega.
    /// </summary>
    /// <remarks>
    /// Quien reclama un cobro trae el código de reserva o su nombre; quien
    /// cuadra con el banco trae la referencia; quien depura un webhook trae el
    /// id del evento. Son entradas distintas a la misma fila.
    /// </remarks>
    [Fact]
    public void Search_reaches_booking_guest_unit_reference_and_event()
    {
        var blob = Make(
            code: "AUR-2026-0087",
            guest: "Lucía Medina",
            unit: "Cabaña Marea",
            reference: "pi_3Qx8abc",
            eventId: "evt_9912").SearchBlob;

        Assert.Contains("AUR-2026-0087", blob);
        Assert.Contains("Lucía Medina", blob);
        Assert.Contains("Cabaña Marea", blob);
        Assert.Contains("pi_3Qx8abc", blob);
        Assert.Contains("evt_9912", blob);
    }

    // ───────────────────── Reserva con saldo ─────────────────────

    /// <summary>
    /// El saldo nunca sale negativo.
    /// </summary>
    /// <remarks>
    /// Si se cobró de más, eso es una incidencia que se arregla con un
    /// reembolso, no un «saldo de -300» que el selector del alta ofrecería
    /// como si quedara algo por cobrar.
    /// </remarks>
    [Theory]
    [InlineData(10000, 3000, 7000)]
    [InlineData(10000, 10000, 0)]
    [InlineData(10000, 12000, 0)]
    public void A_booking_balance_is_never_negative(
        decimal total, decimal paid, decimal expected)
    {
        var booking = new PayableBooking
        {
            Id = Guid.NewGuid(),
            Code = "AUR-2026-0087",
            GuestName = "Lucía Medina",
            UnitName = "Cabaña Marea",
            Total = total,
            Paid = paid
        };

        Assert.Equal(expected, booking.Balance);
    }

    // ───────────────────── Fecha del cobro ─────────────────────

    /// <summary>
    /// Un día pasado se guarda al mediodía local.
    /// </summary>
    /// <remarks>
    /// <b>El mediodía no es decorativo.</b> El formulario solo pide la fecha,
    /// así que alguna hora hay que inventar; la medianoche se desplazaría al
    /// día anterior o al siguiente al pasar a UTC en cualquier huso del
    /// continente, y el cobro aparecería en el corte del día equivocado.
    /// </remarks>
    [Fact]
    public void A_payment_dated_in_the_past_is_stored_at_local_noon()
    {
        var day = DateOnly.FromDateTime(DateTime.Now).AddDays(-3);

        var utc = PaymentService.LocalDayToUtc(day);

        Assert.Equal(DateTimeKind.Utc, utc.Kind);

        // Al volver a local tiene que caer en el mismo día que se eligió.
        Assert.Equal(day, DateOnly.FromDateTime(utc.ToLocalTime()));
        Assert.Equal(12, utc.ToLocalTime().Hour);
    }

    /// <summary>
    /// Si la fecha es hoy se guarda la hora real.
    /// </summary>
    /// <remarks>
    /// El cobro acaba de ocurrir, y esa hora es la que ordena el corte del
    /// día: clavarla al mediodía pondría los cobros de la tarde por delante
    /// de los de la mañana.
    /// </remarks>
    [Fact]
    public void A_payment_dated_today_stores_the_time_it_was_recorded()
    {
        var before = DateTime.UtcNow.AddSeconds(-5);
        var utc = PaymentService.LocalDayToUtc(DateOnly.FromDateTime(DateTime.Now));
        var after = DateTime.UtcNow.AddSeconds(5);

        Assert.InRange(utc, before, after);
    }
}
