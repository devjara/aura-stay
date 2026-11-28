using AuraStay.Web.Features.Hospitality.RateRules.Models;
using Xunit;
using D = AuraStay.Web.Common.Domain;

namespace AuraStay.Tests.RateRules;

/// <summary>
/// El puente entre la máscara de días del modelo de vista
/// (<see cref="RuleDays"/>) y la de la tabla
/// (<see cref="D.RuleDaysMask"/>).
/// </summary>
/// <remarks>
/// <para>
/// <b>Por qué existe este archivo.</b> <c>RateRuleService</c> traduce las dos
/// máscaras con un cast —<c>(RuleDays)(byte)row.DaysOfWeekMask</c>— apoyándose
/// en que las dos ponen el lunes en el bit 0. Es cierto hoy, y es una
/// suposición que <b>ningún compilador vigila</b>: son dos enumeraciones
/// independientes, en dos ensamblados de ideas distintas, y reordenar
/// cualquiera de las dos seguiría compilando sin un warning.
/// </para>
/// <para>
/// Lo que pasaría es que las reglas empezarían a cobrar en días distintos de
/// los que gerencia marcó en la pantalla: un recargo de fin de semana aplicado
/// de lunes a miércoles. Es la misma familia de fallo que los dos
/// <c>* 0.3m</c> del modal de alta y que la insignia «finde» que no coincidía
/// con su propia fila —dos cuentas válidas, una sola correcta—, y la única
/// defensa posible es una prueba que ate los valores.
/// </para>
/// </remarks>
public class RateRuleMaskMappingTests
{
    public static TheoryData<RuleDays, D.RuleDaysMask> EquivalentDays() => new()
    {
        { RuleDays.None, D.RuleDaysMask.None },
        { RuleDays.Monday, D.RuleDaysMask.Monday },
        { RuleDays.Tuesday, D.RuleDaysMask.Tuesday },
        { RuleDays.Wednesday, D.RuleDaysMask.Wednesday },
        { RuleDays.Thursday, D.RuleDaysMask.Thursday },
        { RuleDays.Friday, D.RuleDaysMask.Friday },
        { RuleDays.Saturday, D.RuleDaysMask.Saturday },
        { RuleDays.Sunday, D.RuleDaysMask.Sunday },
        { RuleDays.All, D.RuleDaysMask.All }
    };

    [Theory]
    [MemberData(nameof(EquivalentDays))]
    public void Cada_dia_vale_lo_mismo_en_las_dos_mascaras(RuleDays model, D.RuleDaysMask row)
    {
        Assert.Equal((byte)row, (byte)model);
    }

    [Theory]
    [MemberData(nameof(EquivalentDays))]
    public void El_viaje_de_ida_y_vuelta_conserva_el_valor(RuleDays model, D.RuleDaysMask row)
    {
        var toRow = (D.RuleDaysMask)(byte)model;
        var backToModel = (RuleDays)(byte)toRow;

        Assert.Equal(row, toRow);
        Assert.Equal(model, backToModel);
    }

    /// <summary>
    /// Los dos atajos del formulario, que son máscaras compuestas y no un bit.
    /// </summary>
    /// <remarks>
    /// <c>FridayToSunday</c> no existe en la enumeración de la tabla: allí se
    /// guarda como la suma de los tres bits. Es el caso donde un
    /// desplazamiento pasaría más desapercibido, porque el valor sigue siendo
    /// «tres días» y solo cambian cuáles.
    /// </remarks>
    [Fact]
    public void Los_atajos_del_formulario_suman_los_bits_que_dicen()
    {
        Assert.Equal(
            (byte)(D.RuleDaysMask.Friday | D.RuleDaysMask.Saturday | D.RuleDaysMask.Sunday),
            (byte)RuleDays.FridayToSunday);

        Assert.Equal(
            (byte)(D.RuleDaysMask.Monday | D.RuleDaysMask.Tuesday
                 | D.RuleDaysMask.Wednesday | D.RuleDaysMask.Thursday),
            (byte)RuleDays.MondayToThursday);
    }

    /// <summary>
    /// <c>All</c> son los siete días y nada más, en las dos.
    /// </summary>
    /// <remarks>
    /// Un octavo bit encendido en cualquiera de las dos pasaría el resto de
    /// las comprobaciones: <c>All</c> seguiría conteniendo los siete días y el
    /// cast seguiría dando el mismo número. Lo que rompería es la igualdad de
    /// una regla leída de la base con la que se escribió.
    /// </remarks>
    [Fact]
    public void All_son_exactamente_los_siete_dias()
    {
        Assert.Equal(0b0111_1111, (byte)RuleDays.All);
        Assert.Equal(0b0111_1111, (byte)D.RuleDaysMask.All);
    }

    /// <summary>
    /// El bit 0 es el lunes en las dos, que es la suposición de fondo.
    /// </summary>
    /// <remarks>
    /// Se comprueba contra <c>DayOfWeek</c>, que empieza en domingo: es el
    /// desplazamiento que hay que corregir y el que ya se equivocó una vez en
    /// la insignia de fin de semana.
    /// </remarks>
    [Fact]
    public void El_bit_cero_es_lunes_y_no_domingo()
    {
        Assert.Equal(1, (byte)RuleDays.Monday);
        Assert.Equal(1, (byte)D.RuleDaysMask.Monday);
        Assert.Equal(1, (byte)D.RuleDaysMaskExtensions.Of(DayOfWeek.Monday));

        Assert.Equal(64, (byte)RuleDays.Sunday);
        Assert.Equal(64, (byte)D.RuleDaysMask.Sunday);
        Assert.Equal(64, (byte)D.RuleDaysMaskExtensions.Of(DayOfWeek.Sunday));
    }

    /// <summary>
    /// Los siete días de .NET caen en el bit que les toca, uno por uno.
    /// </summary>
    [Theory]
    [InlineData(DayOfWeek.Monday, 1)]
    [InlineData(DayOfWeek.Tuesday, 2)]
    [InlineData(DayOfWeek.Wednesday, 4)]
    [InlineData(DayOfWeek.Thursday, 8)]
    [InlineData(DayOfWeek.Friday, 16)]
    [InlineData(DayOfWeek.Saturday, 32)]
    [InlineData(DayOfWeek.Sunday, 64)]
    public void Cada_dia_de_dotnet_cae_en_su_bit(DayOfWeek day, int expected)
    {
        Assert.Equal(expected, (byte)D.RuleDaysMaskExtensions.Of(day));

        // Y el modelo contesta "sí cubre" para ese mismo día cuando su único
        // bit encendido es ese. Esto ata las dos máscaras al predicado que de
        // verdad decide si una noche se cobra.
        var onlyThatDay = (RuleDays)expected;
        Assert.True(onlyThatDay.Includes(day));
    }
}
