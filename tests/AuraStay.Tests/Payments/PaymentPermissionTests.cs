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
    /// Recepción cobra y pide reembolsos; la autorización la pone otra persona (ver <see cref="RefundApproval"/>).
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
        Assert.Equal(RefundApproval.NoApproverMessage, RefundApproval.Denied(Requester, null, null));
        Assert.Equal(RefundApproval.NoApproverMessage, RefundApproval.Denied(Requester, Guid.Empty, UserGrants.Everything));
    }

    /// <summary>
    /// Ni el administrador se autoriza a sí mismo: dos personas, siempre.
    /// </summary>
    [Fact]
    public void Nobody_approves_their_own_refund()
    {
        Assert.Equal(RefundApproval.SelfApprovalMessage, RefundApproval.Denied(Requester, Requester, UserGrants.Everything));
    }

    [Fact]
    public void The_approver_needs_the_critical_payments_grant()
    {
        Assert.Equal(RefundApproval.ApproverCannotMessage,
            RefundApproval.Denied(Requester, Approver, Payments(view: true, edit: true, critical: false)));
        Assert.Equal(RefundApproval.ApproverCannotMessage, RefundApproval.Denied(Requester, Approver, null));
        Assert.Null(RefundApproval.Denied(Requester, Approver, Payments(view: true, edit: true, critical: true)));
        Assert.Null(RefundApproval.Denied(Requester, Approver, UserGrants.Everything));
    }

    /// <summary>
    /// Primero el PIN de quien está frente a la pantalla, luego el de quien autoriza.
    /// </summary>
    [Theory]
    [InlineData(false, false, false, RefundApproval.NoOwnPinMessage)]
    [InlineData(true, false, true, RefundApproval.WrongOwnPinMessage)]
    [InlineData(true, false, false, RefundApproval.WrongOwnPinMessage)]
    [InlineData(true, true, false, RefundApproval.WrongApproverPinMessage)]
    [InlineData(true, true, true, null)]
    public void Both_pins_must_match(bool requesterHasPin, bool requesterOk, bool approverOk, string? expected)
    {
        Assert.Equal(expected, RefundApproval.PinFailure(requesterHasPin, requesterOk, approverOk));
    }
}
