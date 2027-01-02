using System.Globalization;
using System.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Xml.Linq;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>La solicitud de cancelación del SAT, con firma XML-DSig.</summary>
internal sealed class MexicoCancel(IInvoiceRules invoices) : ICancelRules
{
    private const int AnswerDays = 3;
    private const int SealTail = 8;
    private const string Namespace = "http://cancelacfd.sat.gob.mx";
    private const string Signature = "http://www.w3.org/2000/09/xmldsig#";

    /// <summary>No se usan, pero SW los espera y entran en lo que se firma.</summary>
    private const string Schemas = "xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\"";

    public SignedFile Request(CancelOrder order, byte[] certificate, byte[] privateKey, string password, DateTime nowUtc)
    {
        using var seal = SealReader.Read(certificate);
        using var key = RSA.Create();
        if (SealReader.Open(seal, key, privateKey, password, order.IssuerTaxId, nowUtc) is { } problem)
            return new SignedFile(null, null, problem);

        var replacement = order is { Reason: CancelReason.Replaced, ReplacementId: { } id } ? Escape(id) : "";
        var open = string.Create(CultureInfo.InvariantCulture, $"<Cancelacion xmlns=\"{Namespace}\" {Schemas} Fecha=\"{order.On:yyyy-MM-dd'T'HH:mm:ss}\" RfcEmisor=\"{Escape(order.IssuerTaxId)}\">");
        var body = $"<Folios><Folio FolioSustitucion=\"{replacement}\" Motivo=\"{invoices.CancelCode(order.Reason)}\" UUID=\"{Escape(order.FiscalId)}\"></Folio></Folios>";
        var original = $"{open}{body}</Cancelacion>";

        var content = $"<CanonicalizationMethod Algorithm=\"http://www.w3.org/TR/2001/REC-xml-c14n-20010315\"></CanonicalizationMethod><SignatureMethod Algorithm=\"{Signature}rsa-sha1\"></SignatureMethod>"
            + $"<Reference URI=\"\"><Transforms><Transform Algorithm=\"{Signature}enveloped-signature\"></Transform></Transforms><DigestMethod Algorithm=\"{Signature}sha1\"></DigestMethod><DigestValue>{Digest(original)}</DigestValue></Reference></SignedInfo>";
        var sealedWith = Convert.ToBase64String(key.SignData(Encoding.UTF8.GetBytes($"<SignedInfo xmlns=\"{Signature}\" {Schemas}>{content}"), HashAlgorithmName.SHA1, RSASignaturePadding.Pkcs1));
        var serial = new System.Numerics.BigInteger(seal!.SerialNumberBytes.Span, isUnsigned: true, isBigEndian: true);

        var text = $"{MexicoFile.Declaration}{open}{body}<Signature xmlns=\"{Signature}\"><SignedInfo>{content}<SignatureValue>{sealedWith}</SignatureValue>"
            + $"<KeyInfo><X509Data><X509Certificate>{Convert.ToBase64String(seal.RawData)}</X509Certificate>"
            + $"<X509IssuerSerial><X509IssuerName>{Escape(seal.IssuerName.Decode(X500DistinguishedNameFlags.None))}</X509IssuerName><X509SerialNumber>{serial}</X509SerialNumber></X509IssuerSerial></X509Data></KeyInfo></Signature></Cancelacion>";
        return new SignedFile(text, original, null);
    }

    public string StatusQuery(string stampedFile)
    {
        var voucher = XElement.Parse(stampedFile);
        var id = (string?)voucher.Descendants(MexicoStamp.Stamp + "TimbreFiscalDigital").Single().Attribute("UUID");
        var seal = (string?)voucher.Attribute("Sello") ?? "";
        string Party(string name) => Escape((string?)voucher.Element(MexicoFile.Cfdi + name)?.Attribute("Rfc") ?? "");

        return $"?re={Party("Emisor")}&rr={Party("Receptor")}&tt={(string?)voucher.Attribute("Total")}&id={id?.ToUpperInvariant()}&fe={seal[Math.Max(0, seal.Length - SealTail)..]}";
    }

    public DateOnly AnswerBy(DateOnly requested)
    {
        var day = requested;
        for (var left = AnswerDays; left > 0;)
        {
            day = day.AddDays(1);
            if (IsWorkingDay(day))
                left--;
        }
        return day;
    }

    /// <summary>Los días que descarta el artículo 12 del Código Fiscal. No incluye las vacaciones del SAT.</summary>
    private static bool IsWorkingDay(DateOnly day)
    {
        if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            return false;
        if (day.DayOfWeek == DayOfWeek.Monday && (day.Month, (day.Day - 1) / 7) is (2, 0) or (3, 2) or (11, 2))
            return false;
        return (day.Month, day.Day) is not ((1, 1) or (5, 1) or (5, 5) or (9, 16) or (12, 25));
    }

    private static string Digest(string text) => Convert.ToBase64String(SHA1.HashData(Encoding.UTF8.GetBytes(text)));

    private static string Escape(string value) => SecurityElement.Escape(value)!.Replace("&apos;", "'");
}
