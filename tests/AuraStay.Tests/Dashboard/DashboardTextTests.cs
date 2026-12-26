using AuraStay.Web.Features.Dashboard.Models;
using Xunit;

namespace AuraStay.Tests.Dashboard;

/// <summary>Los textos que comparten las tarjetas del Inicio.</summary>
public class DashboardTextTests
{
    /// <summary>En castellano ni el «de» ni el mes llevan mayúscula.</summary>
    [Fact]
    public void A_long_day_capitalises_only_its_first_letter() =>
        Assert.Equal("Viernes 25 de diciembre", DashboardText.LongDay(new DateOnly(2026, 12, 25)));
}
