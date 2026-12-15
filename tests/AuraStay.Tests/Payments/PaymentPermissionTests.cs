using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using Xunit;

namespace AuraStay.Tests.Payments;

/// <summary>
/// Quién puede mover dinero en Pagos: ver no basta para cobrar, y cobrar no basta para reembolsar.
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
    /// Recepción cobra, pero devolver dinero es de quien tiene el permiso crítico.
    /// </summary>
    [Fact]
    public void Editing_charges_but_does_not_refund()
    {
        var grants = Payments(view: true, edit: true, critical: false);

        Assert.Null(PaymentService.Denied(grants, refund: false));
        Assert.Equal(PaymentService.NoRefundMessage, PaymentService.Denied(grants, refund: true));
    }

    [Fact]
    public void Critical_refunds()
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
}
