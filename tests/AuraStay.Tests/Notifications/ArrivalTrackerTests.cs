using AuraStay.Web.Components.Layout;
using AuraStay.Web.Features.Notifications.Center.Models;
using Xunit;

namespace AuraStay.Tests.Notifications;

public sealed class ArrivalTrackerTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 18, 0, 0, DateTimeKind.Utc);

    private static AlertCard Alert(string title, int minutesAgo = 0, bool read = false) =>
        new() { Title = title, CreatedAtUtc = Now.AddMinutes(-minutesAgo), IsRead = read };

    /// <summary>
    /// Lo que ya estaba en la campana al abrir la pestaña no «acaba de llegar».
    /// </summary>
    [Fact]
    public void The_first_reading_only_learns_what_was_there()
    {
        var tracker = new ArrivalTracker();

        Assert.Equal(0, tracker.Observe([Alert("Viejo", 3), Alert("Otro viejo", 60)], Now));
        Assert.Empty(tracker.Items);
    }

    /// <summary>
    /// Una recarga o una reconexión justo después de que llegue un aviso no se lo
    /// traga: la campana lo contaba y el panel salía vacío.
    /// </summary>
    [Fact]
    public void A_fresh_unread_alert_survives_a_new_circuit()
    {
        var tracker = new ArrivalTracker();

        Assert.Equal(1, tracker.Observe([Alert("Recién llegado", 1), Alert("Leído", read: true), Alert("Viejo", 30)], Now));
        Assert.Equal("Recién llegado", Assert.Single(tracker.Items).Title);
    }

    /// <summary>
    /// Lo nuevo y sin leer entra arriba, lo más reciente primero; lo que llega
    /// ya leído no se anuncia.
    /// </summary>
    [Fact]
    public void New_unread_alerts_arrive_newest_first()
    {
        var tracker = new ArrivalTracker();
        var old = Alert("Viejo", 30);
        tracker.Observe([old], Now);

        var message = Alert("Mensaje", 2);
        var order = Alert("Pedido", 1);
        var seen = Alert("Leído", read: true);

        Assert.Equal(2, tracker.Observe([order, message, seen, old], Now));
        Assert.Equal(["Pedido", "Mensaje"], tracker.Items.Select(a => a.Title));
        Assert.Equal(0, tracker.Observe([order, message, seen, old], Now));
    }

    /// <summary>
    /// Si el aviso se leyó desde la campana o ya no aparece, sale del panel; y
    /// solo se enseñan tres aunque cuenten todos.
    /// </summary>
    [Fact]
    public void Read_or_gone_alerts_leave_and_only_three_show()
    {
        var tracker = new ArrivalTracker();
        tracker.Observe([], Now);

        var alerts = Enumerable.Range(1, 5).Select(i => Alert($"Aviso {i}", i)).ToList();
        tracker.Observe(alerts, Now);
        Assert.Equal(3, tracker.Shown.Count());

        alerts[0].IsRead = true;
        tracker.Observe(alerts.Take(4).ToList(), Now);

        Assert.Equal(["Aviso 2", "Aviso 3", "Aviso 4"], tracker.Items.Select(a => a.Title));
    }
}
