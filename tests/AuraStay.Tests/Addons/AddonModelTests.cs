using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Addons.Models;
using Xunit;
using P = AuraStay.Web.Features.Hospitality.Pricing.Models;

namespace AuraStay.Tests.Addons;

/// <summary>
/// Los derivados de la ficha de un servicio premium: cómo se multiplica el
/// precio, cuándo es una cortesía y cuándo se puede borrar. De estas cuentas
/// cuelgan la pill de tipo de cobro, el simulador del modal y el botón de
/// eliminar.
/// </summary>
public class AddonModelTests
{
    private static Addon Make(
        decimal price = 1_000m,
        AddonPricingType pricing = AddonPricingType.PerStay,
        bool active = true,
        int salesThisMonth = 0,
        decimal revenueThisMonth = 0m,
        int salesEver = 0) => new()
    {
        Id = Guid.NewGuid(),
        Name = "Prueba",
        Price = price,
        PricingType = pricing,
        IsActive = active,
        SalesThisMonth = salesThisMonth,
        RevenueThisMonth = revenueThisMonth,
        SalesEver = salesEver
    };

    // ───────────────────── La regla de dinero ─────────────────────

    [Theory]
    [InlineData(AddonPricingType.PerStay, 3, 2, 850)]
    [InlineData(AddonPricingType.PerNight, 3, 2, 2550)]
    [InlineData(AddonPricingType.PerGuest, 3, 2, 1700)]
    public void The_pricing_type_decides_the_multiplier(
        AddonPricingType pricing, int nights, int guests, decimal expected)
    {
        Assert.Equal(expected, pricing.TotalFor(850m, nights, guests));
    }

    /// <summary>
    /// «Por huésped» multiplica por personas y <b>no</b> por personas y noches.
    /// </summary>
    /// <remarks>
    /// Es la confusión que más dinero mueve de las tres, y la que un desayuno
    /// invita a cometer: se consume cada día, así que parece que debería
    /// escalar con las noches también. El motor de precios ya lo resolvió al
    /// revés y este test fija el criterio para que las dos pantallas no
    /// discrepen.
    /// </remarks>
    [Fact]
    public void Per_guest_does_not_also_multiply_by_nights()
    {
        var total = AddonPricingType.PerGuest.TotalFor(320m, nights: 7, guests: 2);

        Assert.Equal(640m, total);
        Assert.NotEqual(320m * 7 * 2, total);
    }

    /// <summary>
    /// La misma estancia da el mismo importe en el slice y en el motor.
    /// </summary>
    /// <remarks>
    /// <b>Este es el test que ata las dos copias.</b> El motor de precios nació
    /// con su propio <c>AddonCharge</c> porque se creyó que <c>core.Addons</c>
    /// no guardaba el tipo de cobro, y sí lo guarda. Mientras las dos
    /// funciones existan, el día que una cambie esta prueba rompe en vez de
    /// que las dos pantallas cobren distinto en silencio.
    /// </remarks>
    [Theory]
    [InlineData(AddonPricingType.PerStay, P.AddonCharge.PerStay)]
    [InlineData(AddonPricingType.PerNight, P.AddonCharge.PerNight)]
    [InlineData(AddonPricingType.PerGuest, P.AddonCharge.PerGuest)]
    public void The_catalog_and_the_engine_multiply_alike(
        AddonPricingType mine, P.AddonCharge theirs)
    {
        var engine = new P.PremiumAddon("Prueba", 475m, theirs);

        foreach (var (nights, guests) in new[] { (1, 1), (3, 2), (7, 4), (14, 6) })
        {
            Assert.Equal(
                engine.TotalFor(nights, guests),
                mine.TotalFor(475m, nights, guests));
        }
    }

    /// <summary>
    /// Una estancia de cero noches no cobra noches negativas.
    /// </summary>
    /// <remarks>
    /// El rango de una reserva nunca debería llegar vacío, pero el simulador
    /// del modal no pregunta de dónde vienen los números: si alguna vez llega
    /// un cero, el extra tiene que costar cero y no un importe negativo que se
    /// reste del folio.
    /// </remarks>
    [Theory]
    [InlineData(AddonPricingType.PerNight)]
    [InlineData(AddonPricingType.PerGuest)]
    public void An_empty_stay_never_yields_a_negative_amount(AddonPricingType pricing)
    {
        Assert.Equal(0m, pricing.TotalFor(500m, nights: 0, guests: 0));
        Assert.Equal(0m, pricing.TotalFor(500m, nights: -3, guests: -2));
    }

    // ───────────────────── Cortesías ─────────────────────

    /// <summary>
    /// Un extra de precio cero es una cortesía, no un dato que falta.
    /// </summary>
    /// <remarks>
    /// La cuna del bebé es el caso real del catálogo. Tiene que seguir
    /// apareciendo en el checkout, así que no se puede tratar el cero como
    /// «sin precio» ni esconderlo.
    /// </remarks>
    [Fact]
    public void A_zero_price_reads_as_complimentary()
    {
        var free = Make(price: 0m);

        Assert.True(free.IsComplimentary);
        Assert.Equal("Gratis", free.PriceLabel);
    }

    [Fact]
    public void A_priced_addon_is_not_complimentary()
    {
        var paid = Make(price: 1m);

        Assert.False(paid.IsComplimentary);
        Assert.NotEqual("Gratis", paid.PriceLabel);
    }

    /// <summary>Una cortesía no suma, cualquiera que sea su tipo de cobro.</summary>
    [Theory]
    [InlineData(AddonPricingType.PerStay)]
    [InlineData(AddonPricingType.PerNight)]
    [InlineData(AddonPricingType.PerGuest)]
    public void A_complimentary_addon_adds_nothing_even_when_it_multiplies(AddonPricingType pricing)
    {
        Assert.Equal(0m, pricing.TotalFor(0m, nights: 7, guests: 4));
    }

    // ───────────────────── Borrado ─────────────────────

    /// <summary>
    /// Lo que decide el borrado es el total histórico, no el del mes.
    /// </summary>
    /// <remarks>
    /// Un extra vendido el año pasado sigue citado por <c>AddonId</c> en esas
    /// reservas aunque este mes no haya movido nada. Mirar el mes dejaría
    /// borrar la ficha a la que apuntan.
    /// </remarks>
    [Fact]
    public void An_addon_sold_before_cannot_be_deleted_even_with_a_zero_month()
    {
        var addon = Make(salesThisMonth: 0, revenueThisMonth: 0m, salesEver: 12);

        Assert.False(addon.CanDelete);
    }

    [Fact]
    public void An_addon_never_sold_can_be_deleted()
    {
        Assert.True(Make(salesEver: 0).CanDelete);
    }

    [Fact]
    public void A_single_sale_already_blocks_deletion()
    {
        Assert.False(Make(salesEver: 1).CanDelete);
    }

    // ───────────────────── Ticket medio ─────────────────────

    [Fact]
    public void The_average_ticket_splits_revenue_across_sales()
    {
        var addon = Make(salesThisMonth: 4, revenueThisMonth: 3_400m);

        Assert.Equal(850m, addon.AverageTicket);
    }

    /// <summary>Sin ventas no se divide por cero.</summary>
    [Fact]
    public void The_average_ticket_of_a_month_without_sales_is_zero()
    {
        Assert.Equal(0m, Make(salesThisMonth: 0, revenueThisMonth: 0m).AverageTicket);
    }

    // ───────────────────── Textos ─────────────────────

    /// <summary>
    /// Los tres tipos tienen etiqueta, subtexto, color e icono propios.
    /// </summary>
    /// <remarks>
    /// Si dos compartieran cualquiera de los cuatro, la columna dejaría de
    /// distinguir lo que existe para distinguir. Un <c>switch</c> con un
    /// <c>_ =&gt;</c> de más es justo como pasa sin que nadie lo note.
    /// </remarks>
    [Fact]
    public void Each_pricing_type_differs_in_all_four_labels()
    {
        var types = Enum.GetValues<AddonPricingType>();

        Assert.Equal(types.Length, types.Select(t => t.Label()).Distinct().Count());
        Assert.Equal(types.Length, types.Select(t => t.Caption()).Distinct().Count());
        Assert.Equal(types.Length, types.Select(t => t.BadgeClass()).Distinct().Count());
        Assert.Equal(types.Length, types.Select(t => t.Icon()).Distinct().Count());
    }

    [Fact]
    public void The_model_exposes_the_labels_of_its_own_type()
    {
        var addon = Make(pricing: AddonPricingType.PerNight);

        Assert.Equal("Por noche", addon.PricingLabel);
        Assert.Equal("Multiplicado por noches", addon.PricingCaption);
    }
}
