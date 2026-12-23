using AuraStay.Web.Common.Security;
using System.Diagnostics;
using System.Net.Sockets;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Devices.Registry.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Devices.Registry.Services;

/// <summary>
/// Dispositivos contra SQL Server: periféricos, placas y el inventario de tags.
/// </summary>
public sealed class HardwareService(IDbContextFactory<AppDbContext> dbFactory, ITenantContext tenant, IEditGuard guard, ILogger<HardwareService> log)
{
    /// <summary>Cuánto se espera a que una impresora de red acepte la conexión.</summary>
    public static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(2);

    public async Task<IReadOnlyList<PeripheralCard>> GetPeripheralsAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Peripherals.AsNoTracking().OrderBy(x => x.Station).ThenBy(x => x.Name).ToListAsync(ct);
        return [.. rows.Select(ToCard)];
    }

    public async Task<IReadOnlyList<ReusableTagRow>> GetTagsAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var tags = await db.LuggageTags.AsNoTracking().ToListAsync(ct);

        var open = await db.LuggageTickets
            .AsNoTracking()
            .Where(t => t.DeliveredAtUtc == null)
            .Select(t => new { t.Code, t.GuestName, t.WristbandId, Tags = t.Pieces.Select(p => p.Tag).ToList() })
            .ToListAsync(ct);

        var holders = new Dictionary<string, (string Code, string Guest)>(StringComparer.OrdinalIgnoreCase);
        foreach (var ticket in open)
        {
            foreach (var tag in ticket.Tags)
                holders.TryAdd(tag, (ticket.Code, ticket.GuestName));
            if (ticket.WristbandId is { Length: > 0 } wristband)
                holders.TryAdd(wristband, (ticket.Code, ticket.GuestName));
        }

        var worn = await db.WristbandAssignments
            .AsNoTracking()
            .Where(a => a.ReturnedAtUtc == null)
            .Select(a => new
            {
                a.Tag!.Code,
                a.Booking!.BookingCode,
                First = a.Booking.Guest != null ? a.Booking.Guest.FirstName : "",
                Last = a.Booking.Guest != null ? a.Booking.Guest.LastName : ""
            })
            .ToListAsync(ct);
        var stays = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var stay in worn)
            if (holders.TryAdd(stay.Code, (stay.BookingCode, $"{stay.First} {stay.Last}".Trim())))
                stays.Add(stay.Code);

        var pieceUse = await db.LuggagePieces
            .AsNoTracking()
            .GroupBy(p => p.Tag)
            .Select(g => new { Tag = g.Key, Uses = g.Count(), Last = g.Max(p => p.VerifiedAtUtc ?? p.Ticket!.ReceivedAtUtc) })
            .ToListAsync(ct);

        var wristbandUse = await db.LuggageTickets
            .AsNoTracking()
            .Where(t => t.WristbandId != null)
            .GroupBy(t => t.WristbandId!)
            .Select(g => new { Tag = g.Key, Uses = g.Count(), Last = g.Max(t => t.DeliveredAtUtc ?? t.ReceivedAtUtc) })
            .ToListAsync(ct);

        var usage = pieceUse.Concat(wristbandUse)
            .GroupBy(u => u.Tag, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => (Uses: g.Sum(x => x.Uses), Last: g.Max(x => x.Last)), StringComparer.OrdinalIgnoreCase);

        return
        [
            .. tags
                .OrderBy(t => t.Kind)
                .ThenBy(t => t.Code.Length)
                .ThenBy(t => t.Code, StringComparer.Ordinal)
                .Select(t =>
                {
                    var held = holders.TryGetValue(t.Code, out var holder);
                    usage.TryGetValue(t.Code, out var use);

                    return new ReusableTagRow
                    {
                        Id = t.Id,
                        Code = t.Code,
                        Uid = t.Uid,
                        Kind = HardwareRules.ToView(t.Kind),
                        Material = t.Material,
                        Status = HardwareRules.StatusFor(t.Condition, held),
                        AssignmentCode = held ? holder.Code : null,
                        AssignedToStay = held && stays.Contains(t.Code),
                        GuestName = held ? holder.Guest : null,
                        UseCycles = use.Uses,
                        LastScannedAtUtc = use.Uses > 0 ? Utc(use.Last) : null
                    };
                })
        ];
    }

    public async Task<IReadOnlyList<FixedPlateRow>> GetPlatesAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var rows = await db.FixedPlates.AsNoTracking().OrderBy(x => x.LocationKind).ThenBy(x => x.Code).ToListAsync(ct);
        return [.. rows.Select(ToRow)];
    }

    public async Task<HardwareKpis> GetKpisAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var peripherals = await GetPeripheralsAsync(ct);
        var tags = await GetTagsAsync(ct);
        var plates = await db.FixedPlates.CountAsync(x => x.IsActive, ct);

        return new HardwareKpis(
            peripherals.Count(x => x.Active && x.Connected),
            peripherals.Count,
            tags.Count(x => x.Status != ReusableTagStatus.Retired),
            tags.Count(x => x.Status == ReusableTagStatus.InUse),
            tags.Count(x => x.Status == ReusableTagStatus.Available),
            plates,
            peripherals.Count(x => x.Active && !x.Connected) + tags.Count(x => x.Status is ReusableTagStatus.Damaged or ReusableTagStatus.Lost));
    }

    public async Task SavePeripheralAsync(PeripheralCard draft, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Devices);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var clean = HardwareRules.NormalizePeripheral(draft);
        var row = await db.Peripherals.FirstOrDefaultAsync(x => x.Id == clean.Id, ct);

        if (row is null)
        {
            row = new E.Peripheral { Id = clean.Id == Guid.Empty ? Guid.CreateVersion7() : clean.Id, PropertyId = PropertyId };
            db.Peripherals.Add(row);

            row.LastProbeOk = clean.LastHeartbeatAtUtc.HasValue ? clean.Connected : null;
            row.LastHeartbeatAtUtc = clean.LastHeartbeatAtUtc;
        }
        else
        {
            var network = HardwareRules.ToDomain(clean.Connection) == DeviceConnection.Network;
            var changed = row.Kind != HardwareRules.ToDomain(clean.Kind)
                || row.Connection != HardwareRules.ToDomain(clean.Connection)
                || (network && (row.IpAddress != clean.IpAddress || row.Port != clean.Port));

            if (changed)
            {
                var probedNow = clean.LastHeartbeatAtUtc > row.LastHeartbeatAtUtc.GetValueOrDefault(DateTime.MinValue);
                row.LastProbeOk = probedNow ? clean.Connected : null;
                row.LastHeartbeatAtUtc = probedNow ? clean.LastHeartbeatAtUtc : null;
            }
        }

        row.Name = clean.Name;
        row.Model = clean.Model;
        row.Kind = HardwareRules.ToDomain(clean.Kind);
        row.Connection = HardwareRules.ToDomain(clean.Connection);
        row.IpAddress = row.Connection == DeviceConnection.Network ? clean.IpAddress : null;
        row.Port = row.Connection == DeviceConnection.Network ? clean.Port : null;
        row.Station = clean.Station;
        row.IsActive = clean.Active;

        await db.SaveChangesAsync(ct);
        log.LogInformation("Periférico guardado: {Name} · {Kind} · {Station}.", row.Name, row.Kind, row.Station);
    }

    public async Task SetPeripheralActiveAsync(Guid id, bool active, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Devices);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await RequirePeripheralAsync(db, id, ct);
        row.IsActive = active;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Prueba un equipo del formulario, sin guardar.
    /// </summary>
    public async Task<HardwareProbeResult> ProbePeripheralDraftAsync(PeripheralCard draft, bool reportedFailure, CancellationToken ct = default)
    {
        HardwareRules.ValidatePeripheral(draft);

        var result = await ProbeAsync(HardwareRules.ToDomain(draft.Connection), draft.IpAddress.Trim(), draft.Port, reportedFailure, ct);
        draft.Connected = result.Connected;
        if (result.Connected)
            draft.LastHeartbeatAtUtc = DateTime.UtcNow;

        return result;
    }

    public async Task<HardwareProbeResult> TestPeripheralAsync(Guid id, bool reportedFailure = false, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Devices);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await RequirePeripheralAsync(db, id, ct);
        if (!row.IsActive)
            throw new InvalidOperationException("Activa el equipo antes de probarlo.");

        var result = await ProbeAsync(row.Connection, row.IpAddress ?? "", row.Port ?? 0, reportedFailure, ct);

        row.LastProbeOk = result.Connected;
        if (result.Connected)
        {
            row.LastHeartbeatAtUtc = DateTime.UtcNow;

            var today = DateOnly.FromDateTime(DateTime.Now);
            row.UsageCount = row.UsageDate == today ? row.UsageCount + 1 : 1;
            row.UsageDate = today;
        }

        await db.SaveChangesAsync(ct);
        return result;
    }

    /// <summary>
    /// El UID se lee con el lector, no lo genera el servidor.
    /// </summary>
    public Task<string> SimulateUidAsync() =>
        throw new InvalidOperationException("Pon el cursor en el campo UID y acerca el tag al lector: el lector USB escribe el UID como si fuera un teclado.");

    public async Task SaveTagAsync(ReusableTagRow draft, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Devices);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var clean = HardwareRules.NormalizeTag(draft);

        if (await db.LuggageTags.AnyAsync(x => x.Id != clean.Id && x.Code == clean.Code, ct))
            throw new InvalidOperationException("Ese código visible ya está registrado.");
        if (clean.Uid is not null && await db.LuggageTags.AnyAsync(x => x.Id != clean.Id && x.Uid == clean.Uid, ct))
            throw new InvalidOperationException("Ese UID ya pertenece a otro tag.");

        var row = await db.LuggageTags.FirstOrDefaultAsync(x => x.Id == clean.Id, ct);
        var kind = HardwareRules.ToDomain(clean.Kind);

        if (row is null)
        {
            row = new E.LuggageTag { Id = clean.Id == Guid.Empty ? Guid.CreateVersion7() : clean.Id, PropertyId = PropertyId, Condition = TagCondition.Ok };
            db.LuggageTags.Add(row);
        }
        else
        {
            var holder = await HolderAsync(db, row.Code, ct);
            if (holder is not null && (row.Kind != kind || row.Code != clean.Code))
                throw new InvalidOperationException($"Lo tiene {holder}. Libéralo antes de cambiar su código o su tipo.");
        }

        row.Code = clean.Code;
        row.Kind = kind;
        row.Uid = clean.Uid;
        row.Material = clean.Material;

        await db.SaveChangesAsync(ct);
        log.LogInformation("Tag guardado: {Code} · {Kind}.", row.Code, row.Kind);
    }

    /// <summary>
    /// Da de alta un lote entero o ninguno.
    /// </summary>
    public async Task<int> CreateTagBatchAsync(TagBatchRequest batch, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Devices);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var (codes, material) = HardwareRules.BatchCodes(batch);

        var duplicate = await db.LuggageTags.Where(x => codes.Contains(x.Code)).Select(x => x.Code).FirstOrDefaultAsync(ct);
        if (duplicate is not null)
            throw new InvalidOperationException($"El código {duplicate} ya existe. No se creó ningún tag del lote.");

        var kind = HardwareRules.ToDomain(batch.Kind);
        db.LuggageTags.AddRange(codes.Select(code => new E.LuggageTag
        {
            Id = Guid.CreateVersion7(),
            PropertyId = PropertyId,
            Code = code,
            Kind = kind,
            Material = material,
            Condition = TagCondition.Ok
        }));

        await db.SaveChangesAsync(ct);
        log.LogInformation("Lote de tags creado: {Count} × {Kind}, de {First} a {Last}.", codes.Count, kind, codes[0], codes[^1]);
        return codes.Count;
    }

    public async Task ReleaseTagAsync(Guid id, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Devices);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await RequireTagAsync(db, id, ct);
        var holder = await HolderAsync(db, row.Code, ct);

        throw holder is null
            ? new InvalidOperationException("Este tag no está asignado.")
            : holder.StartsWith("la reserva", StringComparison.Ordinal)
                ? new InvalidOperationException($"La pulsera la lleva {holder}. Se libera al devolverla desde la reserva o al registrar la salida.")
                : new InvalidOperationException($"El tag lo tiene {holder}, que sigue en bodega. Se libera solo al entregarlo en Guardaequipaje.");
    }

    public async Task ChangeTagStatusAsync(Guid id, ReusableTagStatus status, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Devices);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await RequireTagAsync(db, id, ct);

        if (await HolderAsync(db, row.Code, ct) is { } holder)
            throw new InvalidOperationException($"Lo tiene {holder} ahora. Libéralo antes de cambiar el estado del tag.");

        row.Condition = HardwareRules.ConditionFor(status);
        await db.SaveChangesAsync(ct);
        log.LogInformation("Tag {Code}: estado físico {Condition}.", row.Code, row.Condition);
    }

    public async Task SavePlateAsync(FixedPlateRow draft, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Devices);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var clean = HardwareRules.NormalizePlate(draft);

        if (await db.FixedPlates.AnyAsync(x => x.Id != clean.Id && x.Code == clean.Code, ct))
            throw new InvalidOperationException("Ese código de placa ya existe.");

        var row = await db.FixedPlates.FirstOrDefaultAsync(x => x.Id == clean.Id, ct);
        if (row is null)
        {
            row = new E.FixedPlate { Id = clean.Id == Guid.Empty ? Guid.CreateVersion7() : clean.Id, PropertyId = PropertyId, CreatedAtUtc = DateTime.UtcNow };
            db.FixedPlates.Add(row);
        }

        row.Code = clean.Code;
        row.Action = HardwareRules.Actions[clean.Action];
        row.LocationKind = HardwareRules.ToDomain(clean.Destination);
        row.Location = clean.Location;
        row.TargetPath = clean.Target;
        row.IsActive = clean.Active;

        await db.SaveChangesAsync(ct);
    }

    public async Task SetPlateActiveAsync(Guid id, bool active, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Devices);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await RequirePlateAsync(db, id, ct);
        row.IsActive = active;
        await db.SaveChangesAsync(ct);
    }

    public async Task DeletePlateAsync(Guid id, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Devices);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        db.FixedPlates.Remove(await RequirePlateAsync(db, id, ct));
        await db.SaveChangesAsync(ct);
    }

    private Guid PropertyId => tenant.PropertyId ?? throw new InvalidOperationException("Selecciona una propiedad antes de registrar dispositivos.");

    /// <summary>El folio sin entregar que tiene este tag, o <c>null</c>.</summary>
    /// <summary>Quién tiene el tag ahora, ya escrito para un mensaje: «el folio X» o «la reserva X».</summary>
    private async Task<string?> HolderAsync(AppDbContext db, string code, CancellationToken ct)
    {
        var ticket = await db.LuggageTickets
            .Where(t => t.DeliveredAtUtc == null && (t.WristbandId == code || t.Pieces.Any(p => p.Tag == code)))
            .Select(t => t.Code)
            .FirstOrDefaultAsync(ct);
        if (ticket is not null) return $"el folio {ticket}";

        var stay = await db.WristbandAssignments
            .Where(a => a.ReturnedAtUtc == null && a.Tag!.Code == code)
            .Select(a => a.Booking!.BookingCode)
            .FirstOrDefaultAsync(ct);
        return stay is null ? null : $"la reserva {stay}";
    }

    private async Task<HardwareProbeResult> ProbeAsync(DeviceConnection connection, string ip, int port, bool reportedFailure, CancellationToken ct)
    {
        if (connection != DeviceConnection.Network)
        {
            return reportedFailure
                ? new(false, "Marcado sin respuesta desde el mostrador. Revisa el cable USB y que el navegador tenga permiso.")
                : new(true, "Confirmado desde el mostrador. El servidor no ve los equipos USB ni los de navegador.");
        }

        HardwareRules.ValidatePrinterProbe(ip, port);

        using var client = new TcpClient();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(ProbeTimeout);
        var watch = Stopwatch.StartNew();

        try
        {
            await client.ConnectAsync(ip, port, timeout.Token);
            return new(true, $"La impresora aceptó la conexión en {ip}:{port} · {watch.ElapsedMilliseconds} ms.");
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException)
        {
            log.LogInformation("Impresora {Ip}:{Port} sin respuesta: {Error}", ip, port, ex.Message);
            return new(false, $"Sin respuesta en {ip}:{port}. Revisa que esté encendida y en la misma red que el servidor.");
        }
    }

    private async Task<E.Peripheral> RequirePeripheralAsync(AppDbContext db, Guid id, CancellationToken ct) =>
        await db.Peripherals.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new InvalidOperationException("No se encontró el periférico.");

    private async Task<E.LuggageTag> RequireTagAsync(AppDbContext db, Guid id, CancellationToken ct) =>
        await db.LuggageTags.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new InvalidOperationException("No se encontró el tag.");

    private async Task<E.FixedPlate> RequirePlateAsync(AppDbContext db, Guid id, CancellationToken ct) =>
        await db.FixedPlates.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new InvalidOperationException("No se encontró la placa.");

    private static PeripheralCard ToCard(E.Peripheral row) => new()
    {
        Id = row.Id,
        Name = row.Name,
        Model = row.Model,
        Kind = HardwareRules.ToView(row.Kind),
        Connection = HardwareRules.ToView(row.Connection),
        IpAddress = row.IpAddress ?? "",
        Port = row.Port ?? 9100,
        Station = row.Station,
        Active = row.IsActive,
        Connected = row.LastProbeOk == true,
        LastHeartbeatAtUtc = row.LastHeartbeatAtUtc is { } t ? Utc(t) : null,

        UsageToday = row.UsageDate == DateOnly.FromDateTime(DateTime.Now) ? row.UsageCount : 0
    };

    private static FixedPlateRow ToRow(E.FixedPlate row) => new()
    {
        Id = row.Id,
        Code = row.Code,
        Action = HardwareRules.Label(row.Action),
        Destination = HardwareRules.ToView(row.LocationKind),
        Location = row.Location,
        Target = row.TargetPath,
        Active = row.IsActive,

        Scans30Days = 0
    };

    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
