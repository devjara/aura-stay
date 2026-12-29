using AuraStay.Web.Features.Luggage.LostProperty.Services;
using Xunit;

namespace AuraStay.Tests.Luggage;

public sealed class PropertyFolioTests
{
    [Theory]
    [InlineData("OP-0112", true)]
    [InlineData("OP-12345", true)]
    [InlineData("op-0112", false)]
    [InlineData("OP-112", false)]
    [InlineData("OP-123456789", false)]
    [InlineData("AUR-0112", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_a_complete_uppercase_folio_is_valid(string? code, bool expected) =>
        Assert.Equal(expected, PropertyFolio.IsValid(code));

    [Theory]
    [InlineData("O", true)]
    [InlineData("OP-", true)]
    [InlineData("OP-01", true)]
    [InlineData("OX", false)]
    [InlineData("OP-A", false)]
    public void A_partial_folio_is_only_flagged_when_it_cannot_be_completed(string code, bool expected) =>
        Assert.Equal(expected, PropertyFolio.CanBecomeValid(code));
}
