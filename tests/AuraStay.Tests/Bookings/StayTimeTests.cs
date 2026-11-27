using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using Xunit;
using D = AuraStay.Web.Common.Domain;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Bookings;

/// <summary>
/// La hora de entrada y de salida de una estancia.
/// </summary>
/// <remarks>
/// <para>
/// La reserva solo guarda hora cuando se pactó una distinta a la de la casa, y
/// <c>null</c> quiere decir «vale la estándar». Eso hace que haya dos cosas
/// que no pueden confundirse: lo que está <b>escrito</b> en la fila y lo que
/// se le <b>promete</b> al huésped.
/// </para>
/// <para>
/// Si se guardara una copia de la hora estándar en cada reserva, las dos se
/// volverían la misma y se perderían dos respuestas: si alguien negoció algo,
/// y qué pasa con las reservas vivas el día que la propiedad cambie su
/// política.
/// </para>
/// </remarks>
public class StayTimeTests
{
    private static readonly StayTimes Casa = new(new TimeOnly(15, 0), new TimeOnly(11, 0));

    [Fact]
    public void Sin_hora_pactada_vale_la_de_la_casa()
    {
        var model = BookingMapping.ToModel(Fila(checkIn: null, checkOut: null), promo: null, 0.16m, Casa);

        Assert.Null(model.CheckInTime);
        Assert.Null(model.CheckOutTime);
        Assert.Equal(new TimeOnly(15, 0), model.EffectiveCheckInTime);
        Assert.Equal(new TimeOnly(11, 0), model.EffectiveCheckOutTime);
        Assert.False(model.HasAgreedTimes);
    }

    [Fact]
    public void Una_hora_pactada_gana_a_la_de_la_casa()
    {
        var model = BookingMapping.ToModel(
            Fila(checkIn: new TimeOnly(11, 30), checkOut: null), promo: null, 0.16m, Casa);

        Assert.Equal(new TimeOnly(11, 30), model.EffectiveCheckInTime);

        // La salida no se pactó, así que sigue siendo la de la casa.
        Assert.Equal(new TimeOnly(11, 0), model.EffectiveCheckOutTime);
        Assert.True(model.HasAgreedTimes);
    }

    /// <summary>
    /// Cambiar la política de la casa mueve a las reservas sin pacto y deja
    /// quietas a las que lo tienen. Es justo lo que se pierde al copiar.
    /// </summary>
    [Fact]
    public void Cambiar_el_horario_de_la_casa_mueve_solo_a_quien_no_pacto()
    {
        var row = Fila(checkIn: null, checkOut: null);
        var pactada = Fila(checkIn: new TimeOnly(11, 30), checkOut: null);

        var nueva = new StayTimes(new TimeOnly(16, 0), new TimeOnly(10, 0));

        Assert.Equal(
            new TimeOnly(16, 0),
            BookingMapping.ToModel(row, promo: null, 0.16m, nueva).EffectiveCheckInTime);

        Assert.Equal(
            new TimeOnly(11, 30),
            BookingMapping.ToModel(pactada, promo: null, 0.16m, nueva).EffectiveCheckInTime);
    }

    /// <summary>
    /// Omitir el horario es cosa de las pruebas; quien lee de la base lo pasa
    /// siempre. Aun así no puede quedar en 00:00.
    /// </summary>
    [Fact]
    public void Sin_horario_de_la_casa_se_cae_en_el_de_referencia()
    {
        var model = BookingMapping.ToModel(Fila(checkIn: null, checkOut: null), promo: null, 0.16m);

        Assert.Equal(StayTimes.Fallback.CheckIn, model.EffectiveCheckInTime);
        Assert.NotEqual(default, model.EffectiveCheckInTime);
    }

    /// <summary>
    /// La salida es más temprana que la entrada en el reloj, y eso es lo
    /// normal: son días distintos.
    /// </summary>
    [Fact]
    public void La_salida_antes_que_la_entrada_en_el_reloj_no_es_un_error()
    {
        var times = new StayTimes(new TimeOnly(15, 0), new TimeOnly(11, 0));

        Assert.True(times.CheckOut < times.CheckIn);
    }

    [Theory]
    [InlineData(15, 0, "15:00")]
    [InlineData(9, 5, "09:05")]
    [InlineData(0, 0, "00:00")]
    [InlineData(23, 59, "23:59")]
    public void El_formato_de_pantalla_es_de_24_horas_con_dos_digitos(int hour, int minute, string expected) =>
        Assert.Equal(expected, StayTimes.Format(new TimeOnly(hour, minute)));

    private static E.Booking Fila(TimeOnly? checkIn, TimeOnly? checkOut)
    {
        var from = new DateOnly(2026, 3, 10);

        return new E.Booking
        {
            Id = Guid.CreateVersion7(),
            PropertyId = Guid.CreateVersion7(),
            BookingCode = "AUR-2026-0042",
            Status = D.BookingStatus.Confirmed,
            Source = D.BookingSource.Manual,
            CheckIn = from,
            CheckOut = from.AddDays(2),
            CheckInTime = checkIn,
            CheckOutTime = checkOut,
            Adults = 2,
            Currency = "MXN",
            CreatedAtUtc = new DateTime(2026, 2, 1, 12, 0, 0, DateTimeKind.Utc),
            UpdatedAtUtc = new DateTime(2026, 2, 1, 12, 0, 0, DateTimeKind.Utc),

            Unit = new E.Unit
            {
                Name = "Cabaña Marea",
                BasePrice = 2_400m,
                Category = new E.UnitCategory { Name = "Cabaña jardín" }
            }
        };
    }
}
