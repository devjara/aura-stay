using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Xml.Linq;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>Lee el sello digital (CSD) en memoria, dice si sirve y firma con él. No guarda nada.</summary>
internal sealed class SealReader : ISealRules
{
    private const string TaxIdOid = "2.5.4.45";
    private const string BranchOid = "2.5.4.11";

    public string? ProblemOf(SealFile file, string name, byte[] content, string taxId, DateTime nowUtc)
    {
        if (file == SealFile.PrivateKey)
            return !name.EndsWith(".key", StringComparison.OrdinalIgnoreCase) ? "SealNotKey" : IsEncryptedKey(content) ? null : "SealKeyInvalid";
        if (!name.EndsWith(".cer", StringComparison.OrdinalIgnoreCase))
            return "SealNotCertificate";

        using var seal = Read(content);
        return ProblemOf(seal, taxId, nowUtc);
    }

    public SealCheck Check(byte[] certificate, byte[] privateKey, string password, string taxId, DateTime nowUtc)
    {
        using var seal = Read(certificate);
        using var key = RSA.Create();
        return Open(seal, key, privateKey, password, taxId, nowUtc) is { } problem
            ? new SealCheck(null, problem)
            : new SealCheck(new SealFacts(Rfc.Clean(taxId), Serial(seal!), seal!.NotAfter.ToUniversalTime()), null);
    }

    public SignedFile Sign(string file, byte[] certificate, byte[] privateKey, string password, DateTime nowUtc)
    {
        var voucher = XElement.Parse(file);
        using var seal = Read(certificate);
        using var key = RSA.Create();
        if (Open(seal, key, privateKey, password, (string?)voucher.Element(MexicoFile.Cfdi + "Emisor")?.Attribute("Rfc") ?? "", nowUtc) is { } problem)
            return new SignedFile(null, null, problem);

        voucher.SetAttributeValue("NoCertificado", Serial(seal!));
        voucher.SetAttributeValue("Certificado", Convert.ToBase64String(seal!.RawData));
        var original = OriginalString.Of(voucher);
        voucher.SetAttributeValue("Sello", Convert.ToBase64String(key.SignData(Encoding.UTF8.GetBytes(original), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)));
        return new SignedFile($"{MexicoFile.Declaration}\n{voucher}", original, null);
    }

    public StampedFile? Attach(string signedFile, string stamp) => MexicoStamp.Attach(signedFile, stamp);

    /// <summary>Abre la llave y comprueba que el sello sirva. Devuelve el problema, o nada.</summary>
    private static string? Open(X509Certificate2? seal, RSA key, byte[] privateKey, string password, string taxId, DateTime nowUtc)
    {
        if (ProblemOf(seal, taxId, nowUtc) is { } problem)
            return problem;

        try { key.ImportEncryptedPkcs8PrivateKey(password, privateKey, out _); }
        catch (CryptographicException) { return "SealPasswordInvalid"; }

        using var expected = seal!.GetRSAPublicKey();
        return expected is not null && expected.ExportSubjectPublicKeyInfo().AsSpan().SequenceEqual(key.ExportSubjectPublicKeyInfo()) ? null : "SealKeyMismatch";
    }

    private static X509Certificate2? Read(byte[] certificate)
    {
        try { return X509CertificateLoader.LoadCertificate(certificate); }
        catch (CryptographicException) { return null; }
    }

    private static string? ProblemOf(X509Certificate2? seal, string taxId, DateTime nowUtc)
    {
        if (seal is null)
            return "SealFileInvalid";

        var subject = seal.SubjectName.EnumerateRelativeDistinguishedNames().Where(p => !p.HasMultipleElements)
            .GroupBy(p => p.GetSingleElementType().Value ?? "").ToDictionary(g => g.Key, g => g.First().GetSingleElementValue() ?? "");
        var owner = Rfc.Clean(subject.GetValueOrDefault(TaxIdOid, "").Split('/')[0]);

        if (owner.Length == 0)
            return "SealFileInvalid";
        if (string.IsNullOrWhiteSpace(subject.GetValueOrDefault(BranchOid)))
            return "SealIsSignature";
        if (owner != Rfc.Clean(taxId))
            return "SealOtherTaxId";
        return nowUtc < seal.NotBefore.ToUniversalTime() || nowUtc >= seal.NotAfter.ToUniversalTime() ? "SealExpired" : null;
    }

    /// <summary>Si tiene la forma de una llave privada con contraseña. No la abre.</summary>
    private static bool IsEncryptedKey(byte[] content)
    {
        try
        {
            var file = new AsnReader(content, AsnEncodingRules.DER);
            var key = file.ReadSequence();
            file.ThrowIfNotEmpty();
            key.ReadSequence().ReadObjectIdentifier();
            key.ReadOctetString();
            key.ThrowIfNotEmpty();
            return true;
        }
        catch (AsnContentException) { return false; }
    }

    /// <summary>El SAT escribe el número de serie como dígitos ASCII.</summary>
    private static string Serial(X509Certificate2 seal)
    {
        var bytes = seal.SerialNumberBytes.ToArray();
        return bytes.All(b => b is >= (byte)'0' and <= (byte)'9') ? Encoding.ASCII.GetString(bytes) : seal.SerialNumber;
    }
}
