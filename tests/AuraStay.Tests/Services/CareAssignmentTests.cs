using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using AuraStay.Web.Features.Services.GuestCare.Models;
using AuraStay.Web.Features.Services.GuestCare.Services;
using Xunit;

namespace AuraStay.Tests.Services;

/// <summary>
/// A quién se avisa de un pedido, y con qué.
/// </summary>
public sealed class CareAssignmentTests
{
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Luis = Guid.NewGuid();

    private static CareOrderRow Order(params CareOrderLine[] lines) =>
        new(Guid.NewGuid(), "SRV-0012", Guid.NewGuid(), DateTimeOffset.Now, CareChannel.Phone, CareBilling.Room, lines, "Tocar antes de entrar");

    private static CareOrderLine Line(string name, string area, Guid? person) => new("x", name, 100m, 2, ServiceTags.Spa.Label, area, person);

    /// <summary>Cada quien recibe un solo aviso con lo suyo.</summary>
    [Fact]
    public void Each_person_hears_only_their_part()
    {
        var order = Order(Line("Masaje", "Spa", Ana), Line("Facial", "Spa", Ana), Line("Toallas", "Limpieza", Luis), Line("Taxi", "Recepción", null));

        var alerts = CareAssignment.AlertsFor(order, "Cabaña Marea", assignedBy: null);

        Assert.Equal(2, alerts.Count);
        var ana = Assert.Single(alerts, a => a.TargetUserId == Ana);
        Assert.Equal("2× Masaje · 2× Facial. Indicaciones: Tocar antes de entrar", ana.Message);
        Assert.Equal((GuestCareAlerts.AssignedEvent, "SRV-0012", (Guid?)order.StayId, true), (ana.EventKey, ana.Code, ana.RelatedId, ana.Repeats));
    }

    /// <summary>Quien se asigna a sí mismo ya lo sabe.</summary>
    [Fact]
    public void Nobody_is_told_what_they_took_themselves() =>
        Assert.Empty(CareAssignment.AlertsFor(Order(Line("Masaje", "Spa", Ana)), "Cabaña Marea", assignedBy: Ana));

    /// <summary>El responsable se entera aunque su perfil no abra Atención al huésped; entonces el aviso no lo lleva a una pantalla cerrada.</summary>
    [Fact]
    public void The_responsible_hears_even_without_the_screen()
    {
        var kitchen = AlertScope.EventsFor(new UserGrants(false, new Dictionary<string, (bool View, bool Edit, bool Critical)> { [ModuleAccess.Kitchen] = (true, true, false) }));

        Assert.Contains(GuestCareAlerts.AssignedEvent, kitchen!);
        Assert.False(AlertScope.CanOpen(GuestCareAlerts.AssignedEvent, kitchen));
        Assert.True(AlertScope.CanOpen(GuestCareAlerts.AssignedEvent, null));
    }
}
