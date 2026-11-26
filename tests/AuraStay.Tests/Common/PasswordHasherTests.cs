using AuraStay.Web.Common.Security;
using Xunit;

namespace AuraStay.Tests.Common;

public class PasswordHasherTests
{
    [Fact]
    public void Una_contrasena_verifica_contra_su_propio_hash()
    {
        var hash = PasswordHasher.Hash("Marea-Alta-2026!");

        Assert.True(PasswordHasher.Verify(hash, "Marea-Alta-2026!"));
    }

    [Fact]
    public void Otra_contrasena_no_verifica()
    {
        var hash = PasswordHasher.Hash("Marea-Alta-2026!");

        Assert.False(PasswordHasher.Verify(hash, "Marea-Alta-2026"));
        Assert.False(PasswordHasher.Verify(hash, "marea-alta-2026!"));
        Assert.False(PasswordHasher.Verify(hash, ""));
    }

    [Fact]
    public void Dos_hashes_de_la_misma_contrasena_son_distintos()
    {
        // Sal distinta en cada uno. Si coincidieran, una tabla precalculada
        // valdría para todas las cuentas que repiten contraseña a la vez.
        var a = PasswordHasher.Hash("Marea-Alta-2026!");
        var b = PasswordHasher.Hash("Marea-Alta-2026!");

        Assert.NotEqual(a, b);
        Assert.True(PasswordHasher.Verify(a, "Marea-Alta-2026!"));
        Assert.True(PasswordHasher.Verify(b, "Marea-Alta-2026!"));
    }

    [Fact]
    public void El_hash_lleva_el_algoritmo_y_las_iteraciones_delante()
    {
        // Es lo que permitirá subir el coste más adelante sin invalidar las
        // contraseñas ya guardadas.
        var parts = PasswordHasher.Hash("Marea-Alta-2026!").Split('$');

        Assert.Equal(4, parts.Length);
        Assert.Equal("pbkdf2-sha256", parts[0]);
        Assert.True(int.Parse(parts[1]) >= 600_000);
    }

    [Theory]
    [InlineData("NO-LOGIN::semilla-de-desarrollo")]   // el centinela de la semilla
    [InlineData("")]
    [InlineData("texto-cualquiera")]
    [InlineData("pbkdf2-sha256$600000$solo-tres-campos")]
    [InlineData("pbkdf2-sha256$600000$no-es-base64!$tampoco")]
    [InlineData("argon2id$1$c2FsdA==$aGFzaA==")]      // algoritmo que no manejamos
    [InlineData("pbkdf2-sha256$0$c2FsdA==$aGFzaA==")] // cero iteraciones
    public void Un_hash_que_no_reconoce_nunca_verifica(string stored)
    {
        // Ningún usuario sembrado puede entrar, pase lo que pase por el
        // formulario, y un hash corrupto es un intento fallido y no un 500.
        Assert.False(PasswordHasher.Verify(stored, "cualquier-cosa"));
        Assert.False(PasswordHasher.Verify(stored, stored));
        Assert.False(PasswordHasher.Verify(stored, ""));
    }

    [Fact]
    public void El_hash_senuelo_es_un_hash_de_verdad_que_nadie_acierta()
    {
        // Lo usa el inicio de sesión cuando el correo no existe, para gastar
        // el mismo tiempo que con un correo real.
        Assert.StartsWith("pbkdf2-sha256$", PasswordHasher.DecoyHash);
        Assert.False(PasswordHasher.Verify(PasswordHasher.DecoyHash, ""));
        Assert.False(PasswordHasher.Verify(PasswordHasher.DecoyHash, "admin"));
    }

    [Fact]
    public void Una_contrasena_larguisima_no_pasa_por_el_derivador()
    {
        // PBKDF2 procesa toda la entrada: sin tope, un megabyte de
        // contraseña es una denegación de servicio barata de provocar.
        var hash = PasswordHasher.Hash("Marea-Alta-2026!");

        Assert.False(PasswordHasher.Verify(hash, new string('x', PasswordHasher.MaxLength + 1)));
    }

    [Theory]
    [InlineData("Marea-Alta-2026!", true)]
    [InlineData("mareaaltados2026", false)]     // solo minÃºsculas y dÃ­gitos: dos clases
    [InlineData("marea alta 2026", true)]        // el espacio ya es la tercera clase
    [InlineData("Corta1!", false)]              // menos de 12
    [InlineData("TODO-MAYUSCULAS-1", true)]     // mayúsculas, dígito y símbolo
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Al_fijar_una_contrasena_se_exige_longitud_y_variedad(string? password, bool expected)
    {
        Assert.Equal(expected, PasswordHasher.IsAcceptable(password, out _));
    }

    [Fact]
    public void Una_contrasena_con_caracteres_de_control_se_rechaza_no_se_limpia()
    {
        // Limpiarla la cambiaría en silencio y la persona no podría volver a
        // entrar con lo que teclea. Por eso aquí se rechaza y se avisa.
        Assert.False(PasswordHasher.IsAcceptable("Marea\0Alta-2026!", out var problem));
        Assert.Contains("control", problem!);
    }

    [Fact]
    public void Los_acentos_y_emojis_sobreviven_al_hash()
    {
        // El personal escribe en español; una contraseña con ñ tiene que
        // verificar igual.
        var hash = PasswordHasher.Hash("Mañana-Peñón-2026!");

        Assert.True(PasswordHasher.Verify(hash, "Mañana-Peñón-2026!"));
        Assert.False(PasswordHasher.Verify(hash, "Manana-Penon-2026!"));
    }
}
