using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Luggage.Storage.Models;

namespace AuraStay.Web.Features.Luggage.Storage.Services;

/// <summary>
/// Almacén en memoria del guardaequipaje.
/// </summary>
/// <remarks>
/// <para>
/// <b>Aquí no hay tabla todavía, y es distinto de las otras maquetas.</b> Se
/// comprobó en <c>staydatabase.md</c> antes de escribir una línea, que es la
/// regla del proyecto: el modelo tiene los esquemas <c>auth</c>, <c>core</c>,
/// <c>cms</c>, <c>events</c> y <c>restaurant</c>, y <b>ninguno</b> guarda
/// equipaje. No existe <c>ops.LuggageTickets</c> ni nada parecido. Las mesas
/// de restaurante sí tenían su tabla vacía esperando; esto no, así que lo que
/// falta para conectarlo es una <b>migración</b> y no una semilla.
/// </para>
/// <para>
/// Lo que haría falta: una tabla de folios, otra de piezas con su tag y su
/// marca de verificación, otra del pool de tags físicos y otra de bodegas. Las
/// piezas aparte y no en una columna JSON, porque la verificación es pieza por
/// pieza y es lo que esta pantalla consulta y escribe todo el rato.
/// </para>
/// <para>
/// <b>El reloj se inyecta como una propiedad.</b> Las horas de ingreso se
/// siembran relativas a <see cref="Now"/> y no fijas, para que la demo no
/// amanezca con todos los folios de ayer y el indicador de olvidados en rojo.
/// </para>
/// </remarks>
public sealed class LuggageMockService
{
    /// <summary>Cuántos tags físicos se grabaron para el mostrador.</summary>
    public const int TagPoolSize = 40;

    private readonly List<RackOption> _racks;
    private readonly List<StorageTicket> _tickets;

    /// <summary>
    /// Los tags tomados, y por qué folio.
    /// </summary>
    /// <remarks>
    /// Se deriva de los folios en cada consulta en vez de guardarse: un tag
    /// marcado «en uso» cuyo folio ya se entregó es un tag perdido del
    /// inventario, y con cuarenta tags físicos eso se nota en una semana.
    /// </remarks>
    private IReadOnlyDictionary<string, string> TakenTags =>
        _tickets
            .Where(t => !t.IsDelivered)
            .SelectMany(t => t.Pieces.Select(p => (p.Tag, t.Code)))
            .GroupBy(x => x.Tag)
            .ToDictionary(g => g.Key, g => g.First().Code);

    /// <summary>La hora de la que habla toda la pantalla.</summary>
    public DateTime Now => DateTime.Now;

    /// <summary>El lector NFC del mostrador está escuchando.</summary>
    /// <remarks>
    /// Vive en el servicio y no en la página porque sobrevive a la navegación:
    /// quien pausa el lector para mover una caja no espera encontrárselo
    /// escuchando al volver de Objetos perdidos.
    /// </remarks>
    public bool NfcListening { get; private set; } = true;

    /// <summary>La impresora térmica responde y tiene papel.</summary>
    public bool PrinterReady { get; private set; } = true;

    /// <summary>Lo último que leyó el lector, para la consola de la barra.</summary>
    public string? LastRead { get; private set; }

    public LuggageMockService()
    {
        var now = DateTime.Now;

        _racks =
        [
            new(Guid.Parse("a1000000-0000-0000-0000-000000000001"), "Rack A", "Bodega Principal", 20),
            new(Guid.Parse("a1000000-0000-0000-0000-000000000002"), "Mostrador", "Bell Desk", 10),
            new(Guid.Parse("a1000000-0000-0000-0000-000000000003"), "VIP", "Cuarto Frágil", 8)
        ];

        _tickets = [.. Seed(now)];
    }

    // ──────────────────────────────── lectura ────────────────────────────────

    public Task<IReadOnlyList<RackOption>> RacksAsync() =>
        Task.FromResult<IReadOnlyList<RackOption>>(_racks);

    public RackOption? Rack(Guid id) => _racks.FirstOrDefault(r => r.Id == id);

    /// <summary>El nombre completo de una bodega, o un guion si ya no existe.</summary>
    public string RackName(Guid id) => Rack(id)?.FullName ?? "—";

    public Task<IReadOnlyList<StorageTicket>> QueryAsync(LuggageFilter filter)
    {
        var now = Now;

        var rows = _tickets.Where(t => filter.Matches(t.Status));

        if (filter.RackId is { } rack)
            rows = rows.Where(t => t.RackId == rack);

        rows = filter.Kind switch
        {
            TicketKindFilter.Fragile => rows.Where(t => t.HasFragile),
            TicketKindFilter.PreCheckIn => rows.Where(t => t.Moment == StorageMoment.PreCheckIn),
            TicketKindFilter.PostCheckOut => rows.Where(t => t.Moment == StorageMoment.PostCheckOut),
            _ => rows
        };

        if (filter.Search is { Length: > 0 } term)
            rows = rows.Where(t => MatchesSearch(t, term));

        // Lo más reciente arriba, salvo los olvidados, que suben: un folio de
        // hace dos días es justo el que nadie va a buscar por su cuenta.
        var ordered = rows
            .OrderByDescending(t => t.IsOverdue(now))
            .ThenByDescending(t => t.ReceivedAt);

        return Task.FromResult<IReadOnlyList<StorageTicket>>([.. ordered]);
    }

    /// <summary>
    /// Busca por folio, huésped, reserva, unidad, pulsera o código de tag.
    /// </summary>
    /// <remarks>
    /// El tag entra en la búsqueda a propósito: en el mostrador lo que se
    /// tiene en la mano es la maleta, no el nombre de quien la dejó.
    /// </remarks>
    private static bool MatchesSearch(StorageTicket ticket, string term)
    {
        const StringComparison Ci = StringComparison.OrdinalIgnoreCase;

        return ticket.Code.Contains(term, Ci)
            || ticket.GuestName.Contains(term, Ci)
            || (ticket.BookingCode?.Contains(term, Ci) ?? false)
            || (ticket.UnitName?.Contains(term, Ci) ?? false)
            || (ticket.WristbandId?.Contains(term, Ci) ?? false)
            || (ticket.Phone?.Contains(term, Ci) ?? false)
            || ticket.Pieces.Any(p => p.Tag.Contains(term, Ci));
    }

    public Task<LuggageKpis> KpisAsync()
    {
        var now = Now;
        var active = _tickets.Where(t => !t.IsDelivered).ToList();
        var taken = TakenTags;

        var kpis = new LuggageKpis(
            PiecesInStorage: active.Sum(t => t.PieceCount - t.VerifiedCount),
            ActiveTickets: active.Count,
            TagsInUse: taken.Count,
            TagsTotal: TagPoolSize,
            DeliveredToday: _tickets.Count(t =>
                t.DeliveredAt is { } at && at.Date == now.Date && t.PartialReason is null),
            FragilePieces: active.Sum(t => t.Pieces.Count(p => p.IsFragile && !p.IsVerified)),
            OverdueTickets: active.Count(t => t.IsOverdue(now)));

        return Task.FromResult(kpis);
    }

    public Task<IReadOnlyList<RackOccupancy>> OccupancyAsync()
    {
        var active = _tickets.Where(t => !t.IsDelivered).ToList();

        var rows = _racks.Select(rack =>
        {
            var here = active.Where(t => t.RackId == rack.Id).ToList();

            return new RackOccupancy(
                rack,
                here.Count,
                here.Sum(t => t.PieceCount - t.VerifiedCount));
        });

        return Task.FromResult<IReadOnlyList<RackOccupancy>>([.. rows]);
    }

    /// <summary>El pool completo, libres y tomados, en orden de grabado.</summary>
    public Task<IReadOnlyList<TagSlot>> TagPoolAsync()
    {
        var taken = TakenTags;

        var slots = Enumerable.Range(1, TagPoolSize)
            .Select(TagCode)
            .Select(code => new TagSlot(code)
            {
                TicketCode = taken.GetValueOrDefault(code)
            });

        return Task.FromResult<IReadOnlyList<TagSlot>>([.. slots]);
    }

    /// <summary>«TAG-07».</summary>
    public static string TagCode(int number) => $"TAG-{number:00}";

    /// <summary>
    /// El siguiente tag sin dueño, contando los que el modal ya apartó.
    /// </summary>
    /// <param name="alsoTaken">
    /// Tags que el modal abierto ya puso en su lista pero que todavía no se
    /// han guardado. Sin esto, dos taps seguidos devolverían el mismo tag.
    /// </param>
    public string? NextFreeTag(IEnumerable<string>? alsoTaken = null)
    {
        var taken = new HashSet<string>(TakenTags.Keys, StringComparer.OrdinalIgnoreCase);

        if (alsoTaken is not null)
            taken.UnionWith(alsoTaken);

        for (var n = 1; n <= TagPoolSize; n++)
        {
            var code = TagCode(n);

            if (!taken.Contains(code))
                return code;
        }

        return null;
    }

    /// <summary>El folio que tiene tomado ese tag, si alguno lo tiene.</summary>
    public StorageTicket? TicketByTag(string tag) =>
        _tickets.FirstOrDefault(t =>
            !t.IsDelivered &&
            t.Pieces.Any(p => string.Equals(p.Tag, tag, StringComparison.OrdinalIgnoreCase)));

    public StorageTicket? Ticket(Guid id) => _tickets.FirstOrDefault(t => t.Id == id);

    // ──────────────────────────────── hardware ───────────────────────────────

    /// <summary>Alterna el lector entre escuchando y pausado.</summary>
    public void ToggleNfc() => NfcListening = !NfcListening;

    /// <summary>Anota lo último leído, para que la consola lo enseñe.</summary>
    public void NoteRead(string tag) => LastRead = tag;

    // ──────────────────────────────── escritura ──────────────────────────────

    /// <summary>
    /// Da de alta un resguardo.
    /// </summary>
    /// <returns>El error que impide guardarlo, o nada si entró.</returns>
    /// <remarks>
    /// Valida aquí y no solo en el modal porque el pool es compartido: entre
    /// que el modal se abrió y se guarda, otro mostrador pudo haberse llevado
    /// el tag.
    /// </remarks>
    public Task<string?> CreateAsync(StorageTicket draft)
    {
        if (draft.PieceCount == 0)
            return Task.FromResult<string?>("Hay que escanear al menos una pieza.");

        if (string.IsNullOrWhiteSpace(draft.GuestName))
            return Task.FromResult<string?>("Falta el nombre del huésped.");

        var taken = TakenTags;

        var clash = draft.Pieces.FirstOrDefault(p => taken.ContainsKey(p.Tag));

        if (clash is not null)
            return Task.FromResult<string?>(
                $"El tag {clash.Tag} ya está en uso por el folio {taken[clash.Tag]}.");

        var duplicated = draft.Pieces
            .GroupBy(p => p.Tag, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(g => g.Count() > 1);

        if (duplicated is not null)
            return Task.FromResult<string?>($"El tag {duplicated.Key} está repetido en este folio.");

        _tickets.Add(draft with { Code = NextCode() });

        return Task.FromResult<string?>(null);
    }

    /// <summary>
    /// Marca una pieza como verificada al leer su tag.
    /// </summary>
    /// <returns>La pieza que se acaba de verificar, o nada si el tag no es de este folio.</returns>
    public StoragePiece? VerifyPiece(Guid ticketId, string tag)
    {
        var index = _tickets.FindIndex(t => t.Id == ticketId);

        if (index < 0)
            return null;

        var ticket = _tickets[index];

        var piece = ticket.Pieces.FirstOrDefault(p =>
            string.Equals(p.Tag, tag, StringComparison.OrdinalIgnoreCase) && !p.IsVerified);

        if (piece is null)
            return null;

        var verified = piece with { VerifiedAt = Now };

        _tickets[index] = ticket with
        {
            Pieces = [.. ticket.Pieces.Select(p => p.Id == piece.Id ? verified : p)]
        };

        return verified;
    }

    /// <summary>Deshace una verificación, para cuando se lee la pieza equivocada.</summary>
    public void UnverifyPiece(Guid ticketId, Guid pieceId)
    {
        var index = _tickets.FindIndex(t => t.Id == ticketId);

        if (index < 0)
            return;

        var ticket = _tickets[index];

        _tickets[index] = ticket with
        {
            Pieces = [.. ticket.Pieces.Select(p => p.Id == pieceId ? p with { VerifiedAt = null } : p)]
        };
    }

    /// <summary>
    /// Cierra el folio y devuelve sus tags al pool.
    /// </summary>
    /// <param name="reason">
    /// Obligatorio solo si falta alguna pieza: es la excepción autorizada, y
    /// sin motivo escrito no hay a quién preguntarle mañana.
    /// </param>
    public Task<string?> DeliverAsync(Guid ticketId, string? reason = null)
    {
        var index = _tickets.FindIndex(t => t.Id == ticketId);

        if (index < 0)
            return Task.FromResult<string?>("Ese folio ya no existe.");

        var ticket = _tickets[index];

        if (ticket.IsDelivered)
            return Task.FromResult<string?>("Ese folio ya se entregó.");

        if (!ticket.IsComplete && string.IsNullOrWhiteSpace(reason))
            return Task.FromResult<string?>(
                $"Faltan {ticket.Missing.Count} piezas por verificar. Autoriza la entrega parcial y escribe el motivo.");

        _tickets[index] = ticket with
        {
            DeliveredAt = Now,
            PartialReason = ticket.IsComplete ? null : reason!.Trim()
        };

        return Task.FromResult<string?>(null);
    }

    /// <summary>El siguiente folio libre, mirando los que ya hay.</summary>
    private string NextCode()
    {
        var highest = _tickets
            .Select(t => int.TryParse(t.Code.AsSpan(3), out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        return $"EQ-{highest + 1:0000}";
    }

    // ──────────────────────────────── semilla ────────────────────────────────

    /// <summary>
    /// Los folios de ejemplo del mostrador.
    /// </summary>
    /// <remarks>
    /// Cubre a propósito los cuatro casos que esta pantalla tiene que saber
    /// pintar: el folio grande de seis piezas con frágil, uno a medio
    /// entregar, uno ya cerrado y uno olvidado de ayer.
    /// </remarks>
    private IEnumerable<StorageTicket> Seed(DateTime now)
    {
        var principal = _racks[0].Id;
        var bellDesk = _racks[1].Id;
        var fragile = _racks[2].Id;

        // El folio destacado: seis piezas, cuatro maletas y dos bolsas.
        yield return new StorageTicket(
            Guid.Parse("b1000000-0000-0000-0000-000000000001"),
            "EQ-0048",
            "Camila Toledo",
            principal,
            StorageMoment.PreCheckIn,
            now.AddHours(-2).AddMinutes(-15),
            [
                Piece(1, "TAG-01", LuggagePieceKind.Suitcase, false, "Maleta rígida azul"),
                Piece(2, "TAG-02", LuggagePieceKind.Suitcase, false, "Maleta rígida gris"),
                Piece(3, "TAG-03", LuggagePieceKind.Suitcase, false, "Maleta blanda negra"),
                Piece(4, "TAG-04", LuggagePieceKind.Suitcase, true, "Maleta con vinos"),
                Piece(5, "TAG-05", LuggagePieceKind.Bag, false, "Bolsa negra"),
                Piece(6, "TAG-06", LuggagePieceKind.Bag, false, "Mochila gris")
            ])
        {
            Phone = "+52 81 1902 4466",
            BookingCode = "AUR-2026-0087",
            UnitName = "Suite Aura",
            WristbandId = "W-204"
        };

        // A medio entregar: dos de cuatro verificadas.
        yield return new StorageTicket(
            Guid.Parse("b1000000-0000-0000-0000-000000000002"),
            "EQ-0047",
            "Familia Lozano",
            bellDesk,
            StorageMoment.PostCheckOut,
            now.AddHours(-4).AddMinutes(-40),
            [
                Piece(7, "TAG-07", LuggagePieceKind.Suitcase, false, "Maleta verde") with
                {
                    VerifiedAt = now.AddMinutes(-9)
                },
                Piece(8, "TAG-08", LuggagePieceKind.Suitcase, false, "Maleta roja") with
                {
                    VerifiedAt = now.AddMinutes(-8)
                },
                Piece(9, "TAG-09", LuggagePieceKind.Bag, false, "Bolsa de playa"),
                Piece(10, "TAG-10", LuggagePieceKind.Box, false, "Carriola plegable")
            ])
        {
            Phone = "+52 55 3131 4141",
            BookingCode = "AUR-2026-0049",
            UnitName = "Cabaña Dunas"
        };

        // Frágil en el cuarto VIP, sin reserva vinculada.
        yield return new StorageTicket(
            Guid.Parse("b1000000-0000-0000-0000-000000000003"),
            "EQ-0046",
            "Giulia Santoro",
            fragile,
            StorageMoment.Temporary,
            now.AddHours(-6),
            [
                Piece(11, "TAG-11", LuggagePieceKind.Box, true, "Caja con cristalería"),
                Piece(12, "TAG-12", LuggagePieceKind.SportsGear, false, "Tabla de surf")
            ])
        {
            Phone = "+39 02 1234 5678"
        };

        // Olvidado: lleva más de un día y nadie ha venido.
        yield return new StorageTicket(
            Guid.Parse("b1000000-0000-0000-0000-000000000004"),
            "EQ-0042",
            "Thiago Ferrer",
            principal,
            StorageMoment.PostCheckOut,
            now.AddHours(-29),
            [
                Piece(13, "TAG-13", LuggagePieceKind.Suitcase, false, "Maleta café"),
                Piece(14, "TAG-14", LuggagePieceKind.Bag, false, "Mochila de montaña")
            ])
        {
            Phone = "+54 11 5566 7788",
            BookingCode = "AUR-2026-0031",
            UnitName = "Loft Salina"
        };

        // Ya entregado hoy: sus tags volvieron al pool.
        yield return new StorageTicket(
            Guid.Parse("b1000000-0000-0000-0000-000000000005"),
            "EQ-0045",
            "Bruno Zamora",
            bellDesk,
            StorageMoment.PreCheckIn,
            now.AddHours(-8),
            [
                Piece(15, "TAG-15", LuggagePieceKind.Suitcase, false, "Maleta plateada") with
                {
                    VerifiedAt = now.AddHours(-3)
                },
                Piece(16, "TAG-16", LuggagePieceKind.Bag, false, "Bolsa de mano") with
                {
                    VerifiedAt = now.AddHours(-3)
                }
            ])
        {
            Phone = "+52 81 4477 2200",
            BookingCode = "AUR-2026-0066",
            UnitName = "Cabaña Marea",
            DeliveredAt = now.AddHours(-3)
        };
    }

    /// <summary>Una pieza sembrada, con id estable para que no baile entre recargas.</summary>
    private static StoragePiece Piece(
        int seed, string tag, LuggagePieceKind kind, bool isFragile, string description) =>
        new(Guid.Parse($"c1000000-0000-0000-0000-{seed:000000000000}"), tag, kind, isFragile, description);
}
