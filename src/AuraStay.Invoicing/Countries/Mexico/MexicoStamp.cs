using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>El timbre fiscal digital dentro de la factura firmada.</summary>
internal sealed class MexicoStamp : IStampRules
{
    private const int SealTail = 8;
    private const string CheckPage = "https://verificacfdi.facturaelectronica.sat.gob.mx/default.aspx";

    internal static readonly XNamespace Stamp = "http://www.sat.gob.mx/TimbreFiscalDigital";

    public StampedFile? Attach(string signedFile, string stamp)
    {
        try
        {
            var (voucher, seal) = (XElement.Parse(signedFile), XElement.Parse(stamp));
            string Value(string name) => (string?)seal.Attribute(name) ?? "";

            if (seal.Name != Stamp + "TimbreFiscalDigital" || voucher.Attribute("Sello") is not { Value.Length: > 0 } own || own.Value != Value("SelloCFD")
                || !Guid.TryParse(Value("UUID"), out var id) || Value("NoCertificadoSAT").Length == 0 || Value("SelloSAT").Length == 0 || TimeOf(seal) is not { } at)
                return null;

            var complement = voucher.Element(MexicoFile.Cfdi + "Complemento");
            if (complement is null)
                voucher.Add(complement = new XElement(MexicoFile.Cfdi + "Complemento"));
            complement.Elements(Stamp + "TimbreFiscalDigital").Remove();
            complement.Add(seal);
            return new StampedFile($"{MexicoFile.Declaration}\n{voucher}", id.ToString("D").ToUpperInvariant(), at, Value("NoCertificadoSAT"), Value("SelloSAT"));
        }
        catch (XmlException) { return null; }
    }

    public StampFacts Read(string stampedFile)
    {
        var voucher = XElement.Parse(stampedFile);
        var seal = voucher.Descendants(Stamp + "TimbreFiscalDigital").Single();
        string Of(XElement? element, string name) => (string?)element?.Attribute(name) ?? "";
        var (id, own) = (Of(seal, "UUID").ToUpperInvariant(), Of(voucher, "Sello"));
        string Party(string name) => Uri.EscapeDataString(Of(voucher.Element(MexicoFile.Cfdi + name), "Rfc"));

        return new StampFacts(id, TimeOf(voucher, "Fecha") ?? default, TimeOf(seal) ?? default, Of(voucher, "NoCertificado"), Of(seal, "NoCertificadoSAT"), own, Of(seal, "SelloSAT"),
            $"||{string.Join('|', new[] { "Version", "UUID", "FechaTimbrado", "RfcProvCertif", "Leyenda", "SelloCFD", "NoCertificadoSAT" }.Select(n => Of(seal, n)).Where(v => v.Length > 0))}||",
            $"{CheckPage}?id={id}&re={Party("Emisor")}&rr={Party("Receptor")}&tt={Of(voucher, "Total")}&fe={Uri.EscapeDataString(own[Math.Max(0, own.Length - SealTail)..])}");
    }

    public IReadOnlyList<InvoiceFileLine> Write(string stampedFile, IReadOnlyList<InvoiceExtra> extras) => MexicoFile.Lines(MexicoFile.AddAddenda(XElement.Parse(stampedFile), extras));

    public string Text(string stampedFile, IReadOnlyList<InvoiceExtra> extras) => $"{MexicoFile.Declaration}\n{MexicoFile.AddAddenda(XElement.Parse(stampedFile), extras)}\n";

    /// <summary>Se fía del atributo que nombra el motivo, no del número del error.</summary>
    public InvoiceField? FieldOf(string reason)
    {
        bool Says(string text) => reason.Contains(text, StringComparison.OrdinalIgnoreCase);
        return Says("DomicilioFiscalReceptor") ? InvoiceField.PostalCode
            : Says("RegimenFiscalReceptor") || Says("RegimenFiscalR") ? InvoiceField.Regime
            : Says("UsoCFDI") ? InvoiceField.Use
            : !Says("receptor") ? null
            : Says("Nombre") ? InvoiceField.Name
            : Says("Rfc") ? InvoiceField.TaxId : null;
    }

    private static DateTime? TimeOf(XElement element, string name = "FechaTimbrado") =>
        DateTime.TryParseExact((string?)element.Attribute(name), "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at : null;
}
