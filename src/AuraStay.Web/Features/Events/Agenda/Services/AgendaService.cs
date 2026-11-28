using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Events.Agenda.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Events.Agenda.Services;

/// <summary>
/// La agenda pública del resort, contra SQL Server.
/// </summary>
/// <remarks>
/// <para>
/// <b>El aislamiento no está aquí.</b> <c>events.ResortActivities</c> lleva
/// filtro global por propiedad en <see cref="AppDbContext"/>, así que ninguna
/// lectura de este archivo nombra <c>PropertyId</c>. Al escribir sí hace
/// falta, y sale de <see cref="ITenantContext"/>.
/// </para>
/// <para>
/// <b>Nace contra la base y no contra un mock.</b> La tabla existe con todas
/// sus columnas —título, fecha, horas, ubicación, cupo y publicada— desde la
/// migración inicial, así que montar un almacén en memoria sería inventar una
/// copia paralela de algo que ya está guardado, y luego migrarla.
/// </para>
/// <para>
/// <b>Solo la agenda pública.</b> Las bodas y los eventos privados viven en
/// <c>events.PrivateEventInquiries</c>, que es una bandeja de solicitudes con
/// cliente, presupuesto y seguimiento. Aquí no se mezclan: lo de esta tabla
/// es lo que el huésped ve publicado.
/// </para>
/// </remarks>
public sealed class AgendaService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ILogger<AgendaService> _log;

    public AgendaService(AppDbContext db, ITenantContext tenant, ILogger<AgendaService> log)
    {
        _db = db;
        _tenant = tenant;
        _log = log;
    }

    /// <summary>El día de hoy, fijado al construir el servicio.</summary>
    public DateOnly Today { get; } = DateOnly.FromDateTime(DateTime.Today);

    // ───────────────────────── Lecturas ─────────────────────────

    /// <summary>
    /// Toda la agenda, en orden de calendario.
    /// </summary>
    /// <remarks>
    /// Sin filtro y sin paginar: la pantalla necesita el conjunto entero para
    /// la tira de indicadores y para poder saltar a cualquier semana sin
    /// volver a consultar. Son decenas de filas por mes.
    /// </remarks>
    public async Task<IReadOnlyList<ActivityRow>> AllAsync(CancellationToken ct = default) =>
        await _db.ResortActivities
            .AsNoTracking()
            .OrderBy(a => a.ActivityDate)
            .ThenBy(a => a.StartTime)
            .ThenBy(a => a.Title)
            .Select(a => new ActivityRow(
                a.Id,
                a.Title,
                a.Description,
                a.ActivityDate,
                a.StartTime,
                a.EndTime,
                a.Location,
                a.Capacity,
                a.IsPublished))
            .ToListAsync(ct);

    /// <summary>
    /// Las ubicaciones ya usadas, para el desplegable y las sugerencias.
    /// </summary>
    /// <remarks>
    /// Salen de los datos y no de una lista fija: el resort abre sitios
    /// nuevos, y una lista escrita a mano empieza a mentir el día que alguien
    /// programa algo en un lugar que no está en ella.
    /// </remarks>
    public async Task<IReadOnlyList<string>> LocationsAsync(CancellationToken ct = default) =>
        await _db.ResortActivities
            .AsNoTracking()
            .Where(a => a.Location != null && a.Location != "")
            .Select(a => a.Location!)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(ct);

    // ───────────────────────── Escrituras ─────────────────────────

    /// <summary>
    /// Guarda la actividad. Devuelve el error, o <c>null</c> si fue bien.
    /// </summary>
    /// <remarks>
    /// Al crear puede dar de alta varias de golpe: una por cada día marcado
    /// en «repetir». Al editar se ignora la repetición, porque convertir una
    /// actividad en siete al guardar un cambio de hora no es lo que nadie
    /// espera de un botón que dice «Guardar cambios».
    /// </remarks>
    public async Task<string?> SaveAsync(ActivityDraft draft, CancellationToken ct = default)
    {
        var title = (draft.Title ?? "").Trim();

        if (title.Length == 0)
            return "La actividad necesita un título.";

        if (draft.EndTime is { } end && end <= draft.StartTime)
            return "La hora de fin tiene que ser posterior a la de inicio.";

        if (draft.Capacity is { } cap && cap < 1)
            return "El cupo tiene que ser de al menos una persona.";

        var location = string.IsNullOrWhiteSpace(draft.Location) ? null : draft.Location.Trim();
        var description = string.IsNullOrWhiteSpace(draft.Description) ? null : draft.Description.Trim();

        if (draft.Id is { } id)
        {
            var entity = await _db.ResortActivities.FirstOrDefaultAsync(a => a.Id == id, ct);

            if (entity is null)
                return "Esa actividad ya no existe.";

            entity.Title = title;
            entity.Description = description;
            entity.ActivityDate = draft.Date;
            entity.StartTime = draft.StartTime;
            entity.EndTime = draft.EndTime;
            entity.Location = location;
            entity.Capacity = draft.Capacity;
            entity.IsPublished = draft.IsPublished;

            await _db.SaveChangesAsync(ct);

            return null;
        }

        var propertyId = await PropertyIdAsync(ct);

        foreach (var date in DatesFor(draft))
        {
            _db.ResortActivities.Add(new E.ResortActivity
            {
                Id = Guid.NewGuid(),
                PropertyId = propertyId,
                Title = title,
                Description = description,
                ActivityDate = date,
                StartTime = draft.StartTime,
                EndTime = draft.EndTime,
                Location = location,
                Capacity = draft.Capacity,
                IsPublished = draft.IsPublished
            });
        }

        await _db.SaveChangesAsync(ct);

        return null;
    }

    /// <summary>
    /// Las fechas en las que se da de alta un alta nueva.
    /// </summary>
    /// <remarks>
    /// La de la propia actividad, más la de cada día marcado dentro de su
    /// misma semana. El día propio se añade siempre y las fechas se
    /// deduplican: marcar el día que ya tiene la actividad no debe crear dos
    /// clases a la misma hora en el mismo sitio.
    /// </remarks>
    public static IReadOnlyList<DateOnly> DatesFor(ActivityDraft draft)
    {
        var dates = new SortedSet<DateOnly> { draft.Date };

        if (draft.RepeatOn.Count == 0)
            return [.. dates];

        var monday = AgendaWeek.Of(draft.Date).Monday;

        foreach (var day in draft.RepeatOn)
        {
            var offset = ((int)day + 6) % 7;

            dates.Add(monday.AddDays(offset));
        }

        return [.. dates];
    }

    /// <summary>
    /// Copia la actividad al día siguiente, como borrador.
    /// </summary>
    /// <remarks>
    /// Sin publicar y un día después a propósito: duplicar sirve para repetir
    /// una clase, y una copia publicada encima de la original dejaría dos
    /// actividades idénticas a la vista del huésped hasta que alguien
    /// corrigiera la fecha.
    /// </remarks>
    public async Task<string?> DuplicateAsync(Guid id, CancellationToken ct = default)
    {
        var source = await _db.ResortActivities.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == id, ct);

        if (source is null)
            return "Esa actividad ya no existe.";

        _db.ResortActivities.Add(new E.ResortActivity
        {
            Id = Guid.NewGuid(),
            PropertyId = source.PropertyId,
            Title = source.Title,
            Description = source.Description,
            ActivityDate = source.ActivityDate.AddDays(1),
            StartTime = source.StartTime,
            EndTime = source.EndTime,
            Location = source.Location,
            Capacity = source.Capacity,
            IsPublished = false
        });

        await _db.SaveChangesAsync(ct);

        return null;
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await _db.ResortActivities.FirstOrDefaultAsync(a => a.Id == id, ct);

        if (entity is null)
            return;

        // Borrado físico: la tabla no tiene marca de borrado y una actividad
        // no cuelga de nada —ni reservas, ni cobros—, así que no hay historial
        // que preservar.
        _db.ResortActivities.Remove(entity);

        await _db.SaveChangesAsync(ct);
    }

    public async Task SetPublishedAsync(Guid id, bool published, CancellationToken ct = default)
    {
        var entity = await _db.ResortActivities.FirstOrDefaultAsync(a => a.Id == id, ct);

        if (entity is null)
            return;

        entity.IsPublished = published;

        await _db.SaveChangesAsync(ct);

        _log.LogInformation(
            "Actividad {Id} {Estado} en la web.", id, published ? "publicada" : "oculta");
    }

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
