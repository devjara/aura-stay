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
/// <remarks>
/// <para>
/// <b>El aislamiento no está aquí.</b> <c>events.PrivateEventInquiries</c>
/// lleva filtro global por propiedad en <see cref="AppDbContext"/>, así que
/// ninguna lectura nombra <c>PropertyId</c>. Al escribir sí hace falta, y
/// sale de <see cref="ITenantContext"/>.
/// </para>
/// <para>
/// <b>Una boda confirmada por día la impone la base, no esta clase.</b> La
/// tabla tiene un índice único filtrado
/// (<c>UX_PrivateEventInquiries_OneWeddingPerDay</c>, sobre
/// <c>PropertyId + DesiredDate</c> cuando <c>BlocksWeddingDate = 1</c> y el
/// estado es <c>confirmed</c>). La comprobación previa de este servicio
/// existe para poder dar un mensaje con el nombre de la otra boda; la que de
/// verdad impide el choque es la de SQL, y por eso el guardado también
/// atrapa la violación del índice: entre la comprobación y el
/// <c>SaveChanges</c> cabe otro coordinador confirmando la misma fecha.
/// </para>
/// <para>
/// <b>Solo leads.</b> Aquí se recibe, se sigue y se confirma o se descarta
/// una solicitud. Ni banquetes, ni cotizador de platillos, ni facturación.
/// </para>
/// </remarks>
public sealed class LeadService
{
    /// <summary>Lo que SQL Server devuelve al chocar contra un índice único.</summary>
    private const int UniqueIndexViolation = 2601;

    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ILogger<LeadService> _log;

    public LeadService(AppDbContext db, ITenantContext tenant, ILogger<LeadService> log)
    {
        _db = db;
        _tenant = tenant;
        _log = log;
    }

    public DateOnly Today { get; } = DateOnly.FromDateTime(DateTime.Today);

    // ───────────────────────── Lecturas ─────────────────────────

    /// <summary>
    /// Toda la bandeja, de la fecha más próxima a la más lejana.
    /// </summary>
    /// <remarks>
    /// Sin paginar: el tablero necesita el conjunto entero para contar cada
    /// columna, y la tira de indicadores para contar sobre el total.
    /// </remarks>
    public async Task<IReadOnlyList<InquiryRow>> AllAsync(CancellationToken ct = default) =>
        await (
            from i in _db.PrivateEventInquiries.AsNoTracking()
            join u in _db.Users.AsNoTracking() on i.AssignedToUserId equals u.Id into assigned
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
                i.CreatedAtUtc))
            .ToListAsync(ct);

    /// <summary>
    /// Quién puede llevar una solicitud.
    /// </summary>
    /// <remarks>
    /// Salen de <c>auth.Users</c> porque <c>AssignedToUserId</c> es una clave
    /// foránea contra esa tabla: una lista de nombres escrita aparte no se
    /// podría guardar. Solo los activos; las cuentas dadas de baja no reciben
    /// trabajo nuevo.
    /// </remarks>
    public async Task<IReadOnlyList<Coordinator>> CoordinatorsAsync(CancellationToken ct = default) =>
        await _db.Users.AsNoTracking()
            .Where(u => u.IsActive)
            .Where(u => _tenant.IsSuperAdmin || u.PropertyId == _tenant.PropertyId)
            .OrderBy(u => u.FullName)
            .Select(u => new Coordinator(u.Id, u.FullName))
            .ToListAsync(ct);

    /// <summary>
    /// La boda confirmada que ya ocupa esa fecha, si la hay.
    /// </summary>
    /// <remarks>
    /// <paramref name="excludeId"/> deja fuera la solicitud que se está
    /// editando: una boda ya confirmada no choca consigo misma al guardar un
    /// cambio de teléfono.
    /// </remarks>
    public async Task<WeddingClash?> WeddingClashAsync(
        DateOnly date,
        Guid? excludeId = null,
        CancellationToken ct = default) =>
        await _db.PrivateEventInquiries.AsNoTracking()
            .Where(i => i.BlocksWeddingDate
                && i.Status == InquiryStatus.Confirmed
                && i.DesiredDate == date
                && (excludeId == null || i.Id != excludeId))
            .Select(i => new WeddingClash(i.Id, i.Title, i.DesiredDate))
            .FirstOrDefaultAsync(ct);

    // ───────────────────────── Escrituras ─────────────────────────

    /// <summary>
    /// Guarda la solicitud. Devuelve el error, o <c>null</c> si fue bien.
    /// </summary>
    public async Task<string?> SaveAsync(InquiryDraft draft, CancellationToken ct = default)
    {
        if (Validate(draft) is { } invalid)
            return invalid;

        if (await ClashMessageAsync(draft, ct) is { } clash)
            return clash;

        var title = draft.Title.Trim();
        var clientName = draft.ClientName.Trim();
        var email = draft.ClientEmail.Trim();
        var phone = Clean(draft.ClientPhone);
        var notes = Clean(draft.Notes);

        if (draft.Id is { } id)
        {
            var entity = await _db.PrivateEventInquiries.FirstOrDefaultAsync(i => i.Id == id, ct);

            if (entity is null)
                return "Esa solicitud ya no existe.";

            entity.Title = title;
            entity.EventType = draft.EventType;
            entity.DesiredDate = draft.DesiredDate;
            entity.EstimatedGuests = draft.EstimatedGuests;
            entity.ClientName = clientName;
            entity.ClientEmail = email;
            entity.ClientPhone = phone;
            entity.Notes = notes;
            entity.BlocksWeddingDate = draft.BlocksWeddingDate;
            entity.Status = draft.Status;
            entity.AssignedToUserId = draft.AssignedToUserId;
        }
        else
        {
            _db.PrivateEventInquiries.Add(new E.PrivateEventInquiry
            {
                Id = Guid.NewGuid(),
                PropertyId = await PropertyIdAsync(ct),
                Title = title,
                EventType = draft.EventType,
                DesiredDate = draft.DesiredDate,
                EstimatedGuests = draft.EstimatedGuests,
                ClientName = clientName,
                ClientEmail = email,
                ClientPhone = phone,
                Notes = notes,
                BlocksWeddingDate = draft.BlocksWeddingDate,
                Status = draft.Status,
                AssignedToUserId = draft.AssignedToUserId,
                CreatedAtUtc = DateTime.UtcNow
            });
        }

        return await CommitAsync(draft.DesiredDate, ct);
    }

    /// <summary>
    /// Cambia el estado. Devuelve el error, o <c>null</c> si fue bien.
    /// </summary>
    /// <remarks>
    /// Es el camino del tablero y del selector del detalle, no del formulario
    /// completo, así que vuelve a comprobar la exclusividad por su cuenta:
    /// mover una tarjeta a «Confirmada» puede chocar igual que guardarla.
    /// </remarks>
    public async Task<string?> SetStatusAsync(
        Guid id,
        InquiryStatus status,
        CancellationToken ct = default)
    {
        var entity = await _db.PrivateEventInquiries.FirstOrDefaultAsync(i => i.Id == id, ct);

        if (entity is null)
            return "Esa solicitud ya no existe.";

        if (status == InquiryStatus.Confirmed && entity.BlocksWeddingDate
            && await WeddingClashAsync(entity.DesiredDate, id, ct) is { } clash)
        {
            return clash.Message;
        }

        entity.Status = status;

        return await CommitAsync(entity.DesiredDate, ct);
    }

    public async Task<string?> AssignAsync(
        Guid id,
        Guid? coordinatorId,
        CancellationToken ct = default)
    {
        var entity = await _db.PrivateEventInquiries.FirstOrDefaultAsync(i => i.Id == id, ct);

        if (entity is null)
            return "Esa solicitud ya no existe.";

        entity.AssignedToUserId = coordinatorId;

        await _db.SaveChangesAsync(ct);

        return null;
    }

    // ───────────────────── Lista de invitados ─────────────────────

    /// <summary>
    /// Los invitados con nombre de una solicitud, con su recuento.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Devuelve también <c>EstimatedGuests</c> porque el recuento no tiene
    /// sentido sin él: «12 invitados» no dice nada, «12 de 90» dice todo lo
    /// que el coordinador necesita saber al abrir la ficha.
    /// </para>
    /// <para>
    /// <b>El aislamiento tampoco está aquí</b>, aunque la tabla no tenga
    /// <c>PropertyId</c>: <c>events.InquiryGuests</c> lleva filtro global
    /// navegando a su solicitud, que es la segunda excepción a la regla de no
    /// navegar en un filtro. Está explicada en <c>AppDbContext</c>.
    /// </para>
    /// </remarks>
    public async Task<GuestRoster> GuestsAsync(Guid inquiryId, CancellationToken ct = default)
    {
        var inquiry = await _db.PrivateEventInquiries
            .AsNoTracking()
            .Where(i => i.Id == inquiryId)
            .Select(i => new { i.EstimatedGuests })
            .FirstOrDefaultAsync(ct);

        if (inquiry is null)
            return GuestRoster.Empty;

        var rows = await _db.InquiryGuests
            .AsNoTracking()
            .Where(g => g.InquiryId == inquiryId)
            .OrderBy(g => g.SortOrder)
            .ThenBy(g => g.Id)
            .ToListAsync(ct);

        return new GuestRoster([.. rows.Select(ToModel)], inquiry.EstimatedGuests);
    }

    /// <summary>
    /// Añade un invitado al final de la lista.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>No se compara con <c>EstimatedGuests</c>.</b> Capturar el invitado
    /// 91 de una boda estimada en 90 no es un error: la estimación salió del
    /// primer correo y la lista es la realidad. La ficha lo dice —«3 más de
    /// lo estimado»— y no lo impide, porque quien lleva el evento sabe mejor
    /// que la tabla cuánta gente va.
    /// </para>
    /// <para>
    /// <b>Tampoco se comprueba que el nombre sea único.</b> En una boda hay
    /// dos «María García», y rechazar el segundo obligaría a inventarle un
    /// apellido falso para poder apuntarlo.
    /// </para>
    /// </remarks>
    public async Task<string?> AddGuestAsync(
        Guid inquiryId,
        string name,
        EventGuestKind kind,
        string? notes,
        CancellationToken ct = default)
    {
        if (Validate(name, notes) is { } problem)
            return problem;

        var exists = await _db.PrivateEventInquiries.AnyAsync(i => i.Id == inquiryId, ct);

        if (!exists)
            return "Esa solicitud ya no existe.";

        // El siguiente hueco de orden, para que la lista conserve el orden de
        // captura aunque se haya borrado alguno por el medio.
        var nextOrder = await _db.InquiryGuests
            .Where(g => g.InquiryId == inquiryId)
            .Select(g => (int?)g.SortOrder)
            .MaxAsync(ct) ?? 0;

        _db.InquiryGuests.Add(new E.InquiryGuest
        {
            Id = Guid.NewGuid(),
            InquiryId = inquiryId,
            Name = name.Trim(),
            Kind = kind,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            SortOrder = nextOrder + 1
        });

        await _db.SaveChangesAsync(ct);

        _log.LogInformation(
            "Invitado añadido a la solicitud {Solicitud}: {Clase}.", inquiryId, kind);

        return null;
    }

    /// <summary>Guarda cambios en un invitado ya capturado.</summary>
    public async Task<string?> UpdateGuestAsync(
        Guid guestId,
        string name,
        EventGuestKind kind,
        string? notes,
        CancellationToken ct = default)
    {
        if (Validate(name, notes) is { } problem)
            return problem;

        var row = await _db.InquiryGuests.FirstOrDefaultAsync(g => g.Id == guestId, ct);

        if (row is null)
            return "Ese invitado ya no está en la lista.";

        row.Name = name.Trim();
        row.Kind = kind;
        row.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        await _db.SaveChangesAsync(ct);

        return null;
    }

    /// <summary>
    /// Quita un invitado de la lista.
    /// </summary>
    /// <remarks>
    /// Borrado físico y sin confirmación en dos pasos, al revés que un cupón
    /// o un extra: una fila aquí no la referencia nada y volver a teclear un
    /// nombre cuesta tres segundos. Pedir confirmación para cada uno
    /// convertiría en un suplicio corregir una lista de noventa.
    /// </remarks>
    public async Task<string?> RemoveGuestAsync(Guid guestId, CancellationToken ct = default)
    {
        var row = await _db.InquiryGuests.FirstOrDefaultAsync(g => g.Id == guestId, ct);

        if (row is null)
            return "Ese invitado ya no está en la lista.";

        _db.InquiryGuests.Remove(row);
        await _db.SaveChangesAsync(ct);

        return null;
    }

    /// <summary>Lo que impide guardar un invitado, o <c>null</c> si todo va bien.</summary>
    private static string? Validate(string name, string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "El nombre del invitado es obligatorio.";

        if (name.Trim().Length > 150)
            return "El nombre no puede pasar de 150 caracteres.";

        if (notes is { Length: > 0 } && notes.Trim().Length > 200)
            return "La nota no puede pasar de 200 caracteres.";

        return null;
    }

    private static EventGuest ToModel(E.InquiryGuest row) => new(
        row.Id,
        row.InquiryId,
        row.Name,
        row.Kind,
        row.Notes,
        row.SortOrder);

    public async Task<RsvpShare?> RsvpShareAsync(Guid inquiryId, CancellationToken ct = default)
    {
        var inquiry = await _db.PrivateEventInquiries.AsNoTracking()
            .Where(i => i.Id == inquiryId)
            .Select(i => new { i.Id, i.Title, i.ClientName, i.ClientPhone })
            .FirstOrDefaultAsync(ct);
        if (inquiry is null) return null;
        var code = inquiry.Id.ToString("N").ToUpperInvariant();
        var hotel = await _db.Properties.AsNoTracking()
            .Where(p => p.Id == _tenant.PropertyId && p.WhatsAppEnabled)
            .Select(p => p.WhatsAppNumber).FirstOrDefaultAsync(ct);
        var digits = InputSanitizer.Digits(hotel);
        if (digits.Length is < 8 or > 15) return new RsvpShare(code, null, null);
        var invite = $"Hola, escribo por {inquiry.Title}.\nCódigo: {code}\nMi respuesta es: ";
        var guestLink = $"https://wa.me/{digits}?text={Uri.EscapeDataString(invite)}";
        var clientDigits = InquiryRow.WhatsAppDigitsOf(inquiry.ClientPhone);
        var message = $"Hola {inquiry.ClientName}, comparte este enlace con tus invitados para que respondan sí, no o aún no lo decido:\n\n{guestLink}";
        var clientLink = clientDigits.Length > 0
            ? $"https://wa.me/{clientDigits}?text={Uri.EscapeDataString(message)}" : null;
        return new RsvpShare(code, guestLink, clientLink);
    }

    /// <summary>
    /// Guarda y traduce el choque contra el índice único.
    /// </summary>
    /// <remarks>
    /// Sin esto, dos coordinadores confirmando la misma fecha a la vez verían
    /// una pantalla de error con la traza de SQL: la comprobación previa pasa
    /// en los dos, y es el <c>SaveChanges</c> del segundo el que revienta.
    /// </remarks>
    private async Task<string?> CommitAsync(DateOnly date, CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);

            return null;
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is Microsoft.Data.SqlClient.SqlException sql
                && sql.Number == UniqueIndexViolation)
        {
            _log.LogWarning(ex, "Choque de bodas el {Fecha} al guardar.", date);

            // Se relee para nombrar la boda que ganó la carrera.
            var winner = await WeddingClashAsync(date, ct: ct);

            return winner?.Message
                ?? "Otra boda acaba de confirmarse para esa fecha. Solo se permite una por día.";
        }
    }

    private async Task<string?> ClashMessageAsync(InquiryDraft draft, CancellationToken ct)
    {
        if (!draft.BlocksWeddingDate || draft.Status != InquiryStatus.Confirmed)
            return null;

        return (await WeddingClashAsync(draft.DesiredDate, draft.Id, ct))?.Message;
    }

    private static string? Validate(InquiryDraft draft)
    {
        if (string.IsNullOrWhiteSpace(draft.Title))
            return "La solicitud necesita un título.";

        if (string.IsNullOrWhiteSpace(draft.ClientName))
            return "Falta el nombre del cliente.";

        if (string.IsNullOrWhiteSpace(draft.ClientEmail))
            return "Falta el correo del cliente.";

        // Comprobación a ras de suelo: que tenga arroba y algo a cada lado.
        // Validar correos a fondo con una expresión regular rechaza
        // direcciones válidas y deja pasar otras que no lo son; quien dice si
        // existe es el mensaje que se le mande.
        var at = draft.ClientEmail.Trim().IndexOf('@');

        if (at < 1 || at == draft.ClientEmail.Trim().Length - 1)
            return "El correo del cliente no parece una dirección válida.";

        // La base tiene CK_PrivateEventInquiries_Guests con lo mismo; aquí se
        // comprueba para poder decirlo en español en vez de reventar.
        if (draft.EstimatedGuests < 1)
            return "Los invitados estimados tienen que ser al menos 1.";

        return null;
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// El mensaje cordial que se copia para responderle al cliente.
    /// </summary>
    /// <remarks>
    /// Se arma aquí y no en el componente porque es texto de negocio, y sale
    /// en el idioma y con el tono con el que esta casa contesta. Sin importes
    /// ni promesas: la solicitud todavía no es una cotización.
    /// </remarks>
    public static string Summary(InquiryRow row)
    {
        var text = new StringBuilder();

        text.Append("Hola ").Append(FirstName(row.ClientName)).AppendLine(", ¡gracias por escribirnos!");
        text.AppendLine();
        text.Append("Recibimos tu solicitud de ")
            .Append(EventTypeText.Label(row.EventType).ToLower(InquiryRow.Culture))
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
    /// <remarks>
    /// Un SuperAdmin no tiene propiedad activa, así que se toma la primera en
    /// vez de inventar una.
    /// </remarks>
    private async Task<Guid> PropertyIdAsync(CancellationToken ct)
    {
        if (_tenant.PropertyId is { } mine)
            return mine;

        return await _db.Properties.AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => p.Id)
            .FirstAsync(ct);
    }
}
