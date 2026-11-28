using AuraStay.Web.Common.Ui.Paging;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>
/// El paginador que comparten las cinco listas de la vista de reportes.
/// </summary>
/// <remarks>
/// Se prueba aquí y no en el navegador a propósito: la base de ejemplo tiene
/// cuatro extras y ocho unidades, así que nunca llega a una segunda página de
/// alojados ni de lejos a una ventana con puntos suspensivos. Los casos que
/// rompen un paginador —la última página a medias, la página que deja de
/// existir al filtrar, la lista vacía— solo aparecen con volumen, y el
/// volumen aquí es una lista de enteros.
/// </remarks>
public class PageSliceTests
{
    private static IReadOnlyList<int> Items(int count) => [.. Enumerable.Range(1, count)];

    [Fact]
    public void FirstPageTakesTheFirstItems()
    {
        var slice = PageSlice<int>.Of(Items(20), page: 1, size: 6);

        Assert.Equal([1, 2, 3, 4, 5, 6], slice.Items);
        Assert.Equal(1, slice.Page);
        Assert.Equal(0, slice.FirstIndex);
        Assert.Equal(20, slice.TotalItems);
    }

    [Fact]
    public void LastPageMayBePartial()
    {
        var slice = PageSlice<int>.Of(Items(20), page: 4, size: 6);

        // 20 entre 6 son tres páginas llenas y dos sueltos.
        Assert.Equal([19, 20], slice.Items);
        Assert.Equal(4, slice.TotalPages);
        Assert.Equal(18, slice.FirstIndex);
    }

    [Fact]
    public void AnExactMultipleDoesNotAddAnEmptyPage()
    {
        var slice = PageSlice<int>.Of(Items(18), page: 1, size: 6);

        Assert.Equal(3, slice.TotalPages);
    }

    [Fact]
    public void APageBeyondTheEndFallsBackToTheLastOne()
    {
        // Es lo que pasa al filtrar: la lista encoge bajo los pies y la
        // página 9 deja de existir.
        var slice = PageSlice<int>.Of(Items(10), page: 9, size: 6);

        Assert.Equal(2, slice.Page);
        Assert.Equal([7, 8, 9, 10], slice.Items);
    }

    [Fact]
    public void APageBelowOneFallsBackToTheFirst()
    {
        var slice = PageSlice<int>.Of(Items(10), page: 0, size: 6);

        Assert.Equal(1, slice.Page);
    }

    [Fact]
    public void AnEmptyListStillHasOnePageAndHidesThePager()
    {
        var slice = PageSlice<int>.Of([], page: 1, size: 6);

        Assert.Empty(slice.Items);
        Assert.Equal(1, slice.TotalPages);
        Assert.False(slice.HasPages);
        Assert.Equal("Sin registros", slice.RangeLabel);
    }

    [Fact]
    public void ASingleFullPageHidesThePager()
    {
        // El caso de casi todos los días en la hoja de recepción.
        var slice = PageSlice<int>.Of(Items(6), page: 1, size: 6);

        Assert.False(slice.HasPages);
    }

    [Fact]
    public void OneItemOverThePageSizeShowsThePager()
    {
        var slice = PageSlice<int>.Of(Items(7), page: 1, size: 6);

        Assert.True(slice.HasPages);
        Assert.Equal(2, slice.TotalPages);
    }

    [Fact]
    public void TheRangeLabelCountsFromOneAndNotFromZero()
    {
        var slice = PageSlice<int>.Of(Items(48), page: 3, size: 6);

        Assert.Equal("13–18 de 48", slice.RangeLabel);
    }

    [Fact]
    public void TheWindowStaysInsideTheRealPages()
    {
        var slice = PageSlice<int>.Of(Items(12), page: 1, size: 6);

        Assert.Equal([1, 2], slice.Window);
    }

    [Fact]
    public void TheWindowFollowsTheCurrentPage()
    {
        var slice = PageSlice<int>.Of(Items(600), page: 50, size: 6);

        Assert.Equal([48, 49, 50, 51, 52], slice.Window);
        Assert.Equal(100, slice.TotalPages);
    }

    [Fact]
    public void TheWindowDoesNotRunPastTheLastPage()
    {
        var slice = PageSlice<int>.Of(Items(60), page: 10, size: 6);

        Assert.Equal([8, 9, 10], slice.Window);
    }

    [Fact]
    public void PrintingWithAHugePageSizeTakesEverythingInOnePage()
    {
        // Lo que hace la hoja del día al imprimir: sin esto el papel sale con
        // la primera página y nadie nota lo que falta.
        var slice = PageSlice<int>.Of(Items(43), page: 1, size: int.MaxValue);

        Assert.Equal(43, slice.Items.Count);
        Assert.Equal(1, slice.TotalPages);
        Assert.False(slice.HasPages);
    }

    [Fact]
    public void ASizeBelowOneIsRejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(
            () => PageSlice<int>.Of(Items(10), page: 1, size: 0));
}
