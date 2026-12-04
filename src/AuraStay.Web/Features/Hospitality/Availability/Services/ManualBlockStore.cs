using System.Data;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Availability.Models;
using Microsoft.EntityFrameworkCore;
using D = AuraStay.Web.Common.Domain;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Hospitality.Availability.Services;

/// <summary>Quien crea, edita o libera un bloqueo, ya comprobado por el servicio.</summary>
public sealed record BlockActor(Guid UserId, string Name, string Role);

/// <summary>
/// Bloqueos manuales y retenciones web contra SQL Server
/// (<c>core.ManualBlocks</c> y <c>core.BookingLocks</c>).
/// </summary>
/// <remarks>
/// <para>
/// Recibe la propiedad de forma explícita, para probarlo contra la base sin
/// sesión. Los permisos los pone <see cref="AvailabilityService"/>.
/// </para>
/// <para>
/// <b>Lo que sostiene aquí</b>, igual que hacía el mock:
/// </para>
/// <list type="bullet">
/// <item>El alta en lote es todo o nada: si una unidad choca, no se crea ninguna.</item>
/// <item>Choca con reservas vivas, con otros bloqueos y con retenciones web
/// sin caducar, con el mismo solape semiabierto que el alta de reservas.</item>
/// <item>Comprobar y escribir van en una transacción serializable: dos
/// pestañas que bloquean la misma cabaña a la vez no pueden entrar las dos.</item>
/// <item>Los bloqueos de la sincronización iCal no se tocan a mano.</item>
/// </list>
/// <para>
/// Cada cambio deja línea en <c>auth.AuditEntries</c>, módulo <c>bookings</c>.
/// Un contexto propio por operación, de la fábrica.
/// </para>
/// </remarks>
public sealed class ManualBlockStore(IDbContextFactory<AppDbContext> factory)
{
    private const string AuditModule = "bookings";
    private const int NoteLimit = 500;

    public const string ExternalMessage =
        "Ese bloqueo viene del calendario de una OTA: lo administra la sincronización iCal.";

    // Los estados que ocupan inventario, los mismos que mira el alta de reservas.
    private static readonly D.BookingStatus[] Occupying =
        [D.BookingStatus.Pending, D.BookingStatus.Confirmed, D.BookingStatus.CheckedIn];

    // ─────────────────────────────── lecturas ───────────────────────────────

    /// <summary>Los bloqueos de la propiedad; con rango, solo los que lo tocan.</summary>
    public async Task<IReadOnlyList<ManualBlock>> BlocksAsync(Guid propertyId, DateOnly? from = null,
        DateOnly? toExclusive = null, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        var query = db.ManualBlocks.AsNoTracking().IgnoreQueryFilters().Where(b => b.PropertyId == propertyId);
        if (from is { } f) query = query.Where(b => b.EndDate > f);
        if (toExclusive is { } t) query = query.Where(b => b.StartDate < t);

        var rows = await (
            from b in query
            join u in db.Units.IgnoreQueryFilters() on b.UnitId equals u.Id
            join a in db.Users.IgnoreQueryFilters() on b.CreatedByUserId equals a.Id into authors
            from a in authors.DefaultIfEmpty()
            orderby b.StartDate
            select new { Block = b, UnitName = u.Name, Author = a != null ? a.FullName : "" })
            .ToListAsync(ct);

        return [.. rows.Select(x => ToModel(x.Block, x.UnitName, x.Author))];
    }

    /// <summary>Las retenciones del motor web que no han caducado y tocan el rango.</summary>
    public async Task<IReadOnlyList<AvailabilityHold>> HoldsAsync(Guid propertyId, DateOnly from, DateOnly toExclusive,
        CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var nowUtc = DateTime.UtcNow;

        var rows = await (
            from l in db.BookingLocks.AsNoTracking().IgnoreQueryFilters()
            join u in db.Units.IgnoreQueryFilters() on l.UnitId equals u.Id
            where l.PropertyId == propertyId && l.BookingId == null && l.ExpiresAtUtc > nowUtc
                  && l.CheckIn < toExclusive && @from < l.CheckOut
            select new { Lock = l, UnitName = u.Name })
            .ToListAsync(ct);

        // La cinta cuenta minutos con la hora local, como el resto de la pantalla.
        return [.. rows.Select(x => new AvailabilityHold
        {
            Id = x.Lock.Id,
            UnitName = x.UnitName,
            From = x.Lock.CheckIn,
            To = x.Lock.CheckOut,
            ExpiresAt = x.Lock.ExpiresAtUtc.ToLocalTime()
        })];
    }

    /// <summary>Qué estorba para dejar [from, to) fuera de venta. Lista vacía = se puede.</summary>
    public async Task<IReadOnlyList<string>> ConflictsAsync(Guid propertyId, string unitName, DateOnly from,
        DateOnly to, Guid? ignoreBlockId = null, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var unitId = await UnitIdAsync(db, propertyId, unitName, ct);
        return unitId is { } id
            ? await ConflictsAsync(db, propertyId, id, from, to, ignoreBlockId, ct)
            : [$"La unidad «{unitName}» no existe en esta propiedad."];
    }

    // ─────────────────────────────── escrituras ──────────────────────────────

    /// <summary>El mismo bloqueo en una o varias unidades, todo o nada.</summary>
    public async Task<BlockBatchResult> CreateManyAsync(Guid propertyId, IReadOnlyList<string> unitNames,
        DateOnly from, DateOnly to, BlockKind kind, string? note, bool exportToIcal, BlockActor actor,
        CancellationToken ct = default)
    {
        var names = unitNames.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.Ordinal).ToArray();
        if (names.Length == 0) return Failed("Elige al menos una unidad.");
        if (Validate(from, to, kind, note) is { } problem) return Failed(problem);

        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        var units = await db.Units.IgnoreQueryFilters()
            .Where(u => u.PropertyId == propertyId && names.Contains(u.Name))
            .Select(u => new { u.Id, u.Name })
            .ToListAsync(ct);

        var missing = names.Except(units.Select(u => u.Name), StringComparer.Ordinal).ToArray();
        if (missing.Length > 0) return Failed([.. missing.Select(m => $"La unidad «{m}» no existe en esta propiedad.")]);

        var conflicts = new List<string>();
        foreach (var unit in units)
        {
            var reasons = await ConflictsAsync(db, propertyId, unit.Id, from, to, null, ct);
            conflicts.AddRange(reasons.Select(r => $"{unit.Name} · {r}"));
        }
        if (conflicts.Count > 0) return Failed([.. conflicts]);

        var now = DateTime.UtcNow;
        var created = new List<ManualBlock>(units.Count);
        foreach (var unit in units)
        {
            var row = new E.ManualBlock
            {
                Id = Guid.CreateVersion7(),
                PropertyId = propertyId,
                UnitId = unit.Id,
                StartDate = from,
                EndDate = to,
                Reason = ToEntity(kind),
                Notes = Clean(note),
                ExportToIcal = exportToIcal,
                CreatedByUserId = actor.UserId,
                CreatedAtUtc = now
            };
            db.ManualBlocks.Add(row);
            created.Add(ToModel(row, unit.Name, actor.Name));
        }

        var what = units.Count == 1 ? units[0].Name : $"{units.Count} unidades";
        Audit(db, propertyId, actor, $"Bloqueó {what} del {from:yyyy-MM-dd} al {to:yyyy-MM-dd} · {kind.Label()}", now);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new BlockBatchResult(created, []);
    }

    /// <summary>Cambia fechas, motivo, nota o exportación. La unidad no cambia.</summary>
    public async Task<BlockBatchResult> UpdateAsync(Guid propertyId, Guid id, DateOnly from, DateOnly to,
        BlockKind kind, string? note, bool exportToIcal, BlockActor actor, CancellationToken ct = default)
    {
        if (Validate(from, to, kind, note) is { } problem) return Failed(problem);

        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        var row = await db.ManualBlocks.IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.Id == id && b.PropertyId == propertyId, ct);
        if (row is null) return Failed("El bloqueo ya no existe.");
        if (row.Reason == D.BlockKind.ExternalIcal) return Failed(ExternalMessage);

        var unitName = await db.Units.IgnoreQueryFilters().Where(u => u.Id == row.UnitId).Select(u => u.Name).FirstAsync(ct);
        var reasons = await ConflictsAsync(db, propertyId, row.UnitId, from, to, id, ct);
        if (reasons.Count > 0) return Failed([.. reasons.Select(r => $"{unitName} · {r}")]);

        row.StartDate = from;
        row.EndDate = to;
        row.Reason = ToEntity(kind);
        row.Notes = Clean(note);
        row.ExportToIcal = exportToIcal;

        var now = DateTime.UtcNow;
        Audit(db, propertyId, actor, $"Editó el bloqueo de {unitName}: del {from:yyyy-MM-dd} al {to:yyyy-MM-dd} · {kind.Label()}", now);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var author = await db.Users.IgnoreQueryFilters().Where(u => u.Id == row.CreatedByUserId).Select(u => u.FullName).FirstOrDefaultAsync(ct);
        return new BlockBatchResult([ToModel(row, unitName, author ?? "")], []);
    }

    /// <summary>
    /// Devuelve la unidad a la venta: si el bloqueo está en curso se corta en
    /// hoy (las noches pasadas sí estuvieron fuera de venta); si no, se borra.
    /// </summary>
    /// <returns><c>false</c> si ya no existe.</returns>
    public async Task<bool> ReleaseAsync(Guid propertyId, Guid id, DateOnly today, BlockActor actor,
        CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var row = await db.ManualBlocks.IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.Id == id && b.PropertyId == propertyId, ct);
        if (row is null) return false;
        if (row.Reason == D.BlockKind.ExternalIcal) throw new InvalidOperationException(ExternalMessage);

        var unitName = await db.Units.IgnoreQueryFilters().Where(u => u.Id == row.UnitId).Select(u => u.Name).FirstAsync(ct);
        var now = DateTime.UtcNow;

        if (row.StartDate < today && today < row.EndDate)
        {
            row.EndDate = today;
            row.ReleasedAtUtc = now;
            Audit(db, propertyId, actor, $"Liberó {unitName} desde el {today:yyyy-MM-dd} (bloqueo acortado)", now);
        }
        else
        {
            db.ManualBlocks.Remove(row);
            Audit(db, propertyId, actor, $"Quitó el bloqueo de {unitName} del {row.StartDate:yyyy-MM-dd} al {row.EndDate:yyyy-MM-dd}", now);
        }

        await db.SaveChangesAsync(ct);
        return true;
    }

    // ─────────────────────────────── interno ───────────────────────────────

    private static async Task<IReadOnlyList<string>> ConflictsAsync(AppDbContext db, Guid propertyId, Guid unitId,
        DateOnly from, DateOnly to, Guid? ignoreBlockId, CancellationToken ct)
    {
        var reasons = new List<string>();

        // Solape semiabierto: [a,b) choca con [c,d) si a<d y c<b. Quien se va
        // el 12 no estorba a quien entra el 12.
        var bookings = await (
            from b in db.Bookings.AsNoTracking().IgnoreQueryFilters()
            join g in db.Guests.IgnoreQueryFilters() on b.GuestId equals g.Id
            where b.PropertyId == propertyId && b.UnitId == unitId && Occupying.Contains(b.Status)
                  && b.CheckIn < to && @from < b.CheckOut
            orderby b.CheckIn
            select new { b.BookingCode, g.FirstName, g.LastName, b.CheckIn, b.CheckOut })
            .ToListAsync(ct);
        reasons.AddRange(bookings.Select(b =>
            $"{b.BookingCode} · {b.FirstName} {b.LastName} ({b.CheckIn:dd MMM}–{b.CheckOut:dd MMM})"));

        var blocks = await db.ManualBlocks.AsNoTracking().IgnoreQueryFilters()
            .Where(b => b.PropertyId == propertyId && b.UnitId == unitId && b.Id != ignoreBlockId
                        && b.StartDate < to && from < b.EndDate)
            .OrderBy(b => b.StartDate)
            .Select(b => new { b.Reason, b.StartDate, b.EndDate })
            .ToListAsync(ct);
        reasons.AddRange(blocks.Select(b => $"{FromEntity(b.Reason).Label()} ({b.StartDate:dd MMM}–{b.EndDate:dd MMM})"));

        var nowUtc = DateTime.UtcNow;
        var holds = await db.BookingLocks.AsNoTracking().IgnoreQueryFilters()
            .Where(l => l.PropertyId == propertyId && l.UnitId == unitId && l.BookingId == null
                        && l.ExpiresAtUtc > nowUtc && l.CheckIn < to && from < l.CheckOut)
            .Select(l => l.ExpiresAtUtc)
            .ToListAsync(ct);
        reasons.AddRange(holds.Select(e => $"Retención web, {Math.Max(1, (int)Math.Ceiling((e - nowUtc).TotalMinutes))} min"));

        return reasons;
    }

    private static async Task<Guid?> UnitIdAsync(AppDbContext db, Guid propertyId, string unitName, CancellationToken ct) =>
        await db.Units.IgnoreQueryFilters()
            .Where(u => u.PropertyId == propertyId && u.Name == unitName)
            .Select(u => (Guid?)u.Id)
            .FirstOrDefaultAsync(ct);

    private static string? Validate(DateOnly from, DateOnly to, BlockKind kind, string? note)
    {
        if (to <= from) return "El rango de fechas no es válido.";
        if (to.DayNumber - from.DayNumber > 366) return "Un bloqueo no puede pasar de un año.";
        if (kind == BlockKind.ExternalIcal || !Enum.IsDefined(kind)) return "Elige un motivo de bloqueo válido.";
        if (note is { Length: > NoteLimit }) return $"La nota admite hasta {NoteLimit} caracteres.";
        return null;
    }

    private static string? Clean(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();

    private static BlockBatchResult Failed(params string[] reasons) => new([], reasons);

    private static void Audit(AppDbContext db, Guid propertyId, BlockActor actor, string action, DateTime now) =>
        db.AuditEntries.Add(new E.AuditEntry
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            ActorUserId = actor.UserId,
            ActorName = actor.Name,
            ActorRole = actor.Role,
            Module = AuditModule,
            Action = action.Length > 500 ? action[..500] : action,
            AtUtc = now
        });

    private static ManualBlock ToModel(E.ManualBlock row, string unitName, string author) => new()
    {
        Id = row.Id,
        UnitName = unitName,
        From = row.StartDate,
        To = row.EndDate,
        Kind = FromEntity(row.Reason),
        Note = row.Notes,
        CreatedOn = DateOnly.FromDateTime(row.CreatedAtUtc.ToLocalTime()),
        CreatedBy = author,
        ExportToIcal = row.ExportToIcal
    };

    internal static BlockKind FromEntity(D.BlockKind kind) => kind switch
    {
        D.BlockKind.Maintenance => BlockKind.Maintenance,
        D.BlockKind.DeepCleaning => BlockKind.DeepCleaning,
        D.BlockKind.OwnerUse => BlockKind.OwnerUse,
        D.BlockKind.Internal => BlockKind.Internal,
        D.BlockKind.PrivateEvent => BlockKind.PrivateEvent,
        D.BlockKind.SeasonalClosure => BlockKind.SeasonalClosure,
        _ => BlockKind.ExternalIcal
    };

    private static D.BlockKind ToEntity(BlockKind kind) => kind switch
    {
        BlockKind.Maintenance => D.BlockKind.Maintenance,
        BlockKind.DeepCleaning => D.BlockKind.DeepCleaning,
        BlockKind.OwnerUse => D.BlockKind.OwnerUse,
        BlockKind.Internal => D.BlockKind.Internal,
        BlockKind.PrivateEvent => D.BlockKind.PrivateEvent,
        BlockKind.SeasonalClosure => D.BlockKind.SeasonalClosure,
        _ => throw new InvalidOperationException("Elige un motivo de bloqueo válido.")
    };
}
