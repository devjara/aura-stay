using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Xml.Linq;
using AuraStay.Invoicing.Countries.Mexico;
using AuraStay.Invoicing.Models;
using Xunit;

namespace AuraStay.Tests.Invoicing;

/// <summary>La factura firmada, comprobada con el esquema del SAT y con la llave pública del sello.</summary>
public sealed class SignedInvoiceTests
{
    private const string TaxId = "EKU9003173C9";
    private const string Folio = "5FB2822E-396D-4725-8521-CDC4BDD20CCF";
    private static readonly DateTime Now = new(2027, 1, 1, 18, 0, 0, DateTimeKind.Utc);
    private static readonly InvoiceIssuer Issuer = new(TaxId, "Escuela Kemper Urgate", "601", "42501", new InvoiceRates(16m, 3m));
    private static readonly MexicoInvoicing Mexico = new();

    private static InvoiceFileRequest Request(params InvoiceCharge[] charges)
    {
        var document = Mexico.File!.Sample(Issuer, "URE180429TM6", "Universidad Robotica Española");
        document = document with { Recipient = document.Recipient with { PostalCode = "86991" } };
        if (charges.Length > 0)
            document = document with { Lines = [.. charges.Select(c => MexicoTaxes.Split(c, Issuer.Rates))] };
        return new InvoiceFileRequest(Issuer, document, new DateTime(2027, 1, 1, 12, 0, 0));
    }

    private static InvoiceFileRequest Request(string kind) => kind switch
    {
        "stay" => Request(),
        "account" => Request(new(ChargeKind.Lodging, "Hospedaje", 4640m), new(ChargeKind.Restaurant, "Consumo", 333.33m), new(ChargeKind.Event, "Boda", 0.07m), new(ChargeKind.Other, "Lavandería", 99.99m)),
        "symbols" => Request(new InvoiceCharge(ChargeKind.Lodging, " Cabaña | «Ñandú» & <Sol>  \"2\" ", 1000m)),
        "global" => Request() with { Kind = InvoiceFileKind.Global, Period = new(GlobalPeriodLength.Month, new DateOnly(2026, 12, 1)) },
        "credit" => Request() with { Kind = InvoiceFileKind.CreditNote, Related = new(RelationKind.Credit, Folio) },
        "replacement" => Request() with { Related = new(RelationKind.Replacement, Folio) },
        "foreign" => Request() is var r ? r with { Document = r.Document with { Recipient = new InvoiceRecipient("XEXX010101000", "JOHN DOE", "616", "S01", "42501") { ForeignCountry = "US", ForeignTaxId = "123456789" } } } : r,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    [Theory]
    [InlineData("stay")]
    [InlineData("account")]
    [InlineData("symbols")]
    [InlineData("global")]
    [InlineData("credit")]
    [InlineData("replacement")]
    [InlineData("foreign")]
    public void Every_kind_of_invoice_is_signed_and_follows_the_official_schema(string kind)
    {
        var (certificate, key, password) = TestSeal.Create(TaxId);
        AssertSigned(Mexico.Seal!.Sign(Mexico.File!.ToSign(Request(kind)), certificate, key, password, Now), certificate);
    }

    /// <summary>El orden de los datos es el del Anexo 20, escrito aquí a mano.</summary>
    [Fact]
    public void The_original_string_follows_the_official_order()
    {
        var (certificate, key, password) = TestSeal.Create(TaxId);
        var signed = Mexico.Seal!.Sign(Mexico.File!.ToSign(Request(new InvoiceCharge(ChargeKind.Lodging, "Hospedaje", 1190m))), certificate, key, password, Now);

        Assert.Equal("||4.0|2027-01-01T12:00:00|04|30001000000500003416|1000.00|MXN|1190.00|I|01|PUE|42501|EKU9003173C9|ESCUELA KEMPER URGATE|601"
            + "|URE180429TM6|UNIVERSIDAD ROBOTICA ESPAÑOLA|86991|601|G03|90111501|1|E48|Hospedaje|1000.00|1000.00|02|1000.00|002|Tasa|0.160000|160.00"
            + "|1000.00|002|Tasa|0.160000|160.00|160.00|1.0|0.00|30.00|ISH|3.00|30.00||", signed.Original);
    }

    [Theory]
    [InlineData("password", "SealPasswordInvalid")]
    [InlineData("other", "SealOtherTaxId")]
    [InlineData("expired", "SealExpired")]
    public void A_seal_that_does_not_work_signs_nothing(string what, string problem)
    {
        var (certificate, key, password) = TestSeal.Create(what == "other" ? "URE180429TM6" : TaxId);
        var signed = Mexico.Seal!.Sign(Mexico.File!.ToSign(Request()), certificate, key, what == "password" ? "otra" : password, what == "expired" ? Now.AddYears(5) : Now);

        Assert.Equal(new SignedFile(null, null, problem), signed);
    }

    /// <summary>Con el sello que se usará en el ambiente de pruebas del proveedor.</summary>
    [SatFact]
    public void The_official_test_seal_signs()
    {
        var seal = SatMaterial.Seals().First(s => s.TaxId == TaxId);
        var certificate = File.ReadAllBytes(seal.Certificate);
        AssertSigned(Mexico.Seal!.Sign(Mexico.File!.ToSign(Request("account")), certificate, File.ReadAllBytes(seal.Key), SatMaterial.Password, Now), certificate);
    }

    /// <summary>Sin esto, un esquema mal cargado daría todo por bueno.</summary>
    [Fact]
    public void The_schema_refuses_an_unsigned_or_wrong_file()
    {
        var file = Mexico.File!.ToSign(Request());

        Assert.Contains(SatSchema.ProblemsOf(file), p => p.Contains("Sello"));
        Assert.Contains(SatSchema.ProblemsOf(file.Replace("90111501", "00000000")), p => p.Contains("ClaveProdServ"));
    }

    private static void AssertSigned(SignedFile signed, byte[] certificate)
    {
        Assert.Null(signed.Problem);
        Assert.Empty(SatSchema.ProblemsOf(signed.Text!));
        var root = XDocument.Parse(signed.Text!).Root!;
        using var seal = X509CertificateLoader.LoadCertificate(Convert.FromBase64String((string)root.Attribute("Certificado")!));
        using var key = seal.GetRSAPublicKey()!;

        Assert.Equal(certificate, seal.RawData);
        Assert.True(key.VerifyData(Encoding.UTF8.GetBytes(signed.Original!), Convert.FromBase64String((string)root.Attribute("Sello")!), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }
}
