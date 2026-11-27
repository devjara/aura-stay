using AuraStay.Web.Features.Hospitality.Properties.Models;
using Xunit;

namespace AuraStay.Tests.Properties;

/// <summary>
/// Los derivados de los ajustes de la propiedad. De estas cuentas cuelgan el
/// resumen de la derecha, el aviso de la ventana de limpieza y el enlace de
/// WhatsApp que verán las cuatro pieles públicas.
/// </summary>
public class PropertySettingsTests
{
    private static PropertySettings Make(
        decimal tax = 16m,
        decimal deposit = 30m,
        TimeOnly? checkIn = null,
        TimeOnly? checkOut = null,
        bool whatsApp = true,
        string? number = "5215512345678") => new()
    {
        Id = Guid.NewGuid(),
        Name = "Aura Cabañas",
        Slug = "aura-cabanas",
        ThemeKey = "aura-cabanas",
        Currency = "MXN",
        Language = "es",
        CheckInTime = checkIn ?? new TimeOnly(15, 0),
        CheckOutTime = checkOut ?? new TimeOnly(12, 0),
        TaxRatePercent = tax,
        DepositPercent = deposit,
        WhatsAppEnabled = whatsApp,
        WhatsAppNumber = number
    };

    // ───────────────────── Porcentajes ─────────────────────

    /// <summary>
    /// La columna guarda 16, no 0,16.
    /// </summary>
    /// <remarks>
    /// Es la confusión que más caro sale de este formulario: guardar el factor
    /// en vez del porcentaje cobraría un 0,16 % de impuesto y nadie lo notaría
    /// hasta cuadrar caja. <c>BookingService</c> divide entre 100 al leer, y
    /// esta propiedad hace lo mismo para el resumen.
    /// </remarks>
    [Theory]
    [InlineData(16, 0.16)]
    [InlineData(0, 0)]
    [InlineData(100, 1)]
    [InlineData(8.5, 0.085)]
    public void El_impuesto_se_guarda_en_porciento_y_se_usa_como_factor(
        decimal percent, decimal expected)
    {
        Assert.Equal(expected, Make(tax: percent).TaxRate);
    }

    [Theory]
    [InlineData(30, 10_000, 3_000)]
    [InlineData(50, 10_000, 5_000)]
    [InlineData(0, 10_000, 0)]
    public void El_anticipo_se_calcula_sobre_el_total(
        decimal percent, decimal total, decimal expected)
    {
        Assert.Equal(expected, Make(deposit: percent).DepositFor(total));
    }

    /// <summary>El anticipo se redondea a dos decimales, como el dinero.</summary>
    [Fact]
    public void El_anticipo_se_redondea_a_centimos()
    {
        var deposit = Make(deposit: 33m).DepositFor(1_000.01m);

        Assert.Equal(330m, deposit);
        Assert.Equal(deposit, Math.Round(deposit, 2));
    }

    // ───────────────────── Ventana de limpieza ─────────────────────

    /// <summary>
    /// El horario normal deja hueco entre la salida y la entrada.
    /// </summary>
    [Fact]
    public void Salida_antes_que_entrada_deja_ventana_de_limpieza()
    {
        var s = Make(checkIn: new TimeOnly(15, 0), checkOut: new TimeOnly(12, 0));

        Assert.True(s.HasTurnoverWindow);
        Assert.Equal(180, s.TurnoverMinutes);
    }

    /// <summary>
    /// Si la entrada se adelanta por delante de la salida, no hay ventana.
    /// </summary>
    /// <remarks>
    /// No es un dato inválido —el hotel puede querer eso— pero es la clase de
    /// cosa que se teclea al revés sin notarlo, y el único sitio donde se ve
    /// es leyendo las dos horas juntas. Por eso la pantalla lo avisa.
    /// </remarks>
    [Fact]
    public void Entrada_antes_que_salida_se_detecta_como_sin_ventana()
    {
        var s = Make(checkIn: new TimeOnly(10, 0), checkOut: new TimeOnly(12, 0));

        Assert.False(s.HasTurnoverWindow);
        Assert.True(s.TurnoverMinutes < 0);
    }

    [Fact]
    public void Entrada_y_salida_a_la_misma_hora_tampoco_dejan_ventana()
    {
        var s = Make(checkIn: new TimeOnly(12, 0), checkOut: new TimeOnly(12, 0));

        Assert.False(s.HasTurnoverWindow);
        Assert.Equal(0, s.TurnoverMinutes);
    }

    [Fact]
    public void Las_horas_se_pintan_en_formato_de_24_horas()
    {
        var s = Make(checkIn: new TimeOnly(15, 0), checkOut: new TimeOnly(9, 30));

        Assert.Equal("15:00", s.CheckInLabel);
        Assert.Equal("09:30", s.CheckOutLabel);
    }

    // ───────────────────── Enlace de WhatsApp ─────────────────────

    [Fact]
    public void El_enlace_de_whatsapp_sale_del_numero_guardado()
    {
        Assert.Equal("https://wa.me/5215512345678", Make().WhatsAppLink);
    }

    /// <summary>
    /// Apagado no hay enlace, aunque el número siga guardado.
    /// </summary>
    /// <remarks>
    /// El switch no borra el número a propósito: lo normal es apagar el
    /// concierge una temporada, no cambiar de teléfono. Lo que no puede pasar
    /// es que el enlace siga saliendo.
    /// </remarks>
    [Fact]
    public void Apagado_no_hay_enlace_aunque_quede_el_numero()
    {
        Assert.Null(Make(whatsApp: false, number: "5215512345678").WhatsAppLink);
    }

    /// <summary>
    /// Un número a medio teclear no produce un enlace roto.
    /// </summary>
    /// <remarks>
    /// Un <c>wa.me/521</c> fallaría en las cuatro pieles públicas, que es
    /// donde nadie lo vería fallar.
    /// </remarks>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("521")]
    [InlineData("5215")]
    public void Un_numero_incompleto_no_produce_enlace(string? number)
    {
        Assert.Null(Make(whatsApp: true, number: number).WhatsAppLink);
    }

    // ───────────────────── Catálogos cerrados ─────────────────────

    /// <summary>
    /// Las cuatro pieles del SPEC, ni una más.
    /// </summary>
    /// <remarks>
    /// El <c>ThemeKey</c> decide qué sitio público se sirve. Una errata no da
    /// un error: da una propiedad que no resuelve a ninguna piel, y eso solo
    /// se ve cuando el sitio no carga.
    /// </remarks>
    [Theory]
    [InlineData("aura-cabanas")]
    [InlineData("auralps-beach")]
    [InlineData("aurea")]
    [InlineData("coastal-almanac")]
    public void Las_cuatro_pieles_del_spec_son_validas(string key)
    {
        Assert.True(PropertyThemes.IsKnown(key));
    }

    [Theory]
    [InlineData("aura cabanas")]
    [InlineData("AURA-CABANAS")]
    [InlineData("otra-piel")]
    [InlineData("")]
    [InlineData(null)]
    public void Cualquier_otra_piel_se_rechaza(string? key)
    {
        Assert.False(PropertyThemes.IsKnown(key));
    }

    [Fact]
    public void El_spec_tiene_exactamente_cuatro_pieles()
    {
        Assert.Equal(4, PropertyThemes.All.Count);
    }

    [Fact]
    public void Una_piel_desconocida_se_pinta_tal_cual_en_vez_de_en_blanco()
    {
        // Si la base trae un valor viejo, el selector tiene que enseñar algo
        // antes que un hueco: un desplegable vacío no dice qué hay guardado.
        Assert.Equal("piel-vieja", PropertyThemes.LabelFor("piel-vieja"));
        Assert.Equal("Aura Cabañas", PropertyThemes.LabelFor("aura-cabanas"));
        Assert.Equal("—", PropertyThemes.LabelFor(null));
    }

    [Theory]
    [InlineData("MXN", true)]
    [InlineData("USD", true)]
    [InlineData("EUR", true)]
    [InlineData("mxn", false)]
    [InlineData("GBP", false)]
    public void La_moneda_se_valida_contra_el_catalogo(string code, bool expected)
    {
        Assert.Equal(expected, PropertyCurrencies.IsKnown(code));
    }

    /// <summary>
    /// Los códigos caben en sus columnas de longitud fija.
    /// </summary>
    /// <remarks>
    /// <c>DefaultCurrency</c> es <c>CHAR(3)</c> y <c>DefaultLanguage</c> es
    /// <c>CHAR(2)</c>. Un código más largo se truncaría en la base, y uno más
    /// corto volvería rellenado con espacios y no casaría con ninguna opción
    /// del desplegable.
    /// </remarks>
    [Fact]
    public void Los_codigos_caben_exactos_en_sus_columnas()
    {
        Assert.All(PropertyCurrencies.All, c => Assert.Equal(3, c.Code.Length));
        Assert.All(PropertyLanguages.All, l => Assert.Equal(2, l.Code.Length));
    }

    [Fact]
    public void La_plantilla_cabe_en_su_columna()
    {
        Assert.All(PropertyThemes.All, t => Assert.InRange(t.Key.Length, 1, 50));
    }

    // ───────────────────── El cartel de «qué está conectado» ─────────────────────

    /// <summary>
    /// Los cuatro ajustes que el panel consume hoy están marcados como tales.
    /// </summary>
    /// <remarks>
    /// <b>Este test es el que mantiene honesta a la pantalla.</b> El impuesto,
    /// el anticipo, el horario y el switch de WhatsApp los lee
    /// <c>BookingService</c> de verdad; si alguien los desconectara sin tocar
    /// esta lista, el resumen seguiría prometiendo que funcionan.
    /// </remarks>
    [Fact]
    public void Lo_que_el_panel_usa_esta_marcado_como_en_uso()
    {
        Assert.Equal(AppliedFields.Live, AppliedFields.TaxState);
        Assert.Equal(AppliedFields.Live, AppliedFields.DepositState);
        Assert.Equal(AppliedFields.Live, AppliedFields.TimesState);
        Assert.Equal(AppliedFields.Live, AppliedFields.WhatsAppState);
    }

    /// <summary>
    /// Lo que todavía no hace nada está marcado como tal.
    /// </summary>
    /// <remarks>
    /// El día que se conecten —localización, pieles públicas, multi-moneda—
    /// esta prueba falla, y falla a propósito: es el recordatorio de que la
    /// pantalla sigue diciendo que no funcionan.
    /// </remarks>
    [Fact]
    public void Lo_que_aun_no_hace_nada_no_se_anuncia_como_en_uso()
    {
        Assert.Equal(AppliedFields.Stored, AppliedFields.LanguageState);
        Assert.Equal(AppliedFields.Stored, AppliedFields.ThemeState);
        Assert.Equal(AppliedFields.Stored, AppliedFields.IdentityState);

        // La moneda viaja en el modelo de la reserva pero no cambia el
        // formato, que sigue fijado a es-MX en Money.Culture.
        Assert.Equal(AppliedFields.Partial, AppliedFields.CurrencyState);
    }

    [Fact]
    public void Los_tres_estados_se_distinguen_en_texto_y_en_color()
    {
        string[] states = [AppliedFields.Live, AppliedFields.Partial, AppliedFields.Stored];

        Assert.Equal(3, states.Select(AppliedFields.Label).Distinct().Count());
        Assert.Equal(3, states.Select(AppliedFields.BadgeClass).Distinct().Count());
    }
}
