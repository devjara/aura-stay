using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Wristbands.Services;
using AuraStay.Web.Features.Luggage.Storage.Models;
using Microsoft.EntityFrameworkCore;
using D = AuraStay.Web.Common.Domain;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Luggage.Storage.Services;

/// <summary>
/// El guardaequipaje contra SQL Server.
/// </summary>
public sealed class LuggageService
{
    /// <summary>Cuántos tags físicos se grabaron para el mostrador.</summary>
    public const int DefaultTagPoolSize = 40;

    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ITenantContext _tenant;
    private readonly SessionUser _user;
    private readonly IEditGuard _guard;
    private readonly ILogger<LuggageService> _log;

    /// <summary>
    /// Las bodegas, leídas una vez por circuito.
    /// </summary>
    private IReadOnlyList<RackOption>? _racks;

    /// <summary>
    /// Los tags tomados y por qué folio, de la última lectura.
    /// </summary>
    private IReadOnlyDictionary<string, string> _takenTags =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    private int _tagPoolSize = DefaultTagPoolSize;

    public LuggageService(IDbContextFactory<AppDbContext> dbFactory, ITenantContext tenant, SessionUser user, IEditGuard guard, ILogger<LuggageService> log)
    {
        _dbFactory = dbFactory;
        _tenant = tenant;
        _user = user;
        _guard = guard;
        _log = log;
    }

    /// <summary>La hora de la que habla toda la pantalla.</summary>
    public DateTime Now => DateTime.Now;

    /// <summary>El lector NFC del mostrador está escuchando.</summary>
    public bool NfcListening { get; private set; } = true;

    /// <summary>Lo último que leyó el lector, para la consola de la barra.</summary>
    public string? LastRead { get; private set; }

    /// <summary>Alterna el lector entre escuchando y pausado.</summary>
    public void ToggleNfc() => NfcListening = !NfcListening;

    /// <summary>Anota lo último leído, para que la consola lo enseñe.</summary>
    public void NoteRead(string tag) => LastRead = tag;

    public async Task<IReadOnlyList<RackOption>> RacksAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        if (_racks is not null)
            return _racks;

        var rows = await db.StorageRacks
            .Where(r => r.IsActive)
            .OrderBy(r => r.Area)
            .ThenBy(r => r.Name)
            .Select(r => new RackOption(r.Id, r.Name, r.Area, r.Capacity))
            .ToListAsync(ct);

        return _racks = rows;
    }

    public RackOption? Rack(Guid id) => _racks?.FirstOrDefault(r => r.Id == id);

    /// <summary>El nombre completo de una bodega, o un guion si ya no existe.</summary>
    public string RackName(Guid id) => Rack(id)?.FullName ?? "—";

    /// <summary>
    /// Los folios que pasan el filtro.
    /// </summary>
    public async Task<IReadOnlyList<StorageTicket>> QueryAsync(
        LuggageFilter filter,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await RacksAsync(ct);

        var query = db.LuggageTickets.AsNoTracking();

        if (filter.Scope is TicketScope.InStorage or TicketScope.Verifying)
            query = query.Where(t => t.DeliveredAtUtc == null);

        if (filter.RackId is { } rack)
            query = query.Where(t => t.StorageRackId == rack);

        if (filter.Search is { Length: > 0 } term)
            query = query.Where(t =>
                t.Code.Contains(term)
                || t.GuestName.Contains(term)
                || (t.GuestPhone != null && t.GuestPhone.Contains(term))
                || (t.WristbandId != null && t.WristbandId.Contains(term))
                || t.Pieces.Any(p => p.Tag.Contains(term))
                || (t.Booking != null
                    && (t.Booking.BookingCode.Contains(term)
                        || t.Booking.Unit!.Name.Contains(term))));

        var rows = await LoadAsync(query, ct);

        _takenTags = Taken(rows);

        var now = Now;

        var matching = rows.Where(t => filter.Matches(t.Status));

        matching = filter.Kind switch
        {
            TicketKindFilter.Fragile => matching.Where(t => t.HasFragile),
            TicketKindFilter.PreCheckIn => matching.Where(t => t.Moment == D.StorageMoment.PreCheckIn),
            TicketKindFilter.PostCheckOut => matching.Where(t => t.Moment == D.StorageMoment.PostCheckOut),
            _ => matching
        };

        return
        [
            .. matching
                .OrderByDescending(t => t.IsOverdue(now))
                .ThenByDescending(t => t.ReceivedAt)
        ];
    }

    /// <summary>
    /// Trae las filas y las traduce a modelos de vista.
    /// </summary>
    private static async Task<List<StorageTicket>> LoadAsync(
        IQueryable<E.LuggageTicket> query,
        CancellationToken ct)
    {
        var rows = await query
            .Select(t => new Row(
                t.Id,
                t.Code,
                t.GuestName,
                t.StorageRackId,
                t.Moment,
                t.ReceivedAtUtc,
                t.DeliveredAtUtc,
                t.GuestPhone,
                t.WristbandId,
                t.PartialReason,
                t.Booking == null ? null : t.Booking.BookingCode,
                t.Booking == null || t.Booking.Unit == null ? null : t.Booking.Unit.Name,
                t.Pieces
                    .OrderBy(p => p.Tag)
                    .Select(p => new PieceRow(
                        p.Id, p.Tag, p.Kind, p.IsFragile, p.Description, p.VerifiedAtUtc))
                    .ToList()))
            .ToListAsync(ct);

        return [.. rows.Select(Map)];
    }

    private static StorageTicket Map(Row r) =>
        new(r.Id,
            r.Code,
            r.GuestName,
            r.RackId,
            r.Moment,
            r.ReceivedAtUtc.ToLocalTime(),
            [
                .. r.Pieces.Select(p =>
                    new StoragePiece(p.Id, p.Tag, p.Kind, p.IsFragile, p.Description)
                    {
                        VerifiedAt = p.VerifiedAtUtc?.ToLocalTime()
                    })
            ])
        {
            Phone = r.Phone,
            WristbandId = r.WristbandId,
            PartialReason = r.PartialReason,
            DeliveredAt = r.DeliveredAtUtc?.ToLocalTime(),
            BookingCode = r.BookingCode,
            UnitName = r.UnitName
        };

    /// <summary>La fila tal como la devuelve SQL, todavía en UTC.</summary>
    private sealed record Row(
        Guid Id,
        string Code,
        string GuestName,
        Guid RackId,
        D.StorageMoment Moment,
        DateTime ReceivedAtUtc,
        DateTime? DeliveredAtUtc,
        string? Phone,
        string? WristbandId,
        string? PartialReason,
        string? BookingCode,
        string? UnitName,
        List<PieceRow> Pieces);

    private sealed record PieceRow(
        Guid Id,
        string Tag,
        D.LuggagePieceKind Kind,
        bool IsFragile,
        string? Description,
        DateTime? VerifiedAtUtc);

    /// <summary>
    /// Todos los folios que siguen en bodega, sin los filtros de la pantalla.
    /// </summary>
    private Task<List<StorageTicket>> OpenAsync(AppDbContext db, CancellationToken ct) =>
        LoadAsync(
            db.LuggageTickets.AsNoTracking().Where(t => t.DeliveredAtUtc == null),
            ct);

    /// <summary>Los tags tomados por los folios que siguen abiertos.</summary>
    private static Dictionary<string, string> Taken(IEnumerable<StorageTicket> tickets) =>
        tickets
            .Where(t => !t.IsDelivered)
            .SelectMany(t => t.Pieces.Select(p => (p.Tag, t.Code)))
            .GroupBy(x => x.Tag, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Code, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Refresca el pool a partir de todos los folios abiertos.
    /// </summary>
    private async Task RefreshPoolAsync(AppDbContext db, CancellationToken ct)
    {
        _takenTags = Taken(await OpenAsync(db, ct));
        _tagPoolSize = await PoolSizeAsync(db, ct);
    }

    /// <summary>
    /// Cuántos tags hay grabados y en servicio.
    /// </summary>
    private async Task<int> PoolSizeAsync(AppDbContext db, CancellationToken ct)
    {
        var count = await db.LuggageTags.CountAsync(InPool, ct);

        return count > 0 ? count : DefaultTagPoolSize;
    }

    public async Task<LuggageKpis> KpisAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var now = Now;

        var active = await OpenAsync(db, ct);

        var since = now.Date.ToUniversalTime();
        var until = since.AddDays(1);

        var deliveredToday = await db.LuggageTickets
            .AsNoTracking()
            .CountAsync(
                t => t.DeliveredAtUtc != null
                    && t.DeliveredAtUtc >= since
                    && t.DeliveredAtUtc < until
                    && t.PartialReason == null,
                ct);

        _takenTags = Taken(active);
        _tagPoolSize = await PoolSizeAsync(db, ct);

        return new LuggageKpis(
            PiecesInStorage: active.Sum(t => t.PieceCount - t.VerifiedCount),
            ActiveTickets: active.Count,
            TagsInUse: _takenTags.Count,
            TagsTotal: _tagPoolSize,
            DeliveredToday: deliveredToday,
            FragilePieces: active.Sum(t => t.Pieces.Count(p => p.IsFragile && !p.IsVerified)),
            OverdueTickets: active.Count(t => t.IsOverdue(now)));
    }

    public async Task<IReadOnlyList<RackOccupancy>> OccupancyAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var racks = await RacksAsync(ct);
        var active = await OpenAsync(db, ct);

        return
        [
            .. racks.Select(rack =>
            {
                var here = active.Where(t => t.RackId == rack.Id).ToList();

                return new RackOccupancy(
                    rack,
                    here.Count,
                    here.Sum(t => t.PieceCount - t.VerifiedCount));
            })
        ];
    }

    /// <summary>El pool completo, libres y tomados, en orden de grabado.</summary>
    public async Task<IReadOnlyList<TagSlot>> TagPoolAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await RefreshPoolAsync(db, ct);

        var codes = await db.LuggageTags
            .AsNoTracking()
            .Where(InPool)
            .OrderBy(t => t.Code)
            .Select(t => t.Code)
            .ToListAsync(ct);

        if (codes.Count == 0)
            codes = [.. Enumerable.Range(1, DefaultTagPoolSize).Select(TagCode)];

        return
        [
            .. codes.Select(code => new TagSlot(code)
            {
                TicketCode = _takenTags.GetValueOrDefault(code)
            })
        ];
    }

    /// <summary>«TAG-07».</summary>
    public static string TagCode(int number) => $"TAG-{number:00}";

    /// <summary>
    /// Qué tags puede usar el mostrador: etiquetas de equipaje en buen estado.
    /// </summary>
    private static readonly System.Linq.Expressions.Expression<Func<E.LuggageTag, bool>> InPool =
        t => t.Kind == D.TagKind.Luggage && t.Condition == D.TagCondition.Ok;

    /// <summary>
    /// El siguiente tag sin dueño, contando los que el modal ya apartó.
    /// </summary>
    public string? NextFreeTag(IEnumerable<string>? alsoTaken = null)
    {
        var taken = new HashSet<string>(_takenTags.Keys, StringComparer.OrdinalIgnoreCase);

        if (alsoTaken is not null)
            taken.UnionWith(alsoTaken);

        for (var n = 1; n <= _tagPoolSize; n++)
        {
            var code = TagCode(n);

            if (!taken.Contains(code))
                return code;
        }

        return null;
    }

    /// <summary>El folio que tiene tomado ese tag, si alguno lo tiene.</summary>
    public async Task<StorageTicket?> TicketByTagAsync(string tag, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await RacksAsync(ct);

        var rows = await LoadAsync(
            db.LuggageTickets
                .AsNoTracking()
                .Where(t => t.DeliveredAtUtc == null && t.Pieces.Any(p => p.Tag == tag)),
            ct);

        return rows.FirstOrDefault();
    }

    public async Task<StorageTicket?> TicketAsync(Guid id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await RacksAsync(ct);

        var rows = await LoadAsync(db.LuggageTickets.AsNoTracking().Where(t => t.Id == id), ct);

        return rows.FirstOrDefault();
    }

    /// <summary>
    /// Da de alta un resguardo.
    /// </summary>
    public async Task<string?> CreateAsync(StorageTicket draft, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Luggage);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        if (draft.PieceCount == 0)
            return "Hay que escanear al menos una pieza.";

        if (string.IsNullOrWhiteSpace(draft.GuestName))
            return "Falta el nombre del huésped.";

        var duplicated = draft.Pieces
            .GroupBy(p => p.Tag, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(g => g.Count() > 1);

        if (duplicated is not null)
            return $"El tag {duplicated.Key} está repetido en este folio.";

        await RefreshPoolAsync(db, ct);

        var clash = draft.Pieces.FirstOrDefault(p => _takenTags.ContainsKey(p.Tag));

        if (clash is not null)
            return $"El tag {clash.Tag} ya está en uso por el folio {_takenTags[clash.Tag]}.";

        var bookingCode = Clean(draft.BookingCode);

        if (Clean(draft.WristbandId) is { } band && await StayWearingAsync(db, band, ct) is { } worn)
        {
            if (bookingCode is not null && !string.Equals(bookingCode, worn.Booking, StringComparison.OrdinalIgnoreCase))
                return $"La pulsera {worn.Code} la lleva la reserva {worn.Booking}, no la {bookingCode}. Vincula el folio a esa reserva o usa otra pulsera.";

            bookingCode = worn.Booking;
        }

        var row = new E.LuggageTicket
        {
            Id = draft.Id,
            PropertyId = _tenant.PropertyId ?? Guid.Empty,
            Code = await NextCodeAsync(db, ct),
            GuestName = draft.GuestName.Trim(),
            GuestPhone = Clean(draft.Phone),
            WristbandId = Clean(draft.WristbandId),
            StorageRackId = draft.RackId,
            Moment = draft.Moment,
            ReceivedAtUtc = draft.ReceivedAt.ToUniversalTime(),
            ReceivedByUserId = _user.Id,

            DeliveredAtUtc = null,
            PartialReason = null,

            Pieces =
            [
                .. draft.Pieces.Select(p => new E.LuggagePiece
                {
                    Id = p.Id,
                    Tag = p.Tag,
                    Kind = p.Kind,
                    IsFragile = p.IsFragile,
                    Description = Clean(p.Description),
                    VerifiedAtUtc = null
                })
            ]
        };

        if (bookingCode is { } code)
        {
            row.BookingId = await db.Bookings
                .Where(b => b.BookingCode == code)
                .Select(b => (Guid?)b.Id)
                .FirstOrDefaultAsync(ct);

            if (row.BookingId is null)
                return $"No se encontró la reserva {code}. Vuelve a elegirla de la lista.";
        }

        db.LuggageTickets.Add(row);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            _log.LogWarning(ex, "No se pudo guardar el resguardo {Code}.", row.Code);

            return "No se pudo guardar el resguardo. Comprueba que ningún tag se haya ocupado mientras tanto.";
        }

        await RefreshPoolAsync(db, ct);

        return null;
    }

    /// <summary>
    /// Marca una pieza como verificada al leer su tag.
    /// </summary>
    public async Task<StoragePiece?> VerifyPieceAsync(
        Guid ticketId,
        string tag,
        CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Luggage);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var piece = await db.LuggagePieces
            .FirstOrDefaultAsync(
                p => p.LuggageTicketId == ticketId && p.Tag == tag && p.VerifiedAtUtc == null,
                ct);

        if (piece is null)
            return null;

        piece.VerifiedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);

        return new StoragePiece(piece.Id, piece.Tag, piece.Kind, piece.IsFragile, piece.Description)
        {
            VerifiedAt = piece.VerifiedAtUtc?.ToLocalTime()
        };
    }

    /// <summary>Deshace una verificación, para cuando se lee la pieza equivocada.</summary>
    public async Task UnverifyPieceAsync(Guid ticketId, Guid pieceId, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Luggage);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var piece = await db.LuggagePieces
            .FirstOrDefaultAsync(p => p.LuggageTicketId == ticketId && p.Id == pieceId, ct);

        if (piece is null)
            return;

        piece.VerifiedAtUtc = null;

        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Cierra el folio y devuelve sus tags al pool.
    /// </summary>
    public async Task<string?> DeliverAsync(
        Guid ticketId,
        string? reason = null,
        CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Luggage);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var row = await db.LuggageTickets
            .Include(t => t.Pieces)
            .FirstOrDefaultAsync(t => t.Id == ticketId, ct);

        if (row is null)
            return "Ese folio ya no existe.";

        if (row.DeliveredAtUtc is not null)
            return "Ese folio ya se entregó.";

        var missing = row.Pieces.Count(p => p.VerifiedAtUtc is null);

        if (missing > 0 && string.IsNullOrWhiteSpace(reason))
            return $"{(missing == 1 ? "Falta 1 pieza" : $"Faltan {missing} piezas")} por verificar. Autoriza la entrega parcial y escribe el motivo.";

        row.DeliveredAtUtc = DateTime.UtcNow;
        row.DeliveredByUserId = _user.Id;
        row.PartialReason = missing == 0 ? null : reason!.Trim();

        await db.SaveChangesAsync(ct);
        await RefreshPoolAsync(db, ct);

        return null;
    }

    /// <summary>
    /// La pulsera del inventario que coincide con la lectura y la reserva que
    /// la lleva puesta, o nada si no está puesta en ninguna estancia.
    /// </summary>
    private async Task<(string Code, string Booking)?> StayWearingAsync(AppDbContext db, string read, CancellationToken ct)
    {
        var propertyId = _tenant.PropertyId ?? Guid.Empty;

        var bands = await db.LuggageTags
            .AsNoTracking()
            .Where(t => t.PropertyId == propertyId && t.Kind == D.TagKind.Wristband)
            .Select(t => new { t.Id, t.Code, t.Uid })
            .ToListAsync(ct);

        var band = bands.FirstOrDefault(t => WristbandRules.Matches(read, t.Code, t.Uid));

        if (band is null)
            return null;

        var booking = await db.WristbandAssignments
            .AsNoTracking()
            .Where(a => a.LuggageTagId == band.Id && a.ReturnedAtUtc == null)
            .Select(a => a.Booking!.BookingCode)
            .FirstOrDefaultAsync(ct);

        return booking is null ? null : (band.Code, booking);
    }

    /// <summary>Las reservas a las que se puede vincular equipaje hoy: quien llega, quien está y quien sale.</summary>
    public async Task<IReadOnlyList<StayChoice>> StaysAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var today = DateOnly.FromDateTime(Now);

        var rows = await db.Bookings
            .AsNoTracking()
            .Where(b => b.Status == D.BookingStatus.CheckedIn
                || (b.Status != D.BookingStatus.Cancelled && b.CheckIn <= today && b.CheckOut >= today))
            .OrderBy(b => b.Unit!.Name)
            .ThenBy(b => b.CheckIn)
            .Select(b => new
            {
                b.BookingCode,
                Unit = b.Unit == null ? "" : b.Unit.Name,
                First = b.Guest == null ? null : b.Guest.FirstName,
                Last = b.Guest == null ? null : b.Guest.LastName,
                Phone = b.Guest == null ? null : b.Guest.PhoneNational,
                Country = b.Guest == null ? null : b.Guest.PhoneCountryCode
            })
            .ToListAsync(ct);

        return
        [
            .. rows.Select(r => new StayChoice(
                r.BookingCode,
                $"{r.First} {r.Last}".Trim(),
                r.Unit,
                string.IsNullOrWhiteSpace(r.Phone) ? null : InputSanitizer.FormatPhoneInternational(r.Phone, PhoneCountries.Find(r.Country))))
        ];
    }

    /// <summary>
    /// El siguiente folio libre, mirando los que ya hay.
    /// </summary>
    private async Task<string> NextCodeAsync(AppDbContext db, CancellationToken ct)
    {
        var codes = await db.LuggageTickets
            .AsNoTracking()
            .Select(t => t.Code)
            .ToListAsync(ct);

        var highest = codes
            .Select(c => int.TryParse(c.AsSpan(3), out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        return $"EQ-{highest + 1:0000}";
    }

    /// <summary>Un texto opcional que llega vacío es <c>null</c>, no cadena vacía.</summary>
    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
