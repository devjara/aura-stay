using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Addons.Models;
using Xunit;

namespace AuraStay.Tests.Addons;

/// <summary>
/// Los predicados de la barra de filtros. Importan más de lo que parecen: la
/// página pregunta al mismo <c>Matches</c> si un servicio se sale de la lista
/// al apagarlo, para avisar, así que el filtro y el aviso no pueden discrepar.
/// </summary>
public class AddonFilterTests
{
    private static Addon Make(
        string name = "Traslado aeropuerto",
        string? description = null,
        AddonPricingType pricing = AddonPricingType.PerStay,
        bool active = true) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Description = description,
        Price = 850m,
        PricingType = pricing,
        IsActive = active
    };

    // ───────────────────── Estado ─────────────────────

    /// <summary>
    /// El filtro por defecto enseña solo los encendidos.
    /// </summary>
    /// <remarks>
    /// Es lo que pregunta quien abre la pantalla: qué estoy ofreciendo. Un
    /// catálogo que arrancara con los apagados mezclados haría creer que se
    /// venden cosas que no.
    /// </remarks>
    [Fact]
    public void By_default_only_active_addons_pass()
    {
        var filter = new AddonFilter();

        Assert.True(filter.Matches(Make(active: true)));
        Assert.False(filter.Matches(Make(active: false)));
    }

    [Fact]
    public void Inactive_scope_leaves_only_the_switched_off()
    {
        var filter = new AddonFilter { Scope = AddonScope.Inactive };

        Assert.False(filter.Matches(Make(active: true)));
        Assert.True(filter.Matches(Make(active: false)));
    }

    [Fact]
    public void All_scope_ignores_the_switch()
    {
        var filter = new AddonFilter { Scope = AddonScope.All };

        Assert.True(filter.Matches(Make(active: true)));
        Assert.True(filter.Matches(Make(active: false)));
    }

    // ───────────────────── Tipo de cobro ─────────────────────

    [Theory]
    [InlineData(AddonPricingFilter.PerStay, AddonPricingType.PerStay, true)]
    [InlineData(AddonPricingFilter.PerStay, AddonPricingType.PerNight, false)]
    [InlineData(AddonPricingFilter.PerNight, AddonPricingType.PerNight, true)]
    [InlineData(AddonPricingFilter.PerNight, AddonPricingType.PerGuest, false)]
    [InlineData(AddonPricingFilter.PerGuest, AddonPricingType.PerGuest, true)]
    [InlineData(AddonPricingFilter.PerGuest, AddonPricingType.PerStay, false)]
    [InlineData(AddonPricingFilter.All, AddonPricingType.PerGuest, true)]
    public void The_pricing_filter_separates_the_three_types(
        AddonPricingFilter chosen, AddonPricingType actual, bool expected)
    {
        var filter = new AddonFilter { Pricing = chosen };

        Assert.Equal(expected, filter.Matches(Make(pricing: actual)));
    }

    /// <summary>
    /// Los tres tipos del dominio tienen su opción en el filtro.
    /// </summary>
    /// <remarks>
    /// El día que el negocio añada un cuarto tipo de cobro —«por adulto», por
    /// ejemplo— el enum del dominio crece y este filtro se queda corto sin que
    /// nada avise: las fichas del tipo nuevo solo saldrían con «todos».
    /// </remarks>
    [Fact]
    public void The_filter_covers_every_pricing_type_in_the_domain()
    {
        var domain = Enum.GetValues<AddonPricingType>().Length;
        var filter = Enum.GetValues<AddonPricingFilter>().Length;

        Assert.Equal(domain + 1, filter); // +1 por la opción «todos»
    }

    // ───────────────────── Buscador ─────────────────────

    [Fact]
    public void Search_finds_by_name_ignoring_case()
    {
        var filter = new AddonFilter { Search = "TRASLADO" };

        Assert.True(filter.Matches(Make(name: "Traslado aeropuerto")));
    }

    /// <summary>
    /// Busca también en la descripción, al revés que el de Cupones.
    /// </summary>
    /// <remarks>
    /// Allí se busca una etiqueta exacta que alguien dictó; aquí se busca
    /// «spa» sin recordar si la ficha se llama «Masaje en suite».
    /// </remarks>
    [Fact]
    public void Search_also_looks_at_the_description()
    {
        var addon = Make(name: "Masaje en suite", description: "Terapeuta certificado de spa");

        Assert.True(new AddonFilter { Search = "spa" }.Matches(addon));
    }

    [Fact]
    public void An_addon_without_a_description_does_not_break_search()
    {
        var addon = Make(name: "Cuna para bebé", description: null);

        Assert.False(new AddonFilter { Search = "spa" }.Matches(addon));
        Assert.True(new AddonFilter { Search = "cuna" }.Matches(addon));
    }

    [Fact]
    public void Search_ignores_surrounding_whitespace()
    {
        Assert.True(new AddonFilter { Search = "  masaje  " }.Matches(Make(name: "Masaje en suite")));
    }

    [Fact]
    public void A_blank_search_filters_nothing()
    {
        foreach (var blank in new[] { null, "", "   " })
            Assert.True(new AddonFilter { Search = blank }.Matches(Make()));
    }

    // ───────────────────── Combinaciones ─────────────────────

    /// <summary>
    /// Los tres criterios se exigen a la vez, no por separado.
    /// </summary>
    /// <remarks>
    /// Es lo que hace que el aviso de «ya no entra en el filtro» acierte: al
    /// apagar un servicio con el filtro en «por noche», la fila se va por el
    /// interruptor aunque el tipo siga encajando.
    /// </remarks>
    [Fact]
    public void Every_criterion_must_hold_at_once()
    {
        var filter = new AddonFilter
        {
            Search = "limpieza",
            Scope = AddonScope.Active,
            Pricing = AddonPricingFilter.PerNight
        };

        var match = Make(name: "Limpieza diaria", pricing: AddonPricingType.PerNight, active: true);

        Assert.True(filter.Matches(match));

        // Cada uno de los tres, roto por separado.
        Assert.False(filter.Matches(match with { Name = "Traslado aeropuerto" }));
        Assert.False(filter.Matches(match with { IsActive = false }));
        Assert.False(filter.Matches(match with { PricingType = AddonPricingType.PerStay }));
    }

    // ───────────────────── Botón de limpiar ─────────────────────

    /// <summary>
    /// <c>Active</c> es el estado por defecto, no un filtro puesto.
    /// </summary>
    /// <remarks>
    /// De esto depende que el botón de limpiar solo aparezca cuando hay algo
    /// que limpiar. Si el estado por defecto contara como filtro, el botón
    /// estaría siempre encendido y no significaría nada.
    /// </remarks>
    [Fact]
    public void A_fresh_filter_has_nothing_to_clear()
    {
        Assert.False(new AddonFilter().HasAnyFilter);
    }

    [Theory]
    [InlineData("masaje", AddonScope.Active, AddonPricingFilter.All)]
    [InlineData(null, AddonScope.Inactive, AddonPricingFilter.All)]
    [InlineData(null, AddonScope.All, AddonPricingFilter.All)]
    [InlineData(null, AddonScope.Active, AddonPricingFilter.PerNight)]
    public void Any_criterion_set_turns_on_the_clear_button(
        string? search, AddonScope scope, AddonPricingFilter pricing)
    {
        var filter = new AddonFilter { Search = search, Scope = scope, Pricing = pricing };

        Assert.True(filter.HasAnyFilter);
    }

    /// <summary>Un buscador con solo espacios no cuenta como filtro puesto.</summary>
    [Fact]
    public void A_whitespace_only_search_does_not_turn_on_the_button()
    {
        Assert.False(new AddonFilter { Search = "   " }.HasAnyFilter);
    }
}
