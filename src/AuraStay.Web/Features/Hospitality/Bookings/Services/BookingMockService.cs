using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>
/// Datos de prueba en memoria.
/// </summary>
/// <remarks>
/// <para>
/// <b>Ya no es lo que consume Reservaciones</b>: esa pantalla pasó a
/// <see cref="BookingService"/> y a la base. Esto sigue aquí porque es el
/// <b>generador de la semilla</b> —<c>DatabaseSeeder</c> construye uno y
/// escribe sus filas— y porque Disponibilidad y Reglas de tarifa le piden las
/// unidades y la lista de reservas mientras no tengan su propio servicio con
/// EF Core.
/// </para>
/// <para>
/// Mientras las dos cosas convivan, <b>lo que se vea en Reservaciones y lo que
/// se vea en Disponibilidad se irá separando</b>: esto regenera las fechas
/// relativas a hoy en cada arranque y pierde los cambios al cerrar el
/// circuito; la base guarda lo que de verdad pasó. Coinciden el día que se
/// sembró y empiezan a diferir al siguiente.
/// </para>
/// <para>
/// Scoped = una copia por circuito de Blazor, así lo que un usuario toca en la
/// demo no se filtra a otra sesión. La semilla es fija, de modo que todos
/// arrancan viendo exactamente los mismos datos.
/// </para>
/// </remarks>
public sealed class BookingMockService : IBookingStore
{
    private readonly List<Booking> _bookings;
    private readonly List<Unit> _units;

    /// <summary>Hoy, aislado en una propiedad para poder fijarlo en tests.</summary>
    public DateOnly Today { get; } = DateOnly.FromDateTime(DateTime.Today);

    public BookingMockService()
    {
        _units = BuildUnits();
        _bookings = BuildBookings(_units, Today);
    }

    public IReadOnlyList<Unit> Units => _units;

    public IReadOnlyList<BookingAddon> AvailableAddons { get; } =
    [
        new("Desayuno buffet", 320m, 1),
        new("Traslado aeropuerto", 850m, 1),
        new("Masaje en suite", 1200m, 1),
        new("Cena romántica", 1800m, 1),
        new("Cuna para bebé", 0m, 1)
    ];

    // ───────────────── IBookingStore ─────────────────
    //
    // Los catálogos y los KPIs son asíncronos en el contrato porque leerlos de
    // la base lo es. Aquí ya están en memoria, así que son envoltorios de una
    // línea: la forma la paga quien no la necesita, y es barata.

    public Task<IReadOnlyList<Unit>> GetUnitsAsync(CancellationToken ct = default) =>
        Task.FromResult(Units);

    /// <summary>
    /// Los tres cupones de la semilla.
    /// </summary>
    /// <remarks>
    /// Viven aquí porque este servicio <b>es</b> el generador de la semilla:
    /// de aquí salen los que <c>DatabaseSeeder</c> escribe en
    /// <c>core.PromoCodes</c>. Quien consulta de verdad es
    /// <see cref="BookingService"/>, contra la base.
    /// </remarks>
    public Task<IReadOnlyList<Coupon>> GetCouponsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Coupon>>(
        [
            new Coupon("AURA10", 10m),
            new Coupon("VERANO15", 15m),
            new Coupon("RESIDENTE20", 20m)
        ]);

    /// <summary>El horario de referencia del sector; el mock no tiene propiedad que leer.</summary>
    public Task<StayTimes> GetStayTimesAsync(CancellationToken ct = default) =>
        Task.FromResult(StayTimes.Fallback);

    /// <summary>El 30% de costumbre. Mismo motivo: aquí no hay propiedad que leer.</summary>
    public Task<decimal> GetDepositRateAsync(CancellationToken ct = default) =>
        Task.FromResult(0.30m);

    /// <summary>Encendido, que es como arranca una propiedad nueva.</summary>
    public Task<bool> GetWhatsAppEnabledAsync(CancellationToken ct = default) =>
        Task.FromResult(true);

    public Task<IReadOnlyList<BookingAddon>> GetAddonsAsync(CancellationToken ct = default) =>
        Task.FromResult(AvailableAddons);

    public Task<BookingKpis> CalculateKpisAsync(
        IReadOnlyList<Booking> scope,
        CancellationToken ct = default) =>
        Task.FromResult(CalculateKpis(scope));

    public Task<Booking?> FindByIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(FindById(id));

    // ───────────────────────── Consultas ─────────────────────────

    public Task<IReadOnlyList<Booking>> QueryAsync(BookingFilter filter, CancellationToken ct = default)
    {
        var (from, to) = filter.ResolveRange(Today);

        IEnumerable<Booking> query = _bookings.Where(b => b.OverlapsRange(from, to));

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(b => b.MatchesSearch(term));
        }

        if (filter.Status is { } status)
            query = query.Where(b => b.Status == status);

        if (filter.Source is { } source)
            query = query.Where(b => b.Source == source);

        if (!string.IsNullOrWhiteSpace(filter.UnitName))
            query = query.Where(b => b.UnitName == filter.UnitName);

        var result = query
            .OrderBy(b => b.CheckIn)
            .ThenBy(b => b.Code, StringComparer.Ordinal)
            .ToList();

        return Task.FromResult<IReadOnlyList<Booking>>(result);
    }

    /// <summary>
    /// KPIs sobre el conjunto ya filtrado, salvo "Check-ins hoy", que siempre
    /// mira el día de hoy: recepción necesita ese número aunque esté filtrando otro rango.
    /// </summary>
    public BookingKpis CalculateKpis(IReadOnlyList<Booking> scope) => new(
        CheckInsToday: _bookings.Count(b => b.CheckIn == Today && b.Status is BookingStatus.Confirmed or BookingStatus.CheckedIn),
        Confirmed: scope.Count(b => b.IsActive),
        PendingPayment: scope.Count(b => b.IsActive && !b.IsFullyPaid),
        OutstandingBalance: scope.Where(b => b.IsActive).Sum(b => b.Balance));

    public Booking? FindById(Guid id) => _bookings.FirstOrDefault(b => b.Id == id);

    /// <summary>
    /// La lista completa, sin filtrar y sin async.
    /// </summary>
    /// <remarks>
    /// Existe para que otro mock pueda sembrarse alrededor de estos datos
    /// (Disponibilidad necesita colocar bloqueos en huecos de verdad, y eso
    /// hay que resolverlo en un inicializador, donde no se puede esperar).
    /// Las vistas usan QueryAsync, que es la firma que tendrá el repositorio.
    /// </remarks>
    public IReadOnlyList<Booking> Snapshot => _bookings;

    // ───────────────────────── Comandos ─────────────────────────

    /// <summary>Aplica una transición si la máquina de estados la permite. Devuelve la reserva actualizada.</summary>
    public Task<Booking?> TransitionAsync(Guid id, BookingStatus target, CancellationToken ct = default)
    {
        var index = _bookings.FindIndex(b => b.Id == id);
        if (index < 0)
            return Task.FromResult<Booking?>(null);

        var current = _bookings[index];
        if (!BookingLifecycle.CanTransition(current.Status, target))
            return Task.FromResult<Booking?>(current);

        var updated = current with { Status = target };
        _bookings[index] = updated;
        return Task.FromResult<Booking?>(updated);
    }

    public Task<Booking?> RegisterPaymentAsync(Guid id, decimal amount, PaymentMethod method, string? reference, CancellationToken ct = default)
    {
        var index = _bookings.FindIndex(b => b.Id == id);
        if (index < 0 || amount <= 0)
            return Task.FromResult<Booking?>(index < 0 ? null : _bookings[index]);

        var current = _bookings[index];
        var payment = new BookingPayment(Guid.NewGuid(), Today, amount, method, reference);
        var updated = current with { Payments = [.. current.Payments, payment] };

        _bookings[index] = updated;
        return Task.FromResult<Booking?>(updated);
    }

    public Task<Booking> CreateAsync(Booking draft, CancellationToken ct = default)
    {
        var created = draft with
        {
            Id = Guid.NewGuid(),
            Code = NextCode(),
            CreatedOn = Today
        };

        _bookings.Add(created);
        return Task.FromResult(created);
    }

    private string NextCode()
    {
        var year = Today.Year;
        var prefix = $"AUR-{year}-";

        var last = _bookings
            .Where(b => b.Code.StartsWith(prefix, StringComparison.Ordinal))
            .Select(b => int.TryParse(b.Code[prefix.Length..], out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        return $"{prefix}{last + 1:0000}";
    }

    // ───────────────────────── Seed ─────────────────────────

    private static List<Unit> BuildUnits() =>
    [
        //           nombre            categoría                 tarifa  ad  ni
        new("Cabaña Marea",   "Cabaña frente al mar", 2400m, 2, 1),
        new("Cabaña Coral",   "Cabaña frente al mar", 2400m, 2, 1),
        new("Cabaña Dunas",   "Cabaña jardín",        1950m, 2, 0),
        new("Suite Aura",     "Suite premium",        3800m, 3, 1),
        new("Suite Poniente", "Suite premium",        3800m, 3, 1),
        new("Suite Amanecer", "Suite estándar",       2900m, 2, 1),
        new("Villa Arena",    "Villa privada",        6200m, 6, 2),
        new("Loft Salina",    "Loft",                 1700m, 2, 0)
    ];

    private static List<Booking> BuildBookings(List<Unit> units, DateOnly today)
    {
        // Semilla fija: el dataset es idéntico en cada arranque.
        var rng = new Random(20261124);

        string[] firstNames =
        [
            "Lucía", "Mateo", "Sofía", "Diego", "Valentina", "Hugo", "Camila", "Álvaro",
            "Martina", "Nicolás", "Emma", "Thiago", "Isabella", "Leo", "Olivia", "Samuel",
            "Renata", "Bruno", "Carla", "Adrián", "Noa", "Julián", "Paula", "Iván"
        ];

        string[] lastNames =
        [
            "Álvarez", "Benítez", "Castro", "Domínguez", "Ferrer", "Gallardo", "Herrera",
            "Jiménez", "Lozano", "Medina", "Navarro", "Ortega", "Peralta", "Rivas",
            "Salazar", "Toledo", "Vargas", "Zamora", "Moretti", "Dubois"
        ];

        string?[] notes =
        [
            null, null, null,
            "Llegada tardía, sobre las 23:00.",
            "Cuna para bebé de 1 año.",
            "Celebración de aniversario: botella de cava en la habitación.",
            "Alergia a frutos secos — avisar a cocina.",
            "Prefiere planta alta y habitación silenciosa.",
            "Solicita traslado desde el aeropuerto."
        ];

        string[] addonNames = ["Desayuno buffet", "Traslado aeropuerto", "Masaje en suite", "Cena romántica"];
        decimal[] addonPrices = [320m, 850m, 1200m, 1800m];
        string?[] coupons = [null, null, null, null, "AURA10", "VERANO15", "RESIDENTE20"];

        // Patrón fijo de canales. Se recorre cíclicamente en vez de sortearlo:
        // con muestreo aleatorio salían rachas largas del mismo origen y la
        // tabla parecía rota. Proporción resultante ≈ 35% web, 25% Booking,
        // 20% Airbnb, 20% manual.
        BookingSource[] sourceCycle =
        [
            BookingSource.WebDirect, BookingSource.BookingIcal, BookingSource.AirbnbIcal,
            BookingSource.WebDirect, BookingSource.Manual,      BookingSource.BookingIcal,
            BookingSource.WebDirect, BookingSource.AirbnbIcal,  BookingSource.Manual,
            BookingSource.BookingIcal, BookingSource.WebDirect, BookingSource.AirbnbIcal,
            BookingSource.WebDirect, BookingSource.Manual,      BookingSource.BookingIcal,
            BookingSource.WebDirect, BookingSource.Manual,      BookingSource.AirbnbIcal,
            BookingSource.WebDirect, BookingSource.BookingIcal
        ];

        var bookings = new List<Booking>();
        var sequence = 1;
        var guestCounter = 0;

        // Ocupación secuencial por unidad: se avanza un cursor por el calendario
        // dejando huecos. Garantiza densidad y, por construcción, que ninguna
        // unidad se solape consigo misma.
        var windowStart = today.AddDays(-60);
        var windowEnd = today.AddDays(75);

        foreach (var unit in units)
        {
            // Arranque escalonado para que las unidades no cambien de huésped el mismo día.
            var cursor = windowStart.AddDays(rng.Next(0, 6));

            while (cursor < windowEnd)
            {
                var nights = rng.NextDouble() switch
                {
                    < 0.18 => 1,
                    < 0.42 => 2,
                    < 0.66 => 3,
                    < 0.82 => 4,
                    < 0.93 => 5,
                    _ => 7
                };

                var checkIn = cursor;
                var checkOut = checkIn.AddDays(nights);
                if (checkOut > windowEnd)
                    break;

                var status = ResolveStatus(checkIn, checkOut, today, rng);
                var first = firstNames[rng.Next(firstNames.Length)];
                var last = lastNames[rng.Next(lastNames.Length)];

                var phoneCountry = GuestCountry(rng);
                var adults = rng.Next(1, 4);
                var children = rng.NextDouble() < 0.35 ? rng.Next(1, 3) : 0;

                var addons = new List<BookingAddon>();
                var addonCount = rng.Next(0, 3);
                foreach (var idx in Enumerable.Range(0, addonNames.Length).OrderBy(_ => rng.Next()).Take(addonCount))
                    addons.Add(new BookingAddon(addonNames[idx], addonPrices[idx], rng.Next(1, 3)));

                var coupon = coupons[rng.Next(coupons.Length)];
                var seasonFactor = 1m + (decimal)((rng.NextDouble() - 0.4) * 0.3);

                var booking = new Booking
                {
                    Id = Guid.NewGuid(),
                    Code = $"AUR-{checkIn.Year}-{sequence:0000}",
                    Status = status,
                    Source = sourceCycle[sequence % sourceCycle.Length],
                    GuestName = $"{first} {last}",
                    GuestEmail = $"{Slug(first)}.{Slug(last)}{guestCounter}@example.com",
                    // Dígitos pelados del número nacional; la lada va en el país.
                    // El "+52 55 1234 5678" lo arma Booking.PhoneDisplay.
                    GuestPhone = NationalNumber(phoneCountry, rng),
                    GuestPhoneCountry = phoneCountry.Iso,
                    GuestNotes = notes[rng.Next(notes.Length)],
                    Adults = adults,
                    Children = children,
                    Companions = BuildCompanions(first, last, adults, children, firstNames, lastNames, rng),
                    UnitName = unit.Name,
                    UnitCategory = unit.Category,
                    CheckIn = checkIn,
                    CheckOut = checkOut,
                    RatePerNight = Math.Round(unit.BaseRate * seasonFactor, 2),
                    Addons = addons,
                    CouponCode = coupon,
                    CouponPercent = coupon switch
                    {
                        "AURA10" => 10m,
                        "VERANO15" => 15m,
                        "RESIDENTE20" => 20m,
                        _ => 0m
                    },
                    CreatedOn = checkIn.AddDays(-rng.Next(3, 60))
                };

                bookings.Add(booking with { Payments = BuildPayments(booking, rng) });
                sequence++;
                guestCounter++;

                // Hueco entre estancias: 0 = back-to-back, que es lo que
                // genera trabajo real de housekeeping.
                cursor = checkOut.AddDays(rng.Next(0, 7));
            }
        }

        // Orden estable por fecha, para que los códigos no salgan a saltos en la tabla.
        return bookings
            .OrderBy(b => b.CheckIn)
            .ThenBy(b => b.UnitName, StringComparer.Ordinal)
            .ToList();
    }

    private static List<BookingPayment> BuildPayments(Booking booking, Random rng)
    {
        var total = booking.Total;
        if (total <= 0)
            return [];

        var method = (PaymentMethod)rng.Next(0, 4);
        var reference = $"PAY-{rng.Next(100000, 999999)}";

        return booking.Status switch
        {
            // Liquidada al salir.
            BookingStatus.CheckedOut =>
                [new BookingPayment(Guid.NewGuid(), booking.CheckOut, total, method, reference)],

            // En casa: casi siempre liquidado al hacer check-in.
            BookingStatus.CheckedIn => rng.NextDouble() < 0.7
                ? [new BookingPayment(Guid.NewGuid(), booking.CheckIn, total, method, reference)]
                : [new BookingPayment(Guid.NewGuid(), booking.CheckIn, Math.Round(total * 0.5m, 2), method, reference)],

            // Confirmada: anticipo del 30% en la mayoría.
            BookingStatus.Confirmed => rng.NextDouble() < 0.75
                ? [new BookingPayment(Guid.NewGuid(), booking.CreatedOn, Math.Round(total * 0.3m, 2), method, reference)]
                : [],

            // Pendiente: sin cobrar.
            _ => []
        };
    }

    /// <summary>
    /// País del huésped. Un resort de playa recibe sobre todo nacionales, pero
    /// la mezcla de extranjeros es justo lo que hay que ver en la demo: si todos
    /// fueran mexicanos, el selector de país nunca se probaría.
    /// </summary>
    private static PhoneCountry GuestCountry(Random rng) => rng.NextDouble() switch
    {
        < 0.45 => PhoneCountries.Find("MX"),
        < 0.65 => PhoneCountries.Find("US"),
        < 0.73 => PhoneCountries.Find("CA"),
        < 0.81 => PhoneCountries.Find("ES"),
        < 0.86 => PhoneCountries.Find("AR"),
        < 0.90 => PhoneCountries.Find("FR"),
        < 0.94 => PhoneCountries.Find("CO"),
        < 0.97 => PhoneCountries.Find("GB"),
        _      => PhoneCountries.Find("BR")
    };

    /// <summary>Número nacional con la cantidad de dígitos que pide el país.</summary>
    private static string NationalNumber(PhoneCountry country, Random rng)
    {
        var length = rng.Next(country.MinDigits, country.MaxDigits + 1);
        var digits = new char[length];

        // El primero nunca es 0: ningún plan nacional empieza así.
        digits[0] = (char)("1"[0] + rng.Next(0, 9));
        for (var i = 1; i < length; i++)
            digits[i] = (char)("0"[0] + rng.Next(0, 10));

        return new string(digits);
    }

    /// <summary>
    /// Lista de alojados aparte del titular.
    /// </summary>
    /// <remarks>
    /// No siempre se llena del todo: en la realidad recepción captura los
    /// nombres a cuentagotas, y la vista tiene que saber mostrar una lista
    /// incompleta ("faltan N nombres"). Los menores heredan el apellido del
    /// titular, que es lo que pasa cuando viaja una familia.
    /// </remarks>
    private static IReadOnlyList<BookingGuest> BuildCompanions(
        string titularFirstName,
        string titularLastName,
        int adults,
        int children,
        string[] firstNames,
        string[] lastNames,
        Random rng)
    {
        var slots = adults + children - 1;      // el titular ya ocupa uno
        if (slots <= 0)
            return [];

        // Una de cada cinco reservas llega sin ningún acompañante capturado.
        if (rng.NextDouble() < 0.20)
            return [];

        var adultSlots = adults - 1;
        var childSlots = children;

        // A veces solo se tiene parte de la lista.
        var captured = rng.NextDouble() < 0.30
            ? rng.Next(1, slots + 1)
            : slots;

        var usedName = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            $"{titularFirstName} {titularLastName}"
        };

        var companions = new List<BookingGuest>(captured);

        for (var i = 0; i < captured; i++)
        {
            var isChild = adultSlots <= 0 || (childSlots > 0 && rng.NextDouble() < 0.5);

            if (isChild)
                childSlots--;
            else
                adultSlots--;

            var firstName = firstNames[rng.Next(firstNames.Length)];

            // El menor comparte apellido con el titular; el adulto no siempre.
            var lastName = isChild || rng.NextDouble() < 0.6
                ? titularLastName
                : lastNames[rng.Next(lastNames.Length)];

            string fullName;
            do
            {
                fullName = $"{firstNames[rng.Next(firstNames.Length)]} {lastName}";
            } while (!usedName.Add(fullName));

            companions.Add(new BookingGuest($"{firstName} {lastName}", isChild));
        }

        return companions;
    }

    private static BookingStatus ResolveStatus(DateOnly checkIn, DateOnly checkOut, DateOnly today, Random rng)
    {
        if (checkOut <= today)
            return rng.NextDouble() < 0.9 ? BookingStatus.CheckedOut : BookingStatus.Cancelled;

        if (checkIn <= today && checkOut > today)
            return rng.NextDouble() < 0.9 ? BookingStatus.CheckedIn : BookingStatus.Confirmed;

        return rng.NextDouble() switch
        {
            < 0.60 => BookingStatus.Confirmed,
            < 0.90 => BookingStatus.Pending,
            _ => BookingStatus.Cancelled
        };
    }

    private static string Slug(string value) =>
        string.Concat(value.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c)
                        != System.Globalization.UnicodeCategory.NonSpacingMark))
        .ToLowerInvariant();
}
