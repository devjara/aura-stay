using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Supplies.Services;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Restaurant.TableService.Services;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using AuraStay.Web.Features.Services.GuestCare.Models;
using AuraStay.Web.Features.Services.GuestCare.Services;
using Xunit;

namespace AuraStay.Tests.Notifications;

/// <summary>
/// Qué avisos ve cada perfil en la campana y qué dicen los de Housekeeping e Insumos.
/// </summary>
public sealed class AlertScopeTests
{
    private static UserGrants GrantsOf(string profile) =>
        new(false, RoleTemplates.All.Single(t => t.Name == profile).ToRole(Guid.NewGuid(), DateTime.UtcNow)
            .Grants.ToDictionary(g => g.Module, g => (g.CanView, g.CanEdit, g.CanCritical)));

    /// <summary>
    /// Housekeeping oye sus pedidos, los insumos y los hallazgos, y nada del chat ni de los pagos. De Atención al huésped, solo lo que se le asigna a la persona.
    /// </summary>
    [Fact]
    public void Housekeeping_only_hears_its_own_screens()
    {
        var events = AlertScope.EventsFor(GrantsOf(RoleTemplates.Housekeeping));

        Assert.NotNull(events);
        Assert.Contains(HousekeepingOrders.Event, events);
        Assert.Contains(SupplyAlertService.Event, events);
        Assert.Contains("ops.lost_item_found", events);
        Assert.Equal([GuestCareAlerts.AssignedEvent], events.Where(e => e.StartsWith("guestcare.")));
        Assert.DoesNotContain(events, e => e.StartsWith("payment.") || e.StartsWith("booking."));
        Assert.Null(AlertScope.AllLink(events));
    }

    /// <summary>
    /// Quien ya recibe el pedido en Atención al huésped no recibe además el de Housekeeping.
    /// </summary>
    [Fact]
    public void The_same_order_is_not_announced_twice()
    {
        var both = new UserGrants(false, new Dictionary<string, (bool, bool, bool)>
        {
            [ModuleAccess.Bookings] = (true, false, false),
            [ModuleAccess.Units] = (true, false, false)
        });

        var events = AlertScope.EventsFor(both)!;

        Assert.Contains(GuestCareAlerts.ServiceEvent, events);
        Assert.DoesNotContain(HousekeepingOrders.Event, events);
    }

    /// <summary>
    /// La comanda es de Cocina: Meseros recibe lo que ya está, y a Recepción no le suena aunque vea el centro completo.
    /// </summary>
    [Fact]
    public void Orders_ring_in_the_kitchen_only()
    {
        Assert.Contains(TableAlerts.OrderSent, AlertScope.EventsFor(GrantsOf(RoleTemplates.Kitchen))!);

        var waiters = AlertScope.EventsFor(GrantsOf(RoleTemplates.Waiters))!;
        Assert.DoesNotContain(TableAlerts.OrderSent, waiters);
        Assert.Contains(TableAlerts.OrderReady, waiters);

        Assert.Equal([TableAlerts.OrderSent], AlertScope.SkippedFor(GrantsOf(RoleTemplates.Reception)));
        Assert.Empty(AlertScope.SkippedFor(UserGrants.Everything));
    }

    /// <summary>
    /// Todos los perfiles de partida tienen campana; el centro completo, solo quien ve Notificaciones.
    /// </summary>
    [Fact]
    public void Every_base_profile_has_a_bell()
    {
        Assert.All(RoleTemplates.All, t => Assert.NotEqual([], AlertScope.EventsFor(GrantsOf(t.Name))));
        Assert.Null(AlertScope.EventsFor(GrantsOf(RoleTemplates.Reception)));
        Assert.Null(AlertScope.EventsFor(UserGrants.Everything));
        Assert.Empty(AlertScope.EventsFor(UserGrants.None)!);
    }

    /// <summary>
    /// Avisa al cruzar el límite, no cada vez que se mueve un insumo que ya estaba bajo.
    /// </summary>
    [Theory]
    [InlineData(20, 12, "Insumo en mínimo · Jabón")]
    [InlineData(20, 0, "Insumo agotado · Jabón")]
    [InlineData(5, 0, "Insumo agotado · Jabón")]
    [InlineData(10, 8, null)]
    [InlineData(20, 13, null)]
    [InlineData(0, 5, null)]
    [InlineData(0, 0, null)]
    public void A_supply_is_announced_when_it_crosses_the_limit(int before, int after, string? title)
    {
        Assert.Equal(title, SupplyAlertService.AlertFor(Guid.NewGuid(), "Jabón", "INS-001", "pzas", before, after, 12)?.Title);
    }

    /// <summary>
    /// De un pedido mixto, a Housekeeping solo le llega lo suyo; sin nada suyo, no hay aviso.
    /// </summary>
    [Fact]
    public void Housekeeping_only_gets_its_lines_of_an_order()
    {
        var towels = new CareOrderLine("assist:1", "Toallas", 0, 2, ServiceTags.Assistance.Label, " Limpieza ");
        var dinner = new CareOrderLine("menu:1", "Tacos", 180, 1, ServiceTags.Assistance.Label, "Cocina");

        var alert = HousekeepingOrders.AlertFor(Order(towels, dinner), "Cabaña Marea");

        Assert.Equal("Pedido · Cabaña Marea", alert?.Title);
        Assert.Equal("2× Toallas.", alert?.Message);
        Assert.Null(HousekeepingOrders.AlertFor(Order(dinner), "Cabaña Marea"));
        Assert.Null(HousekeepingOrders.AlertFor(Order(towels with { AssignedToUserId = Guid.NewGuid() }), "Cabaña Marea"));
    }

    private static CareOrderRow Order(params CareOrderLine[] lines) =>
        new(Guid.NewGuid(), "SRV-8001", Guid.NewGuid(), DateTimeOffset.UtcNow, default, default, lines, "Alergia al polvo");
}
