using AuraStay.Tests.Support.Database;
using AuraStay.Web.Features.Hospitality.Reporting.Models;
using AuraStay.Web.Features.Hospitality.Reporting.Services;
using Xunit;

namespace AuraStay.Tests.Reporting;

/// <summary>
/// Reportes pedidos uno encima de otro desde el mismo servicio, como pasa al
/// cambiar dos filtros seguidos en Blazor Server.
/// </summary>
[Collection("SQL Server")]
public class ReportingConcurrencySqlTests(SqlTestDatabase database)
{
    /// <summary>
    /// Cada <c>BuildAsync</c> abre su contexto: el segundo ya no choca con el
    /// primero («A second operation was started on this context instance»).
    /// </summary>
    [Fact]
    public async Task Overlapping_reports_do_not_collide()
    {
        await using var db = database.CreateContext();
        var service = new ReportingService(new SqlContextFactory(database));
        var today = DateOnly.FromDateTime(DateTime.Today);

        var all = await Task.WhenAll(
            service.BuildAsync(new ReportFilter { Period = ReportPeriod.ThisMonth }, today),
            service.BuildAsync(new ReportFilter { Period = ReportPeriod.Last90Days }, today),
            service.BuildAsync(new ReportFilter { Period = ReportPeriod.Last7Days }, today));

        Assert.Equal(3, all.Length);
        Assert.NotNull(await service.DaySheetAsync(today));
    }
}
