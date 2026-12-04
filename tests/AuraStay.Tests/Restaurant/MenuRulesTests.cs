using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.Menus.Services;
using Xunit;

namespace AuraStay.Tests.Restaurant;

/// <summary>
/// Las reglas de la carta que no tocan la base: lo que se rechaza antes de
/// escribir y cómo se nombran las copias.
/// </summary>
public class MenuRulesTests
{
    private static readonly DayOfWeek[] EveryDay = [.. Enum.GetValues<DayOfWeek>()];

    private static Venue VenueWith(params VenueSchedule[] schedules) =>
        new(Guid.NewGuid(), "Centro", "Cocina", "", 10, null, true, schedules, false);

    /// <summary>La segunda copia no choca con la primera: se numera.</summary>
    [Fact]
    public void Copies_are_numbered_after_the_first()
    {
        Assert.Equal("Pulpo (copia)", MenuRules.NextCopyName("Pulpo", ["Pulpo"]));
        Assert.Equal("Pulpo (copia 2)", MenuRules.NextCopyName("Pulpo", ["Pulpo", "pulpo (COPIA)"]));
        Assert.Equal("Pulpo (copia 3)", MenuRules.NextCopyName("Pulpo", ["Pulpo (copia)", "Pulpo (copia 2)"]));
    }

    /// <summary>
    /// Dos turnos de cena dejarían al huésped con dos horarios sin saber cuál
    /// vale: se pide juntarlos.
    /// </summary>
    [Fact]
    public void Two_shifts_of_the_same_period_are_refused()
    {
        var venue = VenueWith(
            new VenueSchedule(MealPeriod.Dinner, [DayOfWeek.Friday], new(19, 0), new(23, 0)),
            new VenueSchedule(MealPeriod.Dinner, [DayOfWeek.Saturday], new(19, 0), new(23, 0)));

        Assert.Contains("Junta sus días", MenuRules.ValidateVenue(venue));
    }

    /// <summary>Un turno que cierra antes de abrir o sin días no se guarda.</summary>
    [Fact]
    public void A_broken_or_dayless_shift_is_refused()
    {
        Assert.Contains("posterior",
            MenuRules.ValidateVenue(VenueWith(new VenueSchedule(MealPeriod.Lunch, EveryDay, new(16, 0), new(13, 0)))));
        Assert.Contains("ningún día",
            MenuRules.ValidateVenue(VenueWith(new VenueSchedule(MealPeriod.Lunch, [], new(13, 0), new(16, 0)))));
        Assert.Null(MenuRules.ValidateVenue(VenueWith(new VenueSchedule(MealPeriod.Lunch, EveryDay, new(13, 0), new(16, 0)))));
    }

    [Fact]
    public void A_dish_needs_a_name_and_a_non_negative_price()
    {
        var dish = new Dish(Guid.NewGuid(), Guid.NewGuid(), "Sopa", "", DishCategory.Starters, 80m, [], null, true);

        Assert.Null(MenuRules.ValidateDish(dish));
        Assert.NotNull(MenuRules.ValidateDish(dish with { Name = "  " }));
        Assert.NotNull(MenuRules.ValidateDish(dish with { Price = -1m }));
        Assert.NotNull(MenuRules.ValidateDish(dish with { Category = (DishCategory)99 }));
    }

    /// <summary>Se reconoce un PDF por su firma, no por la extensión.</summary>
    [Fact]
    public void A_pdf_is_recognized_by_its_signature()
    {
        Assert.True(MenuRules.IsPdf("%PDF-1.4\n"u8));
        Assert.False(MenuRules.IsPdf("PK\u0003\u0004"u8));
        Assert.False(MenuRules.IsPdf("%PDF"u8));
    }

    /// <summary>
    /// El nombre del PDF pierde la ruta y lo que rompería la cabecera de
    /// descarga, y siempre termina en .pdf.
    /// </summary>
    [Fact]
    public void The_pdf_name_is_cleaned_for_download()
    {
        Assert.Equal("Carta.pdf", MenuRules.SafePdfName("C:\\temp\\Carta.pdf"));
        Assert.Equal("carta invierno.pdf", MenuRules.SafePdfName("carta \"invierno\""));
        Assert.Equal("carta.pdf", MenuRules.SafePdfName("   "));
        Assert.Equal(200, MenuRules.SafePdfName(new string('a', 300) + ".pdf").Length);
    }

    /// <summary>
    /// El QR es un PNG de verdad, y la ruta que codifica es la de la carta
    /// pública que sirve la aplicación.
    /// </summary>
    [Fact]
    public void The_qr_is_a_png_of_the_public_menu_route()
    {
        var id = Guid.NewGuid();
        Assert.Equal($"menu/{id}", MenuQr.PathFor(id));

        var uri = MenuQr.PngDataUri("https://aurastay.mx/" + MenuQr.PathFor(id));
        Assert.StartsWith("data:image/png;base64,", uri);

        var png = Convert.FromBase64String(uri["data:image/png;base64,".Length..]);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png[..4]);
    }
}
