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
    public void Por_defecto_solo_entran_los_activos()
    {
        var filter = new AddonFilter();

        Assert.True(filter.Matches(Make(active: true)));
        Assert.False(filter.Matches(Make(active: false)));
    }

    [Fact]
    public void Inactivos_deja_solo_los_apagados()
    {
        var filter = new AddonFilter { Scope = AddonScope.Inactive };

        Assert.False(filter.Matches(Make(active: true)));
        Assert.True(filter.Matches(Make(active: false)));
    }

    [Fact]
    public void Todos_no_mira_el_interruptor()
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
    public void El_filtro_de_cobro_separa_los_tres_tipos(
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
    public void El_filtro_cubre_todos_los_tipos_de_cobro_del_dominio()
    {
        var domain = Enum.GetValues<AddonPricingType>().Length;
        var filter = Enum.GetValues<AddonPricingFilter>().Length;

        Assert.Equal(domain + 1, filter); // +1 por la opción «todos»
    }

    // ───────────────────── Buscador ─────────────────────

    [Fact]
    public void El_buscador_encuentra_por_nombre_sin_distinguir_mayusculas()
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
    public void El_buscador_tambien_mira_la_descripcion()
    {
        var addon = Make(name: "Masaje en suite", description: "Terapeuta certificado de spa");

        Assert.True(new AddonFilter { Search = "spa" }.Matches(addon));
    }

    [Fact]
    public void Un_servicio_sin_descripcion_no_rompe_la_busqueda()
    {
        var addon = Make(name: "Cuna para bebé", description: null);

        Assert.False(new AddonFilter { Search = "spa" }.Matches(addon));
        Assert.True(new AddonFilter { Search = "cuna" }.Matches(addon));
    }

    [Fact]
    public void El_buscador_ignora_los_espacios_de_sobra()
    {
        Assert.True(new AddonFilter { Search = "  masaje  " }.Matches(Make(name: "Masaje en suite")));
    }

    [Fact]
    public void Un_buscador_en_blanco_no_filtra_nada()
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
    public void Los_criterios_se_cumplen_todos_a_la_vez()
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
    public void Un_filtro_recien_creado_no_tiene_nada_que_limpiar()
    {
        Assert.False(new AddonFilter().HasAnyFilter);
    }

    [Theory]
    [InlineData("masaje", AddonScope.Active, AddonPricingFilter.All)]
    [InlineData(null, AddonScope.Inactive, AddonPricingFilter.All)]
    [InlineData(null, AddonScope.All, AddonPricingFilter.All)]
    [InlineData(null, AddonScope.Active, AddonPricingFilter.PerNight)]
    public void Cualquier_criterio_puesto_enciende_el_boton_de_limpiar(
        string? search, AddonScope scope, AddonPricingFilter pricing)
    {
        var filter = new AddonFilter { Search = search, Scope = scope, Pricing = pricing };

        Assert.True(filter.HasAnyFilter);
    }

    /// <summary>Un buscador con solo espacios no cuenta como filtro puesto.</summary>
    [Fact]
    public void Un_buscador_con_solo_espacios_no_enciende_el_boton()
    {
        Assert.False(new AddonFilter { Search = "   " }.HasAnyFilter);
    }
}
