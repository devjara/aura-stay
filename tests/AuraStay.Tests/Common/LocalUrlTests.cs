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
    public void Una_ruta_local_se_respeta(string url) =>
        Assert.Equal(url, LocalUrl.SafeOrRoot(url));

    [Theory]
    [InlineData("https://aurastay-falso.test/")]      // otro sitio, sin disimulo
    [InlineData("http://aurastay-falso.test/login")]
    [InlineData("//aurastay-falso.test/login")]       // dos barras: el navegador lo ve absoluto
    [InlineData("/\\aurastay-falso.test/login")]      // barra y contrabarra: lo mismo
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    [InlineData("reservas")]                          // relativa sin barra
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Cualquier_cosa_que_salga_del_sitio_acaba_en_la_raiz(string? url) =>
        Assert.Equal("/", LocalUrl.SafeOrRoot(url));

    [Theory]
    [InlineData("/reservas\r\nSet-Cookie: AuraStay.Auth=robada")]
    [InlineData("/reservas\nLocation: https://aurastay-falso.test")]
    [InlineData("/reservas\0")]
    public void Un_salto_de_linea_no_puede_partir_la_cabecera(string url)
    {
        // Con un carácter de control dentro, la cabecera Location se podría
        // partir e inyectar otra detrás.
        Assert.Equal("/", LocalUrl.SafeOrRoot(url));
    }
}
