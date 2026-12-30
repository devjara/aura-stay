using AuraStay.Web.Common.Security;
using System.Text;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Events.Leads.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Events.Leads.Services;

/// <summary>
/// La bandeja de solicitudes de bodas y eventos privados, contra SQL Server.
/// </summary>
public sealed class LeadService
{
    /// <summary>Lo que SQL Server devuelve al chocar contra un índice único.</summary>
    private const int UniqueIndexViolation = 2601;

    public const string HeldUnitsMessage =
        "Este evento ya tiene unidades apartadas. Pásalo a En revisión, cambia la fecha o las noches y vuelve a confirmarlo.";

    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ITenantContext _tenant;
    private readonly IEditGuard _guard;
    private readonly ILogger<LeadService> _log;

    public LeadService(IDbContextFactory<AppDbContext> dbFactory, ITenantContext tenant, IEditGuard guard, ILogger<LeadService> log)
    {
        _dbFactory = dbFactory;
        _tenant = tenant;
        _guard = guard;
        _log = log;
    }

    public DateOnly Today { get; } = DateOnly.FromDateTime(DateTime.Today);

    /// <summary>
    /// Toda la bandeja, de la fecha más próxima a la más lejana.
    /// </summary>
    public async Task<IReadOnlyList<InquiryRow>> AllAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await (
            from i in db.PrivateEventInquiries.AsNoTracking()
            join u in db.Users.AsNoTracking() on i.AssignedToUserId equals u.Id into assigned
            from u in assigned.DefaultIfEmpty()
            orderby i.DesiredDate, i.Title
            select new InquiryRow(
                i.Id,
                i.Title,
                i.EventType,
                i.DesiredDate,
                i.EstimatedGuests,
                i.ClientName,
                i.ClientEmail,
                i.ClientPhone,
                i.Notes,
                i.BlocksWeddingDate,
                i.Status,
                i.AssignedToUserId,
                u == null ? null : u.FullName,
                i.CreatedAtUtc)
            {
                CustomTypeName = i.CustomTypeName,
                Nights = i.Nights,
                VenueFee = i.VenueFee,
                TaxRatePercent = i.TaxRatePercent,
                Lodging = i.Units.Sum(x => x.StayAmount),
                Paid = db.Payments.Where(p => p.InquiryId == i.Id && (p.Status == PaymentStatus.Succeeded || p.Status == PaymentStatus.Refunded))
                    .Sum(p => p.PaymentType == PaymentType.Refund ? -p.Amount : p.Amount),
                PendingTasks = i.Tasks.Count(t => !t.IsDone)
            })
            .ToListAsync(ct);
    }

    /// <summary>
    /// Quién puede llevar una solicitud.
    /// </summary>
    public async Task<IReadOnlyList<Coordinator>> CoordinatorsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Users.AsNoTracking()
            .Where(u => u.IsActive)
            .Where(u => _tenant.IsSuperAdmin || u.PropertyId == _tenant.PropertyId)
            .OrderBy(u => u.FullName)
            .Select(u => new Coordinator(u.Id, u.FullName))
            .ToListAsync(ct);
    }

    /// <summary>
    /// El evento confirmado que ya aparta esa fecha, si lo hay.
    /// </summary>
    public async Task<WeddingClash?> WeddingClashAsync(
        DateOnly date,
        Guid? excludeId = null,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await WeddingClashAsync(db, date, excludeId, ct);
    }

    /// <summary>Lo mismo, en el contexto de quien va a guardar.</summary>
    internal static Task<WeddingClash?> WeddingClashAsync(AppDbContext db, DateOnly date, Guid? excludeId, CancellationToken ct) =>
        db.PrivateEventInquiries.AsNoTracking()
            .Where(i => i.BlocksWeddingDate
                && i.Status == InquiryStatus.Confirmed
                && i.DesiredDate == date
                && (excludeId == null || i.Id != excludeId))
            .Select(i => new WeddingClash(i.Id, i.Title, i.DesiredDate))
            .FirstOrDefaultAsync(ct);

    /// <summary>
    /// Guarda la solicitud. Devuelve el error, o <c>null</c> si fue bien.
    /// </summary>
    public async Task<string?> SaveAsync(InquiryDraft draft, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Events);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        if (LeadRules.Problem(draft) is { } invalid)
            return invalid;

        var title = draft.Title.Trim();
        var clientName = draft.ClientName.Trim();
        var email = draft.ClientEmail.Trim();
        var phone = Clean(draft.ClientPhone);
        var notes = Clean(draft.Notes);
        var customType = draft.EventType == PrivateEventType.Other ? Clean(draft.CustomTypeName) : null;

        if (draft.Id is { } id)
        {
            var entity = await db.PrivateEventInquiries.Include(i => i.Units).FirstOrDefaultAsync(i => i.Id == id, ct);

            if (entity is null)
                return "Esa solicitud ya no existe.";

            if (entity.DesiredDate != draft.DesiredDate && draft.DesiredDate < Today)
                return LeadRules.PastDateMessage;

            if (draft.BlocksWeddingDate && entity.Status == InquiryStatus.Confirmed
                && await WeddingClashAsync(db, draft.DesiredDate, id, ct) is { } clash)
                return clash.Message;

            if ((entity.DesiredDate != draft.DesiredDate || entity.Nights != draft.Nights) && entity.Units.Count > 0)
            {
                if (entity.Status == InquiryStatus.Confirmed)
                    return HeldUnitsMessage;

                await RequoteAsync(db, entity, draft, ct);
            }

            entity.Nights = draft.Nights;
            entity.VenueFee = draft.VenueFee;
            entity.TaxRatePercent = draft.TaxRatePercent;
            entity.Title = title;
            entity.EventType = draft.EventType;
            entity.CustomTypeName = customType;
            entity.DesiredDate = draft.DesiredDate;
            entity.EstimatedGuests = draft.EstimatedGuests;
            entity.ClientName = clientName;
            entity.ClientEmail = email;
            entity.ClientPhone = phone;
            entity.Notes = notes;
            entity.BlocksWeddingDate = draft.BlocksWeddingDate;
            Assign(entity, draft.AssignedToUserId);
        }
        else
        {
            if (draft.DesiredDate < Today)
                return LeadRules.PastDateMessage;

            db.PrivateEventInquiries.Add(new E.PrivateEventInquiry
            {
                Id = Guid.NewGuid(),
                PropertyId = await PropertyIdAsync(db, ct),
                Title = title,
                EventType = draft.EventType,
                CustomTypeName = customType,
                DesiredDate = draft.DesiredDate,
                EstimatedGuests = draft.EstimatedGuests,
                ClientName = clientName,
                ClientEmail = email,
                ClientPhone = phone,
                Notes = notes,
                BlocksWeddingDate = draft.BlocksWeddingDate,
                Status = InquiryStatus.New,
                AssignedToUserId = draft.AssignedToUserId,
                Nights = draft.Nights,
                VenueFee = draft.VenueFee,
                TaxRatePercent = draft.TaxRatePercent,
                Tasks = EventPlanService.NewTasks(),
                CreatedAtUtc = DateTime.UtcNow
            });
        }

        return await CommitAsync(db, draft.DesiredDate, ct);
    }

    /// <summary>
    /// Vuelve a calcular el hospedaje de lo elegido con la fecha y las noches nuevas.
    /// </summary>
    private static async Task RequoteAsync(AppDbContext db, E.PrivateEventInquiry entity, InquiryDraft draft, CancellationToken ct)
    {
        if (draft.Nights == 0)
        {
            db.InquiryUnits.RemoveRange(entity.Units);
            return;
        }

        var ids = entity.Units.Select(u => u.UnitId).ToArray();
        var units = await db.Units.IgnoreQueryFilters().AsNoTracking().Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.Name, u.BasePrice }).ToDictionaryAsync(u => u.Id, ct);
        var rules = await EventQuote.RulesAsync(db, entity.PropertyId, draft.DesiredDate, draft.Nights, ct);

        foreach (var row in entity.Units)
            row.StayAmount = EventQuote.Stay(rules, units[row.UnitId].Name, units[row.UnitId].BasePrice, draft.DesiredDate, draft.Nights);
    }

    public async Task<string?> AssignAsync(
        Guid id,
        Guid? coordinatorId,
        CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Events);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var entity = await db.PrivateEventInquiries.FirstOrDefaultAsync(i => i.Id == id, ct);

        if (entity is null)
            return "Esa solicitud ya no existe.";

        Assign(entity, coordinatorId);

        await db.SaveChangesAsync(ct);

        return null;
    }

    /// <summary>Cambia quién la lleva y apunta la hora, que es lo que dispara su aviso.</summary>
    private static void Assign(E.PrivateEventInquiry entity, Guid? coordinatorId)
    {
        if (entity.AssignedToUserId == coordinatorId)
            return;

        entity.AssignedToUserId = coordinatorId;
        entity.AssignedAtUtc = coordinatorId is null ? null : DateTime.UtcNow;
    }

    /// <summary>
    /// Los invitados con nombre de una solicitud, con su recuento.
    /// </summary>
    public async Task<GuestRoster> GuestsAsync(Guid inquiryId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var inquiry = await db.PrivateEventInquiries
            .AsNoTracking()
            .Where(i => i.Id == inquiryId)
            .Select(i => new { i.EstimatedGuests })
            .FirstOrDefaultAsync(ct);

        if (inquiry is null)
            return GuestRoster.Empty;

        var rows = await db.InquiryGuests
            .AsNoTracking()
            .Where(g => g.InquiryId == inquiryId)
            .OrderBy(g => g.SortOrder)
            .ThenBy(g => g.Id)
            .ToListAsync(ct);

        return new GuestRoster([.. rows.Select(ToModel)], inquiry.EstimatedGuests);
    }

    /// <summary>
    /// Añade invitados al final de la lista, todos o ninguno.
    /// </summary>
    public async Task<string?> AddGuestsAsync(Guid inquiryId, IReadOnlyList<GuestDraft> guests, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Events);

        if (guests.Count == 0)
            return "No hay nombres que agregar.";

        if (guests.Count > GuestList.MaxLines)
            return $"Agrega hasta {GuestList.MaxLines} invitados a la vez.";

        if (guests.Select(g => g.Problem).FirstOrDefault(p => p is not null) is { } problem)
            return problem;

        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        if (!await db.PrivateEventInquiries.AnyAsync(i => i.Id == inquiryId, ct))
            return "Esa solicitud ya no existe.";

        var order = await db.InquiryGuests
            .Where(g => g.InquiryId == inquiryId)
            .Select(g => (int?)g.SortOrder)
            .MaxAsync(ct) ?? 0;

        foreach (var guest in guests)
        {
            var row = new E.InquiryGuest { Id = Guid.CreateVersion7(), InquiryId = inquiryId, SortOrder = ++order };
            Write(row, guest);
            db.InquiryGuests.Add(row);
        }

        await db.SaveChangesAsync(ct);

        _log.LogInformation("{Cuantos} invitados añadidos a la solicitud {Solicitud}.", guests.Count, inquiryId);

        return null;
    }

    /// <summary>Guarda cambios en un invitado ya capturado.</summary>
    public async Task<string?> UpdateGuestAsync(Guid guestId, GuestDraft guest, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Events);

        if (guest.Problem is { } problem)
            return problem;

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var row = await db.InquiryGuests.FirstOrDefaultAsync(g => g.Id == guestId, ct);

        if (row is null)
            return "Ese invitado ya no está en la lista.";

        Write(row, guest);
        await db.SaveChangesAsync(ct);

        return null;
    }

    private static void Write(E.InquiryGuest row, GuestDraft guest)
    {
        row.Name = guest.Name.Trim();
        row.Kind = guest.Kind;
        row.Notes = Clean(guest.Notes);
        row.ExtraAdults = guest.ExtraAdults;
        row.ExtraMinors = guest.ExtraMinors;
    }

    /// <summary>
    /// Quita un invitado de la lista.
    /// </summary>
    public async Task<string?> RemoveGuestAsync(Guid guestId, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Events);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var row = await db.InquiryGuests.FirstOrDefaultAsync(g => g.Id == guestId, ct);

        if (row is null)
            return "Ese invitado ya no está en la lista.";

        db.InquiryGuests.Remove(row);
        await db.SaveChangesAsync(ct);

        return null;
    }

    private static EventGuest ToModel(E.InquiryGuest row) => new(
        row.Id,
        row.InquiryId,
        row.Name,
        row.Kind,
        row.Notes,
        row.SortOrder)
    {
        ExtraAdults = row.ExtraAdults,
        ExtraMinors = row.ExtraMinors
    };

    /// <summary>
    /// Guarda y traduce el choque contra el índice único.
    /// </summary>
    private async Task<string?> CommitAsync(AppDbContext db, DateOnly date, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);

            return null;
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is Microsoft.Data.SqlClient.SqlException sql
                && sql.Number == UniqueIndexViolation)
        {
            _log.LogWarning(ex, "Choque de eventos el {Fecha} al guardar.", date);

            var winner = await WeddingClashAsync(date, ct: ct);

            return winner?.Message
                ?? "Otro evento acaba de apartar esa fecha.";
        }
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// El mensaje cordial que se copia para responderle al cliente.
    /// </summary>
    public static string Summary(InquiryRow row)
    {
        var text = new StringBuilder();

        text.Append("Hola ").Append(FirstName(row.ClientName)).AppendLine(", ¡gracias por escribirnos!");
        text.AppendLine();
        text.Append("Recibimos tu solicitud de ")
            .Append(row.TypeLabel.ToLower(InquiryRow.Culture))
            .Append(" para el ").Append(row.DateLabel)
            .Append(", con ").Append(row.EstimatedGuests)
            .AppendLine(row.EstimatedGuests == 1 ? " persona." : " personas.");
        text.AppendLine();

        text.AppendLine(row.Status switch
        {
            InquiryStatus.Confirmed =>
                "Tu fecha ya está confirmada y reservada a tu nombre. En breve te compartimos los siguientes pasos.",
            InquiryStatus.InReview =>
                "Estamos revisando la disponibilidad y te confirmamos muy pronto.",
            InquiryStatus.Discarded =>
                "Por ahora no podemos atender esa fecha, pero con gusto buscamos otra que te acomode.",
            _ =>
                "Ya la tenemos en nuestras manos y te respondemos a la brevedad."
        });

        if (row.AssignedToName is { } coordinator)
        {
            text.AppendLine();
            text.Append("Tu coordinador asignado es ").Append(coordinator).AppendLine(".");
        }

        text.AppendLine();
        text.Append("Un saludo.");

        return text.ToString();
    }

    private static string FirstName(string full) =>
        full.Split(' ', StringSplitOptions.RemoveEmptyEntries) is { Length: > 0 } parts
            ? parts[0]
            : full;

    /// <summary>
    /// La propiedad en la que se escribe.
    /// </summary>
    private async Task<Guid> PropertyIdAsync(AppDbContext db, CancellationToken ct)
    {
        if (_tenant.PropertyId is { } mine)
            return mine;

        return await db.Properties.AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => p.Id)
            .FirstAsync(ct);
    }
}
