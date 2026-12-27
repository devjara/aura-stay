using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Opportunities.Models;

namespace AuraStay.Web.Features.Hospitality.Opportunities.Services;

/// <summary>Los festivos y temporadas de México que llenan un alojamiento, calculados para cualquier año.</summary>
public static class MexicanHolidays
{
    /// <summary>Los que tocan el tramo. <c>to</c> no entra.</summary>
    public static IReadOnlyList<StrongDate> Between(DateOnly from, DateOnly to) =>
        [.. Enumerable.Range(from.Year - 1, to.Year - from.Year + 2).SelectMany(Of).Where(d => d.From < to && d.To > from).OrderBy(d => d.From)];

    private static IEnumerable<StrongDate> Of(int year)
    {
        yield return LongWeekend("Día de la Constitución", NthMonday(year, 2, 1));
        yield return LongWeekend("Natalicio de Benito Juárez", NthMonday(year, 3, 3));

        var easter = Easter(year);
        yield return new StrongDate("Semana Santa", easter.AddDays(-4), easter, DemandLevel.High);
        yield return Around("Día del Trabajo", new DateOnly(year, 5, 1));
        yield return Around("Independencia", new DateOnly(year, 9, 16));
        yield return LongWeekend("Revolución Mexicana", NthMonday(year, 11, 3));
        yield return new StrongDate("Navidad", new DateOnly(year, 12, 24), new DateOnly(year, 12, 26), DemandLevel.Medium);
        yield return new StrongDate("Año Nuevo", new DateOnly(year, 12, 30), new DateOnly(year + 1, 1, 2), DemandLevel.High);
    }

    /// <summary>De viernes a lunes.</summary>
    private static StrongDate LongWeekend(string name, DateOnly monday) => new(name, monday.AddDays(-3), monday, DemandLevel.Medium);

    /// <summary>La víspera y la noche del festivo; si cae junto al fin de semana, el puente entero.</summary>
    private static StrongDate Around(string name, DateOnly day) => day.DayOfWeek switch
    {
        DayOfWeek.Monday => LongWeekend(name, day),
        DayOfWeek.Friday => new(name, day.AddDays(-1), day.AddDays(2), DemandLevel.Medium),
        DayOfWeek.Saturday => new(name, day.AddDays(-1), day.AddDays(1), DemandLevel.Medium),
        DayOfWeek.Sunday => new(name, day.AddDays(-2), day, DemandLevel.Medium),
        _ => new(name, day.AddDays(-1), day.AddDays(1), DemandLevel.Medium)
    };

    private static DateOnly NthMonday(int year, int month, int nth)
    {
        var first = new DateOnly(year, month, 1);
        return first.AddDays(((int)DayOfWeek.Monday - (int)first.DayOfWeek + 7) % 7 + 7 * (nth - 1));
    }

    /// <summary>El domingo de Pascua del calendario gregoriano.</summary>
    private static DateOnly Easter(int year)
    {
        int a = year % 19, b = year / 100, c = year % 100;
        var h = (19 * a + b - b / 4 - (b - (b + 8) / 25 + 1) / 3 + 15) % 30;
        var l = (32 + 2 * (b % 4) + 2 * (c / 4) - h - c % 4) % 7;
        var m = (a + 11 * h + 22 * l) / 451;
        var month = (h + l - 7 * m + 114) / 31;
        return new DateOnly(year, month, (h + l - 7 * m + 114) % 31 + 1);
    }
}
