namespace AuraStay.Web.Features.Admin.Roles.Models;

public enum AccessCapability { View, Edit, Critical }

public sealed record StaffMemberRow
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public Guid RoleId { get; set; }
    /// <summary>Solo de ida: un PIN nuevo que guardar. El servicio real nunca lo devuelve, ni cifrado.</summary>
    public string Pin { get; set; } = "";

    /// <summary>Si tiene PIN guardado, sin decir cuál.</summary>
    public bool HasPin { get; init; }
    public bool AccessEnabled { get; set; } = true;
    public bool InvitationPending { get; set; }
    public bool IsOwner { get; init; }
    public bool IsCurrent { get; init; }
    public bool HasActiveSession { get; set; }
    public DateTime? LastAccessAtUtc { get; set; }
    public DateTime? InvitationSentAtUtc { get; set; }
    public bool Active => AccessEnabled && !InvitationPending;
    public bool Protected => IsOwner || IsCurrent;
    public string Status => !AccessEnabled ? "suspended" : InvitationPending ? "pending" : "active";
    public string StatusLabel => !AccessEnabled ? "Suspendido" : InvitationPending ? "Invitación pendiente" : "Activo";
    public string StatusColor => !AccessEnabled ? "danger" : InvitationPending ? "warning" : "success";
    public string Initials => AccessCatalog.Initials(Name);
    public string LastAccessLabel => InvitationPending ? "Sin ingresar" : AccessCatalog.LastAccess(LastAccessAtUtc);
}

public sealed record RoleProfileCard
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Color { get; set; } = "primary";
    public bool Protected { get; init; }
    public List<ModuleGrantRow> Permissions { get; set; } = [];
    public RoleProfileCard Copy() => this with { Permissions = Permissions.Select(x => x with { }).ToList() };
    public IReadOnlyList<string> VisibleModules => Permissions.Where(x => x.View).Select(x => AccessCatalog.Modules.FirstOrDefault(m => m.Key == x.Module)?.ShortName).OfType<string>().ToArray();
}

public sealed record ModuleGrantRow(string Module)
{
    public bool View { get; set; }
    public bool Edit { get; set; }
    public bool Critical { get; set; }
    public bool Get(AccessCapability capability) => capability switch { AccessCapability.View => View, AccessCapability.Edit => Edit, _ => Critical };
    public void Set(AccessCapability capability, bool enabled)
    {
        switch (capability) { case AccessCapability.View: View = enabled; if (!enabled) { Edit = false; Critical = false; } break; case AccessCapability.Edit: Edit = enabled; if (enabled) View = true; break; case AccessCapability.Critical: Critical = enabled; if (enabled) View = true; break; }
    }
}

public sealed record AccessModule(string Key, string Group, string Name, string ShortName);
public sealed record ActivityAuditRow
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public DateTime AtUtc { get; init; } = DateTime.UtcNow;
    public string ActorName { get; init; } = "";
    public string ActorRole { get; init; } = "";
    public string Module { get; init; } = "";
    public string Action { get; init; } = "";
    public string Origin { get; init; } = "";
    public string DateLabel => AtUtc.ToLocalTime().Date == DateTime.Today ? $"Hoy · {AtUtc.ToLocalTime():HH:mm}" : AtUtc.ToLocalTime().ToString("dd/MM/yyyy · HH:mm");
}
public sealed record AccessKpis(int ActiveMembers, int TotalMembers, int Roles, int PendingInvitations, int SessionsToday);
public sealed record InviteMemberRequest(StaffMemberRow Member, bool SendInvitation);
public sealed record SaveRoleRequest(RoleProfileCard Role, Guid? BaseRoleId);
public sealed record PermissionChange(string? Module, AccessCapability Capability, bool Enabled);

/// <summary>Una excepción de una persona, como la enseña su ficha.</summary>
public sealed record AccessExceptionRow(string Module, bool View, bool Edit, bool Critical, string Reason,
    string GrantedByName, DateTime CreatedAtUtc, DateTime? ExpiresAtUtc);

/// <summary>Lo que pide el formulario de excepción. Sin «ver» quita el módulo.</summary>
public sealed record AccessExceptionRequest(Guid UserId, string Module, bool View, bool Edit, bool Critical,
    string Reason, DateOnly? ExpiresOn);

/// <summary>Un módulo que pasa a usarse, o deja de usarse, en todo el negocio.</summary>
public sealed record ModuleUse(string Module, bool InUse);

public static class AccessCatalog
{
    public static readonly (string Key, string Name)[] Colors = [("primary", "Teal"), ("info", "Azul"), ("success", "Verde"), ("warning", "Ámbar"), ("purple", "Morado"), ("secondary", "Gris")];
    public static readonly AccessModule[] Modules = [
        new("bookings", "Hospedaje", "Reservas y disponibilidad", "Reservas"),
        new("pricing", "Hospedaje", "Reglas de tarifa y cupones", "Tarifas"),
        new("properties", "Hospedaje", "Datos y horarios de la propiedad", "Propiedad"),
        new("units", "Hospedaje", "Unidades", "Unidades"),
        new("cleaning", "Hospedaje", "Limpieza de unidades", "Limpieza"),
        new("supplies", "Hospedaje", "Insumos y almacén", "Insumos"),
        new("payments", "Operación", "Pagos y reembolsos", "Pagos"),
        new("seal", "Operación", "Sello fiscal: cargarlo, cambiarlo y quitarlo", "Sello fiscal"),
        new("ical", "Operación", "Sincronización iCal", "iCal"),
        new("reports", "Operación", "Reportes y cortes", "Reportes"),
        new("cms", "Módulos", "CMS web", "CMS web"),
        new("events", "Módulos", "Eventos y bodas", "Eventos"),
        new("restaurant", "Módulos", "Restaurante y mesas", "Restaurante"),
        new("kitchen", "Módulos", "Cocina: recibir comandas y marcar listo", "Cocina"),
        new("luggage", "Módulos", "Guardaequipaje NFC/QR", "Equipaje"),
        new("lost-property", "Módulos", "Objetos perdidos", "Objetos perdidos"),
        new("notifications", "Configuración", "Notificaciones y webhooks", "Notificaciones"),
        new("devices", "Configuración", "Dispositivos IoT", "Dispositivos"),
        new("users", "Configuración", "Usuarios y roles", "Usuarios"),
        new("appearance", "Configuración", "Apariencia y marca", "Apariencia")
    ];
    public static string Initials(string name) => string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(x => x[0])).ToUpperInvariant();
    public static string LastAccess(DateTime? timestamp)
    {
        if (!timestamp.HasValue) return "Sin ingresar";
        var age = DateTime.UtcNow - timestamp.Value;
        var local = timestamp.Value.ToLocalTime();
        return age.TotalMinutes < 1 ? "Ahora" : age.TotalMinutes < 60 ? $"Hace {(int)age.TotalMinutes} min" : local.Date == DateTime.Today ? $"Hace {(int)age.TotalHours} h" : local.Date == DateTime.Today.AddDays(-1) ? $"Ayer {local:HH:mm}" : local.ToString("dd/MM/yyyy HH:mm");
    }
}
