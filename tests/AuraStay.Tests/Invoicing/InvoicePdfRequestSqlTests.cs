using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Email;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AuraStay.Tests.Invoicing;

/// <summary>El negocio nos pide su propio PDF.</summary>
public sealed partial class InvoiceServiceSqlTests
{
    private const string Support = "soporte@example.com";

    /// <summary>Queda guardado y nos llega el correo; pedirlo otra vez cambia lo anterior.</summary>
    [Fact]
    public async Task A_custom_pdf_request_is_saved_and_mailed()
    {
        await using var db = database.CreateContext();
        try
        {
            await PdfRequests(Support).SendAsync("Logo a la derecha");
            await PdfRequests(Support).SendAsync("  Logo al centro ");

            Assert.Equal("Logo al centro", (await PdfRequests(Support).GetAsync())!.Notes);
            var mails = await db.EmailMessages.IgnoreQueryFilters().AsNoTracking().Where(m => m.Kind == EmailTemplates.InvoicePdfKind).ToListAsync();
            Assert.Equal(2, mails.Count);
            Assert.All(mails, m => Assert.Equal(Support, m.ToAddress));
        }
        finally { await ForgetPdfAsync(); }
    }

    /// <summary>Sin una dirección nuestra configurada, la solicitud no se pierde.</summary>
    [Fact]
    public async Task A_custom_pdf_request_without_support_address_is_still_saved()
    {
        await using var db = database.CreateContext();
        try
        {
            await PdfRequests("").SendAsync("Con los colores del hotel");

            Assert.NotNull(await PdfRequests("").GetAsync());
            Assert.False(await db.EmailMessages.IgnoreQueryFilters().AnyAsync(m => m.Kind == EmailTemplates.InvoicePdfKind));
        }
        finally { await ForgetPdfAsync(); }
    }

    [Fact]
    public async Task A_custom_pdf_request_needs_notes_and_permission()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => PdfRequests(Support).SendAsync("  "));
        await Assert.ThrowsAsync<InvalidOperationException>(() => PdfRequests(Support).SendAsync(new string('a', InvoicePdfRequests.MaxNotes + 1)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => PdfRequests(Support, signedIn: false).SendAsync("Logo"));
        Assert.Null(await PdfRequests(Support).GetAsync());
    }

    private InvoicePdfRequests PdfRequests(string support, bool signedIn = true)
    {
        var factory = new SqlContextFactory(database);
        var options = Options.Create(new EmailOptions { SupportAddress = support, PlatformDomain = "correo.example.com" });
        return new(factory, Access(signedIn), _countries, new EmailOutbox(factory, options, TimeProvider.System, NullLogger<EmailOutbox>.Instance), options, NullLogger<InvoicePdfRequests>.Instance);
    }

    private async Task ForgetPdfAsync()
    {
        await using var db = database.CreateContext();
        await db.EmailMessages.IgnoreQueryFilters().Where(m => m.Kind == EmailTemplates.InvoicePdfKind).ExecuteDeleteAsync();
        await db.PropertyBilling.IgnoreQueryFilters().ExecuteUpdateAsync(s => s.SetProperty(b => b.PdfRequestNotes, (string?)null)
            .SetProperty(b => b.PdfRequestedAtUtc, (DateTime?)null).SetProperty(b => b.PdfRequestedByUserId, (Guid?)null));
    }
}
