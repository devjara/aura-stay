using AuraStay.Web.Features.Hospitality.RateRules.Models;
using Xunit;

namespace AuraStay.Tests.RateRules;

/// <summary>
/// Aritmética de una regla suelta: vigencia inclusiva, máscara de días,
/// noches cubiertas y comparación contra la base. Son las cuentas de las que
/// cuelgan la pill de estado, los chips y el micro-dato de la tabla.
/// </summary>
public class RateRuleModelTests
{
    private static readonly DateOnly Today = new(2026, 11, 25); // miércoles

    private static RateRule Rule(
        DateOnly from,
        DateOnly through,
        RuleDays days = RuleDays.All,
        decimal rate = 1000m,
        int priority = 1,
        bool active = true) => new()
    {
        Id = Guid.NewGuid(),
        Name = "Prueba",
        UnitName = "Suite Aura",
        From = from,
        Through = through,
        Days = days,
        RatePerNight = rate,
        Priority = priority,
        IsActive = active,
        CreatedOn = Today
    };

    /// <summary>
    /// El punto que distingue una regla de una estancia: la última noche
    /// <b>entra</b>. En reservas y bloqueos el extremo final es la salida y no
    /// se duerme; aquí sí, y de eso depende cobrar una noche de más o de menos.
    /// </summary>
    [Fact]
    public void La_vigencia_incluye_la_ultima_noche()
    {
        var rule = Rule(new DateOnly(2026, 12, 18), new DateOnly(2027, 1, 5));

        Assert.True(rule.SpanContains(new DateOnly(2027, 1, 5)));
        Assert.False(rule.SpanContains(new DateOnly(2027, 1, 6)));
        Assert.True(rule.SpanContains(new DateOnly(2026, 12, 18)));
        Assert.False(rule.SpanContains(new DateOnly(2026, 12, 17)));

        // 18 dic a 5 ene, los dos incluidos: 19 noches.
        Assert.Equal(19, rule.SpanNights);
    }

    [Fact]
    public void Una_regla_de_una_sola_noche_mide_una_noche()
    {
        var rule = Rule(Today, Today);

        Assert.Equal(1, rule.SpanNights);
        Assert.Equal(1, rule.CoveredNights);
    }

    [Theory]
    [InlineData(RulePhase.Expired, -20, -2)]
    [InlineData(RulePhase.Current, -2, 5)]
    [InlineData(RulePhase.Upcoming, 10, 20)]
    public void La_fase_sale_de_la_vigencia(RulePhase expected, int fromOffset, int throughOffset)
    {
        var rule = Rule(Today.AddDays(fromOffset), Today.AddDays(throughOffset));

        Assert.Equal(expected, rule.Phase(Today));
    }

    /// <summary>
    /// Con la vigencia inclusiva, una regla que acaba hoy sigue vigente: cobra
    /// la noche de hoy. Si el corte fuera <c>Through &lt;= today</c> se daría
    /// por expirada una temporada que todavía está cobrando.
    /// </summary>
    [Fact]
    public void Una_regla_que_acaba_hoy_todavia_esta_vigente()
    {
        var rule = Rule(Today.AddDays(-5), Today);

        Assert.Equal(RulePhase.Current, rule.Phase(Today));
        Assert.True(rule.AppliesOn(Today));
    }

    /// <summary>
    /// La fase habla del rango de fechas; aplicar es otra pregunta. Una regla
    /// de solo viernes está "Vigente" un miércoles de su temporada y aun así no
    /// toca el precio esa noche. Confundirlas haría que el KPI de vigentes hoy
    /// contara reglas que hoy no cobran.
    /// </summary>
    [Fact]
    public void Estar_vigente_no_es_lo_mismo_que_aplicar_esta_noche()
    {
        var rule = Rule(Today.AddDays(-10), Today.AddDays(10), RuleDays.Friday);

        Assert.Equal(RulePhase.Current, rule.Phase(Today));   // miércoles
        Assert.False(rule.AppliesOn(Today));
        Assert.True(rule.AppliesOn(new DateOnly(2026, 11, 27))); // viernes
    }

    [Fact]
    public void Una_regla_apagada_no_aplica_nunca()
    {
        var rule = Rule(Today.AddDays(-5), Today.AddDays(5), active: false);

        Assert.True(rule.SpanContains(Today));
        Assert.False(rule.AppliesOn(Today));
    }

    [Fact]
    public void Las_noches_cubiertas_criban_la_vigencia_por_los_dias()
    {
        // Lunes 23 nov a domingo 29 nov: una semana entera.
        var week = Rule(new DateOnly(2026, 11, 23), new DateOnly(2026, 11, 29));

        Assert.Equal(7, week.SpanNights);
        Assert.Equal(7, week.CoveredNights);

        var weekend = week with { Days = RuleDays.FridayToSunday };
        Assert.Equal(7, weekend.SpanNights);
        Assert.Equal(3, weekend.CoveredNights);

        var weekdays = week with { Days = RuleDays.MondayToThursday };
        Assert.Equal(4, weekdays.CoveredNights);

        // Las dos máscaras complementarias cubren la semana sin repetir noche.
        Assert.Equal(week.CoveredNights, weekend.CoveredNights + weekdays.CoveredNights);
    }

    [Fact]
    public void La_mascara_de_dias_se_alterna_y_se_cuenta()
    {
        Assert.Equal(7, RuleDays.All.Count());
        Assert.Equal(3, RuleDays.FridayToSunday.Count());
        Assert.Equal(4, RuleDays.MondayToThursday.Count());
        Assert.Equal(0, RuleDays.None.Count());

        var days = RuleDays.All.Toggle(RuleDays.Monday);
        Assert.Equal(6, days.Count());
        Assert.False(days.Includes(DayOfWeek.Monday));

        Assert.Equal(RuleDays.All, days.Toggle(RuleDays.Monday));
    }

    [Fact]
    public void Los_dos_grupos_del_formulario_no_comparten_ningun_dia()
    {
        Assert.Equal(RuleDays.None, RuleDays.FridayToSunday & RuleDays.MondayToThursday);
        Assert.Equal(RuleDays.All, RuleDays.FridayToSunday | RuleDays.MondayToThursday);
    }

    /// <summary>
    /// El traslape necesita las dos condiciones. Comparar solo fechas daría un
    /// falso positivo diario entre una regla de fin de semana y otra de entre
    /// semana sobre el mismo trimestre, y un aviso que salta siempre deja de
    /// leerse.
    /// </summary>
    [Fact]
    public void Dos_reglas_con_fechas_cruzadas_y_dias_ajenos_no_se_pisan()
    {
        var weekend = Rule(Today, Today.AddDays(90), RuleDays.FridayToSunday);
        var weekdays = Rule(Today, Today.AddDays(90), RuleDays.MondayToThursday);

        Assert.False(weekend.Overlaps(weekdays));
        Assert.False(weekdays.Overlaps(weekend));
    }

    [Fact]
    public void Dos_reglas_con_fechas_cruzadas_y_algun_dia_comun_si_se_pisan()
    {
        var all = Rule(Today, Today.AddDays(30), RuleDays.All);
        var weekend = Rule(Today.AddDays(10), Today.AddDays(60), RuleDays.FridayToSunday);

        Assert.True(all.Overlaps(weekend));
        Assert.True(weekend.Overlaps(all));
    }

    [Fact]
    public void Dos_reglas_de_unidades_distintas_nunca_se_pisan()
    {
        var a = Rule(Today, Today.AddDays(30));
        var b = a with { Id = Guid.NewGuid(), UnitName = "Villa Arena" };

        Assert.False(a.Overlaps(b));
    }

    /// <summary>
    /// Vigencias que se tocan por un solo día. Con el extremo inclusivo, una
    /// regla que acaba el 10 y otra que empieza el 10 comparten esa noche: no
    /// son contiguas, se pisan.
    /// </summary>
    [Fact]
    public void Dos_vigencias_que_comparten_un_solo_dia_se_pisan()
    {
        var first = Rule(Today, Today.AddDays(10));
        var second = Rule(Today.AddDays(10), Today.AddDays(20));

        Assert.True(first.Overlaps(second));

        var apart = Rule(Today.AddDays(11), Today.AddDays(20));
        Assert.False(first.Overlaps(apart));
    }

    [Theory]
    [InlineData(1150, 1000, 15)]
    [InlineData(900, 1000, -10)]
    [InlineData(1000, 1000, 0)]
    public void El_porcentaje_contra_la_base_se_redondea(decimal rate, decimal baseRate, int expected)
    {
        var rule = Rule(Today, Today.AddDays(3), rate: rate);

        Assert.Equal(expected, rule.PercentVsBase(baseRate));
    }

    /// <summary>
    /// Sin base no se inventa un 0%: un 0% se leería como "igual que la base",
    /// que es una afirmación distinta de "no se sabe".
    /// </summary>
    [Fact]
    public void Sin_tarifa_base_no_hay_porcentaje()
    {
        var rule = Rule(Today, Today.AddDays(3), rate: 1500m);

        Assert.Null(rule.PercentVsBase(0m));
        Assert.Null(rule.PercentVsBase(-100m));
    }

    [Fact]
    public void Las_etiquetas_de_dias_nombran_los_grupos_conocidos()
    {
        Assert.Equal("Toda la semana", RuleDays.All.Label());
        Assert.Equal("Vie–Dom", RuleDays.FridayToSunday.Label());
        Assert.Equal("Lun–Jue", RuleDays.MondayToThursday.Label());
        Assert.Equal("Ningún día", RuleDays.None.Label());

        // Una combinación sin nombre cae a las iniciales, en orden de semana.
        Assert.Equal("L V", (RuleDays.Monday | RuleDays.Friday).Label());
    }
}
