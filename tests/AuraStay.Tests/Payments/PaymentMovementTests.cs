using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Payments.Models;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using Xunit;

namespace AuraStay.Tests.Payments;

/// <summary>
/// Los derivados de un movimiento de dinero.
/// </summary>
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

    /// <summary>
    /// El importe se guarda positivo; el signo lo pone el concepto.
    /// </summary>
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

    /// <summary>
    /// Solo lo exitoso cuenta como dinero.
    /// </summary>
    [Theory]
    [InlineData(PaymentStatus.Succeeded, true)]
    [InlineData(PaymentStatus.Pending, false)]
    [InlineData(PaymentStatus.Failed, false)]
    [InlineData(PaymentStatus.Refunded, false)]
    public void Only_a_succeeded_payment_is_money_moved(PaymentStatus status, bool expected)
    {
        Assert.Equal(expected, Make(status: status).IsSettled);
    }

    /// <summary>
    /// Se reembolsa un cobro exitoso que no sea ya un reembolso.
    /// </summary>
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

    /// <summary>
    /// Sin persona detrás, fue un webhook.
    /// </summary>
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

    /// <summary>
    /// Sin referencia se dice, no se deja el hueco.
    /// </summary>
    [Theory]
    [InlineData("pi_3Qx8", "pi_3Qx8")]
    [InlineData(null, "Sin referencia")]
    [InlineData("", "Sin referencia")]
    [InlineData("   ", "Sin referencia")]
    public void An_empty_reference_is_named(string? reference, string expected)
    {
        Assert.Equal(expected, Make(reference: reference).ReferenceLabel);
    }

    /// <summary>
    /// La partición la decide el proveedor, no quién la tecleó.
    /// </summary>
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

        var withName = Make(provider: provider, recordedBy: "Ana Recepción");
        Assert.Equal(expected, withName.Provider.IsGateway());
    }

    /// <summary>
    /// Recepción no cobra por pasarela.
    /// </summary>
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
    public void All_five_concepts_have_their_own_name()
    {
        var concepts = Enum.GetValues<PaymentType>();

        Assert.Equal(5, concepts.Length);
        Assert.Equal(5, concepts.Select(PaymentText.Label).Distinct().Count());
        Assert.Equal("Reembolso", PaymentType.Refund.Label());
        Assert.Equal("Propina", PaymentType.Tip.Label());
        Assert.DoesNotContain(PaymentType.Tip, PaymentText.DeskConcepts);
    }

    /// <summary>
    /// El buscador mira las cinco cosas con las que alguien llega.
    /// </summary>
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

    /// <summary>
    /// El saldo nunca sale negativo.
    /// </summary>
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

    /// <summary>
    /// Un día pasado se guarda al mediodía local.
    /// </summary>
    [Fact]
    public void A_payment_dated_in_the_past_is_stored_at_local_noon()
    {
        var day = DateOnly.FromDateTime(DateTime.Now).AddDays(-3);

        var utc = PaymentService.LocalDayToUtc(day);

        Assert.Equal(DateTimeKind.Utc, utc.Kind);

        Assert.Equal(day, DateOnly.FromDateTime(utc.ToLocalTime()));
        Assert.Equal(12, utc.ToLocalTime().Hour);
    }

    /// <summary>
    /// Si la fecha es hoy se guarda la hora real.
    /// </summary>
    [Fact]
    public void A_payment_dated_today_stores_the_time_it_was_recorded()
    {
        var before = DateTime.UtcNow.AddSeconds(-5);
        var utc = PaymentService.LocalDayToUtc(DateOnly.FromDateTime(DateTime.Now));
        var after = DateTime.UtcNow.AddSeconds(5);

        Assert.InRange(utc, before, after);
    }
}
