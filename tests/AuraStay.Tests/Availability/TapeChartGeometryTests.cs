using AuraStay.Web.Features.Hospitality.Availability.Models;
using Xunit;

namespace AuraStay.Tests.Availability;

/// <summary>
/// La colocación de barras es la única parte de la vista con aritmética de
/// verdad, y la que rompe el calendario si se equivoca en medio día.
/// </summary>
public class TapeChartGeometryTests
{
    private static readonly DateOnly Window = new(2026, 11, 24);
    private const int Days = 14;

    private static (double Offset, double Width, bool ClippedStart, bool ClippedEnd) Place(
        int fromOffset, int toOffset, int days = Days)
    {
        var geo = TapeSegment.Place(
            Window.AddDays(fromOffset), Window.AddDays(toOffset), Window, days);

        Assert.NotNull(geo);
        return geo!.Value;
    }

    [Fact]
    public void Una_estancia_arranca_y_acaba_a_media_celda()
    {
        // Entra el día 3 de la ventana, sale el 6: tres noches.
        var geo = Place(3, 6);

        Assert.Equal(3.5, geo.Offset);
        Assert.Equal(3.0, geo.Width);
        Assert.False(geo.ClippedStart);
        Assert.False(geo.ClippedEnd);
    }

    [Fact]
    public void Entrada_y_salida_el_mismo_dia_se_tocan_sin_encimarse()
    {
        // Este es el detalle de UX hotelera que justifica las medias celdas:
        // quien sale el día 6 ocupa la mitad izquierda de esa columna y quien
        // entra el 6 la mitad derecha.
        var saliente = Place(3, 6);
        var entrante = Place(6, 9);

        var finDelSaliente = saliente.Offset + saliente.Width;

        Assert.Equal(finDelSaliente, entrante.Offset);
        Assert.Equal(6.5, entrante.Offset);
    }

    [Fact]
    public void Una_sola_noche_ocupa_una_columna_entera_a_caballo()
    {
        var geo = Place(5, 6);

        // De la mitad del 5 a la mitad del 6: visualmente una celda de ancho,
        // pero montada entre dos columnas.
        Assert.Equal(5.5, geo.Offset);
        Assert.Equal(1.0, geo.Width);
    }

    [Fact]
    public void Lo_que_empieza_antes_de_la_ventana_se_recorta_por_la_izquierda()
    {
        var geo = Place(-5, 2);

        Assert.Equal(0, geo.Offset);
        Assert.Equal(2.5, geo.Width);
        Assert.True(geo.ClippedStart);
        Assert.False(geo.ClippedEnd);
    }

    [Fact]
    public void Lo_que_acaba_despues_de_la_ventana_se_recorta_por_la_derecha()
    {
        var geo = Place(11, 20);

        Assert.Equal(11.5, geo.Offset);
        Assert.Equal(Days - 11.5, geo.Width);
        Assert.False(geo.ClippedStart);
        Assert.True(geo.ClippedEnd);
    }

    [Fact]
    public void Una_estancia_que_cruza_toda_la_ventana_se_recorta_por_los_dos_lados()
    {
        var geo = Place(-10, 30);

        Assert.Equal(0, geo.Offset);
        Assert.Equal(Days, geo.Width);
        Assert.True(geo.ClippedStart);
        Assert.True(geo.ClippedEnd);
    }

    [Theory]
    [InlineData(-30, -10)]   // termina mucho antes
    [InlineData(40, 50)]     // empieza mucho después
    public void Lo_que_no_toca_la_ventana_no_se_dibuja(int from, int to) =>
        Assert.Null(TapeSegment.Place(Window.AddDays(from), Window.AddDays(to), Window, Days));

    [Fact]
    public void Un_checkout_el_primer_dia_visible_asoma_media_celda()
    {
        // Sale el día 0: solo se ve la mitad izquierda de la primera columna.
        var geo = Place(-3, 0);

        Assert.Equal(0, geo.Offset);
        Assert.Equal(0.5, geo.Width);
        Assert.True(geo.ClippedStart);
    }

    [Fact]
    public void Un_checkin_el_ultimo_dia_visible_asoma_media_celda()
    {
        var geo = Place(Days - 1, Days + 3);

        Assert.Equal(Days - 0.5, geo.Offset);
        Assert.Equal(0.5, geo.Width);
        Assert.True(geo.ClippedEnd);
    }

    [Fact]
    public void Un_tramo_sin_noches_no_se_dibuja()
    {
        // from == to no es una estancia: no hay nada que ocupar.
        Assert.Null(TapeSegment.Place(Window.AddDays(4), Window.AddDays(4), Window, Days));
    }

    [Fact]
    public void Una_salida_justo_al_empezar_la_ventana_no_deja_rastro()
    {
        // Check-out el día anterior al primero visible: la barra acabaría en
        // -0.5, fuera de cuadro.
        Assert.Null(TapeSegment.Place(Window.AddDays(-4), Window.AddDays(-1), Window, Days));
    }

    [Theory]
    [InlineData(7)]
    [InlineData(14)]
    [InlineData(30)]
    public void El_ancho_nunca_se_sale_de_la_ventana(int days)
    {
        // Barrido: ningún tramo, por largo que sea, puede pintar fuera.
        for (var from = -40; from < days + 40; from++)
        {
            for (var length = 1; length <= 45; length++)
            {
                var geo = TapeSegment.Place(
                    Window.AddDays(from), Window.AddDays(from + length), Window, days);

                if (geo is null)
                    continue;

                Assert.True(geo.Value.Offset >= 0, $"offset {geo.Value.Offset} < 0");
                Assert.True(geo.Value.Width > 0, $"ancho {geo.Value.Width} <= 0");
                Assert.True(
                    geo.Value.Offset + geo.Value.Width <= days,
                    $"[{from}, {from + length}) se sale: {geo.Value.Offset}+{geo.Value.Width} > {days}");
            }
        }
    }
}
