using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Luggage.Storage.Models;

/// <summary>Una reserva a la que se puede vincular el equipaje.</summary>
public sealed record StayChoice(string Code, string GuestName, string UnitName, string? Phone)
{
    public string Label => $"{Code} · {GuestName} · {UnitName}";
}


/// <summary>En qué punto del resguardo está un folio.</summary>
public enum TicketStatus
{
    /// <summary>Todo en bodega, nadie ha empezado a retirarlo.</summary>
    InStorage,

    /// <summary>Entrega a medias: alguna pieza verificada y otras no.</summary>
    Verifying,

    /// <summary>Cerrado. Los tags volvieron al pool.</summary>
    Delivered
}

/// <summary>Qué folios enseña la lista.</summary>
public enum TicketScope
{
    InStorage,
    Verifying,
    Delivered,
    All
}

/// <summary>El filtro de «Tipo» de la barra.</summary>
public enum TicketKindFilter
{
    All,
    Fragile,
    PreCheckIn,
    PostCheckOut
}

/// <summary>Cómo se enseña cada tipo de bulto.</summary>
public static class PieceKindText
{
    public static readonly LuggagePieceKind[] All =
        [LuggagePieceKind.Suitcase, LuggagePieceKind.Bag, LuggagePieceKind.Box, LuggagePieceKind.SportsGear];

    public static string Label(LuggagePieceKind kind) => kind switch
    {
        LuggagePieceKind.Suitcase => "Maleta",
        LuggagePieceKind.Bag => "Bolsa / Mochila",
        LuggagePieceKind.Box => "Caja / Carriola",
        _ => "Equipo deportivo"
    };

    /// <summary>El nombre en plural para el desglose: «4 maletas · 2 bolsas».</summary>
    public static string Counted(LuggagePieceKind kind, int count) => kind switch
    {
        LuggagePieceKind.Suitcase => count == 1 ? "1 maleta" : $"{count} maletas",
        LuggagePieceKind.Bag => count == 1 ? "1 bolsa" : $"{count} bolsas",
        LuggagePieceKind.Box => count == 1 ? "1 caja" : $"{count} cajas",
        _ => count == 1 ? "1 equipo deportivo" : $"{count} equipos"
    };

    public static string Icon(LuggagePieceKind kind) => kind switch
    {
        LuggagePieceKind.Suitcase => "ti ti-luggage",
        LuggagePieceKind.Bag => "ti ti-backpack",
        LuggagePieceKind.Box => "ti ti-box",
        _ => "ti ti-barbell"
    };
}

/// <summary>Cómo se enseña el momento del resguardo.</summary>
public static class MomentText
{
    public static readonly StorageMoment[] All =
        [StorageMoment.PreCheckIn, StorageMoment.PostCheckOut, StorageMoment.Temporary];

    public static string Label(StorageMoment moment) => moment switch
    {
        StorageMoment.PreCheckIn => "Pre-check-in",
        StorageMoment.PostCheckOut => "Post-check-out",
        _ => "Resguardo temporal"
    };

    public static string Icon(StorageMoment moment) => moment switch
    {
        StorageMoment.PreCheckIn => "ti ti-door-enter",
        StorageMoment.PostCheckOut => "ti ti-door-exit",
        _ => "ti ti-clock-hour-4"
    };
}

/// <summary>Cómo se enseña cada estado de un folio.</summary>
public static class TicketStatusText
{
    public static string Label(TicketStatus status) => status switch
    {
        TicketStatus.InStorage => "En resguardo",
        TicketStatus.Verifying => "Verificando",
        _ => "Entregado"
    };

    public static string Pill(TicketStatus status) => status switch
    {
        TicketStatus.InStorage => "bg-info-transparent text-info",
        TicketStatus.Verifying => "bg-warning-transparent text-warning",
        _ => "bg-success-transparent text-success"
    };

    public static string Icon(TicketStatus status) => status switch
    {
        TicketStatus.InStorage => "ti ti-archive",
        TicketStatus.Verifying => "ti ti-scan",
        _ => "ti ti-circle-check"
    };
}

/// <summary>Cómo se enseña el desplegable de estados de la barra.</summary>
public static class TicketScopeText
{
    public static readonly TicketScope[] All =
        [TicketScope.InStorage, TicketScope.Verifying, TicketScope.Delivered, TicketScope.All];

    public static string Label(TicketScope scope) => scope switch
    {
        TicketScope.InStorage => "En resguardo",
        TicketScope.Verifying => "En entrega parcial",
        TicketScope.Delivered => "Entregados",
        _ => "Todos"
    };
}

/// <summary>Cómo se enseña el desplegable de tipo.</summary>
public static class TicketKindFilterText
{
    public static readonly TicketKindFilter[] All =
        [TicketKindFilter.All, TicketKindFilter.Fragile, TicketKindFilter.PreCheckIn, TicketKindFilter.PostCheckOut];

    public static string Label(TicketKindFilter kind) => kind switch
    {
        TicketKindFilter.Fragile => "Con artículos frágiles",
        TicketKindFilter.PreCheckIn => "Pre-check-in",
        TicketKindFilter.PostCheckOut => "Post-check-out",
        _ => "Todos"
    };
}

/// <summary>
/// Un bulto físico con su tag.
/// </summary>
public sealed record StoragePiece(
    Guid Id,
    string Tag,
    LuggagePieceKind Kind,
    bool IsFragile = false,
    string? Description = null)
{
    /// <summary>Cuándo se leyó su tag en la entrega. Nulo mientras no se haya verificado.</summary>
    public DateTime? VerifiedAt { get; init; }

    public bool IsVerified => VerifiedAt is not null;

    /// <summary>«Maleta rígida azul», o el tipo si nadie escribió nada.</summary>
    public string Title => string.IsNullOrWhiteSpace(Description)
        ? PieceKindText.Label(Kind)
        : Description!;

    /// <summary>«TAG-05 · Bolsa negra», para el aviso de lo que falta.</summary>
    public string ShortLabel => $"{Tag} · {Title}";

    public string VerifiedLabel => VerifiedAt is { } at
        ? $"Verificada {at:HH:mm}"
        : "Pendiente";
}

/// <summary>Una bodega o punto de resguardo.</summary>
public sealed record RackOption(Guid Id, string Name, string Area, int Capacity)
{
    /// <summary>«Bodega Principal · Rack A».</summary>
    public string FullName => $"{Area} · {Name}";
}

/// <summary>
/// Un folio: todo lo que un huésped dejó en una misma entrega.
/// </summary>
public sealed record StorageTicket(
    Guid Id,
    string Code,
    string GuestName,
    Guid RackId,
    StorageMoment Moment,
    DateTime ReceivedAt,
    IReadOnlyList<StoragePiece> Pieces)
{
    /// <summary>Teléfono para el comprobante por WhatsApp.</summary>
    public string? Phone { get; init; }

    /// <summary>Código de la reserva, si el resguardo está vinculado a una estancia.</summary>
    public string? BookingCode { get; init; }

    public string? UnitName { get; init; }

    /// <summary>Pulsera NFC del huésped, en resorts de todo incluido.</summary>
    public string? WristbandId { get; init; }

    /// <summary>Cuándo se cerró el folio. Nulo mientras siga en bodega.</summary>
    public DateTime? DeliveredAt { get; init; }

    /// <summary>Por qué se entregó incompleto, si se autorizó la excepción.</summary>
    public string? PartialReason { get; init; }

    public int PieceCount => Pieces.Count;

    public int VerifiedCount => Pieces.Count(p => p.IsVerified);

    public bool HasFragile => Pieces.Any(p => p.IsFragile);

    public bool IsDelivered => DeliveredAt is not null;

    /// <summary>
    /// El estado se deduce de las piezas, no se guarda.
    /// </summary>
    public TicketStatus Status => IsDelivered
        ? TicketStatus.Delivered
        : VerifiedCount > 0 ? TicketStatus.Verifying : TicketStatus.InStorage;

    /// <summary>«Verificando (4/6)» mientras hay entrega a medias.</summary>
    public string StatusLabel => Status == TicketStatus.Verifying
        ? $"Verificando ({VerifiedCount}/{PieceCount})"
        : TicketStatusText.Label(Status);

    /// <summary>Las piezas que todavía no se han leído.</summary>
    public IReadOnlyList<StoragePiece> Missing => [.. Pieces.Where(p => !p.IsVerified)];

    public bool IsComplete => PieceCount > 0 && VerifiedCount == PieceCount;

    /// <summary>Qué porcentaje de la entrega va, para la barra de progreso.</summary>
    public int Progress => PieceCount == 0 ? 0 : VerifiedCount * 100 / PieceCount;

    /// <summary>Los códigos de los tags de este folio.</summary>
    public IReadOnlyList<string> Tags => [.. Pieces.Select(p => p.Tag)];

    /// <summary>«6 piezas: 4 maletas · 2 bolsas».</summary>
    public string PiecesLabel
    {
        get
        {
            if (PieceCount == 0)
                return "Sin piezas";

            var parts = Pieces
                .GroupBy(p => p.Kind)
                .OrderBy(g => Array.IndexOf(PieceKindText.All, g.Key))
                .Select(g => PieceKindText.Counted(g.Key, g.Count()));

            var total = PieceCount == 1 ? "1 pieza" : $"{PieceCount} piezas";

            return $"{total}: {string.Join(" · ", parts)}";
        }
    }

    /// <summary>«Suite Aura · AUR-2026-0087», o nada si es un resguardo externo.</summary>
    public string? StayLabel => BookingCode is { Length: > 0 } code
        ? string.IsNullOrWhiteSpace(UnitName) ? code : $"{UnitName} · {code}"
        : null;

    public bool IsLinkedToStay => StayLabel is not null;

    /// <summary>
    /// Cuánto lleva en bodega.
    /// </summary>
    public string ElapsedLabel(DateTime now)
    {
        var span = now - ReceivedAt;

        if (span < TimeSpan.Zero)
            span = TimeSpan.Zero;

        if (span.TotalMinutes < 1)
            return "Recién ingresado";

        if (span.TotalHours < 1)
            return $"Hace {(int)span.TotalMinutes} min";

        if (span.TotalDays < 1)
            return $"Hace {(int)span.TotalHours}h {span.Minutes:00}m";

        var days = (int)span.TotalDays;

        return days == 1 ? "Hace 1 día" : $"Hace {days} días";
    }

    /// <summary>
    /// Lleva más de un día en bodega y nadie ha venido por él.
    /// </summary>
    public bool IsOverdue(DateTime now) => !IsDelivered && now - ReceivedAt > TimeSpan.FromHours(24);
}

/// <summary>Un tag físico del pool, grabado y reutilizable.</summary>
public sealed record TagSlot(string Code)
{
    /// <summary>El folio que lo tiene tomado, o nada si está libre.</summary>
    public string? TicketCode { get; init; }

    public bool IsFree => TicketCode is null;
}

/// <summary>Lo que el buscador y los desplegables dejan ver.</summary>
public sealed record LuggageFilter
{
    public string Search { get; init; } = "";

    public TicketScope Scope { get; init; } = TicketScope.InStorage;

    public Guid? RackId { get; init; }

    public TicketKindFilter Kind { get; init; } = TicketKindFilter.All;

    /// <summary>
    /// Hay algo puesto que no sea el estado de arranque.
    /// </summary>
    public bool HasAny =>
        Search.Length > 0 ||
        Scope != TicketScope.InStorage ||
        RackId is not null ||
        Kind != TicketKindFilter.All;

    /// <summary>Si un estado entra en el ámbito elegido.</summary>
    public bool Matches(TicketStatus status) => Scope switch
    {
        TicketScope.All => true,
        TicketScope.InStorage => status == TicketStatus.InStorage,
        TicketScope.Verifying => status == TicketStatus.Verifying,
        _ => status == TicketStatus.Delivered
    };
}

/// <summary>Los cuatro números de la tira de arriba.</summary>
public sealed record LuggageKpis(
    int PiecesInStorage,
    int ActiveTickets,
    int TagsInUse,
    int TagsTotal,
    int DeliveredToday,
    int FragilePieces,
    int OverdueTickets)
{
    public static readonly LuggageKpis Empty = new(0, 0, 0, 0, 0, 0, 0);

    public int TagsFree => TagsTotal - TagsInUse;

    /// <summary>Frágiles en bodega más folios olvidados: lo que hay que mirar.</summary>
    public int Alerts => FragilePieces + OverdueTickets;
}

/// <summary>Ocupación de una bodega, para la tira de racks.</summary>
public sealed record RackOccupancy(RackOption Rack, int Tickets, int Pieces)
{
    public int Capacity => Rack.Capacity;

    public int Percent => Capacity == 0 ? 0 : Math.Min(100, Pieces * 100 / Capacity);

    public bool IsEmpty => Pieces == 0;

    public bool IsFull => Pieces >= Capacity;

    public bool IsNearlyFull => !IsFull && Percent >= 80;

    /// <summary>«10 / 20 espacios».</summary>
    public string CapacityLabel => $"{Pieces} / {Capacity} espacios";

    public string TicketsLabel => Tickets == 1 ? "1 folio" : $"{Tickets} folios";

    public string PiecesLabel => Pieces == 1 ? "1 pieza" : $"{Pieces} piezas";

    public string BarClass => IsFull ? "bg-danger" : IsNearlyFull ? "bg-warning" : "bg-success";

    public string AccentClass => IsFull ? "danger" : IsNearlyFull ? "warning" : "success";
}
