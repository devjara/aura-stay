using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using AuraStay.Invoicing;
using AuraStay.Invoicing.Countries.Mexico;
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
}

/// <summary>Un sello inventado, solo para las pruebas.</summary>
internal static class TestSeal
{
    public static (byte[] Certificate, byte[] Key, string Password) Create(string taxId, bool branch = true)
    {
        using var rsa = RSA.Create(2048);
        var name = new X500DistinguishedNameBuilder();
        name.AddCommonName("ESCUELA KEMPER URGATE");
        name.Add("2.5.4.45", $"{taxId} / VADA800927DJ3", UniversalTagNumber.PrintableString);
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
