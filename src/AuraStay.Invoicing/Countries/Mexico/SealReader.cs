using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>Lee el sello digital (CSD) en memoria y dice si sirve. No guarda nada.</summary>
internal sealed class SealReader : ISealRules
{
    private const string TaxIdOid = "2.5.4.45";
    private const string BranchOid = "2.5.4.11";

    public SealCheck Check(byte[] certificate, byte[] privateKey, string password, string taxId, DateTime nowUtc)
    {
        X509Certificate2 seal;
        try { seal = X509CertificateLoader.LoadCertificate(certificate); }
        catch (CryptographicException) { return Fail("SealFileInvalid"); }

        using (seal)
        {
            var subject = seal.SubjectName.EnumerateRelativeDistinguishedNames().Where(p => !p.HasMultipleElements)
                .GroupBy(p => p.GetSingleElementType().Value ?? "").ToDictionary(g => g.Key, g => g.First().GetSingleElementValue() ?? "");
            var owner = Rfc.Clean(subject.GetValueOrDefault(TaxIdOid, "").Split('/')[0]);

            if (owner.Length == 0)
                return Fail("SealFileInvalid");
            if (string.IsNullOrWhiteSpace(subject.GetValueOrDefault(BranchOid)))
                return Fail("SealIsSignature");
            if (owner != Rfc.Clean(taxId))
                return Fail("SealOtherTaxId");
            if (nowUtc < seal.NotBefore.ToUniversalTime() || nowUtc >= seal.NotAfter.ToUniversalTime())
                return Fail("SealExpired");

            using var key = RSA.Create();
            try { key.ImportEncryptedPkcs8PrivateKey(password, privateKey, out _); }
            catch (CryptographicException) { return Fail("SealPasswordInvalid"); }

            using var expected = seal.GetRSAPublicKey();
            if (expected is null || !expected.ExportSubjectPublicKeyInfo().AsSpan().SequenceEqual(key.ExportSubjectPublicKeyInfo()))
                return Fail("SealKeyMismatch");

            return new SealCheck(new SealFacts(owner, Serial(seal), seal.NotAfter.ToUniversalTime()), null);
        }
    }

    /// <summary>El SAT escribe el número de serie como dígitos ASCII.</summary>
    private static string Serial(X509Certificate2 seal)
    {
        var bytes = seal.SerialNumberBytes.ToArray();
        return bytes.All(b => b is >= (byte)'0' and <= (byte)'9') ? Encoding.ASCII.GetString(bytes) : seal.SerialNumber;
    }

    private static SealCheck Fail(string key) => new(null, key);
}
