using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Units.Models;
using AuraStay.Web.Features.Hospitality.Units.Services;
using Xunit;

namespace AuraStay.Tests.Units;

/// <summary>
/// Los derivados del inventario de unidades. De estas cuentas cuelgan la tira
/// de KPIs, la columna de media que delata las fichas a medio llenar, el
/// botón de borrar y el icono de cada chip de amenidad.
/// </summary>
public class StayUnitTests
{
    private static StayUnit Make(
        string name = "Cabaña Marea",
        string? slug = null,
        decimal price = 2400m,
        int adults = 2,
        int children = 1,
        int? area = 68,
        UnitStatus status = UnitStatus.Active,
        IReadOnlyList<UnitPhoto>? photos = null,
        IReadOnlyList<UnitAmenityRef>? amenities = null,
        int bookingsEver = 0,
        Guid? categoryId = null) => new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            Slug = slug ?? UnitService.Slugify(name),
            CategoryId = categoryId ?? Guid.Empty,
            CategoryName = "Cabaña frente al mar",
            BasePrice = price,
            MaxAdults = adults,
            MaxChildren = children,
            AreaSqm = area,
            Status = status,
            Photos = photos ?? [],
            Amenities = amenities ?? [],
            BookingsEver = bookingsEver
        };

    private static UnitPhoto Photo(bool cover = false, int order = 0, string? url = null) => new()
    {
        Id = Guid.NewGuid(),
        Url = url ?? $"/assets/images/media/media-{22 + order}.jpg",
        IsCover = cover,
        SortOrder = order
    };

    [Theory]
    [InlineData(2, 1, 3)]
    [InlineData(6, 2, 8)]
    [InlineData(1, 0, 1)]
    public void Capacity_adds_adults_and_children(int adults, int children, int expected)
    {
        Assert.Equal(expected, Make(adults: adults, children: children).Capacity);
    }

    /// <summary>
    /// La etiqueta se abrevia, y esconde los menores cuando no hay.
    /// </summary>
    [Theory]
    [InlineData(2, 1, "2 ad · 1 ni")]
    [InlineData(6, 2, "6 ad · 2 ni")]
    [InlineData(2, 0, "2 ad")]
    public void The_capacity_label_omits_children_when_none_are_allowed(
        int adults, int children, string expected)
    {
        Assert.Equal(expected, Make(adults: adults, children: children).CapacityLabel);
    }

    /// <summary>
    /// Sin área no se escribe «0 m²».
    /// </summary>
    [Fact]
    public void With_no_area_the_label_says_the_data_is_missing()
    {
        Assert.Equal("68 m²", Make(area: 68).AreaLabel);
        Assert.Equal("— m²", Make(area: null).AreaLabel);
    }

    [Fact]
    public void The_cover_is_the_photo_marked_as_such()
    {
        var cover = Photo(cover: true, order: 1);
        var unit = Make(photos: [Photo(order: 0), cover, Photo(order: 2)]);

        Assert.Equal(cover.Id, unit.Cover?.Id);
        Assert.True(unit.HasCover);
    }

    /// <summary>
    /// Sin ninguna marcada, manda la primera.
    /// </summary>
    [Fact]
    public void With_no_cover_marked_the_first_one_is_promoted()
    {
        var first = Photo(order: 0);
        var unit = Make(photos: [first, Photo(order: 1)]);

        Assert.Equal(first.Id, unit.Cover?.Id);
        Assert.True(unit.HasCover);
    }

    [Fact]
    public void With_no_photos_there_is_no_cover()
    {
        var unit = Make(photos: []);

        Assert.Null(unit.Cover);
        Assert.False(unit.HasCover);
        Assert.Equal(0, unit.PhotoCount);
    }

    /// <summary>
    /// Publicable es activa <b>y</b> con portada.
    /// </summary>
    [Theory]
    [InlineData(UnitStatus.Active, true, true)]
    [InlineData(UnitStatus.Active, false, false)]
    [InlineData(UnitStatus.Maintenance, true, false)]
    [InlineData(UnitStatus.Inactive, true, false)]
    public void Only_an_active_unit_with_a_cover_is_publishable(
        UnitStatus status, bool withPhoto, bool expected)
    {
        var unit = Make(status: status, photos: withPhoto ? [Photo(cover: true)] : []);

        Assert.Equal(expected, unit.IsPublishable);
    }

    /// <summary>
    /// Una unidad con historial no se borra.
    /// </summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(48, false)]
    public void Only_a_unit_never_booked_can_be_deleted(int bookings, bool expected)
    {
        Assert.Equal(expected, Make(bookingsEver: bookings).CanDelete);
    }

    [Fact]
    public void The_three_statuses_differ_in_label_icon_and_colour()
    {
        UnitStatus[] states = [UnitStatus.Active, UnitStatus.Maintenance, UnitStatus.Inactive];

        Assert.Equal(3, states.Select(UnitStatusText.Label).Distinct().Count());
        Assert.Equal(3, states.Select(UnitStatusText.Icon).Distinct().Count());
        Assert.Equal(3, states.Select(UnitStatusText.BadgeClass).Distinct().Count());
        Assert.Equal(3, states.Select(UnitStatusText.Caption).Distinct().Count());
    }

    /// <summary>
    /// El slug quita acentos por descomposición Unicode.
    /// </summary>
    [Theory]
    [InlineData("Cabaña Marea", "cabana-marea")]
    [InlineData("Suite Amanecer", "suite-amanecer")]
    [InlineData("Villa Arena", "villa-arena")]
    [InlineData("Loft  Salina  ", "loft-salina")]
    [InlineData("Cabaña Marea (copia)", "cabana-marea-copia")]
    [InlineData("Habitación Nº 7", "habitacion-n-7")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void The_slug_comes_from_the_name_without_accents_or_symbols(string? name, string expected)
    {
        Assert.Equal(expected, UnitService.Slugify(name));
    }

    /// <summary>
    /// El slug cabe en su columna y no termina en guion.
    /// </summary>
    [Fact]
    public void The_slug_is_trimmed_to_the_column_length()
    {
        var slug = UnitService.Slugify(new string('a', 200) + " final");

        Assert.Equal(150, slug.Length);
        Assert.DoesNotContain("--", slug);
        Assert.False(slug.EndsWith('-'));
    }

    /// <summary>
    /// El icono se adivina del nombre cuando no hay clave guardada.
    /// </summary>
    [Theory]
    [InlineData("Wi-Fi", "ti ti-wifi")]
    [InlineData("Aire acondicionado", "ti ti-air-conditioning")]
    [InlineData("Alberca privada", "ti ti-pool")]
    [InlineData("Tina exterior", "ti ti-bath")]
    [InlineData("Pet friendly", "ti ti-paw")]
    [InlineData("Accesible", "ti ti-wheelchair")]
    [InlineData("Cocina equipada", "ti ti-tools-kitchen-2")]
    [InlineData("Chimenea", "ti ti-flame")]
    public void The_icon_is_guessed_from_the_amenity_name(string name, string expected)
    {
        Assert.Equal(expected, AmenityIcons.Resolve(null, name));
    }

    /// <summary>
    /// «Vista al mar» gana por «vista», no por «mar».
    /// </summary>
    [Fact]
    public void The_first_matching_word_is_the_one_that_decides_the_icon()
    {
        Assert.Equal("ti ti-binoculars", AmenityIcons.Resolve(null, "Vista al mar"));
        Assert.Equal("ti ti-beach", AmenityIcons.Resolve(null, "Acceso al mar"));
    }

    [Fact]
    public void A_stored_key_overrides_the_guess()
    {
        Assert.Equal("ti ti-star", AmenityIcons.Resolve("star", "Wi-Fi"));
        Assert.Equal("ti ti-star", AmenityIcons.Resolve("ti ti-star", "Wi-Fi"));
    }

    /// <summary>
    /// Nunca devuelve cadena vacía.
    /// </summary>
    [Theory]
    [InlineData("Algo que nadie reconoce")]
    [InlineData("")]
    [InlineData(null)]
    public void An_unknown_name_yields_the_neutral_icon(string? name)
    {
        Assert.Equal(AmenityIcons.Fallback, AmenityIcons.Resolve(null, name!));
        Assert.NotEqual("", AmenityIcons.Resolve(null, name!));
    }
}
