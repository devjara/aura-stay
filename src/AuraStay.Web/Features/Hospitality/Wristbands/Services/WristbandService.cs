using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Wristbands.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Hospitality.Wristbands.Services;

/// <summary>
/// Pone y devuelve pulseras de una estancia. La pulsera sale del inventario de
/// tags de Dispositivos y no puede estar a la vez en otra estancia ni en un
/// folio de equipaje.
/// </summary>
public sealed class WristbandService(
    IDbContextFactory<AppDbContext> factory,
    ITenantContext tenant,
    SessionUser user,
    PrincipalAccessor principal,
    IAuthorizationService authorization,
    ILogger<WristbandService> log)
{
    public const string NoEditMessage = "Tu perfil puede ver las reservas pero no ponerles pulseras.";

    /// <summary>Las pulseras de una estancia; <c>null</c> si no es de la propiedad de la sesión.</summary>
    public async Task<StayWristbands?> GetAsync(Guid bookingId, CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await StateAsync(db, propertyId, bookingId, await CanEditAsync(), ct);
    }

    /// <summary>La propiedad tiene pulseras en el inventario; si no, las pantallas no hablan de ellas.</summary>
    public async Task<bool> UsesAsync(CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId) return false;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.LuggageTags.AnyAsync(t => t.PropertyId == propertyId && t.Kind == TagKind.Wristband, ct);
    }

    /// <summary>
    /// Si la llegada o la salida pasan por el paso de pulseras: la llegada,
    /// cuando la propiedad tiene pulseras; la salida, cuando hay alguna puesta.
    /// </summary>
    public async Task<bool> NeedsStepAsync(Guid bookingId, bool checkingOut, CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId) return false;
        await using var db = await factory.CreateDbContextAsync(ct);
        return checkingOut
            ? await db.WristbandAssignments.AnyAsync(a => a.BookingId == bookingId && a.PropertyId == propertyId && a.ReturnedAtUtc == null, ct)
            : await db.LuggageTags.AnyAsync(t => t.PropertyId == propertyId && t.Kind == TagKind.Wristband, ct);
    }

    /// <summary>
    /// Pone a alguien de la estancia la pulsera leída: el UID que teclea el
    /// lector o el código impreso.
    /// </summary>
    public async Task<WristbandResult> AssignAsync(Guid bookingId, string read, Guid? bookingGuestId = null, CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId) return new(false, "No hay una propiedad en esta sesión.", null);
        if (!await CanEditAsync()) return new(false, NoEditMessage, null);

        await using var db = await factory.CreateDbContextAsync(ct);
        var booking = await db.Bookings.AsNoTracking()
            .Where(b => b.Id == bookingId && b.PropertyId == propertyId)
            .Select(b => new { b.Id, b.BookingCode, b.Status })
            .FirstOrDefaultAsync(ct);
        if (booking is null) return new(false, "Esa reserva ya no existe.", null);

        async Task<WristbandResult> Fail(string message) => new(false, message, await StateAsync(db, propertyId, bookingId, true, ct));

        if (!WristbandRules.AcceptsWristbands(booking.Status))
            return await Fail("Solo se ponen pulseras a reservas confirmadas o en casa.");

        var shown = read.Trim();
        if (WristbandRules.Key(shown).Length == 0)
            return await Fail("Acerca la pulsera al lector o escribe su código.");

        var tags = await db.LuggageTags.AsNoTracking()
            .Where(t => t.PropertyId == propertyId)
            .Select(t => new { t.Id, t.Code, t.Uid, t.Kind, t.Condition })
            .ToListAsync(ct);
        var tag = tags.FirstOrDefault(t => WristbandRules.Matches(shown, t.Code, t.Uid));
        if (tag is null) return await Fail($"No hay una pulsera con «{shown}» en el inventario de Dispositivos.");
        if (tag.Kind != TagKind.Wristband) return await Fail($"{tag.Code} es un tag de equipaje, no una pulsera.");
        if (tag.Condition != TagCondition.Ok) return await Fail($"La pulsera {tag.Code} está marcada como {WristbandRules.Condition(tag.Condition)}.");

        var holder = await db.WristbandAssignments.AsNoTracking()
            .Where(a => a.LuggageTagId == tag.Id && a.ReturnedAtUtc == null)
            .Select(a => new { a.BookingId, Code = a.Booking!.BookingCode })
            .FirstOrDefaultAsync(ct);
        if (holder is not null)
            return await Fail(holder.BookingId == bookingId
                ? $"La pulsera {tag.Code} ya está puesta en esta estancia."
                : $"La pulsera {tag.Code} ya está puesta en la reserva {holder.Code}.");

        var luggage = await db.LuggageTickets.AsNoTracking()
            .Where(t => t.PropertyId == propertyId && t.DeliveredAtUtc == null && t.WristbandId == tag.Code)
            .Select(t => t.Code)
            .FirstOrDefaultAsync(ct);
        if (luggage is not null) return await Fail($"La pulsera {tag.Code} está en uso en el folio de equipaje {luggage}.");

        if (bookingGuestId is { } guestId)
        {
            var guest = await db.BookingGuests.AsNoTracking()
                .Where(g => g.Id == guestId && g.BookingId == bookingId)
                .Select(g => g.Name)
                .FirstOrDefaultAsync(ct);
            if (guest is null) return await Fail("Esa persona no es de esta estancia.");

            var worn = await db.WristbandAssignments.AsNoTracking()
                .Where(a => a.BookingGuestId == guestId && a.ReturnedAtUtc == null)
                .Select(a => a.Tag!.Code)
                .FirstOrDefaultAsync(ct);
            if (worn is not null) return await Fail($"{guest} ya lleva la pulsera {worn}.");
        }

        db.WristbandAssignments.Add(new E.WristbandAssignment
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            LuggageTagId = tag.Id,
            BookingId = bookingId,
            BookingGuestId = bookingGuestId,
            AssignedAtUtc = DateTime.UtcNow,
            AssignedByUserId = user.Id
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (SqlConflicts.IsDuplicate(ex))
        {
            log.LogWarning(ex, "Pulsera {Pulsera} para {Reserva}: otra sesión la puso antes.", tag.Code, booking.BookingCode);
            db.ChangeTracker.Clear();
            return await Fail($"La pulsera {tag.Code} se acaba de poner en otra estancia.");
        }

        log.LogInformation("Pulsera {Pulsera} puesta en la reserva {Reserva} por {Usuario}.", tag.Code, booking.BookingCode, user.Id?.ToString() ?? "sesión sin usuario");
        return new(true, $"Pulsera {tag.Code} puesta.", await StateAsync(db, propertyId, bookingId, true, ct));
    }

    /// <summary>Devuelve una pulsera puesta: queda libre en el inventario.</summary>
    public async Task<WristbandResult> ReturnAsync(Guid bookingId, Guid assignmentId, CancellationToken ct = default) =>
        await CloseAsync(bookingId, [assignmentId], [], ct);

    /// <summary>
    /// Cierra todas las pulseras de la estancia, como al registrar la salida.
    /// Las que no regresaron quedan cerradas y el tag se marca como extraviado.
    /// </summary>
    public async Task<WristbandResult> ReturnAllAsync(Guid bookingId, IReadOnlyCollection<Guid> lost, CancellationToken ct = default) =>
        await CloseAsync(bookingId, null, lost, ct);

    private async Task<WristbandResult> CloseAsync(Guid bookingId, IReadOnlyCollection<Guid>? only, IReadOnlyCollection<Guid> lost, CancellationToken ct)
    {
        if (tenant.PropertyId is not { } propertyId) return new(false, "No hay una propiedad en esta sesión.", null);
        if (!await CanEditAsync()) return new(false, NoEditMessage, null);

        await using var db = await factory.CreateDbContextAsync(ct);
        var open = await db.WristbandAssignments
            .Include(a => a.Tag)
            .Where(a => a.BookingId == bookingId && a.PropertyId == propertyId && a.ReturnedAtUtc == null)
            .ToListAsync(ct);
        if (only is not null) open = open.Where(a => only.Contains(a.Id)).ToList();
        if (open.Count == 0) return new(false, "No hay pulseras puestas que devolver.", await StateAsync(db, propertyId, bookingId, true, ct));

        var now = DateTime.UtcNow;
        foreach (var assignment in open)
        {
            assignment.ReturnedAtUtc = now;
            assignment.ReturnedByUserId = user.Id;
            if (lost.Contains(assignment.Id) && assignment.Tag is { } tag) tag.Condition = TagCondition.Lost;
        }
        await db.SaveChangesAsync(ct);

        var missing = open.Count(a => lost.Contains(a.Id));
        log.LogInformation("Reserva {Reserva}: {Devueltas} pulseras devueltas y {Extraviadas} extraviadas.", bookingId, open.Count - missing, missing);

        var message = missing == 0
            ? open.Count == 1 ? $"Pulsera {open[0].Tag?.Code} devuelta." : $"{open.Count} pulseras devueltas."
            : $"{open.Count - missing} devueltas y {missing} marcadas como extraviadas.";
        return new(true, message, await StateAsync(db, propertyId, bookingId, true, ct));
    }

    private async Task<bool> CanEditAsync() =>
        principal.Current is { } current
        && (await authorization.AuthorizeAsync(current, ModuleAccess.Policy(ModuleAccess.Bookings, AccessLevel.Edit))).Succeeded;

    private static async Task<StayWristbands?> StateAsync(AppDbContext db, Guid propertyId, Guid bookingId, bool canEdit, CancellationToken ct)
    {
        var booking = await db.Bookings.AsNoTracking()
            .Where(b => b.Id == bookingId && b.PropertyId == propertyId)
            .Select(b => new
            {
                b.BookingCode,
                b.Adults,
                b.Children,
                First = b.Guest != null ? b.Guest.FirstName : null,
                Last = b.Guest != null ? b.Guest.LastName : null
            })
            .FirstOrDefaultAsync(ct);
        if (booking is null) return null;

        var holder = $"{booking.First} {booking.Last}".Trim();
        if (holder.Length == 0) holder = "Titular";

        var companions = await db.BookingGuests.AsNoTracking()
            .Where(g => g.BookingId == bookingId)
            .OrderBy(g => g.SortOrder)
            .Select(g => new WristbandPerson(g.Id, g.Name, g.IsChild))
            .ToListAsync(ct);

        var people = new List<WristbandPerson> { new(null, holder, false) };
        people.AddRange(companions);
        var total = Math.Max(people.Count, booking.Adults + booking.Children);
        while (people.Count < total) people.Add(new WristbandPerson(null, $"Sin nombre {people.Count + 1}", false));

        var names = companions.ToDictionary(c => c.BookingGuestId!.Value, c => c.Name);
        var worn = await db.WristbandAssignments.AsNoTracking()
            .Where(a => a.BookingId == bookingId && a.ReturnedAtUtc == null)
            .OrderBy(a => a.AssignedAtUtc)
            .Select(a => new { a.Id, a.LuggageTagId, a.Tag!.Code, a.Tag.Uid, a.BookingGuestId, a.AssignedAtUtc })
            .ToListAsync(ct);

        var stock = await db.LuggageTags.AsNoTracking()
            .Where(t => t.PropertyId == propertyId && t.Kind == TagKind.Wristband)
            .Select(t => new { t.Id, t.Code, t.Condition })
            .ToListAsync(ct);
        var taken = await db.WristbandAssignments.AsNoTracking()
            .Where(a => a.PropertyId == propertyId && a.ReturnedAtUtc == null)
            .Select(a => a.LuggageTagId)
            .ToListAsync(ct);
        var inLuggage = await db.LuggageTickets.AsNoTracking()
            .Where(t => t.PropertyId == propertyId && t.DeliveredAtUtc == null && t.WristbandId != null)
            .Select(t => t.WristbandId!)
            .ToListAsync(ct);
        var free = stock.Count(t => t.Condition == TagCondition.Ok && !taken.Contains(t.Id)
            && !inLuggage.Contains(t.Code, StringComparer.OrdinalIgnoreCase));

        return new StayWristbands(
            bookingId,
            booking.BookingCode,
            stock.Count > 0,
            canEdit,
            free,
            people,
            worn.Select(w => new WristbandWorn(w.Id, w.LuggageTagId, w.Code, w.Uid, w.BookingGuestId,
                w.BookingGuestId is { } id && names.TryGetValue(id, out var name) ? name : holder, w.AssignedAtUtc)).ToList());
    }
}
