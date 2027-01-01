using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using Microsoft.EntityFrameworkCore;
using D = AuraStay.Web.Common.Domain;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>
/// Reservaciones contra SQL Server.
/// </summary>
public sealed class BookingService : IBookingStore
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ITenantContext _tenant;
    private readonly SessionUser _user;
    private readonly IEditGuard _guard;
    private readonly ILogger<BookingService> _log;
    private readonly AuraStay.Web.Features.Services.GuestCare.Chat.IChatBroadcaster? _chat;

    /// <summary>
    /// La política de la propiedad —impuesto, moneda y horario—, leída una
    /// sola vez por ámbito.
    /// </summary>
    private PropertyPolicy? _policy;

    public BookingService(
        IDbContextFactory<AppDbContext> dbFactory,
        ITenantContext tenant,
        SessionUser user,
        IEditGuard guard, ILogger<BookingService> log,
        AuraStay.Web.Features.Services.GuestCare.Chat.IChatBroadcaster? chat = null)
    {
        _dbFactory = dbFactory;
        _tenant = tenant;
        _user = user;
        _guard = guard;
        _log = log;
        _chat = chat;
    }

    public DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    public async Task<IReadOnlyList<Unit>> GetUnitsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var units = await db.Units
            .AsNoTracking()
            .Include(u => u.Category)
            .Where(u => u.Status == D.UnitStatus.Active)
            .OrderBy(u => u.Category!.SortOrder)
            .ThenBy(u => u.Name)
            .ToListAsync(ct);

        return [.. units.Select(BookingMapping.ToModel)];
    }

    public async Task<IReadOnlyList<BookingAddon>> GetAddonsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var addons = await db.Addons
            .AsNoTracking()
            .Where(a => a.IsActive)
            .OrderBy(a => a.Id)
            .ToListAsync(ct);

        return [.. addons.Select(BookingMapping.ToModel)];
    }

    public async Task<IReadOnlyList<Booking>> QueryAsync(BookingFilter filter, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var (from, to) = filter.ResolveRange(Today);

        var query = WithDetail(db.Bookings.AsNoTracking())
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

        return await MapAsync(db, rows, ct);
    }

    public async Task<BookingKpis> CalculateKpisAsync(
        IReadOnlyList<Booking> scope,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var today = Today;

        var arrivals = await db.Bookings
            .AsNoTracking()
            .Where(b => b.CheckIn == today
                        && (b.Status == D.BookingStatus.Confirmed || b.Status == D.BookingStatus.CheckedIn))
            .GroupBy(b => b.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        return BookingKpis.From(
            scope,
            today,
            checkInsToday: arrivals.Sum(a => a.Count),
            arrivedToday: arrivals.Where(a => a.Status == D.BookingStatus.CheckedIn).Sum(a => a.Count));
    }

    public async Task<Booking?> FindByIdAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var row = await WithDetail(db.Bookings.AsNoTracking())
            .FirstOrDefaultAsync(b => b.Id == id, ct);

        if (row is null)
        {
            return null;
        }

        var mapped = await MapAsync(db, [row], ct);

        return mapped[0];
    }

    /// <summary>
    /// Los pedidos de servicio que ya se cargaron al folio de una reserva.
    /// </summary>
    public async Task<IReadOnlyList<BookingServiceCharge>> GetServiceChargesAsync(
        Guid bookingId,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.ServiceOrders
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

    public async Task<Booking?> TransitionAsync(
        Guid id,
        BookingStatus target,
        string? reason = null,
        CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Bookings);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var row = await WithDetail(db.Bookings).FirstOrDefaultAsync(b => b.Id == id, ct);

        if (row is null)
        {
            return null;
        }

        await db.Entry(row).ReloadAsync(ct);
        if (db.Entry(row).State == EntityState.Detached) return null;
        var current = BookingMapping.ToModel(row.Status);

        if (!BookingLifecycle.CanTransition(current, target))
        {
            return await SingleAsync(db, row, ct);
        }

        BookingDateRules.RequireArrivalDay(target, row.CheckIn, Today);
        BookingPaymentRules.RequirePayment(target, row.PaidAmount, row.TotalAmount);
        var cancellationReason = target == BookingStatus.Cancelled
            ? BookingCancellationRules.RequireReason(reason)
            : null;
        var now = DateTime.UtcNow;

        row.Status = BookingMapping.ToEntity(target);
        row.UpdatedAtUtc = now;

        db.BookingStatusHistory.Add(new E.BookingStatusHistory
        {
            Id = Guid.CreateVersion7(),
            BookingId = row.Id,
            FromStatus = BookingMapping.ToEntity(current),
            ToStatus = row.Status,
            ChangedByUserId = _user.Id,
            Reason = cancellationReason,
            ChangedAtUtc = now
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            _log.LogWarning(
                "Transicion de {Codigo} a {Destino} descartada: otra sesion la cambio antes.",
                row.BookingCode,
                target);

            db.ChangeTracker.Clear();

            return await FindByIdAsync(id, ct);
        }

        _log.LogInformation(
            "Reserva {Codigo}: {Origen} -> {Destino} por {Usuario}.",
            row.BookingCode,
            current,
            target,
            _user.Id?.ToString() ?? "sesion sin usuario");

        if (target == BookingStatus.CheckedOut)
            await RequestCleaningAsync(row, now, ct);

        if (target != BookingStatus.CheckedIn)
        {
            await RevokePortalAccessAsync(db, row, ct);

            if (_chat is not null)
                await _chat.PublishAsync(new(row.PropertyId, row.Id, Guid.Empty, D.ChatAuthor.System, false,
                    AuraStay.Web.Features.Services.GuestCare.Chat.ChatEventKind.Session));
        }

        return await SingleAsync(db, row, ct);
    }

    /// <summary>
    /// Cambia el idioma de los correos al huésped. <c>null</c> es el del alojamiento. Vale para los que aún no se han preparado.
    /// </summary>
    public async Task<Booking?> ChangeLanguageAsync(Guid id, string? language, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Bookings);

        if (language is not null && !Properties.Models.PropertyLanguages.IsKnown(language))
            throw new InvalidOperationException("Elige un idioma de la lista.");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var row = await WithDetail(db.Bookings).FirstOrDefaultAsync(b => b.Id == id, ct);

        if (row is null)
            return null;

        if (row.Status == D.BookingStatus.Cancelled)
            throw new InvalidOperationException("La reserva está cancelada y ya no admite cambios.");

        row.LanguageCode = language;
        row.UpdatedAtUtc = DateTime.UtcNow;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new InvalidOperationException("Otra persona cambió esta reserva. Vuelve a abrirla e inténtalo de nuevo.");
        }

        return await SingleAsync(db, row, ct);
    }

    /// <summary>
    /// Deja la unidad «Por limpiar» tras la salida. Si choca con alguien de Limpieza, lo intenta de nuevo; si no puede, la salida sigue registrada.
    /// </summary>
    private async Task RequestCleaningAsync(E.Booking row, DateTime now, CancellationToken ct)
    {
        const int attempts = 3;

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(ct);
                await Cleaning.Services.CleaningRecords.RequestAsync(db, row.PropertyId, row.UnitId, row.Id, now, ct);
                return;
            }
            catch (DbUpdateException) when (attempt < attempts)
            {
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _log.LogError(ex, "Reserva {Codigo}: la salida quedó registrada, pero la unidad no pasó a «Por limpiar».", row.BookingCode);
                return;
            }
        }
    }

    /// <summary>
    /// Borra el acceso al portal de una reserva que deja de estar en casa.
    /// </summary>
    private async Task RevokePortalAccessAsync(AppDbContext db, E.Booking row, CancellationToken ct)
    {
        try
        {
            var revoked = await db.GuestPortalAccess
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
        Guid? command = null,
        CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Bookings);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var row = await WithDetail(db.Bookings).FirstOrDefaultAsync(b => b.Id == id, ct);

        if (row is null)
        {
            return null;
        }

        if (amount <= 0m)
        {
            return await SingleAsync(db, row, ct);
        }

        amount = Math.Round(amount, 2);

        if (command is { } sent)
        {
            var (done, mismatch) = await Payments.Services.PaymentCommands.FindAsync(db, sent, row.Id, null, amount, ct);
            if (mismatch is not null) throw new InvalidOperationException(mismatch);
            if (done) return await FindByIdAsync(id, ct);
        }

        if (Payments.Services.PaymentCommands.Refusal(row.Status == D.BookingStatus.Cancelled, row.TotalAmount, row.PaidAmount, amount) is { } refusal)
            throw new InvalidOperationException(refusal);

        var now = DateTime.UtcNow;
        var provider = BookingMapping.ToEntity(method);

        var type = row.PaidAmount <= 0m
            ? amount >= row.TotalAmount ? D.PaymentType.Full : D.PaymentType.Deposit
            : D.PaymentType.Balance;

        db.Payments.Add(new E.Payment
        {
            Id = command ?? Guid.CreateVersion7(),
            PropertyId = row.PropertyId,
            BookingId = row.Id,
            Provider = provider,
            ProviderPaymentRef = reference,

            ProviderEventId = null,

            PaymentType = type,
            Amount = amount,
            Currency = row.Currency,
            Status = D.PaymentStatus.Succeeded,

            RecordedByUserId = provider == D.PaymentProvider.Stripe ? null : _user.Id,

            PaidAtUtc = now,

            CashShiftId = await Payments.Services.CashShiftStamp.RequireAsync(db, row.PropertyId, _user.Id, provider, ct)
        });

        row.PaidAmount += amount;
        row.UpdatedAtUtc = now;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || SqlConflicts.IsDuplicate(ex))
        {
            _log.LogWarning(ex, "Cobro en {Codigo} cruzado con otro movimiento.", row.BookingCode);
            db.ChangeTracker.Clear();

            if (command is { } repeated
                && (await Payments.Services.PaymentCommands.FindAsync(db, repeated, id, null, amount, ct)).Done)
                return await FindByIdAsync(id, ct);

            throw new InvalidOperationException(Payments.Services.PaymentCommands.RaceMessage);
        }

        _log.LogInformation(
            "Cobro de {Importe} ({Tipo}) en {Codigo}.",
            amount,
            type,
            row.BookingCode);

        db.ChangeTracker.Clear();

        return await FindByIdAsync(id, ct);
    }

    public async Task<Booking> CreateAsync(Booking draft, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Bookings);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        BookingDateRules.RequireNewStay(draft.CheckIn, draft.CheckOut, Today);
        if (_tenant.PropertyId is not { } propertyId)
        {
            throw new InvalidOperationException(
                "La sesion no tiene propiedad asignada: no se puede dar de alta una reserva.");
        }

        await using var tx = await DbLocks.BeginAsync(db, DbLocks.Nights(propertyId), ct);

        if (await RepeatedAsync(db, draft, ct) is { } repeated)
            return repeated;

        var unit = await db.Units
            .Include(u => u.Category)
            .FirstOrDefaultAsync(u => u.Name == draft.UnitName, ct)
            ?? throw new InvalidOperationException(
                $"La unidad '{draft.UnitName}' no existe en esta propiedad.");

        await GuardAvailabilityAsync(db, unit, draft.CheckIn, draft.CheckOut, ct);
        var nightRates = await VerifyQuoteAsync(draft, unit, ct);

        var guest = await ResolveGuestAsync(db, propertyId, draft, ct);
        var promo = await ResolvePromoAsync(db, draft.CouponCode, ct);
        var addonIds = await AddonIdsAsync(db, draft, ct);

        var now = DateTime.UtcNow;
        var bookingId = draft.Id == Guid.Empty ? Guid.CreateVersion7() : draft.Id;

        var row = new E.Booking
        {
            Id = bookingId,
            PropertyId = propertyId,
            UnitId = unit.Id,
            GuestId = guest.Id,
            PromoCodeId = promo?.Id,

            BookingCode = await NextCodeAsync(db, ct),
            Source = BookingMapping.ToEntity(draft.Source),

            CheckIn = draft.CheckIn,
            CheckOut = draft.CheckOut,

            CheckInTime = draft.CheckInTime,
            CheckOutTime = draft.CheckOutTime,

            Adults = draft.Adults,
            Children = draft.Children,
            Status = BookingMapping.ToEntity(draft.Status),

            Currency = (await PolicyAsync(db, ct)).Currency,

            SubtotalAmount = draft.RoomSubtotal,
            AddonsAmount = draft.AddonsTotal,
            DiscountAmount = draft.DiscountAmount,
            TaxAmount = draft.Taxes,
            LodgingTaxAmount = draft.LodgingTax,
            TaxRatePercent = draft.TaxRate * 100m,
            LodgingTaxPercent = draft.LodgingTaxRate * 100m,
            MealsAmount = draft.MealsAmount,
            TotalAmount = draft.Total,

            PaidAmount = 0m,

            SpecialRequests = draft.GuestNotes,
            LanguageCode = Properties.Models.PropertyLanguages.IsKnown(draft.GuestLanguage) ? draft.GuestLanguage : null,

            CreatedByUserId = _user.Id,

            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.Bookings.Add(row);

        var order = 0;

        foreach (var companion in draft.Companions)
        {
            db.BookingGuests.Add(new E.BookingGuest
            {
                Id = Guid.CreateVersion7(),
                BookingId = bookingId,
                Name = companion.Name,
                IsChild = companion.IsChild,
                SortOrder = order++
            });
        }

        foreach (var night in nightRates)
        {
            db.BookingNightlyRates.Add(new E.BookingNightlyRate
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

            db.BookingAddons.Add(new E.BookingAddon
            {
                Id = Guid.CreateVersion7(),
                BookingId = bookingId,
                AddonId = addonId,

                AddonNameSnapshot = addon.Name,
                UnitPriceSnapshot = addon.UnitPrice,
                Quantity = addon.Quantity,
                LineTotal = addon.Total
            });
        }

        db.BookingStatusHistory.Add(new E.BookingStatusHistory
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
            promo.CurrentUses += 1;
        }

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            _log.LogError(ex, "No se pudo guardar la reserva {Codigo}.", row.BookingCode);

            throw new InvalidOperationException(
                $"No se pudo guardar la reserva {row.BookingCode}. Vuelve a intentarlo.");
        }

        _log.LogInformation(
            "Reserva {Codigo} creada en {Unidad} del {Entrada} al {Salida}.",
            row.BookingCode,
            unit.Name,
            draft.CheckIn.ToString("yyyy-MM-dd"),
            draft.CheckOut.ToString("yyyy-MM-dd"));

        db.ChangeTracker.Clear();

        return await FindByIdAsync(bookingId, ct)
            ?? throw new InvalidOperationException(
                $"La reserva {row.BookingCode} se guardó pero no se pudo volver a leer.");
    }

    /// <summary>
    /// La reserva que esta misma alta ya dejó guardada, o <c>null</c> si es la primera vez.
    /// </summary>
    private async Task<Booking?> RepeatedAsync(AppDbContext db, Booking draft, CancellationToken ct)
    {
        if (draft.Id == Guid.Empty)
            return null;

        var saved = await db.Bookings.AsNoTracking()
            .Where(b => b.Id == draft.Id)
            .Select(b => new { b.BookingCode, Unit = b.Unit!.Name, b.CheckIn, b.CheckOut, Email = b.Guest == null ? null : b.Guest.Email })
            .FirstOrDefaultAsync(ct);

        if (saved is null)
            return null;

        if (saved.Unit != draft.UnitName || saved.CheckIn != draft.CheckIn || saved.CheckOut != draft.CheckOut
            || !string.Equals(saved.Email ?? "", draft.GuestEmail ?? "", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"Esta alta ya creó la reserva {saved.BookingCode} con otros datos. Revísala en Reservaciones antes de crear otra.");

        return await FindByIdAsync(draft.Id, ct);
    }

    /// <summary>
    /// La reserva con todo lo que el modelo de la vista necesita.
    /// </summary>
    private static IQueryable<E.Booking> WithDetail(IQueryable<E.Booking> query) => query
        .Include(b => b.Unit!).ThenInclude(u => u.Category)
        .Include(b => b.Guest)
        .Include(b => b.Companions)
        .Include(b => b.Addons)
        .Include(b => b.Payments)
        .AsSplitQuery();

    private async Task<Booking> SingleAsync(AppDbContext db, E.Booking row, CancellationToken ct)
    {
        var mapped = await MapAsync(db, [row], ct);

        return mapped[0];
    }

    /// <summary>
    /// Traduce las filas y comprueba que la cuenta que va a pintar la vista es
    /// la que está escrita.
    /// </summary>
    private async Task<IReadOnlyList<Booking>> MapAsync(AppDbContext db,
        IReadOnlyList<E.Booking> rows,
        CancellationToken ct)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var policy = await PolicyAsync(db, ct);
        var promos = await PromosAsync(db, rows, ct);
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

    private async Task<Dictionary<Guid, PromoSnapshot>> PromosAsync(AppDbContext db,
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

        return await db.PromoCodes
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
    private async Task<PropertyPolicy> PolicyAsync(AppDbContext db, CancellationToken ct)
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

        var row = await db.Properties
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
    public void InvalidatePolicy() => _policy = null;

    public async Task<StayTimes> GetStayTimesAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return (await PolicyAsync(db, ct)).Times;
    }

    /// <summary>El anticipo sugerido, en tanto por uno.</summary>
    public async Task<decimal> GetDepositRateAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return (await PolicyAsync(db, ct)).DepositRate;
    }

    /// <summary>El impuesto de la propiedad, en fracción (0.16 = 16 %).</summary>
    public async Task<decimal> GetTaxRateAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return (await PolicyAsync(db, ct)).TaxRate;
    }

    /// <summary>
    /// El descuento por estancia larga de la propiedad, leído de la base.
    /// </summary>
    public async Task<LongStayPolicy> GetLongStayPolicyAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        if (_tenant.PropertyId is not { } propertyId)
            return LongStayPolicy.None;

        var row = await db.Properties.AsNoTracking()
            .Where(p => p.Id == propertyId)
            .Select(p => new { p.LongStayMinNights, p.LongStayPercent })
            .FirstOrDefaultAsync(ct);

        return row is null ? LongStayPolicy.None : new LongStayPolicy(row.LongStayMinNights, row.LongStayPercent);
    }

    /// <summary>
    /// Las reglas de tarifa vigentes para cotizar el alta.
    /// </summary>
    public async Task<IReadOnlyList<RateRules.Models.RateRule>> GetRateRulesAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await (
            from r in db.RateRules.AsNoTracking()
            join u in db.Units.AsNoTracking() on r.UnitId equals u.Id
            select new { Rule = r, UnitName = u.Name }).ToListAsync(ct);

        return [.. rows.Select(x => RateRules.Services.RateRuleService.ToModel(x.Rule, x.UnitName, null))];
    }

    /// <summary>
    /// Lo necesario para cotizar un alta, leído ahora de la base: reglas,
    /// impuesto, descuento por estancia larga y divisa para mostrar los importes.
    /// </summary>
    public async Task<QuoteInputs> GetQuoteInputsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        InvalidatePolicy();

        var rules = await GetRateRulesAsync(ct);

        if (_tenant.PropertyId is not { } propertyId)
            return new QuoteInputs(rules, PropertyPolicy.Default.TaxRate, LongStayPolicy.None);

        var row = await db.Properties.AsNoTracking()
            .Where(p => p.Id == propertyId)
            .Select(p => new { p.TaxRatePercent, p.LodgingTaxMode, p.LodgingTaxPercent, p.MealsPerGuestNight, p.LongStayMinNights, p.LongStayPercent, p.DefaultCurrency })
            .FirstOrDefaultAsync(ct);

        var covered = await db.PropertyPlatforms.AsNoTracking()
            .Where(p => p.PropertyId == propertyId && p.PaysLodgingTax && p.Collection != D.PlatformCollection.Hotel).Select(p => p.Source).ToListAsync(ct);

        return row is null
            ? new QuoteInputs(rules, PropertyPolicy.Default.TaxRate, LongStayPolicy.None)
            : new QuoteInputs(
                rules,
                row.TaxRatePercent / 100m,
                new LongStayPolicy(row.LongStayMinNights, row.LongStayPercent))
                {
                    Currency = row.DefaultCurrency.Trim(),
                    LodgingTaxRate = row.LodgingTaxMode == D.LodgingTaxMode.Added ? row.LodgingTaxPercent / 100m : 0m,
                    LodgingTaxCoveredBy = [.. covered.Select(BookingMapping.ToModel)],
                    MealsPerGuestNight = row.MealsPerGuestNight
                };
    }

    /// <summary>
    /// Comprueba que la cotización del borrador sigue siendo la vigente, y
    /// devuelve las noches a guardar.
    /// </summary>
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

        if (draft.LongStayPercent != inputs.LongStay.PercentFor(draft.Nights))
            changes |= QuoteChange.LongStay;

        var meals = Math.Min(BookingQuoteEngine.MealsFor(inputs.MealsPerGuestNight, draft.GuestCount, draft.Nights), draft.RoomSubtotal - draft.DiscountAmount);

        if (draft.TaxRate != inputs.TaxRate || draft.LodgingTaxRate != inputs.LodgingTaxRateFor(draft.Source) || draft.MealsAmount != meals)
            changes |= QuoteChange.TaxRate;

        if (changes != QuoteChange.None)
            throw new QuoteOutdatedException(changes, QuoteOutdatedException.Describe(changes, unit.Name));

        return draft.NightRates.Count == 0 ? current : draft.NightRates;
    }

    /// <summary>Si la propiedad ofrece concierge por WhatsApp.</summary>
    public async Task<bool> GetWhatsAppEnabledAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return (await PolicyAsync(db, ct)).WhatsAppEnabled;
    }

    public async Task<IReadOnlyList<Coupon>> GetCouponsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var today = Today;

        return await db.PromoCodes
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
    private async Task GuardAvailabilityAsync(AppDbContext db,
        E.Unit unit,
        DateOnly checkIn,
        DateOnly checkOut,
        CancellationToken ct)
    {
        var occupied = await db.Bookings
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

        var blocked = await db.ManualBlocks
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
    private async Task<E.Guest> ResolveGuestAsync(AppDbContext db,
        Guid propertyId,
        Booking draft,
        CancellationToken ct)
    {
        var email = draft.GuestEmail;

        var existing = await db.Guests.FirstOrDefaultAsync(g => g.Email == email, ct);

        if (existing is not null)
        {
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

            NationalityCode = null,

            Notes = draft.GuestNotes,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.Guests.Add(guest);

        return guest;
    }

    /// <summary>El cupón del borrador, rastreado para poder subirle el contador.</summary>
    private async Task<E.PromoCode?> ResolvePromoAsync(AppDbContext db, string? code, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        var today = Today;

        var promo = await db.PromoCodes.FirstOrDefaultAsync(
            p => p.Code == code
              && p.IsActive
              && !p.IsDeleted
              && p.ValidFrom <= today
              && today <= p.ValidTo
              && (p.MaxUses == null || p.CurrentUses < p.MaxUses),
            ct);

        if (promo is null)
        {
            throw new InvalidOperationException(
                $"El cupón '{code}' no existe, no está activo o ya no está vigente. Quítalo para continuar.");
        }

        return promo;
    }

    private async Task<Dictionary<string, Guid>> AddonIdsAsync(AppDbContext db, Booking draft, CancellationToken ct)
    {
        if (draft.Addons.Count == 0)
        {
            return [];
        }

        var names = draft.Addons.Select(a => a.Name).Distinct().ToArray();

        return await db.Addons
            .AsNoTracking()
            .Where(a => names.Contains(a.Name))
            .ToDictionaryAsync(a => a.Name, a => a.Id, ct);
    }

    /// <summary>
    /// El siguiente código de reserva, con la nomenclatura que la propiedad tiene en este momento.
    /// </summary>
    private async Task<string> NextCodeAsync(AppDbContext db, CancellationToken ct)
    {
        var format = await CodeFormatAsync(db, ct);

        return format.Code(Today.Year, await NextNumberAsync(db, format, ct));
    }

    private async Task<BookingCodeFormat> CodeFormatAsync(AppDbContext db, CancellationToken ct) =>
        await db.Properties.AsNoTracking()
            .Where(p => p.Id == _tenant.PropertyId)
            .Select(p => new BookingCodeFormat(p.BookingCodeLetters, p.BookingCodeWithYear))
            .FirstOrDefaultAsync(ct) ?? BookingCodeFormat.Default;

    private async Task<int> NextNumberAsync(AppDbContext db, BookingCodeFormat format, CancellationToken ct)
    {
        var prefix = format.Prefix(Today.Year);

        var codes = await db.Bookings
            .AsNoTracking()
            .Where(b => b.BookingCode.StartsWith(prefix))
            .Select(b => b.BookingCode)
            .ToListAsync(ct);

        return format.NextNumber(Today.Year, codes);
    }

    /// <summary>La nomenclatura de reservas de la propiedad.</summary>
    public async Task<BookingCodeFormat> GetCodeFormatAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await CodeFormatAsync(db, ct);
    }

    /// <summary>Qué códigos saldrían con una nomenclatura todavía sin guardar.</summary>
    public async Task<BookingCodePreview> PreviewCodesAsync(BookingCodeFormat format, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var next = await NextNumberAsync(db, format, ct);
        var recent = await db.Bookings.AsNoTracking()
            .OrderByDescending(b => b.CreatedAtUtc).ThenByDescending(b => b.BookingCode)
            .Select(b => b.BookingCode)
            .Take(2)
            .ToListAsync(ct);

        return new(format.Code(Today.Year, next), format.Code(Today.Year, next + 1), recent);
    }
}
