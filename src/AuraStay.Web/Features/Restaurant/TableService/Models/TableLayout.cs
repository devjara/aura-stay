using System.Globalization;

namespace AuraStay.Web.Features.Restaurant.TableService.Models;

/// <summary>Un grupo dentro de unas mesas juntas: en qué silla empieza, cuántos son y dónde se hospeda.</summary>
public sealed record SeatedGroup(int FirstSeat, int People, string Name, Guid? BookingId = null, string? Unit = null);

/// <summary>Cómo se reparte un grupo entre las mesas físicas que se juntan para él.</summary>
public static class TableLayout
{
    /// <summary>Las mesas que se pueden juntar para un mismo grupo.</summary>
    public const int MaxTables = 10;

    /// <summary>Las personas que se sientan cómodas en una mesa.</summary>
    public const int Comfortable = 4;

    /// <summary>A partir de aquí conviene otra mesa.</summary>
    public const int Crowded = 6;

    private const int MostPerTable = 12;

    /// <summary>Una mesa por cada cuatro personas.</summary>
    public static int Suggest(int people) => Math.Clamp(Ceiling(people, Comfortable), 1, MaxTables);

    /// <summary>Las menos mesas en las que se puede dibujar y sentar al grupo.</summary>
    public static int Fewest(int people) => Math.Clamp(Ceiling(people, MostPerTable), 1, MaxTables);

    /// <summary>Las más mesas que puede usar el grupo: ninguna queda vacía.</summary>
    public static int Most(int people) => Math.Clamp(people, 1, MaxTables);

    /// <summary>Reparte a las personas lo más parejo posible; las que sobran van en las primeras mesas.</summary>
    public static IReadOnlyList<int> Split(int people, int tables)
    {
        var size = Math.Max(1, people);
        var parts = Math.Clamp(tables, 1, Math.Min(size, MaxTables));
        return [.. Enumerable.Range(0, parts).Select(i => size / parts + (i < size % parts ? 1 : 0))];
    }

    /// <summary>Las mesas guardadas si todavía suman al grupo; si no, se reparte de nuevo en las mismas o en las sugeridas.</summary>
    public static IReadOnlyList<int> Of(string? stored, int people)
    {
        var sizes = Parse(stored);
        return sizes.Count > 0 && sizes.Sum() == people ? sizes
            : Split(people, sizes.Count > 0 ? Math.Max(sizes.Count, Fewest(people)) : Suggest(people));
    }

    /// <summary>Como se guarda: <c>4,4,4</c>.</summary>
    public static string Format(IEnumerable<int> sizes) => string.Join(',', sizes.Select(s => s.ToString(CultureInfo.InvariantCulture)));

    /// <summary>La letra de una mesa: la primera es la A.</summary>
    public static char Letter(int table) => (char)('A' + table);

    /// <summary>La primera y la última silla de una mesa.</summary>
    public static (int First, int Last) Range(IReadOnlyList<int> sizes, int table)
    {
        var first = sizes.Take(table).Sum() + 1;
        return (first, first + sizes[table] - 1);
    }

    /// <summary>La mesa en la que está una silla.</summary>
    public static int TableOf(IReadOnlyList<int> sizes, int seat) =>
        Enumerable.Range(0, sizes.Count).FirstOrDefault(i => Range(sizes, i).Last >= seat, sizes.Count - 1);

    private static IReadOnlyList<int> Parse(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored)) return [];

        var parts = stored.Split(',').Select(p => int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0).ToList();
        return parts.Count > MaxTables || parts.Exists(n => n < 1) ? [] : parts;
    }

    private static int Ceiling(int people, int per) => (people + per - 1) / per;
}
