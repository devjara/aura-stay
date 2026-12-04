using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Availability.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.RateRules.Services;
using AuraStay.Web.Features.Luggage.Storage.Services;
using AuraStay.Web.Features.Luggage.LostProperty.Services;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Devices.Registry.Services;
using AuraStay.Web.Features.Admin.Roles.Services;
using AuraStay.Web.Features.Hospitality.Supplies.Services;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.TableBookings.Models;
using Microsoft.AspNetCore.DataProtection;
using ReusableTagKindView = AuraStay.Web.Features.Devices.Registry.Models.ReusableTagKind;
using PlateDestinationView = AuraStay.Web.Features.Devices.Registry.Models.PlateDestination;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;
using MAvail = AuraStay.Web.Features.Hospitality.Availability.Models;
using MLuggage = AuraStay.Web.Features.Luggage.Storage.Models;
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
            log.LogInformation("La semilla ya está aplicada: {Count} propiedades.",
                await db.Properties.CountAsync(ct));

            // Antes esto era un `return` seco. Ya no: el detalle del
            // inventario —m², descripción, fotos y amenidades— se añadió
            // cuando se construyó la pantalla de Unidades, y las bases
            // sembradas antes se quedarían sin él para siempre. Rehacer la
            // base no es alternativa: se llevaría por delante las reservas,
            // los bloqueos y los cupones que ya haya.
            await CompleteInventoryAsync(db, log, ct);
            await CompletePaymentsAsync(db, log, ct);
            await CompleteIcalFeedsAsync(db, log, ct);
            await CompleteResortActivitiesAsync(db, log, ct);
            await CompletePrivateEventInquiriesAsync(db, log, ct);
            await CompleteInquiryGuestsAsync(db, log, ct);
            await CompleteLuggageAsync(db, log, ct);
            await CompleteLostPropertyAsync(db, log, ct);
            await CompleteNotificationsAsync(db, services, log, ct);
            await CompleteDevicesAsync(db, log, ct);
            await CompleteStaffAccessAsync(db, log, ct);
            await CompleteSuppliesAsync(db, log, ct);
            await CompleteRestaurantsAsync(db, log, ct);
            await CompleteServiceCatalogAsync(db, log, ct);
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

        // Tambien en la base nueva: los pagos que salen de las reservas son
        // todos exitosos y de un solo canal, y la pantalla de cortes necesita
        // ver al menos una pasarela distinta, un fallido y un pendiente.
        await CompletePaymentsAsync(db, log, ct);

        // El guardaequipaje va despues de las reservas a proposito: sus folios
        // resuelven la estancia por el codigo de reserva, y si se sembrara
        // antes no habria ninguna que encontrar y los cuatro vinculos
        // quedarian nulos.
        await CompleteLuggageAsync(db, log, ct);

        // Objetos perdidos, por el mismo motivo: vinculan sus hallazgos con
        // estancias reales.
        await CompleteLostPropertyAsync(db, log, ct);

        // Notificaciones al final: sus alertas citan reservas, objetos y
        // folios de equipaje, y toman de ellos los datos reales.
        await CompleteNotificationsAsync(db, services, log, ct);

        // Dispositivos despues del guardaequipaje: completa sus tags.
        await CompleteDevicesAsync(db, log, ct);

        // Perfiles de acceso al final: se asignan a las cuentas ya creadas.
        await CompleteStaffAccessAsync(db, log, ct);

        // Almacén: sus salidas a unidades nombran unidades reales.
        await CompleteSuppliesAsync(db, log, ct);

        // Restaurantes después de las reservas: algunas mesas de hoy se
        // vinculan con huéspedes que de verdad están en casa.
        await CompleteRestaurantsAsync(db, log, ct);
        await CompleteServiceCatalogAsync(db, log, ct);
    }

    // ───────────────────────── Restaurantes ─────────────────────────

    /// <summary>
    /// Los cuatro restaurantes con sus turnos, su carta y una agenda de mesas.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Hasta el 4 de diciembre de 2026 la carta y las mesas vivían en memoria,
    /// y <c>restaurant.Restaurants</c> estaba vacía. Por eso es un «Complete»:
    /// las bases ya sembradas también los reciben.
    /// </para>
    /// <para>
    /// Las mesas son de ayer, hoy y mañana respecto al día en que se siembra,
    /// y algunas de hoy se vinculan con estancias en casa, copiando nombre y
    /// contacto de la reserva: un código de alojamiento inventado es lo que
    /// luego alguien busca en Reservaciones y no encuentra.
    /// </para>
    /// </remarks>
    /// <summary>
    /// Siembra el catálogo de servicios en cada propiedad que todavía no tiene
    /// ninguno. Corre también sobre una base existente: es como llegó el
    /// catálogo a las propiedades que ya operaban.
    /// </summary>
    private static async Task CompleteServiceCatalogAsync(AppDbContext db, ILogger log, CancellationToken ct)
    {
        var withCatalog = await db.ServiceCatalogItems.IgnoreQueryFilters()
            .Select(i => i.PropertyId).Distinct().ToListAsync(ct);

        var pending = await db.Properties.IgnoreQueryFilters()
            .Where(p => !withCatalog.Contains(p.Id))
            .Select(p => p.Id)
            .ToListAsync(ct);

        if (pending.Count == 0)
            return;

        var now = DateTime.UtcNow;

        foreach (var propertyId in pending)
        {
            var order = 0;

            foreach (var item in ServiceCatalogSeed.Items)
            {
                db.ServiceCatalogItems.Add(new E.ServiceCatalogItem
                {
                    Id = Guid.CreateVersion7(),
                    PropertyId = propertyId,
                    Name = item.Name,
                    Description = item.Description,
                    Category = item.Category,
                    Area = item.Area,
                    Price = item.Price,
                    IsActive = true,
                    SortOrder = order += 10,
                    CreatedAtUtc = now
                });
            }
        }

        await db.SaveChangesAsync(ct);
        log.LogInformation("Catálogo de servicios sembrado en {Count} propiedades.", pending.Count);
    }

    private static async Task CompleteRestaurantsAsync(AppDbContext db, ILogger log, CancellationToken ct)
    {
        if (await db.Restaurants.IgnoreQueryFilters().AnyAsync(ct))
            return;

        var propertyId = await db.Properties.OrderBy(p => p.Name).Select(p => p.Id).FirstAsync(ct);
        var now = DateTime.UtcNow;

        foreach (var venue in RestaurantSeed.Venues)
        {
            db.Restaurants.Add(new E.Restaurant
            {
                Id = venue.Id,
                PropertyId = propertyId,
                Name = venue.Name,
                CuisineType = venue.CuisineType,
                DressCode = venue.DressCode,
                MaxCapacityPerSlot = venue.MaxCapacityPerSlot,
                MenuPdfUrl = venue.MenuPdfUrl,
                IsActive = venue.IsActive,
                Schedules =
                [
                    .. venue.Schedules.SelectMany(s => s.Days.Select(d => new E.RestaurantSchedule
                    {
                        Id = Guid.CreateVersion7(),
                        RestaurantId = venue.Id,
                        DayOfWeek = (byte)d,
                        MealPeriod = s.Period,
                        OpenTime = s.OpenTime,
                        CloseTime = s.CloseTime
                    }))
                ]
            });
        }

        foreach (var dish in RestaurantSeed.Dishes)
        {
            db.Dishes.Add(new E.Dish
            {
                Id = dish.Id,
                PropertyId = propertyId,
                RestaurantId = dish.VenueId,
                Name = dish.Name,
                Description = dish.Description,
                Category = dish.Category,
                Price = dish.Price,
                PhotoUrl = dish.PhotoUrl,
                IsAvailableToday = dish.IsAvailableToday,
                CreatedAtUtc = now,
                Tags = [.. dish.Tags.Select(t => new E.DishDietTag { DishId = dish.Id, Tag = t })]
            });
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        var venues = RestaurantSeed.Venues.ToDictionary(v => v.Id);
        var tables = new List<E.RestaurantReservation>();

        foreach (var t in RestaurantSeed.Tables)
        {
            var venue = venues[t.VenueId];
            var date = t.VenueId == RestaurantSeed.KojiId ? FirstOpen(venue, today) : today.AddDays(t.DayOffset);
            var slot = new TimeOnly(t.Hour, t.Minute);

            if (date is not { } day || !SlotPlan.For(venue, day).Any(s => s.Slot == slot))
                continue;

            tables.Add(new E.RestaurantReservation
            {
                Id = Guid.CreateVersion7(),
                RestaurantId = t.VenueId,
                ReservationDate = day,
                TimeSlot = slot,
                PartySize = t.Party,
                GuestName = t.Name,
                GuestEmail = t.Email,
                GuestPhone = t.Phone,
                DietaryNotes = t.Notes,
                Status = t.Status,
                CreatedAtUtc = now
            });
        }

        // Repartidas por el día y no las primeras: si todas las estancias
        // cayeran en el desayuno, parecería que los de casa no cenan.
        var stays = await (
                from b in db.Bookings
                join g in db.Guests on b.GuestId equals g.Id
                where (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.CheckedIn)
                      && b.CheckIn <= today && today <= b.CheckOut
                orderby g.FirstName, g.LastName
                select new { b.Id, FullName = g.FirstName + " " + g.LastName, g.Email, Phone = g.PhoneNational })
            .ToListAsync(ct);

        var active = tables
            .Where(r => r.ReservationDate == today
                        && r.Status is TableStatus.Pending or TableStatus.Confirmed or TableStatus.Seated)
            .OrderBy(r => r.TimeSlot)
            .ToList();

        if (stays.Count > 0 && active.Count > 0)
        {
            var stride = Math.Max(1, active.Count / stays.Count);

            for (var i = 0; i < stays.Count && i * stride < active.Count; i++)
            {
                var table = active[i * stride];
                table.BookingId = stays[i].Id;
                table.GuestName = stays[i].FullName;
                table.GuestEmail = stays[i].Email ?? table.GuestEmail;
                table.GuestPhone = stays[i].Phone ?? table.GuestPhone;
            }
        }

        db.RestaurantReservations.AddRange(tables);

        await db.SaveChangesAsync(ct);

        log.LogInformation(
            "Restaurantes sembrados: {Venues} centros, {Dishes} platillos y {Tables} reservas de mesa.",
            RestaurantSeed.Venues.Count, RestaurantSeed.Dishes.Count, tables.Count);

        static DateOnly? FirstOpen(Venue venue, DateOnly from)
        {
            for (var i = 0; i < 7; i++)
            {
                if (SlotPlan.For(venue, from.AddDays(i)).Count > 0)
                    return from.AddDays(i);
            }

            return null;
        }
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

    /// <summary>
    /// Completa el libro de cobros con lo que la vista de Pagos necesita ver.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Los pagos que salen de las reservas son todos <c>Succeeded</c>, de un
    /// solo proveedor y sin <c>ProviderEventId</c>, porque el mock de reservas
    /// solo guarda importe, fecha y método. Con eso, tres de los cinco
    /// bloques del corte y dos de los cuatro estados nacen vacíos.
    /// </para>
    /// <para>
    /// <b>Hace tres cosas, y cada una se salta sola si ya está hecha:</b>
    /// rellena el <c>ProviderEventId</c> de los cobros de pasarela que no lo
    /// tengan; pasa a Mercado Pago uno de cada tres cobros de Stripe, pero
    /// solo si no hay ya ninguno; y añade unos pocos movimientos fallidos y
    /// pendientes, también solo si no hay ninguno.
    /// </para>
    /// <para>
    /// <b>No toca <c>Bookings.PaidAmount</c>, y no hace falta que lo toque.</b>
    /// Lo que añade es fallido y pendiente, que por definición no es dinero
    /// entrado; lo que cambia de proveedor no cambia de importe. El saldo de
    /// cada reserva queda exactamente igual que antes de correr esto.
    /// </para>
    /// </remarks>
    /// <summary>
    /// Conecta unos cuantos calendarios de OTA, si no hay ninguno.
    /// </summary>
    /// <remarks>
    /// <para>
    /// La tabla existe desde la migración inicial pero nunca se sembró, así
    /// que la pantalla de Sincronización iCal nacería vacía y no habría forma
    /// de ver un error ni un feed pausado sin crearlos a mano.
    /// </para>
    /// <para>
    /// Se reparten por categorías distintas y por las tres OTAs a propósito,
    /// y uno apunta a un host <c>.invalid</c>: el RFC 2606 reserva ese sufijo
    /// para que no pueda existir de verdad, así que ese feed falla siempre y
    /// de la misma manera en cualquier máquina. Es lo que hace que el banner
    /// de errores y «Reintentar fallidos» tengan algo que enseñar.
    /// </para>
    /// <para>
    /// No pone <c>LastSyncedAtUtc</c> ni eventos: eso lo escribe la primera
    /// sincronización. Sembrarlo sería inventar un pasado que nadie vivió.
    /// </para>
    /// </remarks>
    private static async Task CompleteIcalFeedsAsync(
        AppDbContext db,
        ILogger log,
        CancellationToken ct)
    {
        if (await db.IcalFeeds.AnyAsync(ct))
        {
            return;
        }

        var units = await db.Units
            .Where(u => u.Status == UnitStatus.Active)
            .OrderBy(u => u.Name)
            .Select(u => new { u.Id, u.PropertyId, u.Name })
            .ToListAsync(ct);

        if (units.Count == 0)
        {
            return;
        }

        // (índice de unidad, plataforma, host, encendido). El índice se toma
        // en módulo para que funcione con el inventario que haya.
        (int Unit, IcalPlatform Platform, string Host, bool Active)[] plan =
        [
            (0, IcalPlatform.Booking, "ical.booking.com", true),
            (1, IcalPlatform.Airbnb, "calendar.airbnb.com", true),
            (2, IcalPlatform.Booking, "ical.booking.com", true),
            (3, IcalPlatform.Expedia, "ical.expedia-partner.invalid", true),
            (4, IcalPlatform.Airbnb, "calendar.airbnb.com", false),
            (5, IcalPlatform.Booking, "ical.booking.com", true)
        ];

        var added = 0;

        foreach (var (index, platform, host, active) in plan)
        {
            var unit = units[index % units.Count];
            // La cola y no la cabeza: los Id de unidad son secuenciales y
            // comparten los primeros caracteres, así que recortar por delante
            // daba la misma dirección para las seis.
            var slug = unit.Id.ToString("N")[^16..];

            // El índice único es (UnitId, Platform): con un inventario corto
            // el módulo puede repetir pareja, y sembrar dos reventaría.
            var taken = await db.IcalFeeds
                .AnyAsync(f => f.UnitId == unit.Id && f.Platform == platform, ct);

            if (taken)
            {
                continue;
            }

            db.IcalFeeds.Add(new E.IcalFeed
            {
                Id = Guid.NewGuid(),
                PropertyId = unit.PropertyId,
                UnitId = unit.Id,
                Platform = platform,
                ImportUrl = $"https://{host}/calendar/{slug}.ics",
                IsActive = active,
                ExportToken = Guid.NewGuid().ToString("N")[..32]
            });

            added++;
        }

        if (added == 0)
        {
            return;
        }

        await db.SaveChangesAsync(ct);

        log.LogInformation("Semilla iCal: {Added} calendarios conectados.", added);
    }

    private static async Task CompletePaymentsAsync(
        AppDbContext db, ILogger log, CancellationToken ct)
    {
        var property = await db.Properties.AsNoTracking().FirstOrDefaultAsync(ct);

        if (property is null)
        {
            return;
        }

        var tagged = 0;
        var moved = 0;
        var added = 0;

        // ── 1. Id de evento a los cobros de pasarela que no lo traen ──

        var gateway = await db.Payments
            .Where(x => (x.Provider == PaymentProvider.Stripe
                         || x.Provider == PaymentProvider.MercadoPago)
                        && x.ProviderEventId == null)
            .OrderBy(x => x.PaidAtUtc)
            .ToListAsync(ct);

        foreach (var payment in gateway)
        {
            // Con el formato del proveedor de verdad: es lo que se pega en su
            // panel para buscar el cobro, así que otro formato lo haría
            // inútil justo cuando hace falta.
            var slug = payment.Id.ToString("N")[..16];

            payment.ProviderEventId = payment.Provider == PaymentProvider.Stripe
                ? $"evt_{slug}"
                : $"mp-evt-{slug}";

            // La referencia del mock es un "PAY-123456" genérico. Se sustituye
            // solo en los cobros de pasarela: en los de recepción ese folio es
            // el que el recepcionista apuntó, y ahí sí es el dato bueno.
            if (string.IsNullOrWhiteSpace(payment.ProviderPaymentRef)
                || payment.ProviderPaymentRef.StartsWith("PAY-", StringComparison.Ordinal))
            {
                payment.ProviderPaymentRef = payment.Provider == PaymentProvider.Stripe
                    ? $"pi_{slug}"
                    : $"mp-{slug}";
            }

            tagged++;
        }

        // ── 2. Una parte de Stripe pasa a Mercado Pago ──

        if (!await db.Payments.AnyAsync(x => x.Provider == PaymentProvider.MercadoPago, ct))
        {
            var stripe = await db.Payments
                .Where(x => x.Provider == PaymentProvider.Stripe)
                .OrderBy(x => x.PaidAtUtc)
                .ToListAsync(ct);

            // Uno de cada tres, por posición y no al azar: así el reparto sale
            // igual en cada máquina. Una demo que cambiara de números en cada
            // ordenador no se puede comentar por teléfono.
            for (var i = 2; i < stripe.Count; i += 3)
            {
                var payment = stripe[i];
                var slug = payment.Id.ToString("N")[..16];

                payment.Provider = PaymentProvider.MercadoPago;
                payment.ProviderEventId = $"mp-evt-{slug}";
                payment.ProviderPaymentRef = $"mp-{slug}";

                moved++;
            }
        }

        // ── 3. Unos pocos fallidos y pendientes ──

        var hasTrouble = await db.Payments.AnyAsync(
            x => x.Status == PaymentStatus.Failed || x.Status == PaymentStatus.Pending, ct);

        if (!hasTrouble)
        {
            // El recepcionista que ya firma los cobros sembrados. Se lee de la
            // propia tabla en vez de buscar el usuario por su rol: así estas
            // filas quedan a nombre de quien firma las demás.
            var reception = await db.Payments
                .Where(x => x.RecordedByUserId != null)
                .Select(x => x.RecordedByUserId)
                .FirstOrDefaultAsync(ct);

            // Solo reservas con saldo: un intento fallido sobre una ya
            // liquidada no tendría sentido.
            var owing = await db.Bookings
                .Where(x => x.TotalAmount > x.PaidAmount
                            && (x.Status == BookingStatus.Pending
                                || x.Status == BookingStatus.Confirmed
                                || x.Status == BookingStatus.CheckedIn))
                .OrderBy(x => x.CheckIn)
                .Take(5)
                .Select(x => new { x.Id, x.PropertyId, x.Currency, Due = x.TotalAmount - x.PaidAmount })
                .ToListAsync(ct);

            var now = DateTime.UtcNow;

            // Fechas recientes y repartidas, para que el filtro de periodo
            // tenga algo que enseñar en «Hoy» y en «Últimos 7 días», y no solo
            // en «Todo».
            var offsets = new[] { 0, 2, 5, 9, 18 };

            for (var i = 0; i < owing.Count; i++)
            {
                var booking = owing[i];
                var id = Guid.CreateVersion7();
                var slug = id.ToString("N")[..16];

                // Alternos: tarjeta rechazada por la pasarela, y transferencia
                // anunciada que el banco todavía no confirma. Son los dos
                // casos reales de un hotel, y además uno es automático y el
                // otro lo teclea recepción, que es la otra columna que hay que
                // poder ver llena.
                var isFailed = i % 2 == 0;

                db.Payments.Add(new E.Payment
                {
                    Id = id,
                    PropertyId = booking.PropertyId,
                    BookingId = booking.Id,
                    Provider = isFailed
                        ? (i % 4 == 0 ? PaymentProvider.Stripe : PaymentProvider.MercadoPago)
                        : PaymentProvider.Transfer,

                    ProviderEventId = isFailed ? $"evt_{slug}" : null,
                    ProviderPaymentRef = isFailed
                        ? $"pi_{slug}"
                        : $"TRF-{slug[..6].ToUpperInvariant()}",

                    PaymentType = PaymentType.Balance,
                    Amount = Math.Round(booking.Due * 0.5m, 2),
                    Currency = booking.Currency,
                    Status = isFailed ? PaymentStatus.Failed : PaymentStatus.Pending,

                    // El fallido lo reporta el webhook; el pendiente lo anota
                    // recepción cuando el huésped avisa de la transferencia.
                    RecordedByUserId = isFailed ? null : reception,

                    PaidAtUtc = now.AddDays(-offsets[i]).AddHours(-i * 3)
                });

                added++;
            }
        }

        var written = await db.SaveChangesAsync(ct);

        if (written == 0)
        {
            log.LogInformation("Los pagos ya estaban completos: no había nada que añadir.");
            return;
        }

        log.LogInformation(
            "Pagos completados: {Tagged} con id de evento, {Moved} pasados a Mercado Pago, "
            + "{Added} movimientos fallidos o pendientes. {Rows} filas escritas. "
            + "Los importes cobrados y los saldos de las reservas no se han tocado.",
            tagged, moved, added, written);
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

            var detail = DetailFor(u.Name);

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

                // Lo que la semilla dejaba en blanco hasta que existió la
                // pantalla de Unidades. No faltaba esquema: las columnas y las
                // dos tablas hijas estaban desde la migración inicial, igual
                // que pasaba con el PricingType de los extras.
                AreaSqm = detail.AreaSqm,
                Description = detail.Description,
                Status = detail.Status
            };
        }).ToList();

        db.Units.AddRange(units);

        // El catálogo de amenidades, compartido por todas las unidades.
        var amenities = AmenityCatalog
            .Select((name, index) => new E.Amenity
            {
                Id = DeterministicId(6, index),
                PropertyId = SeedIds.Property,
                Name = name,

                // Sin clave de icono a propósito: AmenityIcons lo adivina del
                // nombre, y sembrarla aquí dejaría sin ejercitar justo el
                // camino que usarán las amenidades creadas desde el modal.
                IconKey = null
            })
            .ToList();

        db.Amenities.AddRange(amenities);

        var amenityByName = amenities.ToDictionary(a => a.Name, a => a.Id, StringComparer.Ordinal);
        var imageIndex = 0;

        foreach (var unit in units)
        {
            var detail = DetailFor(unit.Name);

            db.UnitImages.AddRange(detail.Photos.Select((photo, order) => new E.UnitImage
            {
                Id = DeterministicId(7, imageIndex++),
                UnitId = unit.Id,
                ImageUrl = photo.Url,
                AltText = photo.Alt,
                IsCover = order == 0,
                SortOrder = order
            }));

            db.UnitAmenities.AddRange(detail.Amenities.Select(name => new E.UnitAmenity
            {
                UnitId = unit.Id,
                AmenityId = amenityByName[name]
            }));
        }

        return unitIdByName;
    }

    /// <summary>
    /// Rellena el detalle del inventario que falte, sin tocar lo que ya hay.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Solo añade.</b> Escribe m² y descripción donde están en
    /// <c>NULL</c>, da de alta las amenidades del catálogo que no existan por
    /// nombre, y cuelga fotos y amenidades <i>solo</i> de las unidades que no
    /// tengan ninguna. Una unidad con una sola foto puesta a mano se queda
    /// como está: completar no es rehacer.
    /// </para>
    /// <para>
    /// <b>Y no cambia ningún estado.</b> Sería lo único que haría falta para
    /// que la tira de KPIs enseñe sus tres colores, y aun así no se hace:
    /// poner una unidad en mantenimiento la saca de la venta, y eso es una
    /// decisión del hotel, no de un script. En una base nueva la semilla sí
    /// reparte los estados, porque ahí no hay nada que respetar.
    /// </para>
    /// <para>
    /// Es idempotente: correrlo dos veces no duplica nada.
    /// </para>
    /// </remarks>
    private static async Task CompleteInventoryAsync(
        AppDbContext db,
        ILogger log,
        CancellationToken ct)
    {
        var units = await db.Units
            .Include(u => u.Images)
            .Include(u => u.Amenities)
            .ToListAsync(ct);

        if (units.Count == 0)
        {
            log.LogInformation("No hay unidades que completar.");
            return;
        }

        var propertyId = units[0].PropertyId;

        // ── Catálogo de amenidades ──
        var existing = await db.Amenities.ToListAsync(ct);
        var byName = existing.ToDictionary(a => a.Name, a => a, StringComparer.CurrentCultureIgnoreCase);

        var createdAmenities = 0;

        foreach (var name in AmenityCatalog)
        {
            if (byName.ContainsKey(name))
                continue;

            var amenity = new E.Amenity
            {
                Id = Guid.CreateVersion7(),
                PropertyId = propertyId,
                Name = name,
                IconKey = null
            };

            db.Amenities.Add(amenity);
            byName[name] = amenity;
            createdAmenities++;
        }

        // ── Detalle por unidad ──
        var filledDetail = 0;
        var addedPhotos = 0;
        var linkedAmenities = 0;

        foreach (var unit in units)
        {
            var detail = DetailFor(unit.Name);

            if (unit.AreaSqm is null)
            {
                unit.AreaSqm = detail.AreaSqm;
                filledDetail++;
            }

            if (string.IsNullOrWhiteSpace(unit.Description)
                && !string.IsNullOrWhiteSpace(detail.Description))
            {
                unit.Description = detail.Description;
            }

            // Solo si no tiene ninguna: una galería a medio montar es trabajo
            // de alguien, y añadirle fotos de muestra por detrás sería
            // pisarlo.
            if (unit.Images.Count == 0 && detail.Photos.Length > 0)
            {
                db.UnitImages.AddRange(detail.Photos.Select((photo, order) => new E.UnitImage
                {
                    Id = Guid.CreateVersion7(),
                    UnitId = unit.Id,
                    ImageUrl = photo.Url,
                    AltText = photo.Alt,
                    IsCover = order == 0,
                    SortOrder = order
                }));

                addedPhotos += detail.Photos.Length;
            }

            if (unit.Amenities.Count == 0)
            {
                foreach (var name in detail.Amenities)
                {
                    if (!byName.TryGetValue(name, out var amenity))
                        continue;

                    db.UnitAmenities.Add(new E.UnitAmenity
                    {
                        UnitId = unit.Id,
                        AmenityId = amenity.Id
                    });

                    linkedAmenities++;
                }
            }
        }

        var rows = await db.SaveChangesAsync(ct);

        log.LogInformation(
            "Inventario completado: {Amenities} amenidades nuevas en el catálogo, "
            + "{Detail} unidades con m², {Photos} fotos y {Links} amenidades enlazadas. "
            + "{Rows} filas escritas. Los estados no se han tocado.",
            createdAmenities, filledDetail, addedPhotos, linkedAmenities, rows);
    }

    // ─────────────────── Detalle del inventario ───────────────────

    /// <summary>
    /// Lo que la ficha de una unidad necesita y el mock de reservas no tiene.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Vive aquí y no en <c>BookingMockService</c>, al revés que el resto de
    /// la semilla, y es deliberado: aquel modela la unidad <b>vista desde la
    /// venta</b> —nombre, categoría, tarifa y capacidad, lo justo para
    /// cotizar— y cargarlo con fotos y metros cuadrados obligaría a la rejilla
    /// del calendario a arrastrar datos que no pinta.
    /// </para>
    /// <para>
    /// <b>Dos unidades no nacen activas</b>, y hace falta que así sea: con las
    /// ocho en venta, el KPI de «fuera de servicio» marca cero y las tres
    /// pastillas de color de la tabla no tienen ninguna fila que enseñar. Es
    /// el mismo motivo por el que la semilla ganó «Limpieza diaria», el único
    /// extra por noche del catálogo.
    /// </para>
    /// </remarks>
    private sealed record UnitDetail(
        int AreaSqm,
        string Description,
        UnitStatus Status,
        (string Url, string Alt)[] Photos,
        string[] Amenities);

    /// <summary>
    /// Las amenidades de la propiedad. Las siete del SPEC y siete más.
    /// </summary>
    /// <remarks>
    /// Catorce y no siete porque la rejilla de chips del modal con siete
    /// elementos cabe en una línea y no enseña cómo se comporta cuando hay
    /// que buscar entre varias, que es el caso real de un hotel.
    /// </remarks>
    private static readonly string[] AmenityCatalog =
    [
        "Wi-Fi", "Aire acondicionado", "Alberca privada", "Vista al mar",
        "Tina exterior", "Pet friendly", "Accesible", "Terraza",
        "Cocina equipada", "Caja fuerte", "TV por cable", "Estacionamiento",
        "Desayuno incluido", "Chimenea"
    ];

    /// <summary>
    /// Imágenes de muestra de la plantilla Vyzor.
    /// </summary>
    /// <remarks>
    /// <b>No son fotos del hotel y no deben parecerlo.</b> Son los archivos de
    /// ejemplo que ya vienen en <c>wwwroot/assets/images/media</c>: existen,
    /// cargan y no salen a ningún servidor ajeno. La alternativa —apuntar a un
    /// servicio de marcadores de posición en internet— haría que el panel
    /// pidiera imágenes a un tercero en cada carga, y que la galería se viera
    /// vacía sin conexión.
    /// </remarks>
    private static (string Url, string Alt) Photo(int number, string alt) =>
        ($"/assets/images/media/media-{number}.jpg", alt);

    private static UnitDetail DetailFor(string unitName) => unitName switch
    {
        "Cabaña Marea" => new(68,
            "Cabaña de madera a pie de playa, con terraza privada y hamaca sobre la arena.",
            UnitStatus.Active,
            [
                Photo(22, "Terraza de la cabaña con vista al mar al atardecer"),
                Photo(23, "Interior de la cabaña con cama king y ventanal"),
                Photo(24, "Baño con regadera de lluvia"),
                Photo(25, "Hamaca en la terraza frente a la playa")
            ],
            ["Wi-Fi", "Aire acondicionado", "Vista al mar", "Terraza", "Caja fuerte", "TV por cable"]),

        "Cabaña Coral" => new(68,
            "Gemela de Marea, unos metros más al norte y con el mismo frente de playa.",
            UnitStatus.Active,
            [
                Photo(26, "Fachada de la cabaña entre palmeras"),
                Photo(27, "Dormitorio con vista al jardín"),
                Photo(28, "Terraza con mesa para dos")
            ],
            ["Wi-Fi", "Aire acondicionado", "Vista al mar", "Terraza", "Caja fuerte"]),

        "Cabaña Dunas" => new(54,
            "Cabaña en el jardín interior, más resguardada del viento y con acceso directo al sendero de las dunas.",
            UnitStatus.Maintenance,
            [
                Photo(29, "Cabaña rodeada de vegetación"),
                Photo(30, "Interior con cama matrimonial y escritorio")
            ],
            ["Wi-Fi", "Aire acondicionado", "Pet friendly", "Estacionamiento"]),

        "Suite Aura" => new(92,
            "Suite principal con sala independiente, tina exterior en la terraza y vista abierta al mar.",
            UnitStatus.Active,
            [
                Photo(31, "Sala de la suite con sofá y ventanal al mar"),
                Photo(32, "Tina exterior en la terraza privada"),
                Photo(33, "Dormitorio principal con cama king"),
                Photo(34, "Baño de mármol con doble lavabo"),
                Photo(35, "Terraza con tumbonas al atardecer"),
                Photo(36, "Detalle de la amenidad de bienvenida")
            ],
            ["Wi-Fi", "Aire acondicionado", "Vista al mar", "Tina exterior", "Terraza",
             "Caja fuerte", "TV por cable", "Desayuno incluido"]),

        "Suite Poniente" => new(92,
            "La gemela de Aura en el ala oeste: mismas medidas, la puesta de sol de frente.",
            UnitStatus.Active,
            [
                Photo(37, "Suite con la puesta de sol de frente"),
                Photo(38, "Dormitorio con cabecera de madera"),
                Photo(39, "Terraza privada con tina exterior")
            ],
            ["Wi-Fi", "Aire acondicionado", "Vista al mar", "Tina exterior", "Terraza",
             "Caja fuerte", "Desayuno incluido"]),

        "Suite Amanecer" => new(74,
            "Suite estándar orientada al este. Luz de la mañana y terraza con desayunador.",
            UnitStatus.Active,
            [
                Photo(40, "Suite con luz de la mañana"),
                Photo(41, "Desayunador en la terraza")
            ],
            ["Wi-Fi", "Aire acondicionado", "Terraza", "Caja fuerte", "Desayuno incluido"]),

        "Villa Arena" => new(180,
            "Villa de dos plantas con alberca privada, cocina equipada y capacidad para seis adultos. La única con acceso para silla de ruedas en planta baja.",
            UnitStatus.Active,
            [
                Photo(42, "Alberca privada de la villa al atardecer"),
                Photo(43, "Salón de doble altura"),
                Photo(44, "Cocina equipada con isla central"),
                Photo(45, "Dormitorio principal con vestidor"),
                Photo(46, "Segundo dormitorio con dos camas individuales"),
                Photo(47, "Terraza superior con vista panorámica")
            ],
            ["Wi-Fi", "Aire acondicionado", "Alberca privada", "Vista al mar", "Accesible",
             "Terraza", "Cocina equipada", "Caja fuerte", "TV por cable", "Estacionamiento",
             "Chimenea"]),

        // Sin fotos y retirado: es el caso que la tabla tiene que saber
        // enseñar. Una unidad inactiva y sin portada no es un error de la
        // semilla, es el estado real de un alojamiento que todavía no se ha
        // dado de alta del todo, y la columna de media existe para localizarlo.
        "Loft Salina" => new(46,
            "Loft sobre la recepción, pendiente de reforma. Fuera del inventario hasta que termine.",
            UnitStatus.Inactive,
            [],
            ["Wi-Fi", "Aire acondicionado"]),

        _ => new(50, "", UnitStatus.Active, [], ["Wi-Fi"])
    };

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

    /// <summary>
    /// Siembra la agenda pública del resort si está vacía.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Relativa a hoy, no a fechas fijas.</b> Se siembran la semana en
    /// curso y la siguiente contando desde el día en que se ejecuta. Unas
    /// fechas escritas a mano convertirían la agenda en pasado a las pocas
    /// semanas, y «Actividades hoy» y el cuadrante semanal —que es lo que
    /// esta pantalla enseña— saldrían siempre vacíos.
    /// </para>
    /// <para>
    /// El patrón es el de un resort de verdad: lo mismo cada semana, con
    /// clases diarias por la mañana y espectáculos el fin de semana. Un par
    /// quedan sin publicar a propósito, para que se vea la diferencia entre
    /// borrador y publicada sin tener que crear una.
    /// </para>
    /// </remarks>
    private static async Task CompleteResortActivitiesAsync(
        AppDbContext db,
        ILogger log,
        CancellationToken ct)
    {
        if (await db.ResortActivities.AnyAsync(ct))
        {
            return;
        }

        var propertyId = await db.Properties
            .OrderBy(p => p.Name)
            .Select(p => p.Id)
            .FirstOrDefaultAsync(ct);

        if (propertyId == Guid.Empty)
        {
            return;
        }

        // El lunes de esta semana. DayOfWeek pone el domingo en 0, así que se
        // desplaza para que la semana empiece en lunes.
        var today = DateOnly.FromDateTime(DateTime.Today);
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));

        // día de la semana (0 = lunes), título, descripción, ubicación,
        // inicio, fin, cupo, publicada
        var plan = new (int Day, string Title, string Description, string Location,
            string Start, string? End, int? Capacity, bool Published)[]
        {
            (0, "Yoga frente al mar", "Sesión suave de hatha yoga al amanecer, con esterillas incluidas.", "Terraza Océano", "07:30", "08:30", 20, true),
            (0, "Aqua fitness", "Ejercicio de bajo impacto dentro del agua, apto para todos los niveles.", "Alberca Principal", "10:00", "10:45", 18, true),
            (1, "Yoga frente al mar", "Sesión suave de hatha yoga al amanecer, con esterillas incluidas.", "Terraza Océano", "07:30", "08:30", 20, true),
            (1, "Meditación & Sonoterapia", "Cuencos tibetanos y respiración guiada para cerrar el día.", "Jardín Santuario", "18:00", "19:00", 15, true),
            (2, "Yoga frente al mar", "Sesión suave de hatha yoga al amanecer, con esterillas incluidas.", "Terraza Océano", "07:30", "08:30", 20, true),
            (2, "Aqua fitness", "Ejercicio de bajo impacto dentro del agua, apto para todos los niveles.", "Alberca Principal", "10:00", "10:45", 18, true),
            (2, "Cata de vinos al atardecer", "Seis etiquetas de la región maridadas con quesos locales.", "Terraza Océano", "19:00", "20:30", 12, true),
            (3, "Yoga frente al mar", "Sesión suave de hatha yoga al amanecer, con esterillas incluidas.", "Terraza Océano", "07:30", "08:30", 20, true),
            (3, "Meditación & Sonoterapia", "Cuencos tibetanos y respiración guiada para cerrar el día.", "Jardín Santuario", "18:00", "19:00", 15, true),
            (4, "Yoga frente al mar", "Sesión suave de hatha yoga al amanecer, con esterillas incluidas.", "Terraza Océano", "07:30", "08:30", 20, true),
            (4, "Aqua fitness", "Ejercicio de bajo impacto dentro del agua, apto para todos los niveles.", "Alberca Principal", "10:00", "10:45", 18, true),
            (4, "Sunset DJ Sessions", "Música en vivo y coctelería de autor mientras cae el sol.", "Beach Club", "18:30", "21:30", null, true),
            (5, "Yoga frente al mar", "Sesión suave de hatha yoga al amanecer, con esterillas incluidas.", "Terraza Océano", "07:30", "08:30", 20, true),
            (5, "Sunset DJ Sessions", "Música en vivo y coctelería de autor mientras cae el sol.", "Beach Club", "18:30", "21:30", null, true),

            // Sin hora de fin: la proyección termina cuando termina la
            // película, y la tabla tiene que saber enseñar solo la de inicio.
            (5, "Cine bajo las estrellas", "Proyección al aire libre sobre la arena, con mantas y palomitas.", "Playa Privada", "20:30", null, null, true),

            // Sin publicar: se confirma según el tiempo del fin de semana.
            (6, "Torneo de voleibol en playa", "Equipos mixtos de cuatro, inscripción en recepción.", "Playa Privada", "16:00", "18:00", 24, false)
        };

        var activities = new List<E.ResortActivity>();

        foreach (var week in new[] { 0, 1 })
        {
            foreach (var item in plan)
            {
                activities.Add(new E.ResortActivity
                {
                    Id = Guid.NewGuid(),
                    PropertyId = propertyId,
                    Title = item.Title,
                    Description = item.Description,
                    ActivityDate = monday.AddDays(week * 7 + item.Day),
                    StartTime = TimeOnly.Parse(item.Start),
                    EndTime = item.End is null ? null : TimeOnly.Parse(item.End),
                    Location = item.Location,
                    Capacity = item.Capacity,

                    // La cata de la semana que viene sigue en borrador: falta
                    // cerrar con el proveedor.
                    IsPublished = item.Published
                        && !(week == 1 && item.Title.StartsWith("Cata"))
                });
            }
        }

        db.ResortActivities.AddRange(activities);

        await db.SaveChangesAsync(ct);

        log.LogInformation(
            "Agenda del resort sembrada: {Total} actividades entre el {Desde:dd/MM} y el {Hasta:dd/MM}.",
            activities.Count, monday, monday.AddDays(13));
    }

    /// <summary>
    /// Siembra la bandeja de solicitudes privadas si está vacía.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Relativa a hoy.</b> Las fechas deseadas se calculan como días desde
    /// la ejecución, no escritas a mano: con fechas fijas los tramos
    /// «Próximos 30 días» y «Próximos 90 días» del filtro quedarían vacíos a
    /// las pocas semanas, y «Confirmadas (próximas)» marcaría cero.
    /// </para>
    /// <para>
    /// <b>Una sola boda confirmada.</b> La tabla tiene un índice único
    /// filtrado que no deja dos el mismo día, así que la semilla siembra una
    /// confirmada y deja otra boda distinta en revisión sobre esa misma
    /// fecha: es el choque que la pantalla tiene que saber explicar, y sin él
    /// no habría forma de probar la regla sin inventarse datos a mano.
    /// </para>
    /// </remarks>
    private static async Task CompletePrivateEventInquiriesAsync(
        AppDbContext db,
        ILogger log,
        CancellationToken ct)
    {
        if (await db.PrivateEventInquiries.AnyAsync(ct))
        {
            return;
        }

        var propertyId = await db.Properties
            .OrderBy(p => p.Name)
            .Select(p => p.Id)
            .FirstOrDefaultAsync(ct);

        if (propertyId == Guid.Empty)
        {
            return;
        }

        // Los coordinadores son usuarios reales: AssignedToUserId es clave
        // foránea contra auth.Users, así que no se puede inventar un nombre.
        var staff = await db.Users
            .Where(u => u.IsActive && u.PropertyId == propertyId)
            .OrderBy(u => u.FullName)
            .Select(u => u.Id)
            .ToListAsync(ct);

        Guid? Coordinator(int index) =>
            staff.Count == 0 ? null : staff[index % staff.Count];

        var today = DateOnly.FromDateTime(DateTime.Today);
        var now = DateTime.UtcNow;

        // días desde hoy, tipo, título, cliente, correo, teléfono, invitados,
        // estado, coordinador (índice o -1), bloquea fecha, notas
        var plan = new (int Days, PrivateEventType Type, string Title, string Client, string Email,
            string? Phone, int Guests, InquiryStatus Status, int Staff, bool Blocks, string? Notes)[]
        {
            (18, PrivateEventType.Wedding, "Boda Sofía & Marc", "Sofía Rivera", "sofia.rivera@ejemplo.com",
                "+52 998 114 2208", 65, InquiryStatus.Confirmed, 0, true,
                "Ceremonia en la playa al atardecer y cena en la terraza. Quieren arco de flores blancas y música en vivo durante el cóctel."),

            // Misma fecha que la anterior: el choque que la pantalla explica.
            (18, PrivateEventType.Wedding, "Boda Fernanda & Luis", "Fernanda Caballero", "fer.caballero@ejemplo.com",
                "+52 55 2240 7781", 90, InquiryStatus.InReview, 1, true,
                "Preguntan por la misma fecha que otra pareja. Ofrecerles el sábado siguiente si no se libera."),

            (5, PrivateEventType.PrivateDinner, "Cena privada aniversario Molina", "Andrea Molina", "andrea.molina@ejemplo.com",
                "+52 984 330 1194", 12, InquiryStatus.Confirmed, 1, false,
                "Mesa larga frente al mar, menú de mariscos. Alergia a los frutos secos en dos comensales."),

            (2, PrivateEventType.Honeymoon, "Luna de miel Peralta", "Mariana Peralta", "mariana.peralta@ejemplo.com",
                "+52 81 1902 4466", 2, InquiryStatus.New, -1, false,
                "Llegan el viernes por la noche. Piden decoración en la habitación y desayuno tardío."),

            (34, PrivateEventType.Corporate, "Retiro Corporativo Tech Nova", "Daniel Ortega", "d.ortega@technova-ejemplo.com",
                "+52 33 2255 8800", 48, InquiryStatus.InReview, 0, false,
                "Tres días con sala de juntas, coffee breaks y una cena de cierre. Piden factura y cotización por persona."),

            (9, PrivateEventType.Corporate, "Convención regional Grupo Arena", "Patricia Lugo", "p.lugo@grupoarena-ejemplo.com",
                "+52 998 771 3345", 120, InquiryStatus.New, -1, false,
                "Grupo grande, piden bloqueo de unidades completo y transporte desde el aeropuerto."),

            (61, PrivateEventType.Wedding, "Boda Hernández & Ruiz", "Camila Hernández", "camila.hdz@ejemplo.com",
                "+52 55 6610 2093", 140, InquiryStatus.New, -1, true,
                "Boda grande. Todavía comparando fechas entre febrero y marzo."),

            (-12, PrivateEventType.PrivateDinner, "Cena de cumpleaños Arriaga", "Ricardo Arriaga", "r.arriaga@ejemplo.com",
                null, 25, InquiryStatus.Discarded, 1, false,
                "Se fueron con otro proveedor por precio. Volver a contactar el año que viene."),

            (46, PrivateEventType.Honeymoon, "Luna de miel Santoro", "Giulia Santoro", "giulia.santoro@ejemplo.com",
                "+39 348 221 7745", 2, InquiryStatus.InReview, 0, false,
                "Escriben desde Italia. Preguntan por traslados y por una cena privada una de las noches.")
        };

        var inquiries = new List<E.PrivateEventInquiry>();
        var received = 0;

        foreach (var item in plan)
        {
            inquiries.Add(new E.PrivateEventInquiry
            {
                Id = Guid.NewGuid(),
                PropertyId = propertyId,
                EventType = item.Type,
                Title = item.Title,
                DesiredDate = today.AddDays(item.Days),
                EstimatedGuests = item.Guests,
                ClientName = item.Client,
                ClientEmail = item.Email,
                ClientPhone = item.Phone,
                Notes = item.Notes,
                BlocksWeddingDate = item.Blocks,
                Status = item.Status,
                AssignedToUserId = item.Staff < 0 ? null : Coordinator(item.Staff),

                // Escalonadas hacia atrás: una bandeja en la que todo entró
                // en el mismo segundo no deja ver qué lleva más tiempo sin
                // contestar, que es justo lo que se mira al abrirla.
                CreatedAtUtc = now.AddHours(-6 * ++received)
            });
        }

        db.PrivateEventInquiries.AddRange(inquiries);

        await db.SaveChangesAsync(ct);

        log.LogInformation(
            "Solicitudes privadas sembradas: {Total}, {Nuevas} sin atender.",
            inquiries.Count,
            inquiries.Count(i => i.Status == InquiryStatus.New));
    }

    /// <summary>
    /// Invitados con nombre para las solicitudes que ya tienen que enseñarlos.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>No se siembran los nueve eventos, y es el punto.</b> La ficha existe
    /// para enseñar tres situaciones distintas, y si todas las solicitudes
    /// llegaran con la lista completa no se vería ninguna:
    /// </para>
    /// <list type="bullet">
    /// <item>La <b>luna de miel Peralta</b>, con sus dos invitados: la lista
    /// completa y pequeña, donde el recuento cuadra con la estimación.</item>
    /// <item>La <b>cena Molina</b>, 7 nombres de 12, con las dos alergias que
    /// las notas de la solicitud ya mencionaban: la lista a medias, que es el
    /// caso normal de un evento en curso.</item>
    /// <item>La <b>boda Sofía &amp; Marc</b>, 14 de 65, con las cuatro
    /// generaciones y un par sin especificar: la que hace visible la
    /// cuadrícula entera y el avatar neutro.</item>
    /// <item>Las demás se quedan <b>vacías a propósito</b>, para que el estado
    /// «todavía no hay nombres» se vea en la demo y no se descubra en
    /// producción.</item>
    /// </list>
    /// <para>
    /// Las ids son nuevas en cada siembra y no deterministas: a diferencia de
    /// los cupones, aquí nada apunta a un invitado desde fuera, así que no hay
    /// nada que empatar.
    /// </para>
    /// </remarks>
    private static async Task CompleteInquiryGuestsAsync(
        AppDbContext db,
        ILogger log,
        CancellationToken ct)
    {
        if (await db.InquiryGuests.AnyAsync(ct))
        {
            return;
        }

        var inquiries = await db.PrivateEventInquiries
            .Select(i => new { i.Id, i.Title })
            .ToListAsync(ct);

        if (inquiries.Count == 0)
        {
            return;
        }

        // Por título y no por índice: el plan de solicitudes se reordena y una
        // posición fija acabaría colgándole los invitados de una boda a una
        // convención.
        Guid? ByTitle(string title) => inquiries
            .FirstOrDefault(i => i.Title == title)?.Id;

        // título de la solicitud, y sus invitados: nombre, clase, nota
        var plan = new (string Title, (string Name, EventGuestKind Kind, string? Note)[] Guests)[]
        {
            ("Luna de miel Peralta",
            [
                ("Mariana Peralta", EventGuestKind.Adult, null),
                ("Esteban Peralta", EventGuestKind.Adult, null)
            ]),

            ("Cena privada aniversario Molina",
            [
                ("Andrea Molina", EventGuestKind.Adult, null),
                ("Jorge Molina", EventGuestKind.Adult, "Alergia a los frutos secos"),
                ("Rosa Beltrán", EventGuestKind.Adult, "Va en silla de ruedas"),
                ("Alfonso Molina", EventGuestKind.Adult, null),
                ("Valeria Molina", EventGuestKind.Minor, "Alergia a los frutos secos"),
                ("Tomás Molina", EventGuestKind.Minor, "Menú infantil"),
                ("Claudia Serna", EventGuestKind.Adult, null)
            ]),

            ("Boda Sofía & Marc",
            [
                ("Sofía Rivera", EventGuestKind.Adult, "Novia"),
                ("Marc Dubois", EventGuestKind.Adult, "Novio"),
                ("Elena Rivera", EventGuestKind.Adult, "Mesa cerca de la pista"),
                ("Gustavo Rivera", EventGuestKind.Adult, null),
                ("Claire Dubois", EventGuestKind.Adult, "No come gluten"),
                ("Henri Dubois", EventGuestKind.Adult, null),
                ("Paula Rivera", EventGuestKind.Adult, "Dama de honor"),
                ("Lucía Rivera", EventGuestKind.Minor, "Lleva los anillos"),
                ("Mateo Rivera", EventGuestKind.Minor, "Menú infantil"),
                ("Emma Dubois", EventGuestKind.Minor, "Menú infantil, sin gluten"),
                ("Adrián Soto", EventGuestKind.Adult, null),
                ("Natalia Soto", EventGuestKind.Adult, null),

                // Los dos que llegaron en una lista por correo, con el nombre
                // y nada más. Entran como adultos, que es lo que son salvo que
                // alguien diga lo contrario, y lo que había que saber de ellos
                // —si eran menores— se marca cuando se sepa.
                ("A. Fournier", EventGuestKind.Adult, null),
                ("R. Castellanos", EventGuestKind.Adult, null)
            ])
        };

        var rows = new List<E.InquiryGuest>();

        foreach (var (title, guests) in plan)
        {
            if (ByTitle(title) is not { } inquiryId)
            {
                continue;
            }

            var order = 0;

            foreach (var (name, kind, note) in guests)
            {
                rows.Add(new E.InquiryGuest
                {
                    Id = Guid.NewGuid(),
                    InquiryId = inquiryId,
                    Name = name,
                    Kind = kind,
                    Notes = note,
                    SortOrder = ++order
                });
            }
        }

        if (rows.Count == 0)
        {
            return;
        }

        db.InquiryGuests.AddRange(rows);

        await db.SaveChangesAsync(ct);

        log.LogInformation(
            "Invitados de eventos sembrados: {Total} en {Eventos} solicitudes.",
            rows.Count,
            rows.Select(r => r.InquiryId).Distinct().Count());
    }

    // ──────────────────────────── Guardaequipaje ────────────────────────────

    /// <summary>
    /// Siembra las bodegas, el pool de tags y los folios de ejemplo.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Los datos los genera <see cref="LuggageMockService"/></b>, igual que
    /// el resto de este archivo: el mock se construye, se lee su semilla y se
    /// traduce a filas. Reimplementar aquí los cinco folios daría dos datasets
    /// parecidos y ninguna forma de saber cuál está mal.
    /// </para>
    /// <para>
    /// <b>El nombre del huésped sale de la reserva cuando hay reserva, no del
    /// mock.</b> El mock inventó sus propios nombres y no cuadran con los
    /// códigos que cita: <c>AUR-2026-0087</c> es de Camila Castro en la Suite
    /// Poniente, y el mock lo daba como Camila Toledo en la Suite Aura. Al
    /// leer de la FK, la pantalla saca el código y la unidad de la estancia
    /// real, así que dejar el nombre inventado pintaría un folio que se
    /// contradice solo. Los que no tienen reserva —el único externo— sí
    /// conservan el nombre del mock.
    /// </para>
    /// <para>
    /// Las horas del mock son relativas a «ahora» y locales; las columnas son
    /// UTC. La conversión ocurre aquí.
    /// </para>
    /// </remarks>
    private static async Task CompleteLuggageAsync(
        AppDbContext db,
        ILogger log,
        CancellationToken ct)
    {
        if (await db.LuggageTickets.AnyAsync(ct))
        {
            return;
        }

        var mock = new LuggageMockService();

        // ── Bodegas ──
        //
        // Se siembran aunque ya hubiera alguna: sin bodegas no hay folio que
        // pueda colgar de ninguna parte, y es la tabla de la que depende todo
        // lo demás.
        var racks = await db.StorageRacks.ToListAsync(ct);

        if (racks.Count == 0)
        {
            foreach (var rack in await mock.RacksAsync())
            {
                var row = new E.StorageRack
                {
                    Id = rack.Id,
                    PropertyId = SeedIds.Property,
                    Area = rack.Area,
                    Name = rack.Name,
                    Capacity = rack.Capacity,
                    IsActive = true
                };

                db.StorageRacks.Add(row);
                racks.Add(row);
            }
        }

        // ── Pool de tags ──
        //
        // Los cuarenta que el mostrador tiene grabados. Sin columna de
        // estado: si un tag está tomado se deduce de los folios abiertos.
        if (!await db.LuggageTags.AnyAsync(ct))
        {
            for (var n = 1; n <= LuggageMockService.TagPoolSize; n++)
            {
                db.LuggageTags.Add(new E.LuggageTag
                {
                    Id = Guid.CreateVersion7(),
                    PropertyId = SeedIds.Property,
                    Code = LuggageMockService.TagCode(n),
                    Kind = TagKind.Luggage,
                    Condition = TagCondition.Ok
                });
            }
        }

        // ── Folios ──
        var stays = await db.Bookings
            .Select(b => new
            {
                b.Id,
                b.BookingCode,
                Guest = b.Guest == null ? null : b.Guest.FirstName + " " + b.Guest.LastName
            })
            .ToListAsync(ct);

        var tickets = await mock.QueryAsync(new MLuggage.LuggageFilter
        {
            Scope = MLuggage.TicketScope.All
        });

        var rows = new List<E.LuggageTicket>();

        foreach (var ticket in tickets)
        {
            var stay = ticket.BookingCode is { } code
                ? stays.FirstOrDefault(s => s.BookingCode == code)
                : null;

            rows.Add(new E.LuggageTicket
            {
                Id = ticket.Id,
                PropertyId = SeedIds.Property,
                Code = ticket.Code,

                // El de la estancia si la hay; si no, el que trae el mock.
                GuestName = stay?.Guest ?? ticket.GuestName,

                GuestPhone = ticket.Phone,
                BookingId = stay?.Id,
                WristbandId = ticket.WristbandId,
                StorageRackId = ticket.RackId,
                Moment = ticket.Moment,
                ReceivedAtUtc = ticket.ReceivedAt.ToUniversalTime(),
                DeliveredAtUtc = ticket.DeliveredAt?.ToUniversalTime(),
                PartialReason = ticket.PartialReason,

                Pieces =
                [
                    .. ticket.Pieces.Select(p => new E.LuggagePiece
                    {
                        Id = p.Id,
                        Tag = p.Tag,
                        Kind = p.Kind,
                        IsFragile = p.IsFragile,
                        Description = p.Description,
                        VerifiedAtUtc = p.VerifiedAt?.ToUniversalTime()
                    })
                ]
            });
        }

        db.LuggageTickets.AddRange(rows);

        await db.SaveChangesAsync(ct);

        log.LogInformation(
            "Guardaequipaje sembrado: {Racks} bodegas · {Tags} tags · {Tickets} folios · {Pieces} bultos.",
            racks.Count,
            LuggageMockService.TagPoolSize,
            rows.Count,
            rows.Sum(r => r.Pieces.Count));
    }

    // ─────────────────────────── Objetos perdidos ───────────────────────────

    /// <summary>
    /// Siembra los ocho hallazgos de <see cref="LostPropertyMockService"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Las estancias del mock no se copian.</b> Cita códigos que en la base
    /// son otra cosa: <c>AUR-2026-0093</c> y <c>AUR-2026-0095</c> son reservas
    /// <i>futuras</i>, y nadie olvida un reloj en una cabaña en la que todavía
    /// no ha dormido. Es el mismo problema que tuvo la semilla del
    /// guardaequipaje con los nombres. Cada hallazgo vinculado se ata a una
    /// estancia real que estaba en curso el día que se encontró —o, si no hay
    /// ninguna, a la última que había terminado—, y su lugar pasa a ser la
    /// unidad de esa estancia. Así el huésped, el teléfono y la unidad que
    /// pinta la pantalla cuentan la misma historia.
    /// </para>
    /// <para>
    /// Lo demás —descripción, categoría, antigüedad, estado, foto— sí sale del
    /// mock, que es como se siembra todo en este proyecto.
    /// </para>
    /// <para>
    /// Va después de las reservas por lo mismo que el guardaequipaje: sin
    /// ellas no habría estancias con las que vincular.
    /// </para>
    /// </remarks>
    private static async Task CompleteLostPropertyAsync(
        AppDbContext db,
        ILogger log,
        CancellationToken ct)
    {
        if (await db.LostItems.AnyAsync(ct))
        {
            return;
        }

        var units = await db.Units
            .Where(u => u.Status == UnitStatus.Active)
            .OrderBy(u => u.Name)
            .Select(u => new { u.Id, u.Name })
            .ToListAsync(ct);

        if (units.Count == 0)
        {
            log.LogWarning("Objetos perdidos sin sembrar: no hay unidades activas.");
            return;
        }

        var stays = await db.Bookings
            .Where(b => b.Status == BookingStatus.CheckedIn || b.Status == BookingStatus.CheckedOut)
            .Select(b => new { b.Id, b.UnitId, b.CheckIn, b.CheckOut })
            .ToListAsync(ct);

        var used = new HashSet<Guid>();
        var rows = new List<E.LostItem>();

        foreach (var item in await new LostPropertyMockService().GetItemsAsync())
        {
            var found = DateOnly.FromDateTime(item.FoundAt);

            var stay = item.StayCode is null
                ? null
                : stays.Where(s => !used.Contains(s.Id) && s.CheckIn <= found && s.CheckOut >= found).MaxBy(s => s.CheckOut)
                  ?? stays.Where(s => !used.Contains(s.Id) && s.CheckOut <= found).MaxBy(s => s.CheckOut);

            if (stay is not null)
                used.Add(stay.Id);

            Guid? unitId = item.CommonArea
                ? null
                : stay?.UnitId ?? units.FirstOrDefault(u => u.Name == item.Location)?.Id ?? units[0].Id;

            var row = new E.LostItem
            {
                Id = Guid.CreateVersion7(),
                PropertyId = SeedIds.Property,
                Code = item.Code,
                Description = item.Description,
                Category = LostPropertyRules.Categories[item.Category],
                IsHighValue = item.HighValue,
                UnitId = unitId,
                Area = item.CommonArea ? item.Location : null,
                FoundBy = item.FoundBy,
                FoundAtUtc = item.FoundAt.ToUniversalTime(),
                RetentionDays = item.RetentionDays,
                StorageLocation = item.Storage,
                BookingId = stay?.Id,
                NotifiedAtUtc = item.NotifiedAtUtc,

                // El mock marca notificados sin decir por dónde; la base
                // exige que un aviso diga su canal para poder auditarlo.
                NotifyChannel = item.NotifiedAtUtc.HasValue ? NotifyChannel.WhatsApp : null,
                NotificationMessage = item.NotifiedAtUtc.HasValue ? $"Hola, encontramos un objeto que podría ser tuyo: {item.Description}." : null,

                ClaimedAtUtc = item.ClaimedAtUtc,
                DeliveryMethod = item.ClaimedAtUtc.HasValue ? LostItemDelivery.InPerson : null,
                ReceivedBy = item.ClaimedAtUtc.HasValue ? "Titular de la reserva" : null,
                ReceiverIdentification = item.ClaimedAtUtc.HasValue ? "INE presentada en recepción" : null,
                DisposedAtUtc = item.DisposedAtUtc,
                DisposalReason = item.DisposalReason
            };

            if (item.Photo is { } photo)
            {
                var (type, data) = LostPropertyRules.DecodePhoto(photo);
                row.Photo = new E.LostItemPhoto { LostItemId = row.Id, ContentType = type, Data = data };
            }

            rows.Add(row);
        }

        db.LostItems.AddRange(rows);
        await db.SaveChangesAsync(ct);

        log.LogInformation(
            "Objetos perdidos sembrados: {Items} · {Linked} vinculados a una estancia real · {Photos} con foto.",
            rows.Count, rows.Count(r => r.BookingId.HasValue), rows.Count(r => r.Photo is not null));
    }


    // ─────────────────────────── Insumos y almacén ───────────────────────────

    /// <summary>
    /// Siembra el almacén desde <see cref="SupplyMockService"/>: doce insumos,
    /// sus saldos de apertura, los movimientos de hoy y sus compras.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>El saldo concilia.</b> Cada insumo abre con una entrada y los
    /// movimientos de después lo llevan hasta la existencia que se guarda: la
    /// suma del historial y la columna <c>Stock</c> dicen lo mismo.
    /// </para>
    /// <para>
    /// <b>Las tres compras «previas a la apertura» del mock no se siembran.</b>
    /// No tienen movimiento, y en la base una compra es una entrada con pago:
    /// sembrarlas obligaría a inventar entradas que sumarían existencias que
    /// ya están en el saldo de apertura. Las importaciones históricas sin
    /// movimiento quedan fuera hasta que alguien las pida.
    /// </para>
    /// <para>
    /// Las salidas a unidades se atan a una unidad real por su nombre: el mock
    /// se construye con los nombres de la base.
    /// </para>
    /// </remarks>
    private static async Task CompleteSuppliesAsync(AppDbContext db, ILogger log, CancellationToken ct)
    {
        if (await db.SupplyItems.AnyAsync(ct))
        {
            return;
        }

        var units = await db.Units
            .Where(u => u.Status == UnitStatus.Active)
            .OrderBy(u => u.Name)
            .Select(u => new { u.Id, u.Name })
            .ToListAsync(ct);

        var mock = new SupplyMockService([.. units.Select(u => u.Name)]);
        var snapshot = await mock.GetSnapshotAsync();
        var purchases = snapshot.Purchases.Where(p => p.MovementId.HasValue).ToDictionary(p => p.MovementId!.Value);
        var now = DateTime.UtcNow;

        var items = snapshot.Items.Select(item => new E.SupplyItem
        {
            Id = item.Id,
            PropertyId = SeedIds.Property,
            Name = item.Name,
            Sku = item.Sku,
            Category = SupplyRules.ToStock(item.Category),
            Measure = SupplyRules.ToStock(item.Unit),
            Place = SupplyRules.ToStock(item.Location),
            Stock = item.Stock,
            Minimum = item.Minimum,
            UnitCost = item.UnitCost,
            Supplier = item.Supplier,
            IsActive = item.Active,
            Version = 1,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        }).ToList();

        var categories = snapshot.Items.ToDictionary(i => i.Id, i => SupplyRules.ToStock(i.Category));

        var movements = snapshot.Movements.Select(m =>
        {
            var purchase = purchases.GetValueOrDefault(m.Id);
            return new E.SupplyMovement
            {
                Id = m.Id,
                PropertyId = SeedIds.Property,
                SupplyItemId = m.ItemId,
                Type = SupplyRules.ToStock(m.Kind),
                AtUtc = m.At.UtcDateTime,
                Before = m.Before,
                After = m.After,
                Area = SupplyRules.ToStock(m.Area),
                UnitId = m.DestinationUnit is null ? null : units.FirstOrDefault(u => u.Name == m.DestinationUnit)?.Id,
                Reference = m.Reference,
                Notes = m.Notes,
                StaffName = m.Staff,
                ItemName = m.ItemName,
                ItemSku = m.Sku,
                ItemCategory = categories[m.ItemId],
                ItemMeasure = SupplyRules.ToStock(m.Unit),
                PurchaseUnitCost = purchase?.UnitCost,
                PreviousUnitCost = purchase?.PreviousCost,
                Payment = purchase is null ? null : SupplyRules.ToStock(purchase.Payment)
            };
        }).ToList();

        db.SupplyItems.AddRange(items);
        db.SupplyMovements.AddRange(movements);
        await db.SaveChangesAsync(ct);

        log.LogInformation(
            "Almacén sembrado: {Items} insumos · {Movements} movimientos · {Purchases} compras.",
            items.Count, movements.Count, movements.Count(m => m.Payment.HasValue));
    }

    // ─────────────────────────── Notificaciones ───────────────────────────

    /// <summary>
    /// Siembra el centro de notificaciones desde <see cref="NotificationCenterMockService"/>:
    /// las 14 reglas, los 2 endpoints de n8n, las 10 alertas del panel y las
    /// 12 entregas del historial.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Las alertas no se copian tal cual.</b> Nombran huéspedes y unidades
    /// del mock que no cuadran con los folios que citan: «Camila Toledo en
    /// Suite Aura» es, en la base, Camila Castro en Suite Poniente. El texto se
    /// corrige con el dato real de cada folio, igual que hizo la semilla del
    /// guardaequipaje con los nombres. La reserva de mesa no se toca porque
    /// las mesas siguen en mock y no hay con qué contrastarla.
    /// </para>
    /// <para>
    /// <b>Los endpoints apuntan a <c>*.aurastay.example</c>, que no existe.</b>
    /// El historial sembrado dice que respondieron 200, y es solo muestra: en
    /// cuanto alguien pulse «Probar», el envío real fallará por DNS y el
    /// endpoint pasará a rojo, que es la verdad. Los secretos se guardan
    /// cifrados con Data Protection, como los que se den de alta a mano.
    /// </para>
    /// </remarks>
    private static async Task CompleteNotificationsAsync(
        AppDbContext db,
        IServiceProvider services,
        ILogger log,
        CancellationToken ct)
    {
        if (await db.EventRules.AnyAsync(ct) || await db.WebhookEndpoints.AnyAsync(ct))
        {
            return;
        }

        var mock = new NotificationCenterMockService();
        var protector = services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(NotificationCenterService.SecretPurpose);

        // ── Reglas ──
        foreach (var rule in await mock.GetRulesAsync())
        {
            db.EventRules.Add(new E.EventRule
            {
                Id = Guid.CreateVersion7(),
                PropertyId = SeedIds.Property,
                EventType = rule.Key,
                PanelEnabled = rule.Panel,
                EmailEnabled = rule.Email,
                WebhookEnabled = rule.Webhook
            });
        }

        // ── Endpoints y suscripciones ──
        var endpoints = await mock.GetEndpointsAsync();
        foreach (var endpoint in endpoints)
        {
            db.WebhookEndpoints.Add(new E.WebhookEndpoint
            {
                Id = endpoint.Id,
                PropertyId = SeedIds.Property,
                Name = endpoint.Name,
                Url = endpoint.Url,
                ProtectedSecret = protector.Protect(endpoint.Secret),
                IsActive = endpoint.Active,
                LastHttpStatus = endpoint.LastHttpStatus,
                LastTriggeredAtUtc = endpoint.LastTriggeredAtUtc,
                CreatedAtUtc = DateTime.UtcNow,
                Subscriptions = [.. endpoint.Events.Select(e => new E.WebhookSubscription { WebhookEndpointId = endpoint.Id, EventType = e })]
            });
        }

        // ── Historial de entregas ──
        foreach (var delivery in await mock.GetDeliveriesAsync())
        {
            db.WebhookDeliveries.Add(new E.WebhookDelivery
            {
                Id = delivery.Id,
                PropertyId = SeedIds.Property,
                WebhookEndpointId = delivery.EndpointId,
                EndpointName = delivery.EndpointName,
                EventType = delivery.Event,
                Payload = delivery.Payload,
                HttpStatus = delivery.HttpStatus,
                LatencyMs = delivery.LatencyMs,
                Attempts = delivery.Attempts,
                ErrorMessage = delivery.Successful ? null : $"HTTP {delivery.HttpStatus}",
                CreatedAtUtc = delivery.CreatedAtUtc
            });
        }

        // ── Alertas del panel, con los datos reales de cada folio ──
        var bookings = await db.Bookings
            .Where(b => b.BookingCode == "AUR-2026-0087" || b.BookingCode == "AUR-2026-0091")
            .Select(b => new { b.Id, b.BookingCode, b.CheckIn, Unit = b.Unit!.Name, Guest = b.Guest == null ? null : b.Guest.FirstName + " " + b.Guest.LastName })
            .ToDictionaryAsync(b => b.BookingCode, ct);

        // La alerta de cancelación cita AUR-2026-0091, que en la base está
        // confirmada. Se ata a la última reserva que de verdad se canceló.
        var cancelled = await db.Bookings
            .Where(b => b.Status == BookingStatus.Cancelled)
            .OrderByDescending(b => b.UpdatedAtUtc)
            .Select(b => new { b.Id, b.BookingCode, b.CheckIn, Unit = b.Unit!.Name, Guest = (string?)null })
            .FirstOrDefaultAsync(ct);

        var spanish = System.Globalization.CultureInfo.GetCultureInfo("es-MX");

        var lost = await db.LostItems
            .Where(x => x.Code == "OP-0112")
            .Select(x => new { x.Id, Place = x.Area ?? x.Unit!.Name })
            .FirstOrDefaultAsync(ct);

        var luggage = await db.LuggageTickets
            .Where(x => x.Code == "EQ-0042")
            .Select(x => new { x.Id, x.GuestName })
            .FirstOrDefaultAsync(ct);

        var alerts = 0;
        foreach (var alert in await mock.GetAlertsAsync())
        {
            var message = alert.Message;
            var code = alert.Code;
            Guid? related = null;

            var booking = alert.EventKey == "booking.cancelled"
                ? cancelled
                : bookings.GetValueOrDefault(alert.Code);

            if (booking is not null)
            {
                related = booking.Id;
                code = booking.BookingCode;
                message = message
                    .Replace("Suite Aura", booking.Unit)
                    .Replace("Habitación 204", booking.Unit)
                    .Replace("el 4 de diciembre", "el " + booking.CheckIn.ToString("d 'de' MMMM", spanish));
                if (booking.Guest is { } guest)
                    message = message.Replace("Camila Toledo", guest);
            }
            else if (alert.Code == "UNIT-0204" && bookings.TryGetValue("AUR-2026-0091", out var stay))
            {
                message = message.Replace("Habitación 204", stay.Unit);
            }
            else if (alert.Code == "OP-0112" && lost is not null)
            {
                related = lost.Id;
                message = message.Replace("Suite Aura", lost.Place);
            }
            else if (alert.Code == "EQ-0042" && luggage is not null)
            {
                related = luggage.Id;
                message = message.Replace("Diego Herrera", luggage.GuestName);
            }

            db.Notifications.Add(new E.Notification
            {
                Id = Guid.CreateVersion7(),
                PropertyId = SeedIds.Property,
                Channel = NotifyChannel.InApp,
                Status = NotifyStatus.Sent,
                EventType = alert.EventKey,
                Recipient = NotificationCenterService.StaffRecipient,
                Title = alert.Title,
                MessageBody = message,
                ReferenceCode = code,
                RelatedEntityId = related,
                ReadAtUtc = alert.IsRead ? alert.CreatedAtUtc : null,
                CreatedAtUtc = alert.CreatedAtUtc
            });
            alerts++;
        }

        await db.SaveChangesAsync(ct);

        log.LogInformation(
            "Notificaciones sembradas: {Rules} reglas · {Endpoints} endpoints · {Alerts} alertas · {Deliveries} entregas.",
            NotificationCatalog.Events.Count, endpoints.Count, alerts, (await mock.GetDeliveriesAsync()).Count);
    }

    // ─────────────────────────── Usuarios y roles ───────────────────────────

    /// <summary>
    /// Siembra los seis perfiles de <see cref="StaffAccessMockService"/> y se
    /// los asigna a las cuentas que ya existen.
    /// </summary>
    /// <remarks>
    /// <b>Las personas del mock no se siembran.</b> «Andrea Morales» o «Camila
    /// Ruiz» serían cuentas de verdad en <c>auth.Users</c>, con las que alguien
    /// podría intentar entrar. Las cuentas son las que ya había: Gerencia pasa
    /// a Administrador y Recepción al perfil Recepción. La bitácora empieza
    /// vacía: la del mock contaba cosas que nunca pasaron.
    /// </remarks>
    private static async Task CompleteStaffAccessAsync(
        AppDbContext db,
        ILogger log,
        CancellationToken ct)
    {
        if (await db.AccessRoles.IgnoreQueryFilters().AnyAsync(r => r.PropertyId == SeedIds.Property, ct))
        {
            return;
        }

        var mock = new StaffAccessMockService();
        var roles = new List<E.AccessRole>();
        var created = DateTime.UtcNow;

        foreach (var (card, i) in (await mock.GetRolesAsync()).Select((c, i) => (c, i)))
        {
            var role = new E.AccessRole
            {
                Id = Guid.CreateVersion7(),
                PropertyId = SeedIds.Property,
                Name = card.Name,
                Description = card.Description,
                Color = card.Color,
                IsSystem = card.Protected,

                // Un milisegundo de diferencia para que el orden de la
                // pantalla sea el del mock.
                CreatedAtUtc = created.AddMilliseconds(i)
            };

            if (!card.Protected)
            {
                foreach (var grant in card.Permissions.Where(p => p.View))
                    role.Grants.Add(new E.AccessRoleGrant { Module = grant.Module, CanView = true, CanEdit = grant.Edit, CanCritical = grant.Critical });
            }

            roles.Add(role);
        }

        db.AccessRoles.AddRange(roles);

        var admin = roles.Single(r => r.IsSystem);
        var reception = roles.First(r => r.Name == "Recepción");

        var accounts = await db.Users
            .Where(u => u.PropertyId == SeedIds.Property && u.AccessRoleId == null && u.Id != SeedIds.SystemUser)
            .ToListAsync(ct);

        foreach (var user in accounts)
            user.AccessRoleId = user.Role == UserRole.Admin ? admin.Id : reception.Id;

        await db.SaveChangesAsync(ct);

        log.LogInformation(
            "Usuarios y roles sembrados: {Roles} perfiles · {Accounts} cuentas asignadas.",
            roles.Count, accounts.Count);
    }

    // ─────────────────────────── Dispositivos ───────────────────────────

    /// <summary>
    /// Siembra periféricos y placas desde <see cref="HardwareMockService"/>, y
    /// completa los tags que ya existen.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Los tags no se crean: se completan.</b> Los cuarenta del
    /// guardaequipaje ya están en <c>ops.LuggageTags</c>; aquí reciben el
    /// material y el UID que el mock les daba por número, y tres pasan a
    /// dañado o extraviado como en el mock (solo si ningún folio los tiene).
    /// Se añaden además las 12 pulseras del mock. Lo que no se copia es qué
    /// tag está en uso ni a quién: eso lo deducen los folios reales.
    /// </para>
    /// <para>
    /// Las placas de alojamiento del mock citaban unidades inventadas
    /// («Habitación 204», «Villa Palma»). Se reasignan a unidades reales y su
    /// ruta toma el slug de cada una. Los escaneos no se siembran: no hay página
    /// pública que los registre, y una cifra sembrada sería inventada.
    /// </para>
    /// </remarks>
    private static async Task CompleteDevicesAsync(
        AppDbContext db,
        ILogger log,
        CancellationToken ct)
    {
        if (await db.Peripherals.AnyAsync(ct) || await db.FixedPlates.AnyAsync(ct))
        {
            return;
        }

        var mock = new HardwareMockService();

        // ── Periféricos ──
        foreach (var p in await mock.GetPeripheralsAsync())
        {
            var connection = HardwareRules.ToDomain(p.Connection);
            db.Peripherals.Add(new E.Peripheral
            {
                Id = Guid.CreateVersion7(),
                PropertyId = SeedIds.Property,
                Name = p.Name,
                Model = p.Model,
                Kind = HardwareRules.ToDomain(p.Kind),
                Connection = connection,
                IpAddress = connection == DeviceConnection.Network ? p.IpAddress : null,
                Port = connection == DeviceConnection.Network ? p.Port : null,
                Station = p.Station,
                IsActive = p.Active,
                LastProbeOk = p.Connected,
                LastHeartbeatAtUtc = p.LastHeartbeatAtUtc
            });
        }

        // ── Tags existentes: material, UID y estado físico ──
        var held = await db.LuggageTickets
            .Where(t => t.DeliveredAtUtc == null)
            .SelectMany(t => t.Pieces.Select(p => p.Tag))
            .ToListAsync(ct);

        foreach (var tag in await db.LuggageTags.Where(t => t.Kind == TagKind.Luggage).ToListAsync(ct))
        {
            if (!int.TryParse(tag.Code.AsSpan(4), out var n) || !tag.Code.StartsWith("TAG-", StringComparison.Ordinal))
                continue;

            tag.Material = n % 2 == 0 ? "PLA / 3D" : "Acrílico";
            tag.Uid ??= $"04:A2:9F:1C:8B:{n:00}:D7";

            if (!held.Contains(tag.Code))
                tag.Condition = n switch { 26 or 38 => TagCondition.Damaged, 39 => TagCondition.Lost, _ => tag.Condition };
        }

        // ── Pulseras ──
        var wristbands = (await mock.GetTagsAsync()).Where(t => t.Kind == ReusableTagKindView.Wristband).ToList();
        foreach (var (w, i) in wristbands.Select((w, i) => (w, i)))
        {
            db.LuggageTags.Add(new E.LuggageTag
            {
                Id = Guid.CreateVersion7(),
                PropertyId = SeedIds.Property,
                Code = w.Code,
                Kind = TagKind.Wristband,
                Material = w.Material,
                Uid = $"04:A2:9F:1C:8C:{i + 1:00}:D7",
                Condition = TagCondition.Ok
            });
        }

        // ── Placas ──
        var units = await db.Units
            .Where(u => u.Status == UnitStatus.Active)
            .OrderBy(u => u.Name)
            .Select(u => new { u.Name, u.Slug })
            .ToListAsync(ct);

        var nextUnit = 0;
        foreach (var plate in await mock.GetPlatesAsync())
        {
            var location = plate.Location;
            var target = plate.Target;

            if (plate.Destination == PlateDestinationView.Accommodation && units.Count > 0)
            {
                var unit = units[nextUnit++ % units.Count];
                location = unit.Name;
                target = $"/guest/{unit.Slug}";
            }

            db.FixedPlates.Add(new E.FixedPlate
            {
                Id = Guid.CreateVersion7(),
                PropertyId = SeedIds.Property,
                Code = plate.Code,
                Action = HardwareRules.Actions[plate.Action],
                LocationKind = HardwareRules.ToDomain(plate.Destination),
                Location = location,
                TargetPath = target,
                IsActive = plate.Active,
                CreatedAtUtc = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync(ct);

        log.LogInformation(
            "Dispositivos sembrados: {Peripherals} periféricos · {Wristbands} pulseras · {Plates} placas · tags completados.",
            (await mock.GetPeripheralsAsync()).Count, wristbands.Count, (await mock.GetPlatesAsync()).Count);
    }
}
