using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Email;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Admin.Roles.Models;
using AuraStay.Web.Features.Restaurant.TableService.Services;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Notifications.Center.Services;

/// <summary>Una persona del equipo que recibe un aviso por correo.</summary>
public sealed record StaffRecipient(Guid Id, string Name, string Email);

/// <summary>
/// A quién va el correo de cada aviso, sin base de datos: a quien, por su perfil, ve el módulo del tema.
/// </summary>
public static class StaffEmailRules
{
    public const string NoRecipientsMessage = "Nadie con correo tiene un perfil que vea este tema.";

    /// <summary>El módulo de cada evento del catálogo. Lo de Atención al huésped va con Reservas, que es el permiso que pide su pantalla.</summary>
    public static string ModuleOf(string eventKey) => eventKey switch
    {
        _ when eventKey.StartsWith("booking.", StringComparison.Ordinal) => ModuleAccess.Bookings,
        "daily.summary" => ModuleAccess.Bookings,
        "nights.empty" or "local.events" => ModuleAccess.Pricing,
        _ when eventKey.StartsWith("guestcare.", StringComparison.Ordinal) => ModuleAccess.Bookings,
        _ when eventKey.StartsWith("payment.", StringComparison.Ordinal) || eventKey.StartsWith("invoicing.", StringComparison.Ordinal) => ModuleAccess.Payments,
        _ when eventKey.StartsWith("ical.", StringComparison.Ordinal) => ModuleAccess.Ical,
        _ when eventKey.StartsWith("events.", StringComparison.Ordinal) => ModuleAccess.Events,
        TableAlerts.OrderSent => ModuleAccess.Kitchen,
        _ when eventKey.StartsWith("restaurant.", StringComparison.Ordinal) => ModuleAccess.Restaurant,
        "ops.unit_ready" or "ops.housekeeping_requested" => ModuleAccess.Units,
        "ops.supply_low" => ModuleAccess.Supplies,
        "ops.luggage_updated" => ModuleAccess.Luggage,
        "ops.lost_item_found" or "ops.storage_expiring" => ModuleAccess.LostProperty,
        _ => ModuleAccess.Notifications
    };

    /// <summary>El nombre corto del módulo, como lo ve la gente en Usuarios y roles.</summary>
    public static string ModuleName(string module) =>
        AccessCatalog.Modules.FirstOrDefault(m => m.Key == module)?.ShortName ?? module;

    /// <summary>Quienes ven el módulo, una vez por dirección.</summary>
    public static IReadOnlyList<StaffRecipient> Pick(IEnumerable<(StaffRecipient Person, UserGrants Grants)> people, string module) =>
    [
        .. people
            .Where(p => p.Grants.Allows(module, AccessLevel.View))
            .Select(p => p.Person)
            .DistinctBy(p => p.Email, StringComparer.OrdinalIgnoreCase)
    ];
}

/// <summary>
/// Manda por correo los avisos del panel a quien le tocan por su perfil, a través de la bandeja de salida. Cada consulta abre su propio contexto.
/// </summary>
public sealed class StaffAlertMailer(IDbContextFactory<AppDbContext> dbFactory, AccessGrantCache grants, EmailOutbox outbox)
{
    public const string Kind = "staff.alert";

    /// <summary>
    /// Las personas activas de la propiedad, con correo, cuyo perfil ve el módulo del evento. Sin el usuario del sistema ni el superadministrador.
    /// </summary>
    public async Task<IReadOnlyList<StaffRecipient>> RecipientsAsync(Guid propertyId, string eventKey, CancellationToken ct = default)
    {
        List<StaffRecipient> people;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            people = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.PropertyId == propertyId && u.IsActive && u.Email != null && u.Email != ""
                && u.Id != SystemIds.SystemUser && u.Role != UserRole.SuperAdmin)
            .OrderBy(u => u.FullName)
            .Select(u => new StaffRecipient(u.Id, u.FullName, u.Email!))
            .ToListAsync(ct);
        }

        var withGrants = new List<(StaffRecipient, UserGrants)>(people.Count);

        foreach (var person in people)
            withGrants.Add((person, await grants.ForUserAsync(person.Id)));

        return StaffEmailRules.Pick(withGrants, StaffEmailRules.ModuleOf(eventKey));
    }

    /// <summary>La persona a la que va un aviso dirigido, si sigue activa y su perfil ve el tema; si no, <c>null</c> y el aviso es de todos.</summary>
    public async Task<StaffRecipient?> TargetAsync(Guid propertyId, string eventKey, Guid? userId, CancellationToken ct = default)
    {
        if (userId is not { } id)
            return null;

        StaffRecipient? person;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            person = await db.Users.IgnoreQueryFilters().AsNoTracking()
                .Where(u => u.Id == id && u.PropertyId == propertyId && u.IsActive)
                .Select(u => new StaffRecipient(u.Id, u.FullName, u.Email ?? ""))
                .FirstOrDefaultAsync(ct);
        }

        return person is not null && (await grants.ForUserAsync(id)).Allows(StaffEmailRules.ModuleOf(eventKey), AccessLevel.View) ? person : null;
    }

    /// <summary>Solo quien prueba el evento desde Notificaciones, si tiene correo: una prueba no se le manda a todo el equipo.</summary>
    public async Task<IReadOnlyList<StaffRecipient>> TesterAsync(Guid propertyId, Guid? userId, CancellationToken ct = default)
    {
        if (userId is not { } id)
            return [];

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.Id == id && u.PropertyId == propertyId && u.IsActive && u.Email != null && u.Email != "")
            .Select(u => new StaffRecipient(u.Id, u.FullName, u.Email!))
            .ToListAsync(ct);
    }

    /// <summary>Deja en la bandeja un correo por persona.</summary>
    public async Task SendAsync(Guid propertyId, IReadOnlyList<StaffRecipient> recipients, string eventKey, string title,
        string message, string? code, string destination, Guid? relatedId, CancellationToken ct = default)
    {
        if (recipients.Count == 0)
            return;

        var brand = await outbox.BrandAsync(propertyId, ct);
        var link = outbox.Link(destination);
        var module = StaffEmailRules.ModuleName(StaffEmailRules.ModuleOf(eventKey));

        foreach (var person in recipients)
        {
            await outbox.EnqueueAsync(propertyId, Kind, person.Email, person.Name,
                EmailTemplates.StaffAlert(brand, person.Name, title, message, code, link, module), relatedId, ct: ct);
        }
    }
}
