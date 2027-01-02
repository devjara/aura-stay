using AuraStay.Invoicing.Models;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using Xunit;

namespace AuraStay.Tests.Invoicing;

public sealed class CustomerLookTests
{
    [Theory]
    [InlineData(PartyKind.Person, "Mariana Prueba", CustomerKind.Person)]
    [InlineData(PartyKind.Company, "UNIVERSIDAD EJEMPLO", CustomerKind.Company)]
    [InlineData(PartyKind.Person, "PUBLICO EN GENERAL", CustomerKind.Public)]
    public void Each_customer_is_told_apart(PartyKind kind, string name, CustomerKind expected) => Assert.Equal(expected, CustomerLook.Of(kind, name, "PUBLICO EN GENERAL"));

    [Theory]
    [InlineData("Mariana Prueba López", "MP")]
    [InlineData("  (Sin) ángel", "Á")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void The_initials_skip_what_is_not_a_letter(string? name, string expected) => Assert.Equal(expected, CustomerLook.Initials(name));

    /// <summary>La bandera y el país solo salen cuando ya se sabe con qué datos fiscales se factura.</summary>
    [Fact]
    public void The_country_is_named_only_with_tax_data()
    {
        Assert.Equal("Empresa · México · URE180429TM6", CustomerLook.Describe(CustomerKind.Company, "MX", "URE180429TM6"));
        Assert.Equal("México · XAXX010101000", CustomerLook.Describe(CustomerKind.Public, "MX", "XAXX010101000"));
        Assert.Equal("Sin datos fiscales todavía", CustomerLook.Describe(CustomerKind.Person, null, null));
    }
}
