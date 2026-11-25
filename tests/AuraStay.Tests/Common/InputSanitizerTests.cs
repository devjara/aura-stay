using System.ComponentModel.DataAnnotations;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Validation;
using Xunit;

namespace AuraStay.Tests.Common;

public class PhoneSanitizingTests
{
    [Theory]
    [InlineData("5512345678", "5512345678")]              // ya limpio
    [InlineData("55 1234 5678", "5512345678")]            // con espacios
    [InlineData("(55) 1234-5678", "5512345678")]          // con paréntesis y guion
    [InlineData("+52 55 1234 5678", "5512345678")]        // lada internacional
    [InlineData("+521 55 1234 5678", "5512345678")]       // el 1 de móvil heredado
    [InlineData("52 55 1234 5678", "5512345678")]         // lada sin el +
    [InlineData("tel: 55-1234-5678 ext", "5512345678")]   // con letras pegadas
    [InlineData("55.1234.5678", "5512345678")]
    public void Phone_se_queda_con_los_diez_digitos(string raw, string expected) =>
        Assert.Equal(expected, InputSanitizer.Phone(raw));

    [Theory]
    [InlineData("ABCDEFGHIJ", "")]                        // solo letras: no queda nada
    [InlineData("!!!@#$%^&*()", "")]
    [InlineData("", "")]
    [InlineData(null, "")]
    [InlineData("551234", "551234")]                      // incompleto, se respeta
    public void Phone_no_inventa_digitos(string? raw, string expected) =>
        Assert.Equal(expected, InputSanitizer.Phone(raw));

    [Fact]
    public void Phone_recorta_lo_que_sobre()
    {
        // Sin prefijo reconocible se corta por los 10 primeros dígitos.
        Assert.Equal("2345678901", InputSanitizer.Phone("23456789012345"));
    }

    [Theory]
    [InlineData("5512345678", "55 1234 5678")]
    [InlineData("+52 55 1234 5678", "55 1234 5678")]
    [InlineData("551234", "551234")]                      // incompleto: sin separadores inventados
    public void FormatPhone_agrupa_solo_si_esta_completo(string raw, string expected) =>
        Assert.Equal(expected, InputSanitizer.FormatPhone(raw));

    [Fact]
    public void Los_enlaces_llevan_la_lada_y_vacio_si_falta_numero()
    {
        Assert.Equal("+525512345678", InputSanitizer.PhoneE164("55 1234 5678"));
        Assert.Equal("525512345678", InputSanitizer.PhoneForWhatsApp("55 1234 5678"));

        Assert.Equal("", InputSanitizer.PhoneE164("5512"));
        Assert.Equal("", InputSanitizer.PhoneForWhatsApp("5512"));
    }

    [Theory]
    [InlineData("5512345678", true)]
    [InlineData("+52 55 1234 5678", true)]
    [InlineData("551234567", false)]
    [InlineData("abcdefghij", false)]
    public void IsCompletePhone_exige_diez_digitos(string raw, bool expected) =>
        Assert.Equal(expected, InputSanitizer.IsCompletePhone(raw));
}

public class TextSanitizingTests
{
    [Theory]
    [InlineData("  Hola   mundo  ", "Hola mundo")]
    [InlineData("Hola\tmundo", "Hola mundo")]
    [InlineData("Hola\nmundo", "Hola mundo")]
    [InlineData("   ", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Text_junta_espacios_y_recorta(string? raw, string? expected) =>
        Assert.Equal(expected, InputSanitizer.Text(raw));

    [Fact]
    public void Text_quita_invisibles_y_controles()
    {
        // Espacio de ancho cero, anulación bidi y un carácter de control.
        var raw = "Ana​María‮\u0007";

        Assert.Equal("AnaMaría", InputSanitizer.Text(raw));
    }

    [Fact]
    public void Text_no_mutila_texto_legitimo()
    {
        // No quitamos HTML: Blazor ya escapa al renderizar, y hacerlo aquí
        // rompería textos válidos.
        Assert.Equal("5 < 10 & 20 > 15", InputSanitizer.Text("5 < 10 & 20 > 15"));
        Assert.Equal("Habitación nº 3 — piso 2", InputSanitizer.Text("Habitación nº 3 — piso 2"));
    }

    [Fact]
    public void Text_respeta_el_tope_de_longitud() =>
        Assert.Equal("abcde", InputSanitizer.Text("abcdefghij", maxLength: 5));

    [Fact]
    public void MultilineText_conserva_los_saltos()
    {
        var raw = "Primera línea\r\nSegunda línea\n\nTercera";
        var cleaned = InputSanitizer.MultilineText(raw);

        Assert.Equal("Primera línea\nSegunda línea\n\nTercera", cleaned);
    }
}

public class PersonNameSanitizingTests
{
    [Theory]
    [InlineData("María José Gómez", "María José Gómez")]
    [InlineData("García-López", "García-López")]
    [InlineData("D'Angelo", "D'Angelo")]
    [InlineData("Juan Pérez Jr.", "Juan Pérez Jr.")]
    [InlineData("  Ana   Ruiz  ", "Ana Ruiz")]
    public void PersonName_respeta_los_nombres_reales(string raw, string expected) =>
        Assert.Equal(expected, InputSanitizer.PersonName(raw));

    [Theory]
    [InlineData("Ana123", "Ana")]
    [InlineData("Ana <script>", "Ana script")]
    [InlineData("Ana@correo.com", "Anacorreo.com")]   // el punto es válido en un nombre ("Jr.")
    [InlineData("Ana 😀", "Ana")]
    [InlineData("#$%&/()", null)]
    public void PersonName_quita_lo_que_no_es_nombre(string raw, string? expected) =>
        Assert.Equal(expected, InputSanitizer.PersonName(raw));
}

public class EmailSanitizingTests
{
    [Theory]
    [InlineData("  Ana.Ruiz@Example.COM ", "ana.ruiz@example.com")]
    [InlineData("ana ruiz@example.com", "anaruiz@example.com")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Email_normaliza_a_minusculas_sin_espacios(string? raw, string? expected) =>
        Assert.Equal(expected, InputSanitizer.Email(raw));
}

public class CodeSanitizingTests
{
    [Theory]
    [InlineData("aura10", "AURA10")]
    [InlineData(" verano-15 ", "VERANO-15")]
    [InlineData("pay#2026/001", "PAY2026001")]
    [InlineData("!!!", null)]
    public void Code_deja_alfanumerico_en_mayusculas(string raw, string? expected) =>
        Assert.Equal(expected, InputSanitizer.Code(raw));
}

public class ValidationAttributeTests
{
    [Theory]
    [InlineData("5512345678", true)]
    [InlineData("55 1234 5678", true)]
    [InlineData("+52 55 1234 5678", true)]
    [InlineData("551234567", false)]
    [InlineData("cinco cinco", false)]
    [InlineData("", true)]              // vacío lo decide [Required]
    [InlineData(null, true)]
    public void PhoneNumber_valida_diez_digitos(string? value, bool expected) =>
        Assert.Equal(expected, new PhoneNumberAttribute().IsValid(value));

    [Theory]
    [InlineData("ana@example.com", true)]
    [InlineData("ana.ruiz+hotel@sub.example.com.mx", true)]
    [InlineData("ana@example", false)]          // dominio sin punto
    [InlineData("ana@@example.com", false)]     // dos arrobas
    [InlineData("@example.com", false)]         // sin parte local
    [InlineData("ana@example.c", false)]        // TLD de una letra
    [InlineData("ana..ruiz@example.com", false)]
    [InlineData("", true)]
    public void Email_es_mas_estricto_que_el_de_DataAnnotations(string? value, bool expected) =>
        Assert.Equal(expected, new EmailAttribute().IsValid(value));

    [Theory]
    [InlineData("María José", true)]
    [InlineData("A", false)]                    // por debajo del mínimo
    [InlineData("Ana123", false)]               // el saneado lo cambiaría
    [InlineData("Ana <b>", false)]
    [InlineData("", true)]
    public void PersonName_rechaza_lo_que_tendria_que_sanearse(string? value, bool expected) =>
        Assert.Equal(expected, new PersonNameAttribute().IsValid(value));
}

public class InternationalPhoneTests
{
    private static PhoneCountry Mx => PhoneCountries.Find("MX");
    private static PhoneCountry Us => PhoneCountries.Find("US");
    private static PhoneCountry Es => PhoneCountries.Find("ES");
    private static PhoneCountry Other => PhoneCountries.Other;

    [Fact]
    public void Cada_pais_impone_su_longitud()
    {
        Assert.True(InputSanitizer.IsCompletePhone("5512345678", Mx));   // 10
        Assert.False(InputSanitizer.IsCompletePhone("551234567", Mx));   // 9

        Assert.True(InputSanitizer.IsCompletePhone("3055550123", Us));   // 10
        Assert.True(InputSanitizer.IsCompletePhone("612345678", Es));    // 9
        Assert.False(InputSanitizer.IsCompletePhone("61234567", Es));    // 8
    }

    [Fact]
    public void Un_numero_valido_en_un_pais_puede_no_serlo_en_otro()
    {
        // 9 dígitos: bien en España, corto en México.
        Assert.True(InputSanitizer.IsCompletePhone("612345678", Es));
        Assert.False(InputSanitizer.IsCompletePhone("612345678", Mx));
    }

    [Theory]
    [InlineData("MX", "+52 55 1234 5678", "5512345678")]
    [InlineData("US", "+1 305 555 0123", "3055550123")]
    [InlineData("ES", "+34 612 345 678", "612345678")]
    [InlineData("MX", "+521 55 1234 5678", "5512345678")]   // el 1 heredado
    public void Se_quita_la_lada_si_la_pegan_dentro(string iso, string raw, string expected) =>
        Assert.Equal(expected, InputSanitizer.Phone(raw, PhoneCountries.Find(iso)));

    [Theory]
    [InlineData("MX", "5512345678", "55 1234 5678")]
    [InlineData("US", "3055550123", "305 555 0123")]
    [InlineData("ES", "612345678", "612 345 678")]
    public void FormatPhone_agrupa_segun_el_pais(string iso, string raw, string expected) =>
        Assert.Equal(expected, InputSanitizer.FormatPhone(raw, PhoneCountries.Find(iso)));

    [Fact]
    public void Los_enlaces_llevan_la_lada_del_pais_elegido()
    {
        Assert.Equal("+525512345678", InputSanitizer.PhoneE164("5512345678", Mx));
        Assert.Equal("+13055550123", InputSanitizer.PhoneE164("3055550123", Us));
        Assert.Equal("13055550123", InputSanitizer.PhoneForWhatsApp("3055550123", Us));
    }

    [Fact]
    public void El_pais_comodin_no_produce_enlaces()
    {
        // Sin lada no se puede armar un número internacional.
        Assert.True(InputSanitizer.IsCompletePhone("123456789", Other));
        Assert.Equal("", InputSanitizer.PhoneE164("123456789", Other));
        Assert.Equal("", InputSanitizer.PhoneForWhatsApp("123456789", Other));
    }

    [Fact]
    public void Un_iso_desconocido_cae_en_el_pais_por_defecto()
    {
        Assert.Equal(PhoneCountries.DefaultIso, PhoneCountries.Find("inventado").Iso);
        Assert.Equal(PhoneCountries.DefaultIso, PhoneCountries.Find(null).Iso);
    }

    [Fact]
    public void Las_agrupaciones_del_catalogo_cuadran_con_sus_longitudes()
    {
        foreach (var country in PhoneCountries.All)
        {
            if (country.GroupSizes.Count == 0)
                continue;

            var total = country.GroupSizes.Sum();

            // Si no cuadra, FormatPhone nunca agruparía y el formato sería ruido.
            Assert.True(
                total >= country.MinDigits && total <= country.MaxDigits,
                $"{country.Iso}: la agrupación suma {total}, fuera de {country.DigitsHint}.");

            if (country.AltGroupSizes.Count == 0)
                continue;

            var alt = country.AltGroupSizes.Sum();
            Assert.True(
                alt >= country.MinDigits && alt <= country.MaxDigits,
                $"{country.Iso}: la agrupación alternativa suma {alt}, fuera de {country.DigitsHint}.");
        }
    }

    [Fact]
    public void El_validador_usa_el_pais_de_la_propiedad_hermana()
    {
        var espanol = new GuestForm { Phone = "612345678", Country = "ES" };
        var mexicano = new GuestForm { Phone = "612345678", Country = "MX" };

        Assert.Empty(Validate(espanol));
        Assert.NotEmpty(Validate(mexicano));
    }

    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    private sealed class GuestForm
    {
        [PhoneNumber(CountryProperty = nameof(Country))]
        public string? Phone { get; set; }

        public string? Country { get; set; }
    }
}

public class EmailJunkTests
{
    /// <summary>El texto exacto que se coló en el formulario antes del arreglo.</summary>
    private const string Junk =
        "$%^$&^%&%^&$%#$%@#$@#$@#$@#$!@#!$#%$%^$%^&%^$*^&*^%&*%^&*&^%*&(&^*(^*&(^&*(^&*(*&(&*^(&*(^*%^&*%^&*%^&8";

    [Fact]
    public void La_basura_de_simbolos_no_sobrevive_al_saneado()
    {
        var cleaned = InputSanitizer.Email(Junk);

        // Solo quedan los caracteres de la lista blanca y una sola arroba.
        Assert.Equal("@8", cleaned);
        Assert.DoesNotContain('$', cleaned!);
        Assert.DoesNotContain('%', cleaned!);
        Assert.Equal(1, cleaned!.Count(c => c == '@'));
    }

    [Fact]
    public void La_basura_de_simbolos_no_pasa_la_validacion() =>
        Assert.False(new EmailAttribute().IsValid(Junk));

    [Theory]
    [InlineData("ana$ruiz@example.com")]     // símbolo fuera de la lista blanca
    [InlineData("ana@@example.com")]         // dos arrobas
    [InlineData("ana ruiz@example.com")]     // espacio en medio
    [InlineData("ana<script>@example.com")]
    public void Un_correo_que_habria_que_sanear_se_rechaza(string value) =>
        Assert.False(new EmailAttribute().IsValid(value));

    [Theory]
    [InlineData("ana.ruiz@example.com")]
    [InlineData("ana+hotel@sub.example.com.mx")]
    [InlineData("ana_ruiz-99@example.co")]
    [InlineData("Ana.Ruiz@Example.COM")]     // las mayúsculas sí se perdonan
    public void Un_correo_normal_pasa(string value) =>
        Assert.True(new EmailAttribute().IsValid(value));
}

public class MexicanGroupingTests
{
    private static PhoneCountry Mx => PhoneCountries.Find("MX");

    [Theory]
    [InlineData("5512345678", "55 1234 5678")]   // CDMX, lada de 2
    [InlineData("5612345678", "56 1234 5678")]   // CDMX
    [InlineData("8112345678", "81 1234 5678")]   // Monterrey
    [InlineData("3312345678", "33 1234 5678")]   // Guadalajara
    [InlineData("9981234567", "998 123 4567")]   // Cancún, lada de 3
    [InlineData("2400028511", "240 002 8511")]   // el caso que salía partido mal
    public void Las_ciudades_grandes_agrupan_distinto_al_resto(string raw, string expected) =>
        Assert.Equal(expected, InputSanitizer.FormatPhone(raw, Mx));

    [Fact]
    public void Las_dos_agrupaciones_suman_los_mismos_digitos()
    {
        // Si una de las dos no sumara 10, esos números saldrían sin formato.
        Assert.Equal(10, Mx.GroupSizes.Sum());
        Assert.Equal(10, Mx.AltGroupSizes.Sum());
    }
}
