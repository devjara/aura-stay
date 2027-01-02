using System.Globalization;
using AuraStay.Invoicing.Countries.Mexico;
using AuraStay.Invoicing.Models;
using Xunit;

namespace AuraStay.Tests.Invoicing;

/// <summary>Cada rechazo del SAT o de SW, explicado con palabras del hotel.</summary>
public sealed class StampIssueTests
{
    /// <summary>Comercio exterior, a cuenta de terceros, pedimentos, partes, retenciones y factura por el adquirente: aquí no se usan.</summary>
    private static readonly int[] NotOurs = [40122, 40142, .. Enumerable.Range(40181, 20), 40202, 40203, .. Enumerable.Range(40206, 6), 40222];

    private static StampIssue? Of(string reason, string? detail = null) => new MexicoInvoicing().Stamp!.IssueOf(reason, detail);

    /// <summary>Todo lo que se sabe explicar, de la matriz del SAT y de la lista de SW.</summary>
    private static IReadOnlyList<StampIssue> Explained =>
        [.. Enumerable.Range(40101, 122).Select(n => $"CFDI{n}").Concat(["301", "303", "304", "305", "306", "307", "308", "401", "402", "AU2001", "AU4000", "S2000", "S2102"]).Select(code => Of(code)).OfType<StampIssue>().Distinct()];

    /// <summary>La matriz del 24 de marzo de 2026 va del 40101 al 40222: ninguno queda olvidado.</summary>
    [Fact]
    public void Every_official_code_is_explained_or_left_out_on_purpose()
    {
        var unexplained = Enumerable.Range(40101, 122).Where(n => Of($"CFDI{n} - Motivo") is null);

        Assert.Equal(NotOurs, unexplained);
    }

    [Theory]
    [InlineData("es")]
    [InlineData("pt")]
    public void Every_explanation_has_its_texts(string language)
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(language);
            Assert.All(Explained, issue => Assert.NotEqual(issue.Title, issue.Help));
        }
        finally { CultureInfo.CurrentUICulture = before; }
    }

    [Theory]
    [InlineData("CFDI40143 - Este RFC del receptor no existe", StampPlace.Customer, "TaxId")]
    [InlineData("CFDI40145 - El campo Nombre del receptor", StampPlace.Customer, "Name")]
    [InlineData("CFDI40147 - El campo DomicilioFiscalReceptor", StampPlace.Customer, "PostalCode")]
    [InlineData("CFDI40158 - La clave del campo RegimenFiscalR", StampPlace.Customer, "Regime")]
    [InlineData("CFDI40161 - La clave del campo UsoCFDI", StampPlace.Customer, "Use")]
    [InlineData("CFDI40156 - El campo NumRegIdTrib", StampPlace.Customer, "Abroad")]
    [InlineData("CFDI40139 - El campo Nombre del emisor", StampPlace.Business, "BusinessName")]
    [InlineData("CFDI40141 - La clave del campo RegimenFiscal", StampPlace.Business, "BusinessRegime")]
    [InlineData("402 - RFC del emisor no se encuentra en el régimen de contribuyentes", StampPlace.Business, "BusinessBlocked")]
    [InlineData("304 - El CSD del Emisor ha sido revocado", StampPlace.Seal, "SealRevoked")]
    [InlineData("305 - La fecha de emisión no está dentro de la vigencia", StampPlace.Seal, "SealExpired")]
    [InlineData("303 - El RFC del CSD del Emisor no corresponde", StampPlace.Seal, "SealInvalid")]
    [InlineData("CFDI40166 - El valor del campo ValorUnitario", StampPlace.Charges, "ChargeZero")]
    [InlineData("CFDI40179 - El valor del campo TasaOCuota", StampPlace.Charges, "ChargeTax")]
    [InlineData("CFDI40104 - El campo FormaPago", StampPlace.Charges, "ChargePayment")]
    [InlineData("CFDI40120 - Confirmacion", StampPlace.Charges, "ChargeLimit")]
    [InlineData("CFDI40136 - El valor registrado en el campo Año", StampPlace.Period, "Period")]
    [InlineData("401 - El rango de la fecha de generación", StampPlace.Date, "Date")]
    [InlineData("S2000 - El saldo del cliente se ha agotado", StampPlace.Provider, "NoStamps")]
    [InlineData("AU4000 - No fue posible validar el token.", StampPlace.Provider, "Access")]
    [InlineData("CFDI40119 - El campo Total no corresponde", StampPlace.Ours, "Ours")]
    [InlineData("CFDI140226 - ObjetoImp", StampPlace.Ours, "Ours")]
    public void A_code_says_what_is_wrong_and_where_to_fix_it(string reason, StampPlace place, string key)
    {
        var issue = Of(reason)!;

        Assert.Equal((place, key), (issue.Place, issue.Key));
    }

    /// <summary>La estructura es nuestra aunque el detalle nombre un dato del cliente.</summary>
    [Fact]
    public void A_broken_file_is_never_blamed_on_the_customer() =>
        Assert.Equal(StampPlace.Ours, Of("301 - La estructura del comprobante es incorrecta.", "El atributo RegimenFiscalReceptor no es válido")!.Place);

    [Fact]
    public void The_code_may_come_in_the_detail() => Assert.Equal("PostalCode", Of("Error al validar", "CFDI40148 - Motivo")!.Key);

    /// <summary>Sin código, el mensaje todavía puede nombrar el dato.</summary>
    [Theory]
    [InlineData("El campo DomicilioFiscalReceptor del receptor, debe pertenecer al nombre", "PostalCode")]
    [InlineData("El campo Nombre del receptor, debe pertenecer al RFC", "Name")]
    [InlineData("La clave del campo RegimenFiscalReceptor", "Regime")]
    [InlineData("El Rfc del receptor no existe", "TaxId")]
    [InlineData("El campo Nombre del emisor", null)]
    [InlineData("", null)]
    [InlineData("CFDI40190 - NombreACuentaTerceros debe pertenecer al Rfc, distinto del receptor", null)]
    public void Without_a_known_code_it_reads_the_message_or_stays_silent(string reason, string? key) => Assert.Equal(key, Of(reason)?.Key);

    /// <summary>Solo se corrige en la tarjeta lo que es del cliente.</summary>
    [Fact]
    public void Only_customer_issues_name_a_field() =>
        Assert.All(Explained, issue => Assert.Equal(issue.Place == StampPlace.Customer, issue.Field is not null));
}
