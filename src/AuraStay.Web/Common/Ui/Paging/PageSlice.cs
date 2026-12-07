namespace AuraStay.Web.Common.Ui.Paging;

/// <summary>
/// Un trozo de una lista más larga, con todo lo que el paginador necesita
/// para pintarse.
/// </summary>
public sealed record PageSlice<T>(
    IReadOnlyList<T> Items,
    int Page,
    int TotalPages,
    int FirstIndex,
    int TotalItems)
{
    /// <summary>Páginas a cada lado de la actual en la ventana de números.</summary>
    private const int WindowSpan = 2;

    public static PageSlice<T> Empty { get; } = new([], 1, 1, 0, 0);

    /// <summary>
    /// Corta la página pedida, recolocándola si se ha quedado fuera.
    /// </summary>
    public static PageSlice<T> Of(IReadOnlyList<T> source, int page, int size)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);

        var total = Math.Max(1, (int)Math.Ceiling(source.Count / (double)size));
        var current = Math.Clamp(page, 1, total);
        var first = (current - 1) * size;

        return new PageSlice<T>(
            [.. source.Skip(first).Take(size)],
            current,
            total,
            first,
            source.Count);
    }

    public bool HasPages => TotalPages > 1;

    /// <summary>El «3–12 de 48» de la cabecera.</summary>
    public string RangeLabel =>
        TotalItems == 0
            ? "Sin registros"
            : $"{FirstIndex + 1}–{FirstIndex + Items.Count} de {TotalItems:N0}";

    /// <summary>
    /// Los números que se pintan alrededor de la página actual.
    /// </summary>
    public IEnumerable<int> Window
    {
        get
        {
            var from = Math.Max(1, Page - WindowSpan);
            var to = Math.Min(TotalPages, Page + WindowSpan);

            return Enumerable.Range(from, to - from + 1);
        }
    }
}
