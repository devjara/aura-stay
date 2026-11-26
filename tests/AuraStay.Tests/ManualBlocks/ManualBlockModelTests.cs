using AuraStay.Web.Features.Hospitality.Availability.Models;
using Xunit;

namespace AuraStay.Tests.ManualBlocks;

/// <summary>
/// Aritmética del bloqueo: fase y noches recortadas. Son dos cuentas que
/// gobiernan la pill de estado, el botón de liberar y el KPI de inventario
/// perdido, así que se prueban sin servicio ni navegador de por medio.
/// </summary>
public class ManualBlockModelTests
{
    private static readonly DateOnly Today = new(2026, 11, 25);

    private static ManualBlock Block(DateOnly from, DateOnly to) => new()
    {
        Id = Guid.NewGuid(),
        UnitName = "Suite Poniente",
        From = from,
        To = to,
        Kind = BlockKind.Maintenance,
        CreatedOn = from.AddDays(-3),
        CreatedBy = "Marco Ibarra"
    };

    [Fact]
    public void Un_bloqueo_que_empieza_manana_esta_proximo()
    {
        var block = Block(Today.AddDays(1), Today.AddDays(4));

        Assert.Equal(BlockPhase.Upcoming, block.Phase(Today));
    }

    [Fact]
    public void Un_bloqueo_que_empieza_hoy_ya_esta_en_curso()
    {
        var block = Block(Today, Today.AddDays(2));

        Assert.Equal(BlockPhase.InProgress, block.Phase(Today));
    }

    [Fact]
    public void Un_bloqueo_que_cubre_hoy_por_dentro_esta_en_curso()
    {
        var block = Block(Today.AddDays(-2), Today.AddDays(3));

        Assert.Equal(BlockPhase.InProgress, block.Phase(Today));
    }

    /// <summary>
    /// El caso que se presta a error: con <c>To</c> exclusivo, un bloqueo que
    /// libera hoy ya terminó —la unidad se puede vender esta noche—, así que
    /// el corte es <c>To &lt;= today</c>. Si fuera <c>To &lt; today</c>, la
    /// tabla diría "En curso" de algo que recepción ya puede vender.
    /// </summary>
    [Fact]
    public void Un_bloqueo_que_libera_hoy_cuenta_como_finalizado()
    {
        var block = Block(Today.AddDays(-3), Today);

        Assert.Equal(BlockPhase.Finished, block.Phase(Today));
        Assert.False(block.CoversNight(Today));
    }

    [Fact]
    public void Un_bloqueo_pasado_esta_finalizado()
    {
        var block = Block(Today.AddDays(-9), Today.AddDays(-6));

        Assert.Equal(BlockPhase.Finished, block.Phase(Today));
    }

    [Fact]
    public void Las_noches_dentro_de_la_ventana_se_recortan_por_los_dos_bordes()
    {
        // 28 oct – 3 nov: seis noches, de las que solo dos caen en noviembre.
        var block = Block(new DateOnly(2026, 10, 28), new DateOnly(2026, 11, 3));

        var november = block.NightsWithin(new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 1));
        var october = block.NightsWithin(new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 1));

        Assert.Equal(6, block.Nights);
        Assert.Equal(2, november);
        Assert.Equal(4, october);

        // Lo repartido suma el total: ni se pierde ni se cuenta dos veces.
        Assert.Equal(block.Nights, november + october);
    }

    [Fact]
    public void Un_bloqueo_fuera_de_la_ventana_no_aporta_noches()
    {
        var block = Block(new DateOnly(2026, 9, 2), new DateOnly(2026, 9, 5));

        Assert.Equal(0, block.NightsWithin(new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 1)));
    }

    [Fact]
    public void Un_bloqueo_contenido_en_la_ventana_aporta_todas_sus_noches()
    {
        var block = Block(new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 14));

        Assert.Equal(4, block.NightsWithin(new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 1)));
    }
}
