using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.Menus.Services;
using AuraStay.Web.Features.Restaurant.TableBookings.Models;

// BookingStatus existe en Common.Domain y en Bookings.Models con el mismo
// nombre. Aquí mandan las dos importaciones, así que hay que decir cuál: es la
// que usa el modelo de vista de Reservaciones, porque de ahí vienen las
// estancias del desplegable. Es la misma precaución que toman los _Imports de
// esta vista y los de la carta.
using BookingStatus = AuraStay.Web.Features.Hospitality.Bookings.Models.BookingStatus;

namespace AuraStay.Web.Features.Restaurant.TableBookings.Services;

/// <summary>
/// Almacén en memoria de las reservas de mesa.
/// </summary>
/// <remarks>
/// <para>
/// <b>Por qué es maqueta teniendo tabla.</b> <c>restaurant.RestaurantReservations</c>
/// existe con todas las columnas que esta pantalla usa —se comprobó antes de
/// escribir una línea, que es la regla del proyecto— pero está <b>vacía</b>, y
/// también lo están <c>restaurant.Restaurants</c> y
/// <c>restaurant.RestaurantSchedules</c>. Una reserva de mesa necesita un
/// restaurante: mientras los centros vivan en el mock de la carta, las mesas
/// no pueden ir a SQL sin quedar colgando de una FK a filas que no existen.
/// </para>
/// <para>
/// Lo que falta para conectarla es <b>una semilla, no una migración</b>, y ese
/// es el único trabajo que separa a esta vista de la base. Está anotado como
/// tal en la bitácora para que no se lea como «falta el módulo».
/// </para>
/// <para>
/// <b>Los centros los sirve <see cref="MenuMockService"/>, no una copia.</b>
/// Dos listas de restaurantes en la misma aplicación acabarían discrepando el
/// día que alguien apague uno en la carta, y la hostess seguiría sentando
/// gente en un comedor cerrado.
/// </para>
/// </remarks>
public sealed class TableBookingMockService(MenuMockService menus, IBookingStore bookings)
{
    private readonly MenuMockService _menus = menus;
    private readonly IBookingStore _bookings = bookings;

    private readonly List<TableBooking> _store = [];
    private bool _seeded;

    /// <summary>
    /// El día que la pantalla llama «hoy».
    /// </summary>
    /// <remarks>
    /// Una sola lectura del reloj por servicio. Repartir <c>DateTime.Today</c>
    /// por los componentes hace que una sesión abierta a medianoche enseñe dos
    /// fechas distintas en la misma pantalla.
    /// </remarks>
    public DateOnly Today { get; } = DateOnly.FromDateTime(DateTime.Now);

    // ─────────────────────────────── lectura ───────────────────────────────

    public async Task<IReadOnlyList<Venue>> VenuesAsync()
    {
        var all = await _menus.VenuesAsync();
        return [.. all.Where(v => v.IsActive)];
    }

    /// <summary>Las reservas del día que pasan el filtro, en orden de servicio.</summary>
    public async Task<IReadOnlyList<TableBooking>> QueryAsync(TableBookingFilter filter)
    {
        await EnsureSeededAsync();

        var venues = (await VenuesAsync()).ToDictionary(v => v.Id);
        var term = filter.Search?.Trim();

        var rows = _store.Where(r => r.Date == filter.Date && filter.Matches(r.Status));

        if (filter.VenueId is { } venueId)
            rows = rows.Where(r => r.VenueId == venueId);

        if (filter.Period is { } period)
            rows = rows.Where(r =>
                venues.TryGetValue(r.VenueId, out var v) && SlotPlan.PeriodAt(v, r.Slot) == period);

        if (!string.IsNullOrWhiteSpace(term))
            rows = rows.Where(r => Matches(r, term));

        // Por hora y, a igualdad de hora, por restaurante: así la lista se lee
        // como transcurre el servicio y no como se fueron capturando.
        return
        [
            .. rows
                .OrderBy(r => r.Slot)
                .ThenBy(r => venues.TryGetValue(r.VenueId, out var v) ? v.Name : "")
                .ThenBy(r => r.GuestName)
        ];
    }

    /// <summary>
    /// Busca por nombre, teléfono, correo y <b>código de alojamiento</b>.
    /// </summary>
    /// <remarks>
    /// El código entra porque es lo que recepción tiene a mano cuando llama el
    /// huésped: «soy el de la AUR-2026-0087» es más frecuente que deletrear el
    /// apellido.
    /// </remarks>
    private static bool Matches(TableBooking r, string term) =>
        r.GuestName.Contains(term, StringComparison.OrdinalIgnoreCase)
        || (r.GuestPhone?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
        || (r.GuestEmail?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
        || (r.StayCode?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
        || (r.DietaryNotes?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false);

    /// <summary>Los indicadores del día entero, sin filtrar.</summary>
    public async Task<TableKpis> KpisAsync(DateOnly date)
    {
        await EnsureSeededAsync();

        var day = _store.Where(r => r.Date == date).ToList();
        var active = day.Where(r => r.IsActive).ToList();
        var seated = day.Where(r => r.Status == TableStatus.Seated).ToList();

        return new TableKpis(
            GuestsToday: active.Sum(r => r.PartySize),
            ActiveBookings: active.Count,
            PendingBookings: day.Count(r => r.Status == TableStatus.Pending),
            SeatedTables: seated.Count,
            SeatedGuests: seated.Sum(r => r.PartySize),

            // Solo las activas: avisar a cocina de una alergia de alguien que
            // canceló es ruido, y el número existe para que cocina confíe en él.
            DietaryAlerts: active.Count(r => r.HasDietaryNotes));
    }

    /// <summary>La ocupación de cada restaurante en la fecha.</summary>
    public async Task<IReadOnlyList<VenueOccupancy>> OccupancyAsync(DateOnly date)
    {
        await EnsureSeededAsync();

        var venues = await VenuesAsync();
        var result = new List<VenueOccupancy>(venues.Count);

        foreach (var venue in venues)
        {
            var slots = await SlotsAsync(venue.Id, date);
            var day = _store.Where(r => r.VenueId == venue.Id && r.Date == date && r.IsActive).ToList();

            result.Add(new VenueOccupancy(
                venue.Id,
                venue.Name,
                day.Sum(r => r.PartySize),
                day.Count,

                // El turno más cargado manda el color de la tira: es el que
                // decide si todavía cabe un grupo o ya no.
                slots.OrderByDescending(s => s.Percent).ThenBy(s => s.Slot).FirstOrDefault(),
                venue.CuisineType,
                slots,

                // Solo se busca si hoy está cerrado: para un restaurante
                // abierto la próxima apertura es ahora mismo, y calcularla
                // sería recorrer la semana para no enseñar nada.
                slots.Count == 0 ? NextOpeningOf(venue, date) : null));
        }

        return result;
    }

    /// <summary>
    /// El primer día y hora en que un restaurante cerrado vuelve a abrir.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Se mira una semana a partir del día siguiente. Siete días es todo lo
    /// que hace falta: los turnos se definen por día de la semana, así que un
    /// restaurante que no abra en siete días no abre nunca, y seguir buscando
    /// sería recorrer el calendario para devolver lo mismo.
    /// </para>
    /// <para>
    /// Devuelve <c>null</c> cuando ninguno de esos días abre. La tarjeta
    /// entonces se calla en vez de inventar una fecha: un restaurante apagado
    /// para la temporada no tiene próxima apertura que prometer.
    /// </para>
    /// </remarks>
    private static DateTime? NextOpeningOf(Venue venue, DateOnly from)
    {
        for (var ahead = 1; ahead <= 7; ahead++)
        {
            var day = from.AddDays(ahead);
            var slots = SlotPlan.For(venue, day);

            if (slots.Count > 0)
                return day.ToDateTime(slots[0].Slot);
        }

        return null;
    }

    /// <summary>
    /// El cupo de cada horario de un restaurante en una fecha.
    /// </summary>
    /// <param name="excluding">
    /// Una reserva que no cuenta. Es la que se está editando: sin esto, subir
    /// un grupo de 4 a 5 se compararía contra un cupo que ya incluye a esos 4
    /// y se rechazaría sola.
    /// </param>
    public async Task<IReadOnlyList<SlotCapacity>> SlotsAsync(
        Guid venueId,
        DateOnly date,
        Guid? excluding = null)
    {
        await EnsureSeededAsync();

        var venue = (await VenuesAsync()).FirstOrDefault(v => v.Id == venueId);

        if (venue is null)
            return [];

        var taken = _store
            .Where(r => r.VenueId == venueId && r.Date == date && r.IsActive && r.Id != excluding)
            .ToList();

        return
        [
            .. SlotPlan.For(venue, date).Select(s => new SlotCapacity(
                s.Slot,
                s.Period,
                taken.Where(r => r.Slot == s.Slot).Sum(r => r.PartySize),
                venue.MaxCapacityPerSlot))
        ];
    }

    /// <summary>
    /// Las estancias en curso en la fecha, para el desplegable.
    /// </summary>
    /// <remarks>
    /// <b>Esto sí sale de SQL</b>: Reservaciones lleva en la base desde el
    /// apartado 13, así que el desplegable ofrece huéspedes de verdad aunque la
    /// mesa se guarde en memoria. Es el único punto de la pantalla donde el dato
    /// es real, y por eso el aviso de maqueta habla de las mesas y no de todo.
    /// </remarks>
    public async Task<IReadOnlyList<StayOption>> StaysAsync(DateOnly date)
    {
        var all = await _bookings.QueryAsync(new BookingFilter
        {
            Preset = DateRangePreset.Custom,
            CustomFrom = date.AddMonths(-2),
            CustomTo = date.AddMonths(2)
        });

        return
        [
            .. all
                .Where(b => b.Status is BookingStatus.Confirmed or BookingStatus.CheckedIn)
                .Where(b => b.CheckIn <= date && b.CheckOut >= date)
                .OrderBy(b => b.GuestName)
                .Select(b => new StayOption(
                    b.Id, b.Code, b.GuestName, b.UnitName, b.GuestEmail, b.GuestPhone))
        ];
    }

    // ─────────────────────────────── escritura ──────────────────────────────

    /// <summary>
    /// Da de alta o actualiza una reserva. Devuelve el error, o <c>null</c>.
    /// </summary>
    public async Task<string?> SaveAsync(TableBooking booking)
    {
        await EnsureSeededAsync();

        var name = booking.GuestName.Trim();

        if (name.Length == 0)
            return "La reserva necesita un nombre a quien buscar en la puerta.";

        if (booking.PartySize < 1)
            return "Una mesa es de al menos una persona.";

        var venue = (await VenuesAsync()).FirstOrDefault(v => v.Id == booking.VenueId);

        if (venue is null)
            return "Ese restaurante ya no está activo.";

        var slots = await SlotsAsync(booking.VenueId, booking.Date, booking.Id);
        var slot = slots.FirstOrDefault(s => s.Slot == booking.Slot);

        if (slot is null)
            return $"{venue.Name} no abre a las {booking.Slot:HH\\:mm} el {booking.Date:dd/MM}.";

        // El cupo solo se comprueba si la reserva va a ocupar mesa. Cancelar
        // una reserva de un turno lleno tiene que poder guardarse.
        if (booking.IsActive && booking.PartySize > slot.Remaining)
            return slot.Remaining == 0
                ? $"Las {booking.Slot:HH\\:mm} están llenas en {venue.Name}."
                : $"Solo quedan {slot.Remaining} lugares a las {booking.Slot:HH\\:mm} en {venue.Name}.";

        var clean = booking with
        {
            GuestName = name,
            GuestEmail = Blank(booking.GuestEmail),
            GuestPhone = Blank(booking.GuestPhone),
            DietaryNotes = Blank(booking.DietaryNotes)
        };

        var index = _store.FindIndex(r => r.Id == booking.Id);

        if (index >= 0)
            _store[index] = clean;
        else
            _store.Add(clean with { Id = Guid.NewGuid(), CreatedAtUtc = DateTime.UtcNow });

        return null;
    }

    /// <summary>
    /// Mueve una reserva de estado desde los botones de un clic.
    /// </summary>
    /// <remarks>
    /// No comprueba cupo: sentar a quien ya estaba confirmado no añade
    /// comensales, y cancelar solo libera. Lo único que se vigila es que la
    /// reserva exista todavía, porque la hostess puede tener la pantalla
    /// abierta desde antes.
    /// </remarks>
    public async Task<string?> TransitionAsync(Guid id, TableStatus target)
    {
        await EnsureSeededAsync();

        var index = _store.FindIndex(r => r.Id == id);

        if (index < 0)
            return "Esa reserva ya no está en la agenda.";

        _store[index] = _store[index] with { Status = target };
        return null;
    }

    private static string? Blank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // ──────────────────────────────── semilla ───────────────────────────────

    /// <summary>
    /// Llena la agenda la primera vez que alguien la pide.
    /// </summary>
    /// <remarks>
    /// <b>No en el constructor</b>, aunque sería más corto: las estancias de los
    /// huéspedes hospedados salen de SQL y eso es una llamada asíncrona. Un
    /// constructor que la hiciera bloquearía el hilo del circuito de Blazor, que
    /// es el fallo que deja la pantalla en blanco sin ningún error.
    /// </remarks>
    private async Task EnsureSeededAsync()
    {
        if (_seeded)
            return;

        _seeded = true;

        var venues = await VenuesAsync();

        if (venues.Count == 0)
            return;

        var stays = await StaysAsync(Today);
        var byName = venues.ToDictionary(v => v.Name, v => v);

        // Los cuatro centros por nombre. Si la carta cambia de nombres, la
        // semilla se queda corta en vez de reventar: una agenda con menos
        // reservas se nota y se arregla, una excepción al arrancar no.
        Venue? Find(string name) => byName.GetValueOrDefault(name);

        var brasa = Find("Brasa & Mar");
        var olivo = Find("Olivo");
        var koji = Find("Kōji");
        var alba = Find("Terraza Alba");

        var yesterday = Today.AddDays(-1);
        var tomorrow = Today.AddDays(1);

        // Kōji solo abre de miércoles a domingo, así que un lunes no tendría
        // ni una mesa. Se siembra el primer día que abra: la pantalla enseña
        // «No abre este día» en su tira y los datos aparecen al navegar.
        var kojiDay = FirstOpen(koji, Today);

        // ── Cena en Brasa & Mar: el turno que se llena ──
        //
        // Las horas tienen que ser las que el restaurante ofrece de verdad
        // —18:30, 19:30, 20:30, 21:30 para un turno de 18:30 a 23:00—, no las
        // redondas. `Add` descarta en silencio lo que no encaje, que es lo
        // correcto, pero deja la agenda vacía sin decir por qué.
        Add(brasa, Today, 18, 30, 2, "Mariana Peralta", "5255 2211 0044", "mariana.peralta@gmail.com",
            null, TableStatus.Seated);
        Add(brasa, Today, 18, 30, 4, "Familia Rangel", "5255 8800 1177", null,
            "Alergia a mariscos · Sin gluten", TableStatus.Seated);
        Add(brasa, Today, 19, 30, 6, "Grupo Arena", "5255 9080 7060", "eventos@grupoarena.mx",
            "Celebración / Aniversario", TableStatus.Confirmed);
        Add(brasa, Today, 19, 30, 2, "Luis Carranza", "5255 3344 9900", null, null, TableStatus.Confirmed);
        Add(brasa, Today, 20, 30, 8, "Cena de egresados", "5255 1212 3434", null,
            "Vegetariano · Sin lactosa", TableStatus.Pending);
        Add(brasa, Today, 20, 30, 3, "Paola Núñez", null, "paola.nunez@outlook.com", null, TableStatus.Pending);
        Add(brasa, Today, 21, 30, 2, "Rodrigo Elizalde", "5255 7766 5544", null, null, TableStatus.Cancelled);
        Add(brasa, Today, 13, 00, 4, "Comida Zepeda", "5255 1414 2525", null, null, TableStatus.Confirmed);

        // ── Hoy, comida ──
        Add(olivo, Today, 13, 30, 4, "Andrea Molina", "5255 6655 4433", "andrea.molina@gmail.com",
            "Vegano", TableStatus.Seated);
        Add(olivo, Today, 14, 30, 2, "Gabriel Sandoval", "5255 2020 3030", null, null, TableStatus.Confirmed);
        Add(olivo, Today, 15, 30, 5, "Mesa de trabajo Tech Nova", "5255 4545 6767", "d.ortega@technova.mx",
            "Sin gluten", TableStatus.Confirmed);

        Add(alba, Today, 7, 00, 2, "Elena Vidal", "5255 1010 2020", null, null, TableStatus.Seated);
        Add(alba, Today, 8, 00, 3, "Familia Lozano", "5255 3131 4141", null,
            "Alergia a nueces", TableStatus.Seated);
        Add(alba, Today, 9, 00, 2, "Tomás Iriarte", null, "tomas.iriarte@proton.me", null, TableStatus.NoShow);
        Add(alba, Today, 12, 30, 4, "Sofía Bermúdez", "5255 5151 6161", null, null, TableStatus.Confirmed);

        // ── Kōji: 24 cubiertos, así que se llena con tres mesas ──
        if (kojiDay is { } kd)
        {
            Add(koji, kd, 19, 30, 2, "Renata Quiroga", "5255 7878 8989", "renata.q@gmail.com",
                "Sin lactosa", TableStatus.Confirmed);
            Add(koji, kd, 20, 30, 4, "Aniversario Beltrán", "5255 9393 1212", null,
                "Celebración / Aniversario · Alergia a mariscos", TableStatus.Confirmed);
            Add(koji, kd, 20, 30, 2, "Iván Prado", "5255 6464 7373", null, null, TableStatus.Pending);
            Add(koji, kd, 21, 30, 2, "Natalia Esparza", "5255 8181 9292", null, null, TableStatus.Pending);
        }

        // ── Ayer y mañana, para que el navegador de fechas tenga a dónde ir ──
        Add(brasa, yesterday, 19, 30, 4, "Claudia Reyna", "5255 1133 5577", null, null, TableStatus.Seated);
        Add(brasa, yesterday, 20, 30, 2, "Emilio Vargas", "5255 2244 6688", null, null, TableStatus.NoShow);
        Add(olivo, tomorrow, 14, 30, 6, "Comida de cierre Grupo Arena", "5255 9080 7060",
            "eventos@grupoarena.mx", "Vegetariano", TableStatus.Confirmed);
        Add(alba, tomorrow, 8, 00, 4, "Familia Lozano", "5255 3131 4141", null,
            "Alergia a nueces", TableStatus.Pending);

        AttachStays(stays);

        /// <summary>El primer día, desde <paramref name="from"/>, en que el
        /// restaurante ofrece algún horario. <c>null</c> si no abre en toda la
        /// semana.</summary>
        static DateOnly? FirstOpen(Venue? venue, DateOnly from)
        {
            if (venue is null)
                return null;

            for (var i = 0; i < 7; i++)
            {
                var date = from.AddDays(i);

                if (SlotPlan.For(venue, date).Count > 0)
                    return date;
            }

            return null;
        }

        void Add(
            Venue? venue, DateOnly date, int hour, int minute, int party,
            string name, string? phone, string? email, string? notes, TableStatus status)
        {
            if (venue is null)
                return;

            var slot = new TimeOnly(hour, minute);

            // Solo si el restaurante abre de verdad a esa hora ese día. Evita
            // que un cambio de horario en la carta deje reservas fantasma en
            // turnos que ya no existen.
            if (!SlotPlan.For(venue, date).Any(s => s.Slot == slot))
                return;

            _store.Add(new TableBooking(
                Guid.NewGuid(), venue.Id, date, slot, party,
                name, email, phone, notes, status, DateTime.UtcNow));
        }
    }

    /// <summary>
    /// Convierte algunas reservas de hoy en huéspedes hospedados.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Se hace <b>después</b> de sembrar y con las estancias que SQL devuelva,
    /// en vez de escribir códigos a mano: un «AUR-2026-0087» inventado que no
    /// existe en <c>core.Bookings</c> es exactamente la clase de dato de
    /// maqueta que luego alguien busca en la base y no encuentra.
    /// </para>
    /// <para>
    /// Si no hay nadie hospedado, todas las reservas quedan como visitantes
    /// externos. La pantalla se entiende igual y no miente.
    /// </para>
    /// </remarks>
    private void AttachStays(IReadOnlyList<StayOption> stays)
    {
        if (stays.Count == 0)
            return;

        var active = _store
            .Where(r => r.Date == Today && r.IsActive)
            .OrderBy(r => r.Slot)
            .ToList();

        if (active.Count == 0)
            return;

        // Repartidas por el día y no las primeras de la lista: si todas las
        // estancias caen en el desayuno, la pantalla da la impresión de que
        // los huéspedes de casa no cenan, y la cena es donde se mira el aforo.
        var stride = Math.Max(1, active.Count / stays.Count);

        for (var i = 0; i < stays.Count && i * stride < active.Count; i++)
        {
            var stay = stays[i];
            var index = _store.IndexOf(active[i * stride]);

            _store[index] = _store[index] with
            {
                BookingId = stay.BookingId,
                StayCode = stay.Code,
                StayUnitName = stay.UnitName,
                GuestName = stay.GuestName,
                GuestEmail = stay.Email ?? _store[index].GuestEmail,
                GuestPhone = stay.Phone ?? _store[index].GuestPhone
            };
        }
    }
}
