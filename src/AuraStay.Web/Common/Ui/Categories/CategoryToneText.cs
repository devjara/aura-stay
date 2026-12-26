using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Common.Ui.Categories;

/// <summary>El color de una categoría para la hoja de estilos.</summary>
public static class CategoryToneText
{
    /// <summary>La clase que fija la tinta y el fondo; las reglas están en <c>aurastay.css</c>.</summary>
    public static string Css(this CategoryTone tone) => $"category-tone category-tone--{tone.ToString().ToLowerInvariant()}";

    /// <summary>En el orden que eligió el negocio; lo que no tiene subcategoría va primero dentro de su categoría.</summary>
    public static IOrderedEnumerable<T> OrderByCategory<T>(this IEnumerable<T> items, Func<T, CategoryTag> category) =>
        items.OrderBy(x => category(x).SortOrder).ThenBy(x => category(x).Name).ThenBy(x => category(x).SubcategoryOrder);
}
