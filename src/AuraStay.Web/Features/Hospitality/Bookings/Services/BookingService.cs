using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using Microsoft.EntityFrameworkCore;
using D = AuraStay.Web.Common.Domain;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>
/// Reservaciones contra SQL Server. Sustituye a <see cref="BookingMockService"/>
/// en la pantalla.
/// </summary>
/// <remarks>
/// <para>
/// <b>El aislamiento no está aquí.</b> <c>core.Bookings</c>, <c>core.Payments</c>,
/// <c>core.Guests</c> y el inventario llevan filtro global por propiedad en
/// <c>AppDbContext</c>, así que ninguna consulta de este archivo nombra el
/// <c>PropertyId</c> al leer: si lo nombrara, el día que se olvide en una
/// consulta nueva se verían los datos de otro hotel. Al <b>escribir</b> sí hace
/// falta, y de ahí sale de <see cref="ITenantContext"/>.
/// </para>
/// <para>
/// <b>Las hijas de la reserva</b> —acompañantes, extras, noches, bitácora— no
/// llevan filtro global porque solo se leen a través de su padre, que ya está
/// filtrado. Eso obliga a que todas las lecturas pasen por
/// <see cref="ConDetalle"/>: una consulta directa a <c>BookingGuests</c> no
/// estaría acotada por propiedad.
/// </para>
/// <para>
/// <b>Lo que el mock no podía tener.</b> Cada transición y cada cobro escriben
/// su fila de bitácora con el usuario que lo hizo; las transiciones simultáneas
/// las resuelve el <c>RowVersion</c> de la reserva; y el alta rechaza una
/// estancia que solape con otra reserva viva o con un bloqueo, que es para lo
/// que existe el índice filtrado de <c>(UnitId, CheckIn, CheckOut)</c>.
/// </para>
/// </remarks>
public sealed class BookingService : IBookingStore
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly SessionUser _user;
    private readonly ILogger<BookingService> _log;
    private readonly AuraStay.Web.Features.Services.GuestCare.Chat.IChatBroadcaster? _chat;

    /// <summary>
    /// La política de la propiedad —impuesto, moneda y horario—, leída una
    /// sola vez por ámbito.
    /// </summary>
    /// <remarks>
    /// Junta lo que antes eran tres consultas de una columna cada una. Son
    /// campos de la misma fila y se piden en el mismo render, así que pedirlos
    /// por separado eran tres viajes para traer tres valores que ya venían
    /// juntos.
    /// </remarks>
    private PropertyPolicy? _policy;

    public BookingService(
        AppDbContext db,
        ITenantContext tenant,
        SessionUser user,
        ILogger<BookingService> log,
        AuraStay.Web.Features.Services.GuestCare.Chat.IChatBroadcaster? chat = null)
    {
        _db = db;
        _tenant = tenant;
        _user = user;
        _log = log;
        _chat = chat;
    }

    public DateOnly Today { get; } = DateOnly.FromDateTime(DateTime.Today);

    // ───────────────────────── Catálogos ─────────────────────────
    // Solo lo vendible: una unidad en mantenimiento no se ofrece en el
    // alta. El filtro global ya quitó las borradas.
    public async Task<IReadOnlyList<Unit>> GetUnitsAsync(CancellationToken ct = default)
    {
        var units = await _db.Units
            .AsNoTracking()
            .Include(u => u.Category)
            .Where(u => u.Status == D.UnitStatus.Active)
            .OrderBy(u => u.Category!.SortOrder)
            .ThenBy(u => u.Name)
            .ToListAsync(ct);

        return [.. units.Select(BookingMapping.ToModel)];
    }

    // Por Id y no por nombre: la semilla los numera en el orden del
    // catálogo, así que esto conserva el orden con el que se pensaron
    // (desayuno, traslado, masaje, cena, cuna) en vez de alfabetizarlos.
    public async Task<IReadOnlyList<BookingAddon>> GetAddonsAsync(CancellationToken ct = default)
    {
        var addons = await _db.Addons
            .AsNoTracking()
            .Where(a => a.IsActive)
            .OrderBy(a => a.Id)
            .ToListAsync(ct);

        return [.. addons.Select(BookingMapping.ToModel)];
    }

    // ───────────────────────── Consultas ─────────────────────────

    public async Task<IReadOnlyList<Booking>> QueryAsync(BookingFilter filter, CancellationToken ct = default)
    {
        var (from, to) = filter.ResolveRange(Today);

        var query = WithDetail(_db.Bookings.AsNoTracking())
            .Where(b => b.CheckIn <= to && from <= b.CheckOut);
           


        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();

            query = query.Where(b =>
                b.BookingCode.Contains(term) ||
                (b.Guest != null && (b.Guest.FirstName + " " + b.Guest.LastName).Contains(term)) ||
                (b.Guest != null && b.Guest.Email.Contains(term)));
        }

        if (filter.Status is { } status)
        {
            var target = BookingMapping.ToEntity(status);
            query = query.Where(b => b.Status == target);
        }

        if (filter.Source is { } source)
        {
            var target = BookingMapping.ToEntity(source);
            query = query.Where(b => b.Source == target);
        }

        if (!string.IsNullOrWhiteSpace(filter.UnitName))
        {
            var unitName = filter.UnitName;
            query = query.Where(b => b.Unit!.Name == unitName);
        }

        var rows = await query
            .OrderByDescending(b => b.Status == D.BookingStatus.Pending)
            .ThenBy(b => b.BookingCode)
            .ToListAsync(ct);

        return await MapAsync(rows, ct);
    }

    public async Task<BookingKpis> CalculateKpisAsync(
        IReadOnlyList<Booking> scope,
        CancellationToken ct = default)
    {
        // «Check-ins hoy» mira el día de hoy aunque se esté filtrando otro
        // rango, así que no se puede sacar del conjunto que tiene la pantalla:
        // es su propia consulta. Los otros tres son sobre lo filtrado y ya
        // están en memoria.
        var today = Today;

        var checkInsToday = await _db.Bookings
            .AsNoTracking()
            .CountAsync(
                b => b.CheckIn == today
                     && (b.Status == D.BookingStatus.Confirmed || b.Status == D.BookingStatus.CheckedIn),
                ct);

        return new BookingKpis(
            CheckInsToday: checkInsToday,
            Confirmed: scope.Count(b => b.IsActive),
            PendingPayment: scope.Count(b => b.IsActive && !b.IsFullyPaid),
            OutstandingBalance: scope.Where(b => b.IsActive).Sum(b => b.Balance));
    }

    public async Task<Booking?> FindByIdAsync(Guid id, CancellationToken ct = default)
    {
        var row = await WithDetail(_db.Bookings.AsNoTracking())
            .FirstOrDefaultAsync(b => b.Id == id, ct);

        if (row is null)
        {
            return null;
        }

        var mapped = await MapAsync([row], ct);

        return mapped[0];
    }

    /// <summary>
    /// Los pedidos de servicio que ya se cargaron al folio de una reserva.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Solo los entregados <b>con</b> referencia de cargo: la referencia es la
    /// prueba de que el importe se escribió en la reserva. Un pedido en
    /// proceso, uno cancelado o una cortesía no están en el folio y no se
    /// enseñan como si lo estuvieran.
    /// </para>
    /// <para>
    /// Consulta aparte y no un <c>Include</c> de la reserva: la tabla de
    /// reservas no enseña esto, y pedir las líneas de cada pedido de cada fila
    /// de la lista sería un recorrido entero para una columna que no existe.
    /// Lo llama quien abre el detalle.
    /// </para>
    /// </remarks>
    public async Task<IReadOnlyList<BookingServiceCharge>> GetServiceChargesAsync(
        Guid bookingId,
        CancellationToken ct = default)
    {
        var rows = await _db.ServiceOrders
            .AsNoTracking()
            .Where(o => o.BookingId == bookingId
                && o.State == D.ServiceOrderState.Delivered
                && o.ChargeReference != null)
            .OrderBy(o => o.DeliveredAtUtc)
            .Select(o => new
            {
                o.Code,
                o.Total,
                o.DeliveredAtUtc,
                o.PaymentId,
                Lines = o.Lines.OrderBy(l => l.Name).Select(l => new { l.Quantity, l.Name }).ToList()
            })
            .ToListAsync(ct);

        return
        [
            .. rows.Select(o => new BookingServiceCharge(
                o.Code,
                string.Join(" · ", o.Lines.Select(l => $"{l.Quantity}× {l.Name}")),
                o.Total,
                DateOnly.FromDateTime(o.DeliveredAtUtc!.Value),
                o.PaymentId is not null))
        ];
    }

    // ───────────────────────── Comandos ─────────────────────────

    public async Task<Booking?> TransitionAsync(
        Guid id,
        BookingStatus target,
        CancellationToken ct = default)
    {
        var row = await WithDetail(_db.Bookings).FirstOrDefaultAsync(b => b.Id == id, ct);

        if (row is null)
        {
            return null;
        }

        var current = BookingMapping.ToModel(row.Status);

        if (!BookingLifecycle.CanTransition(current, target))
        {
            // La máquina de estados manda. Se devuelve la reserva tal cual
            // para que la pantalla muestre el estado real y no el que creía.
            return await SingleAsync(row, ct);
        }

        var now = DateTime.UtcNow;

        row.Status = BookingMapping.ToEntity(target);
        row.UpdatedAtUtc = now;

        // Append-only y en la misma transacción que el cambio: o se guardan las
        // dos cosas o no se guarda ninguna. Sin esto nadie sabe quién hizo el
        // check-in ni cuándo.
        _db.BookingStatusHistory.Add(new E.BookingStatusHistory
        {
            Id = Guid.CreateVersion7(),
            BookingId = row.Id,
            FromStatus = BookingMapping.ToEntity(current),
            ToStatus = row.Status,
            ChangedByUserId = _user.Id,
            Reason = null,
            ChangedAtUtc = now
        });

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Dos transiciones a la vez: alguien se adelantó. Para esto existe
            // el RowVersion de la reserva. No se reintenta —el estado al que
            // iba ya puede no ser legal desde el nuevo— y se devuelve lo que
            // hay escrito, que es lo que recepción tiene que ver.
            _log.LogWarning(
                "Transicion de {Codigo} a {Destino} descartada: otra sesion la cambio antes.",
                row.BookingCode,
                target);

            _db.ChangeTracker.Clear();

            return await FindByIdAsync(id, ct);
        }

        _log.LogInformation(
            "Reserva {Codigo}: {Origen} -> {Destino} por {Usuario}.",
            row.BookingCode,
            current,
            target,
            _user.Id?.ToString() ?? "sesion sin usuario");

        if (target != BookingStatus.CheckedIn)
        {
            await RevokePortalAccessAsync(row, ct);

            if (_chat is not null)
                await _chat.PublishAsync(new(row.PropertyId, row.Id, Guid.Empty, D.ChatAuthor.System, false,
                    AuraStay.Web.Features.Services.GuestCare.Chat.ChatEventKind.Session));
        }

        return await SingleAsync(row, ct);
    }

    /// <summary>
    /// Borra el acceso al portal de una reserva que deja de estar en casa.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>El PIN muere con la estancia.</b> Sin esto el hash se queda en
    /// <c>guest.GuestPortalAccess</c> para siempre: hoy lo tapa la condición de
    /// <c>checked_in</c> del portal, pero cualquier arreglo de estado en la base
    /// —o un «deshacer check-out» que algún día se añada— volvería a abrir la
    /// puerta con el papelito que el huésped se llevó. Borrada la fila no hay
    /// nada que verificar.
    /// </para>
    /// <para>
    /// Va después de guardar la transición y fuera de su transacción, a
    /// propósito: si falla, el check-out ya está hecho y el portal sigue
    /// cerrado por estado, así que solo se avisa al registro. Lo que no puede
    /// pasar es que un fallo al limpiar deje la salida sin registrar.
    /// </para>
    /// </remarks>
    private async Task RevokePortalAccessAsync(E.Booking row, CancellationToken ct)
    {
        try
        {
            var revoked = await _db.GuestPortalAccess
                .Where(a => a.BookingId == row.Id && a.PropertyId == row.PropertyId)
                .ExecuteDeleteAsync(ct);

            if (revoked > 0)
                _log.LogInformation("Reserva {Codigo}: acceso al portal revocado al dejar de estar en casa.", row.BookingCode);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogError(ex, "Reserva {Codigo}: no se pudo borrar el acceso al portal. El portal sigue cerrado por estado, pero el hash del PIN quedó en la base.", row.BookingCode);
        }
    }

    public async Task<Booking?> RegisterPaymentAsync(
        Guid id,
        decimal amount,
        PaymentMethod method,
        string? reference,
        CancellationToken ct = default)
    {
        var row = await WithDetail(_db.Bookings).FirstOrDefaultAsync(b => b.Id == id, ct);

        if (row is null)
        {
            return null;
        }

        if (amount <= 0m)
        {
            return await SingleAsync(row, ct);
        }

        var now = DateTime.UtcNow;
        var provider = BookingMapping.ToEntity(method);

        // Mismo criterio que la semilla: un solo cobro que cubre el total es un
        // pago completo; el primero de varios es anticipo y los siguientes,
        // saldo.
        var type = row.PaidAmount <= 0m
            ? amount >= row.TotalAmount ? D.PaymentType.Full : D.PaymentType.Deposit
            : D.PaymentType.Balance;

        _db.Payments.Add(new E.Payment
        {
            Id = Guid.CreateVersion7(),
            PropertyId = row.PropertyId,
            BookingId = row.Id,
            Provider = provider,
            ProviderPaymentRef = reference,

            // Sin ProviderEventId: no hubo webhook. La columna existe para la
            // idempotencia de los cobros en línea de verdad.
            ProviderEventId = null,

            PaymentType = type,
            Amount = amount,
            Currency = row.Currency,
            Status = D.PaymentStatus.Succeeded,

            // Cobrado en recepción salvo que haya entrado por pasarela.
            RecordedByUserId = provider == D.PaymentProvider.Stripe ? null : _user.Id,

            PaidAtUtc = now,

            // El anticipo cobrado en recepción entra en la caja abierta.
            CashShiftId = await Payments.Services.CashShiftStamp.ForAsync(_db, row.PropertyId, provider, ct)
        });

        // Derivado y mantenido en la misma transacción que la fila que lo
        // mueve, que es lo que la entidad documenta.
        row.PaidAmount += amount;
        row.UpdatedAtUtc = now;

        await _db.SaveChangesAsync(ct);

        _log.LogInformation(
            "Cobro de {Importe} ({Tipo}) en {Codigo}.",
            amount,
            type,
            row.BookingCode);

        _db.ChangeTracker.Clear();

        return await FindByIdAsync(id, ct);
    }

    public async Task<Booking> CreateAsync(Booking draft, CancellationToken ct = default)
    {
        if (_tenant.PropertyId is not { } propertyId)
        {
            // Un SuperAdmin no tiene propiedad fijada: no hay dónde dar de
            // alta. Es un error de alcance, no del formulario.
            throw new InvalidOperationException(
                "La sesion no tiene propiedad asignada: no se puede dar de alta una reserva.");
        }

        var unit = await _db.Units
            .Include(u => u.Category)
            .FirstOrDefaultAsync(u => u.Name == draft.UnitName, ct)
            ?? throw new InvalidOperationException(
                $"La unidad '{draft.UnitName}' no existe en esta propiedad.");

        await GuardAvailabilityAsync(unit, draft.CheckIn, draft.CheckOut, ct);
        var nightRates = await VerifyQuoteAsync(draft, unit, ct);

        var guest = await ResolveGuestAsync(propertyId, draft, ct);
        var promo = await ResolvePromoAsync(draft.CouponCode, ct);
        var addonIds = await AddonIdsAsync(draft, ct);

        var now = DateTime.UtcNow;
        var bookingId = Guid.CreateVersion7();

        var row = new E.Booking
        {
            Id = bookingId,
            PropertyId = propertyId,
            UnitId = unit.Id,
            GuestId = guest.Id,
            PromoCodeId = promo?.Id,

            BookingCode = await NextCodeAsync(ct),
            Source = BookingMapping.ToEntity(draft.Source),

            CheckIn = draft.CheckIn,
            CheckOut = draft.CheckOut,

            // Solo se guarda la hora si se pactó una distinta a la de la casa.
            // Copiar la estándar dejaría la fila diciendo que se negoció algo
            // que nadie negoció.
            CheckInTime = draft.CheckInTime,
            CheckOutTime = draft.CheckOutTime,

            Adults = draft.Adults,
            Children = draft.Children,
            Status = BookingMapping.ToEntity(draft.Status),

            Currency = (await PolicyAsync(ct)).Currency,

            // Los importes salen del borrador, que es lo que el modal acaba de
            // mostrar y aceptar. Guardar aquí otra cuenta -recotizar con el
            // motor, por ejemplo- haría que la reserva valiera algo distinto de
            // lo que se le dijo al huésped.
            SubtotalAmount = draft.RoomSubtotal,
            AddonsAmount = draft.AddonsTotal,
            DiscountAmount = draft.DiscountAmount,
            TaxAmount = draft.Taxes,
            TotalAmount = draft.Total,

            // El anticipo es una llamada aparte, para que quede como fila de
            // cobro y no como un número suelto.
            PaidAmount = 0m,

            SpecialRequests = draft.GuestNotes,

            // Alta desde el panel: hay autor humano.
            CreatedByUserId = _user.Id,

            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.Bookings.Add(row);

        var order = 0;

        foreach (var companion in draft.Companions)
        {
            _db.BookingGuests.Add(new E.BookingGuest
            {
                Id = Guid.CreateVersion7(),
                BookingId = bookingId,
                Name = companion.Name,
                IsChild = companion.IsChild,
                SortOrder = order++
            });
        }

        // Una fila por noche con la tarifa que se cobró y la regla que la
        // fijó: el desglose del motor, ya comprobado contra las reglas.
        foreach (var night in nightRates)
        {
            _db.BookingNightlyRates.Add(new E.BookingNightlyRate
            {
                Id = Guid.CreateVersion7(),
                BookingId = bookingId,
                StayDate = night.Date,
                RateAmount = night.Rate,
                AppliedRuleName = night.RuleName
            });
        }

        foreach (var addon in draft.Addons)
        {
            if (!addonIds.TryGetValue(addon.Name, out var addonId))
            {
                _log.LogWarning(
                    "Extra '{Extra}' no esta en el catalogo de la propiedad: no se guarda.",
                    addon.Name);
                continue;
            }

            _db.BookingAddons.Add(new E.BookingAddon
            {
                Id = Guid.CreateVersion7(),
                BookingId = bookingId,
                AddonId = addonId,

                // Snapshot: nombre y precio del momento de la compra, no los
                // del catálogo de mañana.
                AddonNameSnapshot = addon.Name,
                UnitPriceSnapshot = addon.UnitPrice,
                Quantity = addon.Quantity,
                LineTotal = addon.Total
            });
        }

        _db.BookingStatusHistory.Add(new E.BookingStatusHistory
        {
            Id = Guid.CreateVersion7(),
            BookingId = bookingId,
            FromStatus = null,
            ToStatus = row.Status,
            ChangedByUserId = _user.Id,
            Reason = "Alta desde el panel.",
            ChangedAtUtc = now
        });

        if (promo is not null)
        {
            // Contador derivado que mantiene el servicio al redimir, como
            // documenta la entidad. Su RowVersion es el que impide que dos
            // altas simultáneas se pasen del máximo de usos.
            promo.CurrentUses += 1;
        }

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            // La vista solo entiende InvalidOperationException, y es a
            // propósito: una pantalla no tiene por qué saber que detrás hay EF
            // Core. Lo que sí tiene que poder es decirle a recepción qué pasó.
            //
            // El caso realista es el índice único (PropertyId, BookingCode):
            // dos altas a la vez piden el mismo folio y la segunda choca.
            _log.LogError(ex, "No se pudo guardar la reserva {Codigo}.", row.BookingCode);

            throw new InvalidOperationException(
                $"No se pudo guardar la reserva {row.BookingCode}. Vuelve a intentarlo.",
                ex);
        }

        // Las fechas en ISO y no con el formato de la cultura: el log lo lee
        // quien opera el servidor, y `03/08/2027` no dice si es marzo o agosto.
        _log.LogInformation(
            "Reserva {Codigo} creada en {Unidad} del {Entrada} al {Salida}.",
            row.BookingCode,
            unit.Name,
            draft.CheckIn.ToString("yyyy-MM-dd"),
            draft.CheckOut.ToString("yyyy-MM-dd"));

        _db.ChangeTracker.Clear();

        return await FindByIdAsync(bookingId, ct)
            ?? throw new InvalidOperationException(
                $"La reserva {row.BookingCode} se guardó pero no se pudo volver a leer.");
    }

    // ───────────────────────── Internos ─────────────────────────

    /// <summary>
    /// La reserva con todo lo que el modelo de la vista necesita.
    /// </summary>
    /// <remarks>
    /// <c>AsSplitQuery</c> porque son tres colecciones: en una sola consulta el
    /// producto cartesiano repetiría la fila de la reserva por cada
    /// acompañante x extra x cobro. Las noches NO se incluyen: el modelo no
    /// lleva desglose por noche y sería un cuarto JOIN para nada.
    /// </remarks>
    private static IQueryable<E.Booking> WithDetail(IQueryable<E.Booking> query) => query
        .Include(b => b.Unit!).ThenInclude(u => u.Category)
        .Include(b => b.Guest)
        .Include(b => b.Companions)
        .Include(b => b.Addons)
        .Include(b => b.Payments)
        .AsSplitQuery();

    private async Task<Booking> SingleAsync(E.Booking row, CancellationToken ct)
    {
        var mapped = await MapAsync([row], ct);

        return mapped[0];
    }

    /// <summary>
    /// Traduce las filas y comprueba que la cuenta que va a pintar la vista es
    /// la que está escrita.
    /// </summary>
    private async Task<IReadOnlyList<Booking>> MapAsync(
        IReadOnlyList<E.Booking> rows,
        CancellationToken ct)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var policy = await PolicyAsync(ct);
        var promos = await PromosAsync(rows, ct);
        var result = new List<Booking>(rows.Count);

        foreach (var row in rows)
        {
            var promo = row.PromoCodeId is { } promoId && promos.TryGetValue(promoId, out var found)
                ? found
                : null;

            var model = BookingMapping.ToModel(row, promo, policy.TaxRate, policy.Times);

            if (BookingMapping.Reconcile(model, row) is { } diff)
            {
                _log.LogWarning(
                    "La reserva {Codigo} no cuadra con lo guardado: {Diferencias}. Manda la fila.",
                    row.BookingCode,
                    diff);
            }

            result.Add(model);
        }

        return result;
    }

    private async Task<Dictionary<Guid, PromoSnapshot>> PromosAsync(
        IReadOnlyList<E.Booking> rows,
        CancellationToken ct)
    {
        var ids = rows
            .Select(r => r.PromoCodeId)
            .OfType<Guid>()
            .Distinct()
            .ToArray();

        if (ids.Length == 0)
        {
            return [];
        }

        return await _db.PromoCodes
            .AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .ToDictionaryAsync(
                p => p.Id,
                p => new PromoSnapshot(p.Code, p.DiscountType, p.DiscountValue),
                ct);
    }

    /// <summary>
    /// Impuesto, moneda y horario de la propiedad, en una sola lectura.
    /// </summary>
    /// <remarks>
    /// Un SuperAdmin no tiene propiedad fijada, así que no hay nada que leer y
    /// se cae a los valores por defecto, diciéndolo en el log: enseñar un
    /// impuesto supuesto es menos malo que una pantalla vacía, pero no es algo
    /// que deba pasar sin dejar rastro.
    /// </remarks>
    private async Task<PropertyPolicy> PolicyAsync(CancellationToken ct)
    {
        if (_policy is { } cached)
        {
            return cached;
        }

        if (_tenant.PropertyId is not { } propertyId)
        {
            _log.LogWarning(
                "Sesion sin propiedad: impuesto, moneda y horario de las reservas se muestran con los valores por defecto.");

            return _policy = PropertyPolicy.Default;
        }

        var row = await _db.Properties
            .AsNoTracking()
            .Where(p => p.Id == propertyId)
            .Select(p => new
            {
                p.TaxRatePercent,
                p.DepositPercent,
                p.DefaultCurrency,
                p.CheckInTime,
                p.CheckOutTime,
                p.WhatsAppEnabled
            })
            .FirstOrDefaultAsync(ct);

        if (row is null)
        {
            _log.LogWarning(
                "La propiedad {PropertyId} de la sesion no existe: se usan los valores por defecto.",
                propertyId);

            return _policy = PropertyPolicy.Default;
        }

        return _policy = new PropertyPolicy(
            row.TaxRatePercent / 100m,
            row.DepositPercent / 100m,
            string.IsNullOrWhiteSpace(row.DefaultCurrency) ? "MXN" : row.DefaultCurrency.Trim(),
            new StayTimes(row.CheckInTime, row.CheckOutTime),
            row.WhatsAppEnabled);
    }

    /// <summary>
    /// Olvida lo cacheado de la propiedad.
    /// </summary>
    /// <remarks>
    /// La caché dura lo que el ámbito, y en Blazor Server eso es el circuito
    /// entero. Sin esto, cambiar el impuesto en la pantalla de Propiedad y
    /// volver a Reservaciones en la misma sesión seguiría cotizando con el
    /// valor viejo hasta cerrar el navegador, <b>y no habría ningún error que
    /// lo delatara</b>: las cifras saldrían bien formadas y mal.
    ///
    /// Lo llama la pantalla que escribe, que por eso inyecta este servicio en
    /// concreto y no <c>IBookingStore</c>: invalidar una caché no es algo que
    /// el contrato deba pedirle a un mock que no cachea nada.
    /// </remarks>
    public void InvalidatePolicy() => _policy = null;

    public async Task<StayTimes> GetStayTimesAsync(CancellationToken ct = default) =>
        (await PolicyAsync(ct)).Times;

    /// <summary>El anticipo sugerido, en tanto por uno.</summary>
    /// <remarks>
    /// Lo pide el modal de alta, que hasta ahora llevaba un <c>0.3m</c>
    /// escrito a mano. Coincidía con el <c>30.00</c> de la base, pero por
    /// casualidad: nada lo ataba, y cambiar el porcentaje en la pantalla de
    /// Propiedad no habría cambiado el anticipo que se le propone a nadie.
    /// </remarks>
    public async Task<decimal> GetDepositRateAsync(CancellationToken ct = default) =>
        (await PolicyAsync(ct)).DepositRate;

    /// <summary>El impuesto de la propiedad, en fracción (0.16 = 16 %).</summary>
    /// <remarks>
    /// Lo pide el modal de alta para cotizar. Antes cotizaba con un 16 % fijo
    /// y la reserva se guardaba con él aunque la propiedad tuviera otro.
    /// </remarks>
    public async Task<decimal> GetTaxRateAsync(CancellationToken ct = default) =>
        (await PolicyAsync(ct)).TaxRate;

    /// <summary>
    /// El descuento por estancia larga de la propiedad, leído de la base.
    /// </summary>
    /// <remarks>
    /// Sin la caché del circuito a propósito: lo cambia quien opera desde la
    /// pantalla de Propiedad, quizá en otra sesión, y el alta lo vuelve a
    /// pedir al guardar para comprobar que no cambió entre cotizar y guardar.
    /// Sin propiedad, ningún descuento.
    /// </remarks>
    public async Task<LongStayPolicy> GetLongStayPolicyAsync(CancellationToken ct = default)
    {
        if (_tenant.PropertyId is not { } propertyId)
            return LongStayPolicy.None;

        var row = await _db.Properties.AsNoTracking()
            .Where(p => p.Id == propertyId)
            .Select(p => new { p.LongStayMinNights, p.LongStayPercent })
            .FirstOrDefaultAsync(ct);

        return row is null ? LongStayPolicy.None : new LongStayPolicy(row.LongStayMinNights, row.LongStayPercent);
    }

    /// <summary>
    /// Las reglas de tarifa vigentes para cotizar el alta.
    /// </summary>
    /// <remarks>
    /// Todas las de la propiedad; las apagadas las descarta la propia
    /// resolución. El filtro de propiedad lo pone la consulta global.
    /// </remarks>
    public async Task<IReadOnlyList<RateRules.Models.RateRule>> GetRateRulesAsync(CancellationToken ct = default)
    {
        var rows = await (
            from r in _db.RateRules.AsNoTracking()
            join u in _db.Units.AsNoTracking() on r.UnitId equals u.Id
            select new { Rule = r, UnitName = u.Name }).ToListAsync(ct);

        return [.. rows.Select(x => RateRules.Services.RateRuleService.ToModel(x.Rule, x.UnitName, null))];
    }

    /// <summary>
    /// Lo necesario para cotizar un alta, leído ahora de la base: reglas,
    /// impuesto y descuento por estancia larga.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Es lo que pide el modal para <b>volver a cotizar</b> cuando el alta se
    /// negó con <see cref="QuoteOutdatedException"/>: las tres cosas que el
    /// alta comprueba, en el estado en que las comprueba. Por eso no pasa por
    /// la caché del circuito, que podría seguir con el impuesto de antes.
    /// </para>
    /// <para>
    /// De paso olvida esa caché, para que lo demás de la sesión (el anticipo,
    /// las cifras de la tabla) deje de usar los valores viejos.
    /// </para>
    /// </remarks>
    public async Task<QuoteInputs> GetQuoteInputsAsync(CancellationToken ct = default)
    {
        InvalidatePolicy();

        var rules = await GetRateRulesAsync(ct);

        if (_tenant.PropertyId is not { } propertyId)
            return new QuoteInputs(rules, PropertyPolicy.Default.TaxRate, LongStayPolicy.None);

        var row = await _db.Properties.AsNoTracking()
            .Where(p => p.Id == propertyId)
            .Select(p => new { p.TaxRatePercent, p.LongStayMinNights, p.LongStayPercent })
            .FirstOrDefaultAsync(ct);

        return row is null
            ? new QuoteInputs(rules, PropertyPolicy.Default.TaxRate, LongStayPolicy.None)
            : new QuoteInputs(
                rules,
                row.TaxRatePercent / 100m,
                new LongStayPolicy(row.LongStayMinNights, row.LongStayPercent));
    }

    /// <summary>
    /// Comprueba que la cotización del borrador sigue siendo la vigente, y
    /// devuelve las noches a guardar.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>No recotiza para cambiar el precio</b>: lo que se guarda es lo que
    /// el modal enseñó y se aceptó. Lo que hace es negarse si, entre cotizar y
    /// guardar, cambió algo que mueve el importe: una regla de tarifa, el
    /// descuento por estancia larga o el impuesto de la propiedad. Sin esto,
    /// la reserva quedaría con un precio que ya no dice nadie, y nadie lo
    /// notaría.
    /// </para>
    /// <para>
    /// <b>Mira las tres cosas antes de negarse</b> y las nombra todas en
    /// <see cref="QuoteOutdatedException.Changes"/>. Parar en la primera haría
    /// que el usuario recotizara por la tarifa y se encontrara después con el
    /// descuento también distinto, sin que nadie se lo hubiera dicho.
    /// </para>
    /// <para>
    /// Un borrador sin desglose —una llamada que no pasó por el motor— se
    /// cotiza aquí, con las reglas de ahora, para que la fila de cada noche
    /// diga la tarifa y la regla verdaderas y no la promedio.
    /// </para>
    /// </remarks>
    /// <exception cref="QuoteOutdatedException">Si algo de lo cotizado cambió.</exception>
    private async Task<IReadOnlyList<QuotedNight>> VerifyQuoteAsync(
        Booking draft, E.Unit unit, CancellationToken ct)
    {
        var inputs = await GetQuoteInputsAsync(ct);
        var current = BookingQuoteEngine.NightsFor(
            inputs.Rules, BookingMapping.ToModel(unit), draft.CheckIn, draft.CheckOut);

        var changes = QuoteChange.None;

        var nightsUnchanged = draft.NightRates.Count == 0
            || (draft.NightRates.Count == current.Count
                && draft.NightRates.Zip(current).All(p => p.First.Date == p.Second.Date && p.First.Rate == p.Second.Rate));

        if (!nightsUnchanged)
            changes |= QuoteChange.NightRates;

        // El descuento viaja en el borrador: no se guarda uno que la propiedad
        // ya no ofrece, ni uno que el cliente del circuito inventó.
        if (draft.LongStayPercent != inputs.LongStay.PercentFor(draft.Nights))
            changes |= QuoteChange.LongStay;

        if (draft.TaxRate != inputs.TaxRate)
            changes |= QuoteChange.TaxRate;

        if (changes != QuoteChange.None)
            throw new QuoteOutdatedException(changes, QuoteOutdatedException.Describe(changes, unit.Name));

        return draft.NightRates.Count == 0 ? current : draft.NightRates;
    }

    /// <summary>Si la propiedad ofrece concierge por WhatsApp.</summary>
    /// <remarks>
    /// Era un <c>const bool ... = true</c> en Reservaciones y en
    /// Disponibilidad, a la espera del módulo CMS. Ya no hace falta esperarlo:
    /// la columna existe y ahora hay una pantalla que la escribe.
    /// </remarks>
    public async Task<bool> GetWhatsAppEnabledAsync(CancellationToken ct = default) =>
        (await PolicyAsync(ct)).WhatsAppEnabled;

    public async Task<IReadOnlyList<Coupon>> GetCouponsAsync(CancellationToken ct = default)
    {
        var today = Today;

        return await _db.PromoCodes
            .AsNoTracking()
            .Where(p => p.IsActive
                     && !p.IsDeleted
                     && p.ValidFrom <= today
                     && today <= p.ValidTo
                     && p.DiscountType == D.DiscountType.Percentage
                     && (p.MaxUses == null || p.CurrentUses < p.MaxUses))
            .OrderBy(p => p.Code)
            .Select(p => new Coupon(p.Code, p.DiscountValue, p.MinNights))
            .ToListAsync(ct);
    }

    /// <summary>Lo que la propiedad aporta a cada reserva que se pinta o se escribe.</summary>
    private sealed record PropertyPolicy(
        decimal TaxRate,
        decimal DepositRate,
        string Currency,
        StayTimes Times,
        bool WhatsAppEnabled)
    {
        public static readonly PropertyPolicy Default =
            new(0.16m, 0.30m, "MXN", StayTimes.Fallback, WhatsAppEnabled: true);
    }

    /// <summary>
    /// Rechaza el alta si la unidad ya está ocupada o bloqueada en esas fechas.
    /// </summary>
    /// <remarks>
    /// No lo impide la base: no hay restricción de solape en
    /// <c>core.Bookings</c>, porque una cancelada o una salida sí pueden
    /// solapar con la siguiente entrada. Lo que sí hay es el índice filtrado
    /// por los tres estados que ocupan inventario, que es exactamente el que
    /// sirve esta consulta.
    /// </remarks>
    private async Task GuardAvailabilityAsync(
        E.Unit unit,
        DateOnly checkIn,
        DateOnly checkOut,
        CancellationToken ct)
    {
        // Salida exclusiva en los dos extremos: quien se va el 12 no estorba a
        // quien entra el 12.
        var occupied = await _db.Bookings
            .AsNoTracking()
            .AnyAsync(
                b => b.UnitId == unit.Id
                     && b.CheckIn < checkOut
                     && checkIn < b.CheckOut
                     && (b.Status == D.BookingStatus.Pending
                         || b.Status == D.BookingStatus.Confirmed
                         || b.Status == D.BookingStatus.CheckedIn),
                ct);

        if (occupied)
        {
            throw new InvalidOperationException(
                $"{unit.Name} ya tiene una reserva viva entre el {checkIn:dd/MM} y el {checkOut:dd/MM}.");
        }

        var blocked = await _db.ManualBlocks
            .AsNoTracking()
            .AnyAsync(
                m => m.UnitId == unit.Id
                     && m.ReleasedAtUtc == null
                     && m.StartDate < checkOut
                     && checkIn < m.EndDate,
                ct);

        if (blocked)
        {
            throw new InvalidOperationException(
                $"{unit.Name} está bloqueada entre el {checkIn:dd/MM} y el {checkOut:dd/MM}.");
        }
    }

    /// <summary>
    /// El huésped de la reserva: el que ya existe con ese correo, o uno nuevo.
    /// </summary>
    /// <remarks>
    /// Un huésped por correo y no uno por reserva, igual que la semilla. Es lo
    /// que hace que el historial de un recurrente exista en vez de quedar
    /// repartido en filas sueltas.
    /// </remarks>
    private async Task<E.Guest> ResolveGuestAsync(
        Guid propertyId,
        Booking draft,
        CancellationToken ct)
    {
        var email = draft.GuestEmail;

        var existing = await _db.Guests.FirstOrDefaultAsync(g => g.Email == email, ct);

        if (existing is not null)
        {
            // El teléfono se actualiza si el borrador trae uno y la ficha no:
            // completar un hueco no es sobrescribir un dato.
            if (string.IsNullOrWhiteSpace(existing.PhoneNational) && draft.GuestPhone.Length > 0)
            {
                existing.PhoneNational = draft.GuestPhone;
                existing.PhoneCountryCode = draft.GuestPhoneCountry;
            }

            return existing;
        }

        var (first, last) = BookingMapping.SplitPersonName(draft.GuestName);

        var guest = new E.Guest
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            FirstName = first,
            LastName = last,
            Email = email,
            PhoneNational = draft.GuestPhone.Length > 0 ? draft.GuestPhone : null,
            PhoneCountryCode = draft.GuestPhone.Length > 0 ? draft.GuestPhoneCountry : null,

            // NationalityCode queda null a propósito: el formulario no la
            // captura, y es un dato distinto del país del teléfono.
            NationalityCode = null,

            Notes = draft.GuestNotes,
            CreatedAtUtc = DateTime.UtcNow
        };

        _db.Guests.Add(guest);

        return guest;
    }

    /// <summary>El cupón del borrador, rastreado para poder subirle el contador.</summary>
    private async Task<E.PromoCode?> ResolvePromoAsync(string? code, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        var today = Today;

        var promo = await _db.PromoCodes.FirstOrDefaultAsync(
            p => p.Code == code
              && p.IsActive
              && !p.IsDeleted
              && p.ValidFrom <= today
              && today <= p.ValidTo
              && (p.MaxUses == null || p.CurrentUses < p.MaxUses),
            ct);

        // Antes esto solo avisaba en el log y seguía: la reserva se guardaba
        // con el descuento aplicado y sin cupón al que apuntar, que es dinero
        // descontado sin motivo registrado. Si el código no vale, el alta no
        // sale, y recepción decide si lo quita o cobra el precio entero.
        if (promo is null)
        {
            throw new InvalidOperationException(
                $"El cupón '{code}' no existe, no está activo o ya no está vigente. Quítalo para continuar.");
        }

        return promo;
    }

    private async Task<Dictionary<string, Guid>> AddonIdsAsync(Booking draft, CancellationToken ct)
    {
        if (draft.Addons.Count == 0)
        {
            return [];
        }

        var names = draft.Addons.Select(a => a.Name).Distinct().ToArray();

        return await _db.Addons
            .AsNoTracking()
            .Where(a => names.Contains(a.Name))
            .ToDictionaryAsync(a => a.Name, a => a.Id, ct);
    }

    /// <summary>
    /// El siguiente folio del año.
    /// </summary>
    /// <remarks>
    /// Se traen los códigos del año y se calcula en memoria, que son decenas de
    /// filas y no hay que parsear en SQL. El índice único es
    /// <c>(PropertyId, BookingCode)</c>, así que dos altas simultáneas podrían
    /// pedir el mismo número: la que pierda recibe un
    /// <c>DbUpdateException</c> y el alta falla con mensaje en vez de guardar
    /// un folio duplicado. Reintentarlo aquí es lo siguiente que toca cuando
    /// haya más de un recepcionista a la vez.
    /// </remarks>
    private async Task<string> NextCodeAsync(CancellationToken ct)
    {
        var prefix = BookingMapping.CodePrefix(Today.Year);

        var codes = await _db.Bookings
            .AsNoTracking()
            .Where(b => b.BookingCode.StartsWith(prefix))
            .Select(b => b.BookingCode)
            .ToListAsync(ct);

        return BookingMapping.NextCode(Today.Year, codes);
    }
}
