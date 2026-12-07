using AuraStay.Web.Common.Security;
using Xunit;

namespace AuraStay.Tests.Common;

public class LocalUrlTests
{
    [Theory]
    [InlineData("/")]
    [InlineData("/reservas")]
    [InlineData("/reservas/0199c0de-0000-7000-8000-000000000001")]
    [InlineData("/reservas?estado=confirmed&pagina=2")]
    [InlineData("/tarifas#reglas")]
    public void A_local_path_is_honoured(string url) =>
        Assert.Equal(url, LocalUrl.SafeOrRoot(url));

    [Theory]
    [InlineData("https://aurastay-falso.test/")]
    [InlineData("http://aurastay-falso.test/login")]
    [InlineData("//aurastay-falso.test/login")]
    [InlineData("/\\aurastay-falso.test/login")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    [InlineData("reservas")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Anything_leaving_the_site_lands_on_the_root(string? url) =>
        Assert.Equal("/", LocalUrl.SafeOrRoot(url));

    [Theory]
    [InlineData("/reservas\r\nSet-Cookie: AuraStay.Auth=robada")]
    [InlineData("/reservas\nLocation: https://aurastay-falso.test")]
    [InlineData("/reservas\0")]
    public void A_line_break_cannot_split_the_header(string url)
    {
        Assert.Equal("/", LocalUrl.SafeOrRoot(url));
    }
}
