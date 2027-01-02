using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using AuraStay.Invoicing;
using AuraStay.Invoicing.Countries.Mexico;
using AuraStay.Invoicing.Models;
using Xunit;

namespace AuraStay.Tests.Invoicing;

/// <summary>
/// El sello se comprueba con certificados inventados aquí, con la forma de los del SAT.
/// </summary>
public sealed class SealTests
{
    private const string TaxId = "EKU9003173C9";
    private static readonly DateTime Now = new(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void A_good_seal_gives_only_public_facts()
    {
        var (certificate, key, password) = TestSeal.Create(TaxId);
        var check = new MexicoInvoicing().Seal!.Check(certificate, key, password, TaxId, Now);

        Assert.Null(check.Problem);
        Assert.Equal((TaxId, "30001000000500003416", new DateTime(2028, 5, 18, 0, 0, 0, DateTimeKind.Utc)), (check.Facts!.TaxId, check.Facts.Serial, check.Facts.ExpiresAtUtc));
    }

    [Theory]
    [InlineData("other", "SealOtherTaxId")]
    [InlineData("signature", "SealIsSignature")]
    [InlineData("expired", "SealExpired")]
    [InlineData("password", "SealPasswordInvalid")]
    [InlineData("key", "SealKeyMismatch")]
    [InlineData("file", "SealFileInvalid")]
    public void A_bad_seal_says_why(string what, string problem)
    {
        var (certificate, key, password) = TestSeal.Create(TaxId, branch: what != "signature");
        if (what == "key") (_, key, password) = TestSeal.Create(TaxId);
        if (what == "file") certificate = [1, 2, 3];

        var check = new MexicoInvoicing().Seal!.Check(certificate, key, what == "password" ? "otra" : password,
            what == "other" ? "URE180429TM6" : TaxId, what == "expired" ? Now.AddYears(5) : Now);

        Assert.Equal((null, problem), (check.Facts, check.Problem));
        Assert.NotEqual(problem, InvoicingTexts.Get(problem));
    }

    /// <summary>Un archivo que no es el que toca se rechaza al elegirlo, aunque le hayan cambiado la terminación.</summary>
    [Theory]
    [InlineData(SealFile.Certificate, "sello.cer", "certificate", null)]
    [InlineData(SealFile.Certificate, "SELLO.CER", "certificate", null)]
    [InlineData(SealFile.Certificate, "foto.png", "certificate", "SealNotCertificate")]
    [InlineData(SealFile.Certificate, "foto.cer", "other", "SealFileInvalid")]
    [InlineData(SealFile.Certificate, "llave.cer", "key", "SealFileInvalid")]
    [InlineData(SealFile.PrivateKey, "sello.key", "key", null)]
    [InlineData(SealFile.PrivateKey, "sello.cer", "key", "SealNotKey")]
    [InlineData(SealFile.PrivateKey, "foto.key", "other", "SealKeyInvalid")]
    [InlineData(SealFile.PrivateKey, "sello.key", "certificate", "SealKeyInvalid")]
    public void A_wrong_file_is_refused_when_picked(SealFile file, string name, string what, string? problem)
    {
        var (certificate, key, _) = TestSeal.Create(TaxId);
        var content = what switch { "certificate" => certificate, "key" => key, _ => [0x89, 0x50, 0x4E, 0x47] };

        Assert.Equal(problem, new MexicoInvoicing().Seal!.ProblemOf(file, name, content, TaxId, Now));
        if (problem is not null) Assert.NotEqual(problem, InvoicingTexts.Get(problem));
    }

    /// <summary>El de otro negocio, la e.firma y el vencido se saben sin contraseña.</summary>
    [Fact]
    public void A_certificate_that_will_not_work_is_refused_when_picked()
    {
        var rules = new MexicoInvoicing().Seal!;
        var (certificate, _, _) = TestSeal.Create(TaxId);
        var (signature, _, _) = TestSeal.Create(TaxId, branch: false);

        Assert.Equal("SealOtherTaxId", rules.ProblemOf(SealFile.Certificate, "a.cer", certificate, "URE180429TM6", Now));
        Assert.Equal("SealIsSignature", rules.ProblemOf(SealFile.Certificate, "a.cer", signature, TaxId, Now));
        Assert.Equal("SealExpired", rules.ProblemOf(SealFile.Certificate, "a.cer", certificate, TaxId, Now.AddYears(5)));
    }
}

/// <summary>Un sello inventado, solo para las pruebas.</summary>
internal static class TestSeal
{
    public static (byte[] Certificate, byte[] Key, string Password) Create(string taxId, bool branch = true)
    {
        using var rsa = RSA.Create(2048);
        var name = new X500DistinguishedNameBuilder();
        name.AddCommonName("ESCUELA KEMPER URGATE");
        name.Add("2.5.4.45", $"{taxId} / VADA800927DJ3", taxId.Contains('&') ? UniversalTagNumber.UTF8String : UniversalTagNumber.PrintableString);
        if (branch) name.AddOrganizationalUnitName("Sucursal 1");
        var subject = name.Build();
        var request = new CertificateRequest(subject, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.Create(subject, X509SignatureGenerator.CreateForRSA(rsa, RSASignaturePadding.Pkcs1),
            new DateTimeOffset(2024, 5, 18, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2028, 5, 18, 0, 0, 0, TimeSpan.Zero), Encoding.ASCII.GetBytes("30001000000500003416"));
        var password = Guid.NewGuid().ToString("N");
        var key = rsa.ExportEncryptedPkcs8PrivateKey(password, new PbeParameters(PbeEncryptionAlgorithm.TripleDes3KeyPkcs12, HashAlgorithmName.SHA1, 2048));
        return (certificate.RawData, key, password);
    }
}
