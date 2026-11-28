namespace AuraStay.Web.Common.Ui.Paging;

/// <summary>
/// Un trozo de una lista más larga, con todo lo que el paginador necesita
/// para pintarse.
/// </summary>
/// <remarks>
/// Vive aquí y no dentro de cada tabla porque en esta pestaña hay cinco
/// listas paginadas —llegadas, salidas, en casa, extras y cupones— y la
/// aritmética de «cuántas páginas hay» y «qué pasa si la página actual se
/// queda fuera de rango» es la misma en las cinco. Repetirla cinco veces es
/// repetir cinco veces el mismo error de redondeo.
/// </remarks>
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
    /// <remarks>
    /// La página se recorta en vez de rechazarse: al cambiar un filtro la
    /// lista encoge y la página 4 puede dejar de existir. Devolver una lista
    /// vacía dejaría una tabla en blanco con el paginador diciendo que hay
    /// datos; recolocar a la última página enseña algo cierto.
    /// </remarks>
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
    /// <remarks>
    /// Ventana y no la lista completa: el número de extras o de alojados no
    /// tiene techo conocido, y cuarenta botones de página ocupan más que la
    /// tabla que paginan.
    /// </remarks>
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
