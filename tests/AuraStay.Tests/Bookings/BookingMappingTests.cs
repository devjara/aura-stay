using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using Xunit;
using D = AuraStay.Web.Common.Domain;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Bookings;

/// <summary>
/// La traducción entre las filas de <c>core.Bookings</c> y el modelo de la
/// pantalla.
/// </summary>
/// <remarks>
/// Sin base de datos: <see cref="BookingMapping"/> es estática y pura, así que
/// se le pasan grafos de entidades construidos a mano. Lo que se comprueba es
/// justo lo que un <c>SELECT</c> no puede comprobar por sí mismo: que la
/// cuenta que la vista recalcula coincide con la que está escrita en la fila.
/// </remarks>
public class BookingMappingTests
{
    // ───────────────────────── Enums ─────────────────────────

    [Fact]
    public void Statuses_round_trip_without_loss()
    {
        foreach (var status in Enum.GetValues<BookingStatus>())
        {
            Assert.Equal(status, BookingMapping.ToModel(BookingMapping.ToEntity(status)));
        }
    }

    [Fact]
    public void Sources_round_trip_without_loss()
    {
        foreach (var source in Enum.GetValues<BookingSource>())
        {
            Assert.Equal(source, BookingMapping.ToModel(BookingMapping.ToEntity(source)));
        }
    }

    [Fact]
    public void Payment_methods_round_trip_without_loss()
    {
        foreach (var method in Enum.GetValues<PaymentMethod>())
        {
            Assert.Equal(method, BookingMapping.ToModel(BookingMapping.ToEntity(method)));
        }
    }

    /// <summary>
    /// La vuelta del proveedor al método pierde información, y está dicho en
    /// el código. Esto fija <b>cuánta</b>: las dos pasarelas caen en el mismo
    /// método, y ninguna otra pareja colisiona.
    /// </summary>
    [Fact]
    public void Both_gateways_collapse_into_the_same_method()
    {
        Assert.Equal(
            PaymentMethod.OnlineGateway,
            BookingMapping.ToModel(D.PaymentProvider.Stripe));

        Assert.Equal(
            PaymentMethod.OnlineGateway,
            BookingMapping.ToModel(D.PaymentProvider.MercadoPago));

        var colapsos = Enum.GetValues<D.PaymentProvider>()
            .GroupBy(BookingMapping.ToModel)
            .Count(g => g.Count() > 1);

        Assert.Equal(1, colapsos);
    }

    // ───────────────────────── Conciliación ─────────────────────────

    /// <summary>
    /// El caso de la semilla: tarifa plana, cupón de porcentaje, dos cobros.
    /// Si esto no cuadra al céntimo, la pantalla muestra un total distinto del
    /// que está escrito en la base.
    /// </summary>
    [Fact]
    public void A_seeded_booking_balances_to_the_cent()
    {
        var row = CreateBookingRow(
            nights: 4,
            ratePerNight: 3_200m,
            addons: [("Desayuno buffet", 320m, 2)],
            couponPercent: 10m,
            taxRate: 0.16m,
            payments: [1_000m, 2_000m]);

        var model = BookingMapping.ToModel(row, CreatePromoSnapshot("AURA10", 10m), 0.16m);

        Assert.Null(BookingMapping.Reconcile(model, row));
        Assert.Equal(3_200m, model.RatePerNight);
        Assert.Equal(row.TotalAmount, model.Total);
        Assert.Equal(3_000m, model.Paid);
        Assert.Equal(row.TotalAmount - 3_000m, model.Balance);
    }

    /// <summary>
    /// <b>Un servicio entregado sube el folio y el saldo</b>, y las dos cuentas
    /// siguen cuadrando.
    /// </summary>
    /// <remarks>
    /// Es lo que escribe la entrega de un pedido de Atención al huésped:
    /// <c>ServicesAmount</c> y <c>TotalAmount</c> en la misma transacción. Si
    /// el modelo no lo sumara, la pantalla cotizaría un total menor que el de
    /// la fila, <see cref="BookingMapping.Reconcile"/> avisaría en cada
    /// lectura, y —peor— recepción cobraría un saldo que se come el desayuno.
    /// </remarks>
    [Fact]
    public void A_delivered_service_raises_the_folio_and_the_balance()
    {
        var row = CreateBookingRow(nights: 2, ratePerNight: 1_000m, taxRate: 0.16m, payments: [500m]);
        var before = row.TotalAmount;

        // Dos desayunos entregados y cargados a la estancia.
        row.ServicesAmount = 240m;
        Recalculate(row, 0m, 0.16m);

        var model = BookingMapping.ToModel(row, promo: null, 0.16m);

        Assert.Equal(before + 240m, row.TotalAmount);
        Assert.Equal(240m, model.ServicesTotal);
        Assert.Equal(row.TotalAmount, model.Total);
        Assert.Equal(row.TotalAmount - 500m, model.Balance);
        Assert.Null(BookingMapping.Reconcile(model, row));
    }

    /// <summary>
    /// Una reserva recién cotizada no tiene servicios, y el total no cambia.
    /// </summary>
    [Fact]
    public void A_fresh_booking_has_no_services_in_its_total()
    {
        var row = CreateBookingRow(nights: 2, ratePerNight: 1_000m, taxRate: 0.16m);
        var model = BookingMapping.ToModel(row, promo: null, 0.16m);

        Assert.Equal(0m, model.ServicesTotal);
        Assert.Equal(model.TaxableBase + model.Taxes, model.Total);
        Assert.Null(BookingMapping.Reconcile(model, row));
    }

    /// <summary>
    /// Noches distintas entre sí: el modelo solo sabe de una tarifa, así que
    /// reparte el subtotal y el alojamiento sigue cuadrando. Es el caso para el
    /// que existe el aviso.
    /// </summary>
    [Fact]
    public void With_uneven_nights_the_lodging_still_balances()
    {
        var row = CreateBookingRow(nights: 2, ratePerNight: 1_000m, taxRate: 0.16m);

        // Una regla de tarifa que solo pegó la segunda noche: 1000 + 1500.
        row.SubtotalAmount = 2_500m;
        Recalculate(row, 0m, 0.16m);

        var model = BookingMapping.ToModel(row, promo: null, 0.16m);

        Assert.Equal(1_250m, model.RatePerNight);
        Assert.Null(BookingMapping.Reconcile(model, row));
    }

    /// <summary>
    /// Un subtotal que no se reparte entre las noches <b>ya no descuadra</b>.
    /// </summary>
    /// <remarks>
    /// Antes sí: el modelo derivaba el alojamiento de tarifa x noches, y
    /// 7.000,03 entre siete noches redondea a 1.000,00, que multiplicado
    /// devuelve 7.000,00. Ahora el alojamiento es el que está escrito y la
    /// tarifa es el promedio que se enseña al lado. Esta prueba existe para
    /// que no se vuelva atrás.
    /// </remarks>
    [Fact]
    public void A_subtotal_that_does_not_divide_evenly_still_balances()
    {
        var row = CreateBookingRow(nights: 7, ratePerNight: 1_000m, taxRate: 0.16m);

        row.SubtotalAmount = 7_000.03m;
        Recalculate(row, 0m, 0.16m);

        var model = BookingMapping.ToModel(row, promo: null, 0.16m);

        Assert.Equal(7_000.03m, model.RoomSubtotal);
        Assert.Equal(1_000.00m, model.RatePerNight);
        Assert.Null(BookingMapping.Reconcile(model, row));
    }

    /// <summary>
    /// Lo que la conciliación sí sigue cazando: una fila cuyos propios números
    /// no suman. Es el caso que llega el día que alguien escriba en la tabla
    /// sin pasar por el servicio.
    /// </summary>
    [Fact]
    public void A_row_that_does_not_add_up_is_detected_and_named()
    {
        var row = CreateBookingRow(nights: 3, ratePerNight: 1_000m, taxRate: 0.16m);

        // El impuesto guardado no corresponde a la base: alguien lo tocó a
        // mano, o se guardó con otro porcentaje del que tiene la propiedad.
        row.TaxAmount = 100m;
        row.TotalAmount = row.SubtotalAmount + 100m;

        var model = BookingMapping.ToModel(row, promo: null, 0.16m);
        var diff = BookingMapping.Reconcile(model, row);

        Assert.NotNull(diff);
        Assert.Contains("impuesto", diff);
        Assert.Contains("total", diff);
    }

    /// <summary>
    /// Y lo que caza al revés: un cobro que está en la tabla pero no en el
    /// contador derivado de la reserva.
    /// </summary>
    [Fact]
    public void A_payment_missing_from_the_counter_is_detected()
    {
        var row = CreateBookingRow(nights: 2, ratePerNight: 1_000m, taxRate: 0.16m, payments: [500m]);

        row.PaidAmount = 0m;

        var model = BookingMapping.ToModel(row, promo: null, 0.16m);
        var diff = BookingMapping.Reconcile(model, row);

        Assert.NotNull(diff);
        Assert.Contains("cobrado", diff);
    }

    /// <summary>
    /// Un cupón de importe fijo no tiene porcentaje que mostrar, pero el
    /// descuento sí existe: se deduce de los importes para que la pantalla no
    /// se lo coma.
    /// </summary>
    [Fact]
    public void A_fixed_amount_coupon_does_not_lose_its_discount()
    {
        var row = CreateBookingRow(nights: 2, ratePerNight: 1_000m, taxRate: 0.16m);

        row.DiscountAmount = 500m;
        Recalculate(row, 500m, 0.16m);

        var model = BookingMapping.ToModel(
            row,
            new PromoSnapshot("FIJO500", D.DiscountType.Fixed, 500m),
            0.16m);

        Assert.Equal(500m, model.DiscountAmount);
        Assert.Equal(0m, model.LongStayPercent);
        Assert.Null(BookingMapping.Reconcile(model, row));
    }

    /// <summary>
    /// Descuento mayor que el del cupón: lo que sobra es el de estancia larga,
    /// y va aparte para que la etiqueta no le atribuya al cupón un porcentaje
    /// que no tiene.
    /// </summary>
    [Fact]
    public void Discount_left_over_from_the_coupon_shows_as_long_stay()
    {
        var row = CreateBookingRow(nights: 7, ratePerNight: 1_000m, taxRate: 0.16m);

        // 10 % de cupón más 8 % de estancia larga sobre 7.000.
        row.DiscountAmount = 1_260m;
        Recalculate(row, 1_260m, 0.16m);

        var model = BookingMapping.ToModel(row, CreatePromoSnapshot("AURA10", 10m), 0.16m);

        Assert.Equal(10m, model.CouponPercent);
        Assert.Equal(8m, model.LongStayPercent);
        Assert.True(model.HasNonCouponDiscount);
        Assert.Null(BookingMapping.Reconcile(model, row));
    }

    /// <summary>
    /// Descuento sin cupón ninguno: es el caso de una estancia de siete noches
    /// o más dada de alta en el panel.
    /// </summary>
    /// <remarks>
    /// Tiene que caer en el cubo que no es del cupón, o la línea del folio se
    /// queda en un «Descuento» a secas sin decir de dónde sale.
    /// </remarks>
    [Fact]
    public void A_discount_without_a_coupon_is_credited_to_the_long_stay()
    {
        var row = CreateBookingRow(nights: 8, ratePerNight: 1_000m, taxRate: 0.16m);

        row.DiscountAmount = 640m;   // 8 % de 8.000
        Recalculate(row, 640m, 0.16m);

        var model = BookingMapping.ToModel(row, promo: null, 0.16m);

        Assert.Equal(0m, model.CouponPercent);
        Assert.Equal(8m, model.LongStayPercent);
        Assert.True(model.HasNonCouponDiscount);
        Assert.Equal(640m, model.DiscountAmount);
        Assert.Null(BookingMapping.Reconcile(model, row));
    }

    [Fact]
    public void With_no_discount_none_is_invented()
    {
        var row = CreateBookingRow(nights: 3, ratePerNight: 1_000m, taxRate: 0.16m);
        var model = BookingMapping.ToModel(row, promo: null, 0.16m);

        Assert.Null(model.CouponCode);
        Assert.Equal(0m, model.CouponPercent);
        Assert.Equal(0m, model.LongStayPercent);
        Assert.False(model.HasNonCouponDiscount);
        Assert.Equal(0m, model.DiscountAmount);
    }

    // ───────────────────────── Cobros ─────────────────────────

    /// <summary>
    /// Un reembolso es una fila con importe positivo y tipo <c>refund</c>.
    /// Sumarlo como cobro diría que la reserva está pagada justo cuando se
    /// devolvió el dinero.
    /// </summary>
    [Fact]
    public void A_refund_does_not_count_as_collected()
    {
        var row = CreateBookingRow(nights: 2, ratePerNight: 1_000m, taxRate: 0.16m, payments: [1_000m]);

        row.Payments.Add(new E.Payment
        {
            Id = Guid.CreateVersion7(),
            BookingId = row.Id,
            Provider = D.PaymentProvider.Cash,
            PaymentType = D.PaymentType.Refund,
            Amount = 400m,
            Status = D.PaymentStatus.Succeeded,
            PaidAtUtc = new DateTime(2026, 1, 2, 12, 0, 0, DateTimeKind.Utc)
        });

        var model = BookingMapping.ToModel(row, promo: null, 0.16m);

        Assert.Single(model.Payments);
        Assert.Equal(1_000m, model.Paid);
    }

    [Fact]
    public void A_payment_that_never_succeeded_does_not_count()
    {
        var row = CreateBookingRow(nights: 2, ratePerNight: 1_000m, taxRate: 0.16m, payments: [1_000m]);

        row.Payments.Add(new E.Payment
        {
            Id = Guid.CreateVersion7(),
            BookingId = row.Id,
            Provider = D.PaymentProvider.Stripe,
            PaymentType = D.PaymentType.Balance,
            Amount = 900m,
            Status = D.PaymentStatus.Failed,
            PaidAtUtc = new DateTime(2026, 1, 3, 12, 0, 0, DateTimeKind.Utc)
        });

        var model = BookingMapping.ToModel(row, promo: null, 0.16m);

        Assert.Single(model.Payments);
        Assert.Equal(1_000m, model.Paid);
    }

    // ───────────────────────── Huésped y unidad ─────────────────────────

    /// <summary>
    /// Una reserva de iCal puede no traer huésped. La pantalla tiene que poder
    /// pintarla igual, no caerse.
    /// </summary>
    [Fact]
    public void A_booking_without_a_guest_can_still_be_rendered()
    {
        var row = CreateBookingRow(nights: 2, ratePerNight: 1_000m, taxRate: 0.16m);
        row.Guest = null;
        row.GuestId = null;

        var model = BookingMapping.ToModel(row, promo: null, 0.16m);

        Assert.Equal("Sin huésped", model.GuestName);
        Assert.Equal("", model.GuestEmail);
        Assert.False(model.HasReachablePhone);
    }

    /// <summary>
    /// Olvidar un <c>Include</c> no debe producir una pantalla con huecos: la
    /// unidad y su categoría son obligatorias y el mensaje dice qué falta.
    /// </summary>
    [Fact]
    public void Without_the_unit_included_it_fails_saying_why()
    {
        var row = CreateBookingRow(nights: 2, ratePerNight: 1_000m, taxRate: 0.16m);
        row.Unit = null;

        var ex = Assert.Throws<InvalidOperationException>(
            () => BookingMapping.ToModel(row, promo: null, 0.16m));

        Assert.Contains("Include", ex.Message);
    }

    [Fact]
    public void Without_the_category_included_it_fails_saying_why()
    {
        var row = CreateBookingRow(nights: 2, ratePerNight: 1_000m, taxRate: 0.16m);
        row.Unit!.Category = null;

        var ex = Assert.Throws<InvalidOperationException>(
            () => BookingMapping.ToModel(row, promo: null, 0.16m));

        Assert.Contains("ThenInclude", ex.Message);
    }

    [Fact]
    public void Companions_come_out_in_the_stored_order()
    {
        var row = CreateBookingRow(nights: 2, ratePerNight: 1_000m, taxRate: 0.16m);

        row.Companions.Add(new E.BookingGuest { Name = "Tercero", SortOrder = 2 });
        row.Companions.Add(new E.BookingGuest { Name = "Primero", SortOrder = 0 });
        row.Companions.Add(new E.BookingGuest { Name = "Segundo", SortOrder = 1, IsChild = true });

        var model = BookingMapping.ToModel(row, promo: null, 0.16m);

        Assert.Equal(
            ["Primero", "Segundo", "Tercero"],
            model.Companions.Select(c => c.Name));

        Assert.True(model.Companions[1].IsChild);
    }

    // ───────────────────────── Altas ─────────────────────────

    [Theory]
    [InlineData("Ana Lucía Moreno", "Ana", "Lucía Moreno")]
    [InlineData("Ana", "Ana", "—")]
    [InlineData("   ", "—", "—")]
    [InlineData(null, "—", "—")]
    public void The_name_splits_the_same_way_as_in_the_seed(string? full, string first, string last)
    {
        var (f, l) = BookingMapping.SplitPersonName(full);

        Assert.Equal(first, f);
        Assert.Equal(last, l);
    }

    [Fact]
    public void The_next_code_continues_the_year_series()
    {
        var next = BookingMapping.NextCode(2026, ["AUR-2026-0007", "AUR-2026-0003", "AUR-2025-0099"]);

        Assert.Equal("AUR-2026-0008", next);
    }

    [Fact]
    public void With_no_codes_for_the_year_it_starts_at_one()
    {
        Assert.Equal("AUR-2026-0001", BookingMapping.NextCode(2026, []));
        Assert.Equal("AUR-2026-0001", BookingMapping.NextCode(2026, ["AUR-2025-0500"]));
    }

    /// <summary>
    /// Un folio con otro formato cuenta como cero y no bloquea el alta
    /// siguiente, que es lo que hacía el mock.
    /// </summary>
    [Fact]
    public void An_imported_code_in_another_format_does_not_block_the_series()
    {
        var next = BookingMapping.NextCode(2026, ["AUR-2026-XYZ", "AUR-2026-0004"]);

        Assert.Equal("AUR-2026-0005", next);
    }

    // ───────────────────────── Andamios ─────────────────────────

    private static PromoSnapshot CreatePromoSnapshot(string code, decimal percent) =>
        new(code, D.DiscountType.Percentage, percent);

    /// <summary>
    /// Una fila de reserva con sus hijas, ya cuadrada: los importes se calculan
    /// con las mismas reglas que usa la semilla.
    /// </summary>
    private static E.Booking CreateBookingRow(
        int nights,
        decimal ratePerNight,
        decimal taxRate,
        (string Name, decimal UnitPrice, int Quantity)[]? addons = null,
        decimal couponPercent = 0m,
        decimal[]? payments = null)
    {
        var id = Guid.CreateVersion7();
        var checkIn = new DateOnly(2026, 3, 10);

        var row = new E.Booking
        {
            Id = id,
            PropertyId = Guid.CreateVersion7(),
            BookingCode = "AUR-2026-0042",
            Status = D.BookingStatus.Confirmed,
            Source = D.BookingSource.Manual,
            CheckIn = checkIn,
            CheckOut = checkIn.AddDays(nights),
            Adults = 2,
            Children = 0,
            Currency = "MXN",
            SpecialRequests = "Llegada tarde.",
            CreatedAtUtc = new DateTime(2026, 2, 1, 12, 0, 0, DateTimeKind.Utc),
            UpdatedAtUtc = new DateTime(2026, 2, 1, 12, 0, 0, DateTimeKind.Utc),

            Unit = new E.Unit
            {
                Name = "Cabaña Marea",
                BasePrice = ratePerNight,
                MaxAdults = 2,
                Category = new E.UnitCategory { Name = "Cabaña" }
            },

            Guest = new E.Guest
            {
                FirstName = "Ana",
                LastName = "Moreno",
                Email = "ana@example.test",
                PhoneNational = "5512345678",
                PhoneCountryCode = "MX"
            }
        };

        foreach (var addon in addons ?? [])
        {
            row.Addons.Add(new E.BookingAddon
            {
                Id = Guid.CreateVersion7(),
                BookingId = id,
                AddonNameSnapshot = addon.Name,
                UnitPriceSnapshot = addon.UnitPrice,
                Quantity = addon.Quantity,
                LineTotal = addon.UnitPrice * addon.Quantity
            });
        }

        var day = 0;

        foreach (var amount in payments ?? [])
        {
            row.Payments.Add(new E.Payment
            {
                Id = Guid.CreateVersion7(),
                BookingId = id,
                Provider = D.PaymentProvider.Cash,
                PaymentType = day == 0 ? D.PaymentType.Deposit : D.PaymentType.Balance,
                Amount = amount,
                Status = D.PaymentStatus.Succeeded,
                PaidAtUtc = new DateTime(2026, 2, 1, 12, 0, 0, DateTimeKind.Utc).AddDays(day++)
            });
        }

        row.SubtotalAmount = ratePerNight * nights;
        var discount = Math.Round(row.SubtotalAmount * (couponPercent / 100m), 2);

        Recalculate(row, discount, taxRate);

        return row;
    }

    /// <summary>
    /// Rellena los importes derivados con las mismas reglas que la semilla, de
    /// modo que la fila es consistente antes de pedirle a la vista que la
    /// recalcule.
    /// </summary>
    private static void Recalculate(E.Booking row, decimal discount, decimal taxRate)
    {
        row.AddonsAmount = row.Addons.Sum(a => a.LineTotal);
        row.DiscountAmount = discount;

        var taxable = row.SubtotalAmount - discount + row.AddonsAmount;

        row.TaxAmount = Math.Round(taxable * taxRate, 2);

        // Los servicios entregados entran en el total sin impuesto encima: los
        // precios del catálogo son los que ve el huésped en el portal.
        row.TotalAmount = taxable + row.TaxAmount + row.ServicesAmount;
        row.PaidAmount = row.Payments
            .Where(p => p.Status == D.PaymentStatus.Succeeded && p.PaymentType != D.PaymentType.Refund)
            .Sum(p => p.Amount);
    }
}
