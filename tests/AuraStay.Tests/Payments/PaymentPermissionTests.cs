using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using Xunit;

namespace AuraStay.Tests.Payments;

/// <summary>
/// Quién puede mover dinero en Pagos: ver no basta para cobrar, y un reembolso lo pide quien cobra pero lo autoriza otra persona con el permiso crítico y su PIN.
/// </summary>
public class PaymentPermissionTests
{
    private static UserGrants Payments(bool view, bool edit, bool critical) =>
        new(false, new Dictionary<string, (bool, bool, bool)> { [ModuleAccess.Payments] = (view, edit, critical) });

    /// <summary>
    /// El hueco que había: con solo ver, la pantalla dejaba cobrar y reembolsar.
    /// </summary>
    [Fact]
    public void Viewing_alone_neither_charges_nor_refunds()
    {
        var grants = Payments(view: true, edit: false, critical: false);

        Assert.Equal(PaymentService.NoRegisterMessage, PaymentService.Denied(grants, refund: false));
        Assert.Equal(PaymentService.NoRefundMessage, PaymentService.Denied(grants, refund: true));
    }

    /// <summary>
    /// Recepción cobra y pide reembolsos; la autorización la pone otra persona (ver <see cref="TwoPinApproval"/>).
    /// </summary>
    [Fact]
    public void Editing_charges_and_requests_refunds()
    {
        var grants = Payments(view: true, edit: true, critical: false);

        Assert.Null(PaymentService.Denied(grants, refund: false));
        Assert.Null(PaymentService.Denied(grants, refund: true));
    }

    [Fact]
    public void Critical_charges_and_requests_refunds()
    {
        var grants = Payments(view: true, edit: true, critical: true);

        Assert.Null(PaymentService.Denied(grants, refund: false));
        Assert.Null(PaymentService.Denied(grants, refund: true));
    }

    [Fact]
    public void No_payments_grant_does_nothing()
    {
        Assert.NotNull(PaymentService.Denied(UserGrants.None, refund: false));
        Assert.NotNull(PaymentService.Denied(UserGrants.None, refund: true));
    }

    /// <summary>
    /// El perfil de sistema, Administrador, puede todo.
    /// </summary>
    [Fact]
    public void Full_access_does_everything()
    {
        Assert.Null(PaymentService.Denied(UserGrants.Everything, refund: false));
        Assert.Null(PaymentService.Denied(UserGrants.Everything, refund: true));
    }

    private static readonly Guid Requester = Guid.NewGuid();
    private static readonly Guid Approver = Guid.NewGuid();

    [Fact]
    public void A_refund_without_an_approver_is_refused()
    {
        Assert.Equal(TwoPinApproval.NoApproverMessage, TwoPinApproval.Denied(Requester, null, null));
        Assert.Equal(TwoPinApproval.NoApproverMessage, TwoPinApproval.Denied(Requester, Guid.Empty, UserGrants.Everything));
    }

    /// <summary>
    /// Ni el administrador se autoriza a sí mismo: dos personas, siempre.
    /// </summary>
    [Fact]
    public void Nobody_approves_their_own_refund()
    {
        Assert.Equal(TwoPinApproval.SelfApprovalMessage, TwoPinApproval.Denied(Requester, Requester, UserGrants.Everything));
    }

    [Fact]
    public void The_approver_needs_the_critical_payments_grant()
    {
        Assert.Equal(TwoPinApproval.ApproverCannotMessage,
            TwoPinApproval.Denied(Requester, Approver, Payments(view: true, edit: true, critical: false)));
        Assert.Equal(TwoPinApproval.ApproverCannotMessage, TwoPinApproval.Denied(Requester, Approver, null));
        Assert.Null(TwoPinApproval.Denied(Requester, Approver, Payments(view: true, edit: true, critical: true)));
        Assert.Null(TwoPinApproval.Denied(Requester, Approver, UserGrants.Everything));
    }

    /// <summary>
    /// Primero el PIN de quien está frente a la pantalla, luego el de quien autoriza.
    /// </summary>
    [Theory]
    [InlineData(false, false, false, TwoPinApproval.NoOwnPinMessage)]
    [InlineData(true, false, true, TwoPinApproval.WrongOwnPinMessage)]
    [InlineData(true, false, false, TwoPinApproval.WrongOwnPinMessage)]
    [InlineData(true, true, false, TwoPinApproval.WrongApproverPinMessage)]
    [InlineData(true, true, true, null)]
    public void Both_pins_must_match(bool requesterHasPin, bool requesterOk, bool approverOk, string? expected)
    {
        Assert.Equal(expected, TwoPinApproval.PinFailure(requesterHasPin, requesterOk, approverOk));
    }

    /// <summary>
    /// Al quinto fallo seguido se bloquea; antes, el aviso dice cuántos intentos quedan.
    /// </summary>
    [Fact]
    public void The_fifth_failure_locks_and_the_earlier_ones_count_down()
    {
        Assert.False(TwoPinApproval.Locks(4));
        Assert.True(TwoPinApproval.Locks(5));

        Assert.EndsWith("Quedan 4 intentos antes de bloquearlo.", TwoPinApproval.AfterFailure(TwoPinApproval.WrongOwnPinMessage, 1, own: true));
        Assert.EndsWith("Queda un intento antes de bloquearlo.", TwoPinApproval.AfterFailure(TwoPinApproval.WrongOwnPinMessage, 4, own: true));
        Assert.Equal(TwoPinApproval.OwnLockedMessage, TwoPinApproval.AfterFailure(TwoPinApproval.WrongOwnPinMessage, 5, own: true));
        Assert.Equal(TwoPinApproval.ApproverLockedMessage, TwoPinApproval.AfterFailure(TwoPinApproval.WrongApproverPinMessage, 5, own: false));
    }

    /// <summary>
    /// Hoy pasa sin más; otro día pasa con el crítico de Pagos o pide autorización; el futuro no pasa nunca.
    /// </summary>
    [Theory]
    [InlineData(0, false, PaymentDating.Today)]
    [InlineData(0, true, PaymentDating.Today)]
    [InlineData(-3, true, PaymentDating.PastAllowed)]
    [InlineData(-3, false, PaymentDating.PastNeedsApproval)]
    [InlineData(1, true, PaymentDating.Future)]
    [InlineData(1, false, PaymentDating.Future)]
    public void A_payment_dated_another_day_needs_the_critical_permission_or_an_approval(int offset, bool critical, PaymentDating expected)
    {
        var today = new DateOnly(2026, 12, 15);

        Assert.Equal(expected, PaymentService.Dating(today.AddDays(offset), today, critical));
    }

    /// <summary>
    /// El tope se puede alcanzar sin autorización; pasarlo, no.
    /// </summary>
    [Theory]
    [InlineData(500, 500, false)]
    [InlineData(500.01, 500, true)]
    [InlineData(1, 0, true)]
    public void An_outflow_beyond_the_hotel_limit_needs_approval(double amount, double limit, bool expected)
    {
        Assert.Equal(expected, CashCutRules.NeedsApproval((decimal)amount, (decimal)limit));
    }
}
