using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>Pone el timbre fiscal digital en la factura firmada.</summary>
internal static class MexicoStamp
{
    private static readonly XNamespace Stamp = "http://www.sat.gob.mx/TimbreFiscalDigital";

    /// <summary>Nada si el timbre no se entiende o es de otra factura.</summary>
    public static StampedFile? Attach(string signedFile, string stamp)
    {
        try
        {
            var (voucher, seal) = (XElement.Parse(signedFile), XElement.Parse(stamp));
            string Value(string name) => (string?)seal.Attribute(name) ?? "";

            if (seal.Name != Stamp + "TimbreFiscalDigital" || voucher.Attribute("Sello") is not { Value.Length: > 0 } own || own.Value != Value("SelloCFD")
                || !Guid.TryParse(Value("UUID"), out var id) || Value("NoCertificadoSAT").Length == 0 || Value("SelloSAT").Length == 0
                || !DateTime.TryParseExact(Value("FechaTimbrado"), "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at))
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
}
