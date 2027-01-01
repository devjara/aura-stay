using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Invoicing.Settings.Models;

/// <summary>Cómo paga una plataforma. Apagada, sus reservas se tratan como directas.</summary>
public sealed record PlatformTerms(bool Used, PlatformCollection Collection = PlatformCollection.Hotel, bool PaysLodgingTax = false)
{
    public static readonly PlatformTerms Off = new(false);

    /// <summary>La noche la factura la plataforma, no el hotel.</summary>
    public bool Resells => Used && Collection == PlatformCollection.Resale;

    /// <summary>El impuesto de hospedaje lo paga la plataforma. Si cobra el hotel, nunca.</summary>
    public bool CoversLodgingTax => Used && Collection != PlatformCollection.Hotel && PaysLodgingTax;
}

/// <summary>Las plataformas por las que vende el negocio.</summary>
public sealed record SalesPlatforms(PlatformTerms Booking, PlatformTerms Airbnb, PlatformTerms Expedia)
{
    public static readonly SalesPlatforms None = new(PlatformTerms.Off, PlatformTerms.Off, PlatformTerms.Off);
    public static readonly IReadOnlyList<BookingSource> Sources = [BookingSource.BookingIcal, BookingSource.AirbnbIcal, BookingSource.Expedia];

    public PlatformTerms this[BookingSource source] => source switch
    {
        BookingSource.BookingIcal => Booking,
        BookingSource.AirbnbIcal => Airbnb,
        BookingSource.Expedia => Expedia,
        _ => PlatformTerms.Off
    };

    public SalesPlatforms With(BookingSource source, PlatformTerms terms) => source switch
    {
        BookingSource.BookingIcal => this with { Booking = terms },
        BookingSource.AirbnbIcal => this with { Airbnb = terms },
        BookingSource.Expedia => this with { Expedia = terms },
        _ => this
    };

    public static SalesPlatforms From(IEnumerable<PropertyPlatform> rows) =>
        rows.Aggregate(None, (all, row) => all.With(row.Source, new(true, row.Collection, row.PaysLodgingTax)));
}
