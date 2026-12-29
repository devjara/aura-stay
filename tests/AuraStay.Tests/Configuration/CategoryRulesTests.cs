using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Common.Ui.Categories;
using AuraStay.Web.Features.Configuration.Categories.Models;
using Xunit;

namespace AuraStay.Tests.Configuration;

/// <summary>Lo que se comprueba de una categoría sin mirar la base, y quién abre su pantalla.</summary>
public sealed class CategoryRulesTests
{
    private static CategoryDraft Draft(string name, params string[] subcategories) =>
        new(null, CategoryCatalog.Dishes, name, CategoryTone.Blue, [.. subcategories.Select(s => new SubcategoryDraft(null, s))]);

    [Fact]
    public void A_complete_category_is_valid_with_or_without_subcategories()
    {
        Assert.Null(CategoryRules.Validate(Draft("Entradas")));
        Assert.Null(CategoryRules.Validate(Draft("Entradas", "Frías", "Calientes")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_category_needs_a_name(string name) => Assert.NotNull(CategoryRules.Validate(Draft(name)));

    [Fact]
    public void Long_empty_or_repeated_names_are_refused()
    {
        Assert.NotNull(CategoryRules.Validate(Draft(new string('a', CategoryRules.MaxName + 1))));
        Assert.NotNull(CategoryRules.Validate(Draft("Entradas", " ")));
        Assert.NotNull(CategoryRules.Validate(Draft("Entradas", "Frías", "FRÍAS ")));
    }

    [Fact]
    public void A_tone_outside_the_palette_is_refused() =>
        Assert.NotNull(CategoryRules.Validate(Draft("Entradas") with { Tone = (CategoryTone)99 }));

    [Fact]
    public void Moving_swaps_neighbours_and_stops_at_the_ends()
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid();
        Guid[] order = [a, b, c];

        Assert.Equal([b, a, c], CategoryRules.Moved(order, b, -1));
        Assert.Equal([a, c, b], CategoryRules.Moved(order, b, 1));
        Assert.Equal(order, CategoryRules.Moved(order, a, -1));
        Assert.Equal(order, CategoryRules.Moved(order, c, 1));
        Assert.Equal(order, CategoryRules.Moved(order, Guid.NewGuid(), 1));
    }

    /// <summary>El alta rápida solo pide el nombre, así que el color lo pone la lista y vuelve a empezar al acabarse.</summary>
    [Fact]
    public void A_new_category_takes_the_next_tone_and_starts_over()
    {
        var tones = CategoryRules.Tones.Select(t => t.Tone).ToList();

        Assert.Equal(tones[0], CategoryRules.NextTone([]));
        Assert.Equal(tones[^1], CategoryRules.NextTone(tones[..^1]));
        Assert.Equal(tones[0], CategoryRules.NextTone(tones));
        Assert.Equal(CategoryTone.Blue, CategoryRules.NextTone([CategoryTone.Sand, CategoryTone.Green, CategoryTone.Lilac]));
    }

    /// <summary>Un turno es de un servicio y nada más: partirlo no tiene dónde guardarse.</summary>
    [Fact]
    public void Restaurant_services_have_no_subcategories()
    {
        CategoryDraft Meal(params string[] subs) => new(null, CategoryCatalog.MealServices, "Brunch", CategoryTone.Pink, [.. subs.Select(s => new SubcategoryDraft(null, s))]);

        Assert.Null(CategoryRules.Validate(Meal()));
        Assert.NotNull(CategoryRules.Validate(Meal("Fin de semana")));
    }

    /// <summary>Las columnas salen en este orden: las de una misma sección van juntas.</summary>
    [Fact]
    public void Catalogs_of_the_same_section_go_together()
    {
        var sections = CategoryCatalogs.All.Select(c => c.Section).ToList();

        Assert.Equal(sections.Distinct().Count(), 1 + sections.Zip(sections.Skip(1)).Count(p => p.First != p.Second));
        Assert.All(CategoryCatalogs.All, c => Assert.False(string.IsNullOrWhiteSpace(c.Meaning) || string.IsNullOrWhiteSpace(c.Hint)));
    }

    /// <summary>Sus permisos son los de los catálogos: la pantalla no añade una casilla a la matriz.</summary>
    [Fact]
    public void The_screen_opens_with_any_of_its_catalogs_and_is_not_in_the_matrix()
    {
        Assert.DoesNotContain(ModuleAccess.Categories, ModuleAccess.Keys);
        Assert.Equal(CategoryCatalogs.All.Select(c => c.ViewModule).Distinct().Order(), ModuleAccess.Openers(ModuleAccess.Categories).Order());
        Assert.Equal([ModuleAccess.Payments], ModuleAccess.Openers(ModuleAccess.Payments));
    }

    /// <summary>Primero el orden de la categoría; dentro, el de la subcategoría.</summary>
    [Fact]
    public void Items_follow_the_order_of_the_business()
    {
        var hot = DishTags.Starters with { SubcategoryId = Guid.NewGuid(), Subcategory = "Calientes", SubcategoryOrder = 20 };
        var cold = hot with { SubcategoryId = Guid.NewGuid(), Subcategory = "Frías", SubcategoryOrder = 10 };
        CategoryTag[] tags = [DishTags.Drinks, hot, DishTags.Breakfast, cold];

        Assert.Equal([DishTags.Breakfast, cold, hot, DishTags.Drinks], tags.OrderByCategory(t => t));
    }

    [Fact]
    public void A_filter_matches_the_category_and_optionally_its_subcategory()
    {
        var sub = Guid.NewGuid();
        var tag = DishTags.Starters with { SubcategoryId = sub, Subcategory = "Frías" };

        Assert.True(CategoryFilter.All.Matches(tag));
        Assert.True(new CategoryFilter(tag.Id).Matches(tag));
        Assert.True(new CategoryFilter(tag.Id, sub).Matches(tag));
        Assert.False(new CategoryFilter(tag.Id, Guid.NewGuid()).Matches(tag));
        Assert.False(new CategoryFilter(DishTags.Drinks.Id).Matches(tag));
    }
}
