using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Luggage.Storage.Models;
using Microsoft.EntityFrameworkCore;
using D = AuraStay.Web.Common.Domain;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Luggage.Storage.Services;

/// <summary>
/// El guardaequipaje contra SQL Server.
/// </summary>
/// <remarks>
/// <para>
/// <b>El aislamiento no está aquí.</b> Las cuatro tablas de <c>ops</c> llevan
/// filtro global en <see cref="AppDbContext"/> —las piezas navegando a su
/// folio, que es la tercera excepción a la regla de no navegar—, así que
/// ninguna lectura de este archivo nombra <c>PropertyId</c>. Al escribir sí
/// hace falta, y sale de <see cref="ITenantContext"/>.
/// </para>
/// <para>
/// <b>El estado del tag y el del folio siguen derivándose</b>, igual que en el
/// mock: el pool sale de las piezas de los folios sin entregar, y el estado
/// del folio de cuántas piezas lleva verificadas. No hay columna que pueda
/// contradecirlos. Lo que cambia respecto al mock es solo de dónde salen las
/// filas.
/// </para>
/// <para>
/// <b>La base guarda UTC y la pantalla habla en hora local.</b> Las columnas
/// se llaman <c>…Utc</c> y los modelos de vista no, así que la conversión
/// ocurre en los dos sentidos dentro de este archivo y en ningún otro sitio.
/// Dejarla a medias es lo que hace que un folio recién creado aparezca con
/// seis horas de antigüedad.
/// </para>
/// </remarks>
public sealed class LuggageService
{
    /// <summary>Cuántos tags físicos se grabaron para el mostrador.</summary>
    /// <remarks>
    /// Se cuenta de <c>ops.LuggageTags</c> en cada consulta; esto es solo el
    /// recurso para cuando la tabla está vacía, que es el caso de una base sin
    /// sembrar.
    /// </remarks>
    public const int DefaultTagPoolSize = 40;

    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ILogger<LuggageService> _log;

    /// <summary>
    /// Las bodegas, leídas una vez por circuito.
    /// </summary>
    /// <remarks>
    /// En caché porque <see cref="RackName"/> se llama <b>desde el marcado</b>
    /// —cinco veces, una por cada sitio que enseña la bodega de un folio— y
    /// ahí no se puede esperar a una consulta. Son tres filas que no cambian
    /// durante un turno.
    /// </remarks>
    private IReadOnlyList<RackOption>? _racks;

    /// <summary>
    /// Los tags tomados y por qué folio, de la última lectura.
    /// </summary>
    /// <remarks>
    /// Misma razón que las bodegas: <see cref="NextFreeTag"/> decide si el
    /// botón de «Nuevo resguardo» está habilitado, y eso se evalúa al pintar.
    /// Se refresca en cada lectura y después de cada escritura, y la pantalla
    /// recarga las cuatro cosas juntas tras cualquier cambio, así que cuando
    /// el marcado lo consulta ya está al día.
    /// </remarks>
    private IReadOnlyDictionary<string, string> _takenTags =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    private int _tagPoolSize = DefaultTagPoolSize;

    public LuggageService(AppDbContext db, ITenantContext tenant, ILogger<LuggageService> log)
    {
        _db = db;
        _tenant = tenant;
        _log = log;
    }

    /// <summary>La hora de la que habla toda la pantalla.</summary>
    public DateTime Now => DateTime.Now;

    /// <summary>El lector NFC del mostrador está escuchando.</summary>
    /// <remarks>
    /// <b>No se persiste, y es deliberado.</b> Es el estado de un aparato
    /// conectado a este mostrador, no un dato del hotel: guardarlo en la base
    /// haría que pausar el lector en recepción lo pausara también en el bar.
    /// Vive en el servicio, que es <c>Scoped</c>, así que sobrevive a la
    /// navegación dentro del circuito y no más.
    /// </remarks>
    public bool NfcListening { get; private set; } = true;

    /// <summary>La impresora térmica responde y tiene papel.</summary>
    public bool PrinterReady { get; private set; } = true;

    /// <summary>Lo último que leyó el lector, para la consola de la barra.</summary>
    public string? LastRead { get; private set; }

    // ──────────────────────────────── hardware ───────────────────────────────

    /// <summary>Alterna el lector entre escuchando y pausado.</summary>
    public void ToggleNfc() => NfcListening = !NfcListening;

    /// <summary>Anota lo último leído, para que la consola lo enseñe.</summary>
    public void NoteRead(string tag) => LastRead = tag;

    // ──────────────────────────────── bodegas ────────────────────────────────

    public async Task<IReadOnlyList<RackOption>> RacksAsync(CancellationToken ct = default)
    {
        if (_racks is not null)
            return _racks;

        var rows = await _db.StorageRacks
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

    // ──────────────────────────────── lectura ────────────────────────────────

    /// <summary>
    /// Los folios que pasan el filtro.
    /// </summary>
    /// <remarks>
    /// <b>El alcance y el tipo se filtran en memoria y la búsqueda en SQL.</b>
    /// No es inconsistencia: «en resguardo», «verificando» y «frágil» son
    /// propiedades <i>derivadas</i> de <see cref="StorageTicket"/> —salen de
    /// contar piezas verificadas—, y traducirlas a SQL significaría escribir
    /// las mismas reglas dos veces. El día que discreparan, la tabla y el
    /// contador de la cabecera dirían cosas distintas de la misma fila. La
    /// búsqueda sí baja a SQL porque mira texto de columnas, incluido el tag
    /// de cualquier pieza, y eso sí se indexa.
    ///
    /// Un mostrador tiene decenas de folios abiertos, no millones; el
    /// histórico entregado es lo que crece, y para eso está el índice filtrado
    /// por <c>DeliveredAtUtc IS NULL</c>.
    /// </remarks>
    public async Task<IReadOnlyList<StorageTicket>> QueryAsync(
        LuggageFilter filter,
        CancellationToken ct = default)
    {
        await RacksAsync(ct);

        var query = _db.LuggageTickets.AsNoTracking();

        // Entregados solo cuando se piden: es el único alcance que mira el
        // histórico, y sin esto la consulta lo arrastraría siempre.
        if (filter.Scope is TicketScope.InStorage or TicketScope.Verifying)
            query = query.Where(t => t.DeliveredAtUtc == null);

        if (filter.RackId is { } rack)
            query = query.Where(t => t.StorageRackId == rack);

        // El tag entra en la búsqueda a propósito: en el mostrador lo que se
        // tiene en la mano es la maleta, no el nombre de quien la dejó.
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

        // Lo más reciente arriba, salvo los olvidados, que suben: un folio de
        // hace dos días es justo el que nadie va a buscar por su cuenta.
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
    /// <remarks>
    /// <para>
    /// <b>En dos pasos, y hace falta que lo sean.</b> La proyección a
    /// <see cref="Row"/> es lo que SQL sabe hacer; la conversión a hora local
    /// no, porque <c>ToLocalTime</c> no tiene traducción. Construir el
    /// <see cref="StorageTicket"/> directamente en la consulta dejaría las
    /// horas en UTC y la pantalla enseñaría cada folio con seis horas de
    /// antigüedad de más.
    /// </para>
    /// <para>
    /// <c>BookingCode</c> y <c>UnitName</c> salen de la reserva por
    /// navegación, no de columnas propias del folio: son de la estancia, y
    /// copiarlas daría un folio que sigue nombrando una unidad de la que al
    /// huésped ya movieron.
    /// </para>
    /// </remarks>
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
    /// <remarks>
    /// Es la base de los indicadores, del aforo y del pool, y los tres hablan
    /// de <b>todo el mostrador</b>: con el filtro en «Rack A», sacarlos de la
    /// consulta de la tabla haría que los tags del Bell Desk parecieran libres
    /// y que el aforo de las otras dos bodegas saliera a cero.
    /// </remarks>
    private Task<List<StorageTicket>> OpenAsync(CancellationToken ct) =>
        LoadAsync(
            _db.LuggageTickets.AsNoTracking().Where(t => t.DeliveredAtUtc == null),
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
    /// <remarks>
    /// Aparte de <see cref="QueryAsync"/> porque esa consulta lleva los
    /// filtros de la pantalla, y el pool habla de todo el mostrador: con el
    /// filtro en «Rack A», los tags del Bell Desk seguirían pareciendo libres.
    /// </remarks>
    private async Task RefreshPoolAsync(CancellationToken ct)
    {
        _takenTags = Taken(await OpenAsync(ct));
        _tagPoolSize = await PoolSizeAsync(ct);
    }

    /// <summary>
    /// Cuántos tags hay grabados y en servicio.
    /// </summary>
    /// <remarks>
    /// Si la tabla está vacía —base sin sembrar— devuelve los cuarenta de
    /// siempre en vez de cero: un pool de cero deja el botón de «Nuevo
    /// resguardo» apagado para siempre y la pantalla parece rota en vez de
    /// vacía.
    /// </remarks>
    private async Task<int> PoolSizeAsync(CancellationToken ct)
    {
        var count = await _db.LuggageTags.CountAsync(InPool, ct);

        return count > 0 ? count : DefaultTagPoolSize;
    }

    public async Task<LuggageKpis> KpisAsync(CancellationToken ct = default)
    {
        var now = Now;

        var active = await OpenAsync(ct);

        var since = now.Date.ToUniversalTime();
        var until = since.AddDays(1);

        // Las entregas de hoy se cuentan en SQL y no trayendo el histórico:
        // es la única cifra de la cabecera que mira folios ya cerrados.
        var deliveredToday = await _db.LuggageTickets
            .AsNoTracking()
            .CountAsync(
                t => t.DeliveredAtUtc != null
                    && t.DeliveredAtUtc >= since
                    && t.DeliveredAtUtc < until
                    && t.PartialReason == null,
                ct);

        _takenTags = Taken(active);
        _tagPoolSize = await PoolSizeAsync(ct);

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
        var racks = await RacksAsync(ct);
        var active = await OpenAsync(ct);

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
    /// <remarks>
    /// Los códigos salen de <c>ops.LuggageTags</c>, que es el inventario de
    /// etiquetas grabadas. Si la tabla está vacía —base sin sembrar— se
    /// generan los cuarenta de siempre, para que la pantalla no aparezca sin
    /// pool y parezca rota.
    /// </remarks>
    public async Task<IReadOnlyList<TagSlot>> TagPoolAsync(CancellationToken ct = default)
    {
        await RefreshPoolAsync(ct);

        var codes = await _db.LuggageTags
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
    /// <remarks>
    /// Desde que Dispositivos gestiona <c>ops.LuggageTags</c> la tabla también
    /// tiene pulseras y tags dañados o extraviados. Una pulsera no se cuelga de
    /// una maleta, y un tag roto no se puede entregar.
    /// </remarks>
    private static readonly System.Linq.Expressions.Expression<Func<E.LuggageTag, bool>> InPool =
        t => t.Kind == D.TagKind.Luggage && t.Condition == D.TagCondition.Ok;

    /// <summary>
    /// El siguiente tag sin dueño, contando los que el modal ya apartó.
    /// </summary>
    /// <param name="alsoTaken">
    /// Tags que el modal abierto ya puso en su lista pero que todavía no se
    /// han guardado. Sin esto, dos taps seguidos devolverían el mismo tag.
    /// </param>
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
        await RacksAsync(ct);

        var rows = await LoadAsync(
            _db.LuggageTickets
                .AsNoTracking()
                .Where(t => t.DeliveredAtUtc == null && t.Pieces.Any(p => p.Tag == tag)),
            ct);

        return rows.FirstOrDefault();
    }

    public async Task<StorageTicket?> TicketAsync(Guid id, CancellationToken ct = default)
    {
        await RacksAsync(ct);

        var rows = await LoadAsync(_db.LuggageTickets.AsNoTracking().Where(t => t.Id == id), ct);

        return rows.FirstOrDefault();
    }

    // ──────────────────────────────── escritura ──────────────────────────────

    /// <summary>
    /// Da de alta un resguardo.
    /// </summary>
    /// <returns>El error que impide guardarlo, o nada si entró.</returns>
    /// <remarks>
    /// Valida aquí y no solo en el modal porque el pool es compartido: entre
    /// que el modal se abrió y se guarda, otro mostrador pudo haberse llevado
    /// el tag. Y se vuelve a mirar al capturar el fallo de la base, porque el
    /// índice único de <c>(LuggageTicketId, Tag)</c> es el que decide de
    /// verdad.
    /// </remarks>
    public async Task<string?> CreateAsync(StorageTicket draft, CancellationToken ct = default)
    {
        if (draft.PieceCount == 0)
            return "Hay que escanear al menos una pieza.";

        if (string.IsNullOrWhiteSpace(draft.GuestName))
            return "Falta el nombre del huésped.";

        var duplicated = draft.Pieces
            .GroupBy(p => p.Tag, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(g => g.Count() > 1);

        if (duplicated is not null)
            return $"El tag {duplicated.Key} está repetido en este folio.";

        await RefreshPoolAsync(ct);

        var clash = draft.Pieces.FirstOrDefault(p => _takenTags.ContainsKey(p.Tag));

        if (clash is not null)
            return $"El tag {clash.Tag} ya está en uso por el folio {_takenTags[clash.Tag]}.";

        var row = new E.LuggageTicket
        {
            Id = draft.Id,
            PropertyId = _tenant.PropertyId ?? Guid.Empty,
            Code = await NextCodeAsync(ct),
            GuestName = draft.GuestName.Trim(),
            GuestPhone = Clean(draft.Phone),
            WristbandId = Clean(draft.WristbandId),
            StorageRackId = draft.RackId,
            Moment = draft.Moment,
            ReceivedAtUtc = draft.ReceivedAt.ToUniversalTime(),

            // Un folio nace en bodega. No se toma del borrador aunque el
            // registro lo lleve: dejar que la pantalla escribiera la entrega
            // al dar de alta permitiría inventar un folio ya cerrado.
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

        // La reserva se resuelve por su código, que es lo que el modal
        // ofrece. Si ya no existe, el folio entra sin vínculo en vez de
        // fallar: las maletas están en la bodega igual.
        if (Clean(draft.BookingCode) is { } code)
        {
            row.BookingId = await _db.Bookings
                .Where(b => b.BookingCode == code)
                .Select(b => (Guid?)b.Id)
                .FirstOrDefaultAsync(ct);
        }

        _db.LuggageTickets.Add(row);

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            _log.LogWarning(ex, "No se pudo guardar el resguardo {Code}.", row.Code);

            return "No se pudo guardar el resguardo. Comprueba que ningún tag se haya ocupado mientras tanto.";
        }

        await RefreshPoolAsync(ct);

        return null;
    }

    /// <summary>
    /// Marca una pieza como verificada al leer su tag.
    /// </summary>
    /// <returns>La pieza que se acaba de verificar, o nada si el tag no es de este folio.</returns>
    public async Task<StoragePiece?> VerifyPieceAsync(
        Guid ticketId,
        string tag,
        CancellationToken ct = default)
    {
        var piece = await _db.LuggagePieces
            .FirstOrDefaultAsync(
                p => p.LuggageTicketId == ticketId && p.Tag == tag && p.VerifiedAtUtc == null,
                ct);

        if (piece is null)
            return null;

        piece.VerifiedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        return new StoragePiece(piece.Id, piece.Tag, piece.Kind, piece.IsFragile, piece.Description)
        {
            VerifiedAt = piece.VerifiedAtUtc?.ToLocalTime()
        };
    }

    /// <summary>Deshace una verificación, para cuando se lee la pieza equivocada.</summary>
    public async Task UnverifyPieceAsync(Guid ticketId, Guid pieceId, CancellationToken ct = default)
    {
        var piece = await _db.LuggagePieces
            .FirstOrDefaultAsync(p => p.LuggageTicketId == ticketId && p.Id == pieceId, ct);

        if (piece is null)
            return;

        piece.VerifiedAtUtc = null;

        await _db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Cierra el folio y devuelve sus tags al pool.
    /// </summary>
    /// <param name="reason">
    /// Obligatorio solo si falta alguna pieza: es la excepción autorizada, y
    /// sin motivo escrito no hay a quién preguntarle mañana.
    /// </param>
    public async Task<string?> DeliverAsync(
        Guid ticketId,
        string? reason = null,
        CancellationToken ct = default)
    {
        var row = await _db.LuggageTickets
            .Include(t => t.Pieces)
            .FirstOrDefaultAsync(t => t.Id == ticketId, ct);

        if (row is null)
            return "Ese folio ya no existe.";

        if (row.DeliveredAtUtc is not null)
            return "Ese folio ya se entregó.";

        var missing = row.Pieces.Count(p => p.VerifiedAtUtc is null);

        if (missing > 0 && string.IsNullOrWhiteSpace(reason))
            return $"Faltan {missing} piezas por verificar. Autoriza la entrega parcial y escribe el motivo.";

        row.DeliveredAtUtc = DateTime.UtcNow;
        row.PartialReason = missing == 0 ? null : reason!.Trim();

        await _db.SaveChangesAsync(ct);
        await RefreshPoolAsync(ct);

        return null;
    }

    /// <summary>
    /// El siguiente folio libre, mirando los que ya hay.
    /// </summary>
    /// <remarks>
    /// Sobre <b>todos</b> los folios y no solo los abiertos: reutilizar el
    /// código de uno ya entregado rompería el único de <c>(PropertyId, Code)</c>
    /// y, peor, haría que el comprobante impreso de hace un mes apuntara a un
    /// folio distinto.
    /// </remarks>
    private async Task<string> NextCodeAsync(CancellationToken ct)
    {
        var codes = await _db.LuggageTickets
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
