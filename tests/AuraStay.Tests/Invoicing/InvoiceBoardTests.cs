using System.Text.RegularExpressions;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using Xunit;

namespace AuraStay.Tests.Invoicing;

public sealed class InvoiceBoardTests
{
    private static readonly DateOnly Today = new(2026, 12, 31);

    /// <summary>Los dos extremos entran.</summary>
    [Fact]
    public void Between_keeps_both_ends_and_drops_the_rest()
    {
        InvoiceAccount Closed(DateOnly on) => new(InvoiceSource.Stay, Guid.CreateVersion7(), "Ana", "Reserva", on, "MXN", []);
        var board = new InvoiceBoard(new BillingProfile("MX", "", "", "", "", new InvoiceRates(16m, 0m)), [Closed(Today), Closed(Today.AddDays(-1)), Closed(Today.AddDays(-9)), Closed(Today.AddDays(-10))], [], true);

        Assert.Equal([Today.AddDays(-1), Today.AddDays(-9)], board.Between(Today.AddDays(-9), Today.AddDays(-1)).Accounts.Select(a => a.ClosedOn));
    }

    /// <summary>Un mes leído a medias dejaría ventas fuera de la factura global sin avisar.</summary>
    [Fact]
    public void The_first_week_and_month_are_always_read_whole()
    {
        for (var day = Today; day < Today.AddYears(1); day = day.AddDays(1))
            Assert.All(Enum.GetValues<InvoicePeriod>(), period => Assert.True(InvoicePeriods.Around(period, InvoiceBoard.Oldest(day)).From >= InvoiceBoard.LoadedFrom(day)));
    }

    /// <summary>Con <c>value</c> y <c>@oninput</c> por separado se pierden letras al escribir rápido.</summary>
    [Fact]
    public void Invoicing_fields_never_lose_letters_while_typing()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(folder!.FullName, "src", "AuraStay.Web"))) folder = folder.Parent;
        var fields = Directory.EnumerateFiles(Path.Combine(folder.FullName, "src", "AuraStay.Web", "Features", "Invoicing"), "*.razor", SearchOption.AllDirectories)
            .Where(file => Regex.IsMatch(File.ReadAllText(file), "@oninput=")).Select(Path.GetFileName);
        Assert.Empty(fields);
    }
}
