using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Availability.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.RateRules.Services;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;
using MAvail = AuraStay.Web.Features.Hospitality.Availability.Models;
using MBook = AuraStay.Web.Features.Hospitality.Bookings.Models;
using MRate = AuraStay.Web.Features.Hospitality.RateRules.Models;

namespace AuraStay.Web.Common.Persistence.Seed;

/// <summary>
/// Siembra la base de desarrollo con los mismos datos que hoy viven en los
/// servicios mock.
/// </summary>
/// <remarks>
/// <b>Los datos los generan los propios mocks</b>, no una copia de su lógica:
/// el sembrador construye <see cref="BookingMockService"/>,
/// <see cref="AvailabilityMockService"/> y <see cref="RateRuleMockService"/>,
/// lee su semilla y la traduce a filas. Así lo que devuelve un
/// <c>SELECT</c> es exactamente lo que pintan las cuatro vistas, y la
/// comparación entre las dos sirve de prueba al sustituir cada servicio por
/// EF Core. Reimplementar aquí la generación daría dos datasets parecidos y
/// ninguna forma de saber cuál está mal.
///
/// Es idempotente: si ya hay una propiedad, no hace nada.
/// </remarks>
public static class DatabaseSeeder
{
    public static async Task RunAsync(IServiceProvider services, CancellationToken ct = default)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var log = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DatabaseSeeder));

        if (await db.Properties.AnyAsync(ct))
        {
            log.LogInformation("La semilla ya está aplicada: {Count} propiedades. No se toca nada.",
                await db.Properties.CountAsync(ct));
            return;
        }

        // Los tres mocks, con el dueño de cada dato en su sitio: las reservas
        // las tiene BookingMockService, y los otros dos se las piden.
        var mockBookings = new BookingMockService();
        var mockAvailability = new AvailabilityMockService(mockBookings);
        var mockRules = new RateRuleMockService(mockBookings);

        var property = SeedProperty(db);
        var users = SeedUsers(db);
        var units = SeedInventory(db, mockBookings);
        var addons = SeedAddons(db, mockBookings);
        var promos = SeedPromoCodes(db, mockBookings);

        var guests = SeedGuests(db, mockBookings);
        SeedBookings(db, mockBookings, units, addons, promos, guests, users, property);
        SeedManualBlocks(db, mockAvailability, units, users);
        SeedRateRules(db, mockRules, units, users);

        var rows = await db.SaveChangesAsync(ct);

        log.LogInformation(
            "Semilla aplicada: {Rows} filas · {Units} unidades · {Bookings} reservas · {Blocks} bloqueos · {Rules} reglas.",
            rows, units.Count, mockBookings.Snapshot.Count, mockAvailability.Blocks.Count, mockRules.Rules.Count);
    }

    // ───────────────────────── Propiedad y usuarios ─────────────────────────

    private static E.Property SeedProperty(AppDbContext db)
    {
        var property = new E.Property
        {
            Id = SeedIds.Property,
            Name = "Aura Cabañas",
            Slug = "aura-cabanas",
            ThemeKey = "aura-cabanas",
            DefaultCurrency = "MXN",
            DefaultLanguage = "es",

            // De aquí saldrá el TaxRate que hoy está clavado en 0.16m en
            // Booking y en PricingEngineMock.
            TaxRatePercent = 16.00m,
            DepositPercent = 30.00m,

            // El switch que hoy está hardcodeado a true en las vistas.
            WhatsAppEnabled = true,
            WhatsAppNumber = "5215512345678",

            CheckInTime = new TimeOnly(15, 0),
            CheckOutTime = new TimeOnly(12, 0),
            IsActive = true
        };

        db.Properties.Add(property);

        // Solo Hospitality está construido. Los otros cuatro módulos existen
        // en el menú como entradas inertes, y aquí quedan apagados: es el dato
        // que el sidebar leerá en vez de la lista fija de MenuData.Service.
        db.PropertyModules.AddRange(
            new E.PropertyModule { PropertyId = property.Id, ModuleKey = "hospitality", IsEnabled = true },
            new E.PropertyModule { PropertyId = property.Id, ModuleKey = "cms", IsEnabled = false },
            new E.PropertyModule { PropertyId = property.Id, ModuleKey = "events", IsEnabled = false },
            new E.PropertyModule { PropertyId = property.Id, ModuleKey = "restaurant", IsEnabled = false },
            new E.PropertyModule { PropertyId = property.Id, ModuleKey = "notifications", IsEnabled = false });

        return property;
    }

    /// <summary>
    /// Los usuarios que hoy son las cadenas <c>"Recepción"</c> y
    /// <c>"Gerencia"</c> clavadas en las vistas.
    /// </summary>
    /// <remarks>
    /// Van antes que cualquier dato operativo porque <c>CreatedByUserId</c> es
    /// NOT NULL en bloqueos y reglas de tarifa: sin estas filas no se puede
    /// insertar ni un bloqueo.
    ///
    /// <b>Ninguno puede iniciar sesión.</b> Se siembran <b>sin contraseña</b>,
    /// que es como ASP.NET Core Identity representa una cuenta que no puede
    /// entrar: no son credenciales, son el destino de las claves ajenas. La
    /// primera contraseña real la pone <c>--set-password</c>, de modo que no
    /// hay ninguna escrita en el repositorio ni en el historial de Git.
    /// </remarks>
    private static StaffIds SeedUsers(AppDbContext db)
    {
        // Las filas se construyen a mano y no con UserManager.CreateAsync:
        // la semilla necesita ids FIJOS para que la base se pueda recrear sin
        // que cambien, y CreateAsync no deja elegirlos. A cambio hay que
        // rellenar lo que normalmente rellena Identity, que es lo que hace
        // este ayudante.
        static E.User Staff(Guid id, string fullName, string email, UserRole role, bool active)
        {
            // Identity busca por la version normalizada, no por el correo tal
            // cual: sin esto, FindByEmailAsync no encontraria a nadie.
            var normalized = email.ToUpperInvariant();

            return new E.User
            {
                Id = id,
                PropertyId = role == UserRole.SuperAdmin ? null : SeedIds.Property,
                FullName = fullName,

                // El correo es tambien el nombre de usuario: el panel no tiene
                // alias, y dos identificadores para la misma persona solo
                // crean la pregunta de cual manda.
                UserName = email,
                NormalizedUserName = normalized,
                Email = email,
                NormalizedEmail = normalized,
                EmailConfirmed = true,

                // Sin contrasena. Identity lo entiende como que esta cuenta no
                // puede entrar.
                PasswordHash = null,

                Role = role,
                IsActive = active,
                LockoutEnabled = true,

                // Derivados del id y no aleatorios, por la misma razon que los
                // ids: sembrar dos veces tiene que dar la misma base. Los dos
                // sellos solo necesitan ser estables y opacos.
                SecurityStamp = id.ToString("N").ToUpperInvariant(),
                ConcurrencyStamp = id.ToString()
            };
        }

        var management = Staff(
            SeedIds.Management, "Gerencia", "gerencia@aura-cabanas.test", UserRole.Admin, active: true);

        var reception = Staff(
            SeedIds.Reception, "Recepción", "recepcion@aura-cabanas.test", UserRole.Staff, active: true);

        // No es una persona: es el autor de lo que entra por web, iCal o
        // webhook y necesita un responsable en la tabla.
        var system = Staff(
            SeedIds.SystemUser, "Sistema", "sistema@aura-cabanas.test", UserRole.Staff, active: false);

        db.Users.AddRange(management, reception, system);

        return new StaffIds(management.Id, reception.Id, system.Id);
    }

    private readonly record struct StaffIds(Guid Management, Guid Reception, Guid System)
    {
        /// <summary>Traduce el <c>CreatedBy</c> de texto de los mocks a una clave ajena.</summary>
        public Guid Resolve(string? createdBy) => createdBy switch
        {
            "Gerencia" => Management,
            "Recepción" => Reception,
            _ => System
        };
    }

    // ───────────────────────────── Inventario ─────────────────────────────

    /// <summary>
    /// Categorías y unidades, con ids <b>deterministas</b>.
    /// </summary>
    /// <remarks>
    /// Deterministas porque el código todavía referencia las unidades por
    /// nombre: mientras dure la transición a <c>UnitId</c>, un id estable
    /// permite escribir consultas a mano y volver a crear la base sin que los
    /// enlaces dejen de valer.
    /// </remarks>
    private static Dictionary<string, Guid> SeedInventory(AppDbContext db, BookingMockService mock)
    {
        var categories = mock.Units
            .Select(u => u.Category)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.Ordinal)
            .Select((name, index) => new E.UnitCategory
            {
                Id = DeterministicId(1, index),
                PropertyId = SeedIds.Property,
                Name = name,
                SortOrder = index
            })
            .ToList();

        db.UnitCategories.AddRange(categories);

        var categoryByName = categories.ToDictionary(c => c.Name, c => c.Id, StringComparer.Ordinal);
        var unitIdByName = new Dictionary<string, Guid>(StringComparer.Ordinal);

        var units = mock.Units.Select((u, index) =>
        {
            var id = DeterministicId(2, index);
            unitIdByName[u.Name] = id;

            return new E.Unit
            {
                Id = id,
                PropertyId = SeedIds.Property,
                UnitCategoryId = categoryByName[u.Category],
                Name = u.Name,
                Slug = Slugify(u.Name),
                BasePrice = u.BaseRate,
                MaxAdults = u.MaxAdults,
                MaxChildren = u.MaxChildren,
                Status = UnitStatus.Active
            };
        }).ToList();

        db.Units.AddRange(units);

        return unitIdByName;
    }

    private static Dictionary<string, Guid> SeedAddons(AppDbContext db, BookingMockService mock)
    {
        var byName = new Dictionary<string, Guid>(StringComparer.Ordinal);

        var addons = mock.AvailableAddons.Select((a, index) =>
        {
            var id = DeterministicId(3, index);
            byName[a.Name] = id;

            return new E.Addon
            {
                Id = id,
                PropertyId = SeedIds.Property,
                Name = a.Name,
                Price = a.UnitPrice,
                PricingType = ChargeFor(a.Name),
                Description = DescriptionFor(a.Name),
                IsActive = true
            };
        }).ToList();

        // «Limpieza diaria» no sale del mock: ninguna reserva sembrada la
        // contrató, y por eso no está en su catálogo. Entra aquí porque es el
        // único extra «por noche» del negocio, y sin ella la columna de tipo
        // de cobro de la pantalla no tendría ninguna fila azul que enseñar
        // —el mismo problema que tenían los seis filtros de Cupones con tres
        // cupones idénticos—. No es un dato inventado: es la quinta entrada
        // que PricingCatalog ya suponía, traída a la tabla que manda.
        addons.Add(new E.Addon
        {
            Id = DeterministicId(3, addons.Count),
            PropertyId = SeedIds.Property,
            Name = "Limpieza diaria",
            Price = 180m,
            PricingType = AddonPricingType.PerNight,
            Description = DescriptionFor("Limpieza diaria"),
            IsActive = true
        });

        db.Addons.AddRange(addons);

        return byName;
    }

    /// <summary>
    /// Cómo se multiplica cada extra del catálogo sembrado.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Antes se sembraban los cinco como <c>per_stay</c></b> y el comentario
    /// decía que «en V1 todos son por estancia». No era cierto del negocio: un
    /// desayuno buffet se cobra por persona, y cobrarlo una sola vez le regala
    /// el de todos los acompañantes. El dato falso no se notaba porque ninguna
    /// pantalla leía la columna.
    /// </para>
    /// <para>
    /// El reparto es <b>el que <c>PricingCatalog</c> ya suponía</b> en el motor
    /// de precios, traído a la tabla que manda. Mientras el motor siga con su
    /// lista escrita a mano hay dos copias, y por eso coinciden a propósito:
    /// el día que el motor lea <c>core.Addons</c>, la cifra no cambia.
    /// </para>
    /// </remarks>
    private static AddonPricingType ChargeFor(string name) => name switch
    {
        "Desayuno buffet" => AddonPricingType.PerGuest,
        "Limpieza diaria" => AddonPricingType.PerNight,

        // Traslado, masaje, cena y cuna son cargo único por reserva. El masaje
        // y la cena son del negocio: se contratan para la pareja, no por
        // cabeza, y así los cotiza ya el motor.
        _ => AddonPricingType.PerStay
    };

    /// <summary>
    /// La descripción comercial de cada extra sembrado.
    /// </summary>
    /// <remarks>
    /// El catálogo del mock solo tiene nombre y precio, así que la columna
    /// quedaba en <c>null</c> en las seis filas. Con todas vacías, la pantalla
    /// de servicios premium enseñaría «Sin descripción» seis veces y no se
    /// vería ni el truncado ni el buscador por descripción.
    /// </remarks>
    private static string? DescriptionFor(string name) => name switch
    {
        "Desayuno buffet" =>
            "Buffet completo en el restaurante principal, de 7:00 a 11:00. Por persona y día.",

        "Traslado aeropuerto" =>
            "Vehículo privado con chofer, hasta 4 pasajeros. Ida y vuelta incluidas.",

        "Masaje en suite" =>
            "Masaje relajante de 60 minutos en la propia unidad, con terapeuta certificado.",

        "Cena romántica" =>
            "Cena de tres tiempos en la playa, con montaje privado y maridaje.",

        "Cuna para bebé" =>
            "Cuna de viaje con ropa de cama, montada antes de la llegada. Sin cargo.",

        "Limpieza diaria" =>
            "Servicio de camarista todos los días de la estancia, en lugar del cambio a mitad.",

        _ => null
    };

    /// <summary>
    /// El catálogo de cupones: los tres que redimen las reservas sembradas,
    /// más cinco que existen para que la pantalla tenga los demás estados.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Los tres primeros —<c>AURA10</c>, <c>VERANO15</c> y
    /// <c>RESIDENTE20</c>— no se pueden tocar de código ni de porcentaje:
    /// <see cref="BookingMockService"/> los reparte entre las reservas que
    /// esta misma semilla escribe, y <c>PricingCatalog</c> y varias pruebas
    /// los nombran. Lo que sí se les da aquí es <b>forma distinta</b>, porque
    /// tres cupones idénticos dejaban la pantalla de Cupones con los seis
    /// filtros y los cuatro indicadores vacíos.
    /// </para>
    /// <para>
    /// <b><c>CurrentUses</c> sale de las reservas</b>, no de un número
    /// inventado. Es un contador derivado: si dijera siete y hubiera seis
    /// reservas apuntando al cupón, la barra de usos mentiría desde el primer
    /// arranque. Los cinco cupones nuevos son la excepción, y se dice por qué
    /// en cada uno.
    /// </para>
    /// <para>
    /// Las fechas de calendario (Navidad, Semana Santa) van en su fecha de
    /// verdad y el resto es relativo a hoy, igual que en las reglas de tarifa.
    /// </para>
    /// </remarks>
    private static Dictionary<string, Guid> SeedPromoCodes(AppDbContext db, BookingMockService mock)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);

        // Cuántas veces redime cada código el lote de reservas que se siembra
        // a continuación. Es la fuente de CurrentUses.
        var redeemed = mock.Snapshot
            .Where(b => !string.IsNullOrEmpty(b.CouponCode))
            .GroupBy(b => b.CouponCode!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        int UsesOf(string code) => redeemed.TryGetValue(code, out var count) ? count : 0;

        var byCode = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var index = 0;

        E.PromoCode Add(
            string code,
            DiscountType type,
            decimal value,
            int minNights,
            DateOnly from,
            DateOnly through,
            int? maxUses,
            int currentUses,
            bool isActive)
        {
            var id = DeterministicId(4, index++);
            byCode[code] = id;

            return new E.PromoCode
            {
                Id = id,
                PropertyId = SeedIds.Property,
                Code = code,
                DiscountType = type,
                DiscountValue = value,
                MinNights = minNights,
                ValidFrom = from,

                // ValidTo es inclusiva, como ThroughDate.
                ValidTo = through,
                MaxUses = maxUses,
                CurrentUses = currentUses,
                IsActive = isActive
            };
        }

        var residenteUses = UsesOf("RESIDENTE20");

        List<E.PromoCode> promos =
        [
            // ── Los tres que las reservas redimen ──

            // El de siempre: sin mínimo y sin límite.
            Add("AURA10", DiscountType.Percentage, 10m, 1,
                today.AddMonths(-6), today.AddMonths(6),
                maxUses: null, currentUses: UsesOf("AURA10"), isActive: true),

            // Con mínimo de noches y un límite holgado.
            Add("VERANO15", DiscountType.Percentage, 15m, 3,
                today.AddMonths(-6), today.AddMonths(6),
                maxUses: UsesOf("VERANO15") + 40, currentUses: UsesOf("VERANO15"), isActive: true),

            // Un uso por encima de lo canjeado, para que quede por encima del
            // 80 % y encienda el indicador de «por agotarse». Se calcula a
            // partir del recuento real en vez de fijar un número: el lote de
            // reservas cambia con la fecha de arranque, y un 7 escrito a mano
            // podría quedar por debajo de los canjes y romper la restricción
            // CK_PromoCodes_Uses.
            Add("RESIDENTE20", DiscountType.Percentage, 20m, 2,
                today.AddMonths(-6), today.AddMonths(6),
                maxUses: residenteUses + 1, currentUses: residenteUses, isActive: true),

            // ── Los cinco que existen para los demás estados ──
            //
            // Ninguna reserva sembrada los nombra, así que su CurrentUses no
            // tiene reservas detrás. Es deliberado y es la única forma de que
            // «agotado» y el bloqueo de borrado se puedan ver: el generador de
            // reservas solo reparte los tres códigos de arriba.

            // Monto fijo, para que la columna de descuento tenga los dos
            // colores. Vence en cinco días: enciende «por vencer».
            Add("BIENVENIDA500", DiscountType.Fixed, 500m, 2,
                today.AddMonths(-1), today.AddDays(5),
                maxUses: null, currentUses: 3, isActive: true),

            // Programado: su vigencia todavía no empieza.
            Add("NAVIDAD25", DiscountType.Percentage, 25m, 3,
                new DateOnly(today.Year, 12, 18), new DateOnly(today.Year + 1, 1, 5),
                maxUses: 30, currentUses: 0, isActive: true),

            // Agotado: sin usos libres aunque esté encendido y vigente. Es
            // también el que no se deja borrar.
            Add("TIKTOK10", DiscountType.Percentage, 10m, 1,
                today.AddMonths(-2), today.AddMonths(2),
                maxUses: 25, currentUses: 25, isActive: true),

            // Expirado: Semana Santa del año pasado.
            Add("SEMANASANTA12", DiscountType.Percentage, 12m, 4,
                new DateOnly(today.Year - 1, 3, 28), new DateOnly(today.Year - 1, 4, 6),
                maxUses: 40, currentUses: 18, isActive: true),

            // Apagado: preparado y sin encender, para el filtro «Inactivos».
            // Sin canjes, así que además es el que sí se puede borrar.
            Add("PRENSA30", DiscountType.Percentage, 30m, 1,
                today, today.AddMonths(3),
                maxUses: 10, currentUses: 0, isActive: false)
        ];

        db.PromoCodes.AddRange(promos);

        return byCode;
    }

    // ────────────────────────── Huéspedes y reservas ──────────────────────────

    /// <summary>
    /// Un huésped por correo, no uno por reserva.
    /// </summary>
    /// <remarks>
    /// Es la primera decisión de normalización del modelo: si dos reservas
    /// traen el mismo correo, comparten fila y el historial del huésped existe.
    /// Los mocks no distinguen, así que aquí es donde se ve el efecto.
    /// </remarks>
    private static Dictionary<string, Guid> SeedGuests(AppDbContext db, BookingMockService mock)
    {
        var byEmail = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var index = 0;

        foreach (var booking in mock.Snapshot.OrderBy(b => b.Code, StringComparer.Ordinal))
        {
            if (byEmail.ContainsKey(booking.GuestEmail))
                continue;

            var (first, last) = SplitName(booking.GuestName);
            var id = DeterministicId(5, index++);
            byEmail[booking.GuestEmail] = id;

            db.Guests.Add(new E.Guest
            {
                Id = id,
                PropertyId = SeedIds.Property,
                FirstName = first,
                LastName = last,
                Email = booking.GuestEmail,

                // El número nacional pelado y el ISO del teléfono, separados,
                // igual que en el modelo de los slices.
                PhoneNational = booking.GuestPhone,
                PhoneCountryCode = booking.GuestPhoneCountry,

                // NationalityCode queda null a propósito: los mocks no
                // capturan nacionalidad, y es un dato distinto del país del
                // teléfono. Rellenarlo con el del teléfono sería inventar.
                NationalityCode = null,

                Notes = booking.GuestNotes
            });
        }

        return byEmail;
    }

    private static void SeedBookings(
        AppDbContext db,
        BookingMockService mock,
        Dictionary<string, Guid> units,
        Dictionary<string, Guid> addons,
        Dictionary<string, Guid> promos,
        Dictionary<string, Guid> guests,
        StaffIds users,
        E.Property property)
    {
        foreach (var b in mock.Snapshot)
        {
            var createdAt = b.CreatedOn.ToDateTime(new TimeOnly(12, 0));

            db.Bookings.Add(new E.Booking
            {
                Id = b.Id,
                PropertyId = property.Id,
                UnitId = units[b.UnitName],
                GuestId = guests[b.GuestEmail],
                PromoCodeId = b.CouponCode is { Length: > 0 } code && promos.TryGetValue(code, out var promoId)
                    ? promoId
                    : null,

                BookingCode = b.Code,
                Source = MapSource(b.Source),
                Status = MapStatus(b.Status),

                CheckIn = b.CheckIn,
                CheckOut = b.CheckOut,
                Adults = b.Adults,
                Children = b.Children,

                Currency = property.DefaultCurrency,
                SubtotalAmount = b.RoomSubtotal,
                AddonsAmount = b.AddonsTotal,
                DiscountAmount = b.DiscountAmount,
                TaxAmount = b.Taxes,
                TotalAmount = b.Total,
                PaidAmount = b.Paid,

                SpecialRequests = b.GuestNotes,

                // Lo que entra por web o por iCal no tiene autor humano.
                CreatedByUserId = b.Source == MBook.BookingSource.Manual ? users.Reception : null,

                CreatedAtUtc = createdAt,
                UpdatedAtUtc = createdAt
            });

            SeedCompanions(db, b);
            SeedNightlyRates(db, b);
            SeedBookingAddons(db, b, addons);
            SeedPayments(db, b, property, users);
            SeedStatusHistory(db, b, users, createdAt);
        }
    }

    private static void SeedCompanions(AppDbContext db, MBook.Booking b)
    {
        var order = 0;

        foreach (var companion in b.Companions)
        {
            db.BookingGuests.Add(new E.BookingGuest
            {
                Id = Guid.CreateVersion7(),
                BookingId = b.Id,
                Name = companion.Name,
                IsChild = companion.IsChild,
                SortOrder = order++
            });
        }
    }

    /// <summary>
    /// Una fila por noche, con la tarifa que se cobró.
    /// </summary>
    /// <remarks>
    /// El mock guarda una sola <c>RatePerNight</c> plana, así que todas las
    /// noches salen iguales y con <c>AppliedRuleName = "Tarifa Base"</c>. No
    /// se reparte el <c>+25%</c> de viernes y sábado de
    /// <c>PricingEngineMock</c> porque la reserva sembrada no lo cobró: esa
    /// columna es un <i>snapshot</i> de lo que se facturó, y rellenarla con lo
    /// que hoy diría el motor desajustaría la suma contra
    /// <c>SubtotalAmount</c>.
    /// </remarks>
    private static void SeedNightlyRates(AppDbContext db, MBook.Booking b)
    {
        for (var night = b.CheckIn; night < b.CheckOut; night = night.AddDays(1))
        {
            db.BookingNightlyRates.Add(new E.BookingNightlyRate
            {
                Id = Guid.CreateVersion7(),
                BookingId = b.Id,
                StayDate = night,
                RateAmount = b.RatePerNight,
                AppliedRuleName = "Tarifa Base"
            });
        }
    }

    private static void SeedBookingAddons(AppDbContext db, MBook.Booking b, Dictionary<string, Guid> addons)
    {
        foreach (var addon in b.Addons)
        {
            if (!addons.TryGetValue(addon.Name, out var addonId))
                continue;

            db.BookingAddons.Add(new E.BookingAddon
            {
                Id = Guid.CreateVersion7(),
                BookingId = b.Id,
                AddonId = addonId,

                // Snapshot: el nombre y el precio del momento de la compra, no
                // los del catálogo de hoy.
                AddonNameSnapshot = addon.Name,
                UnitPriceSnapshot = addon.UnitPrice,
                Quantity = addon.Quantity,
                LineTotal = addon.Total
            });
        }
    }

    private static void SeedPayments(AppDbContext db, MBook.Booking b, E.Property property, StaffIds users)
    {
        var ordered = b.Payments.OrderBy(p => p.Date).ToList();

        for (var i = 0; i < ordered.Count; i++)
        {
            var p = ordered[i];

            // Un solo cobro que cubre el total es un pago completo; el primero
            // de varios es el anticipo y los siguientes, saldo.
            var type = ordered.Count == 1 && p.Amount >= b.Total
                ? PaymentType.Full
                : i == 0 ? PaymentType.Deposit : PaymentType.Balance;

            var provider = MapProvider(p.Method);

            db.Payments.Add(new E.Payment
            {
                Id = p.Id,
                PropertyId = property.Id,
                BookingId = b.Id,
                Provider = provider,
                ProviderPaymentRef = p.Reference,

                // Sin ProviderEventId: no hubo webhook. La columna existe para
                // la idempotencia de los cobros en línea de verdad, y su índice
                // único está filtrado justo por eso.
                ProviderEventId = null,

                PaymentType = type,
                Amount = p.Amount,
                Currency = property.DefaultCurrency,
                Status = PaymentStatus.Succeeded,

                // Cobrado en recepción salvo que haya entrado por pasarela.
                RecordedByUserId = provider == PaymentProvider.Stripe ? null : users.Reception,

                PaidAtUtc = p.Date.ToDateTime(new TimeOnly(12, 0))
            });
        }
    }

    /// <summary>
    /// Una sola fila por reserva: el alta, directa al estado actual.
    /// </summary>
    /// <remarks>
    /// La semilla <b>no reconstruye las transiciones intermedias</b> porque no
    /// las conoce: los mocks guardan el estado final y nada más. Inventar una
    /// cadena <c>pending → confirmed → checked_in</c> con fechas fabricadas
    /// llenaría de ficción la única tabla que existe para saber qué pasó de
    /// verdad.
    /// </remarks>
    private static void SeedStatusHistory(AppDbContext db, MBook.Booking b, StaffIds users, DateTime createdAt)
    {
        db.BookingStatusHistory.Add(new E.BookingStatusHistory
        {
            Id = Guid.CreateVersion7(),
            BookingId = b.Id,
            FromStatus = null,
            ToStatus = MapStatus(b.Status),
            ChangedByUserId = b.Source == MBook.BookingSource.Manual ? users.Reception : null,
            Reason = "Alta de la semilla de desarrollo.",
            ChangedAtUtc = createdAt
        });
    }

    // ──────────────────────── Bloqueos y reglas ────────────────────────

    private static void SeedManualBlocks(
        AppDbContext db,
        AvailabilityMockService mock,
        Dictionary<string, Guid> units,
        StaffIds users)
    {
        foreach (var block in mock.Blocks)
        {
            db.ManualBlocks.Add(new E.ManualBlock
            {
                Id = block.Id,
                PropertyId = SeedIds.Property,
                UnitId = units[block.UnitName],
                StartDate = block.From,

                // To exclusivo en el modelo, EndDate exclusivo en la tabla: el
                // mismo convenio, así que la copia es directa.
                EndDate = block.To,

                Reason = MapBlockKind(block.Kind),
                Notes = block.Note,
                ExportToIcal = block.ExportToIcal,
                CreatedByUserId = users.Resolve(block.CreatedBy),

                // Ninguno de la semilla se liberó antes de tiempo.
                ReleasedAtUtc = null,

                CreatedAtUtc = block.CreatedOn.ToDateTime(new TimeOnly(12, 0))
            });
        }
    }

    private static void SeedRateRules(
        AppDbContext db,
        RateRuleMockService mock,
        Dictionary<string, Guid> units,
        StaffIds users)
    {
        foreach (var rule in mock.Rules)
        {
            db.RateRules.Add(new E.RateRule
            {
                Id = rule.Id,
                PropertyId = SeedIds.Property,
                UnitId = units[rule.UnitName],
                Name = rule.Name,
                StartDate = rule.From,

                // Through inclusiva en el modelo, ThroughDate inclusiva en la
                // tabla. El nombre distinto es justo lo que evita confundirla
                // con el EndDate exclusivo de los bloqueos.
                ThroughDate = rule.Through,

                PriceOverride = rule.RatePerNight,
                MinNights = rule.MinNights,

                // Las dos máscaras ponen el lunes en el bit 0, así que el
                // valor numérico se conserva.
                DaysOfWeekMask = (RuleDaysMask)(byte)rule.Days,

                Priority = rule.Priority,
                IsActive = rule.IsActive,
                CreatedByUserId = users.Resolve(rule.CreatedBy),
                CreatedAtUtc = rule.CreatedOn.ToDateTime(new TimeOnly(12, 0))
            });
        }
    }

    // ───────────────────────────── Traducción ─────────────────────────────

    private static Domain.BookingStatus MapStatus(MBook.BookingStatus status) => status switch
    {
        MBook.BookingStatus.Pending => Domain.BookingStatus.Pending,
        MBook.BookingStatus.Confirmed => Domain.BookingStatus.Confirmed,
        MBook.BookingStatus.CheckedIn => Domain.BookingStatus.CheckedIn,
        MBook.BookingStatus.CheckedOut => Domain.BookingStatus.CheckedOut,
        MBook.BookingStatus.Cancelled => Domain.BookingStatus.Cancelled,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Estado de reserva sin equivalente.")
    };

    private static Domain.BookingSource MapSource(MBook.BookingSource source) => source switch
    {
        MBook.BookingSource.WebDirect => Domain.BookingSource.WebDirect,
        MBook.BookingSource.BookingIcal => Domain.BookingSource.BookingIcal,
        MBook.BookingSource.AirbnbIcal => Domain.BookingSource.AirbnbIcal,
        MBook.BookingSource.Manual => Domain.BookingSource.Manual,
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, "Canal sin equivalente.")
    };

    private static Domain.BlockKind MapBlockKind(MAvail.BlockKind kind) => kind switch
    {
        MAvail.BlockKind.Maintenance => Domain.BlockKind.Maintenance,
        MAvail.BlockKind.OwnerUse => Domain.BlockKind.OwnerUse,
        MAvail.BlockKind.Internal => Domain.BlockKind.Internal,
        MAvail.BlockKind.DeepCleaning => Domain.BlockKind.DeepCleaning,
        MAvail.BlockKind.PrivateEvent => Domain.BlockKind.PrivateEvent,
        MAvail.BlockKind.SeasonalClosure => Domain.BlockKind.SeasonalClosure,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Motivo de bloqueo sin equivalente.")
    };

    /// <summary>
    /// <c>PaymentMethod</c> dice <i>cómo</i> se cobró; <c>Provider</c> dice
    /// <i>con quién</i>. No son el mismo enum con otro nombre.
    /// </summary>
    private static PaymentProvider MapProvider(MBook.PaymentMethod method) => method switch
    {
        MBook.PaymentMethod.Cash => PaymentProvider.Cash,
        MBook.PaymentMethod.Transfer => PaymentProvider.Transfer,
        MBook.PaymentMethod.CardTerminal => PaymentProvider.PosTerminal,

        // La pasarela de la demo es Stripe; el día que haya dos, esto sale del
        // propio movimiento y no de una suposición.
        MBook.PaymentMethod.OnlineGateway => PaymentProvider.Stripe,

        _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Método de pago sin equivalente.")
    };

    // ───────────────────────────── Utilidades ─────────────────────────────

    /// <summary>Id estable entre recreaciones de la base.</summary>
    private static Guid DeterministicId(int bucket, int index) =>
        new($"0199c0de-{bucket:0000}-7000-8000-{index:000000000000}");

    private static (string First, string Last) SplitName(string fullName)
    {
        var parts = fullName.Split(' ', 2, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        return parts.Length switch
        {
            0 => ("—", "—"),
            1 => (parts[0], "—"),
            _ => (parts[0], parts[1])
        };
    }

    private static string Slugify(string name)
    {
        var normalized = name.Normalize(System.Text.NormalizationForm.FormD);
        var builder = new System.Text.StringBuilder(normalized.Length);

        foreach (var ch in normalized)
        {
            var category = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch);

            if (category == System.Globalization.UnicodeCategory.NonSpacingMark)
                continue;

            if (char.IsLetterOrDigit(ch))
                builder.Append(char.ToLowerInvariant(ch));
            else if (builder.Length > 0 && builder[^1] != '-')
                builder.Append('-');
        }

        return builder.ToString().Trim('-');
    }
}
