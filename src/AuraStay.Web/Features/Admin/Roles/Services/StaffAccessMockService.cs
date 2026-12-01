using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Admin.Roles.Models;

namespace AuraStay.Web.Features.Admin.Roles.Services;

/// <summary>Equipo, permisos y bitácora en memoria. No cambia Identity, sesiones ni credenciales reales.</summary>
public sealed class StaffAccessMockService
{
    private readonly List<StaffMemberRow> _members = [];
    private readonly List<RoleProfileCard> _roles = [];
    private readonly List<ActivityAuditRow> _audit = [];
    public StaffAccessMockService()
    {
        AddRole("Administrador", "Acceso completo y administración de la propiedad", "primary", true, AccessCatalog.Modules.Select(x => x.Key).ToArray());
        AddRole("Recepción", "Reservas, cobros y operación de recepción", "info", false, ["bookings", "pricing", "units", "payments", "reports", "luggage", "notifications"]);
        AddRole("Coordinador de Eventos", "Seguimiento de solicitudes, agenda y eventos", "purple", false, ["bookings", "events", "restaurant", "reports"]);
        AddRole("Hostess / Restaurante", "Reservas de mesa, servicio y consulta de estancias", "warning", false, ["bookings", "restaurant"]);
        AddRole("Bell Desk / Equipaje", "Resguardo, entregas y objetos perdidos", "success", false, ["bookings", "luggage", "devices"]);
        AddRole("Limpieza", "Consulta de unidades y registro de hallazgos", "secondary", false, ["units", "luggage"]);
        AddMember("Andrea Morales", "andrea@aurastay.example", 0, 3, owner: true);
        AddMember("Camila Ruiz", "camila.ruiz@aurastay.example", 1, 12);
        AddMember("Javier Torres", "javier.torres@aurastay.example", 2, 26);
        AddMember("Valeria Ríos", "valeria.rios@aurastay.example", 3, 42);
        AddMember("Roberto Méndez", "roberto.mendez@aurastay.example", 4, 68);
        AddMember("Mariana López", "mariana.lopez@aurastay.example", 5, 1500);
        AddMember("Diego Herrera", "diego.herrera@aurastay.example", 1, 2800, suspended: true);
        AddMember("Elena Cruz", "elena.cruz@aurastay.example", 5, 0, pending: true);
        AddSeedAudit(1, "Reservas", "Confirmó la estancia AUR-2026-0087 en Suite Aura", 12);
        AddSeedAudit(0, "Pagos", "Registró reembolso parcial de $1,200 en AUR-2026-0087", 24);
        AddSeedAudit(4, "Equipaje", "Liberó 6 tags NFC del folio EQ-0048", 38);
        AddSeedAudit(2, "Eventos", "Actualizó la solicitud de boda privada EVT-0065", 52);
        AddSeedAudit(3, "Restaurante", "Registró una reserva para 4 personas en Brasa & Mar", 80);
        AddSeedAudit(0, "Tarifas", "Modificó regla Temporada Alta Invierno", 125);
        AddSeedAudit(5, "Unidades", "Marcó Cabaña Brisa como lista para recibir huéspedes", 180);
        AddSeedAudit(0, "Usuarios", "Invitó a Elena Cruz con rol Limpieza (simulado)", 250);
        AddSeedAudit(0, "Usuarios", "Suspendió el acceso de Diego Herrera (simulado)", 1600);
        AddSeedAudit(1, "Reservas", "Revisó disponibilidad de Villa Palma", 4500);
    }
    private void AddRole(string name, string description, string color, bool system, string[] visible) => _roles.Add(new() { Name = name, Description = description, Color = color, Protected = system, Permissions = AccessCatalog.Modules.Select(module => new ModuleGrantRow(module.Key) { View = visible.Contains(module.Key), Edit = system || visible.Contains(module.Key) && module.Key is not ("reports" or "pricing" or "devices") && !(name == "Limpieza" && module.Key == "units"), Critical = system }).ToList() });
    private void AddMember(string name, string email, int role, int minutes, bool owner = false, bool suspended = false, bool pending = false) => _members.Add(new() { Name = name, Email = email, Phone = $"+52 998 555 {1000 + _members.Count:0000}", RoleId = _roles[role].Id, IsCurrent = owner, IsOwner = owner, AccessEnabled = !suspended, InvitationPending = pending, LastAccessAtUtc = pending ? null : DateTime.UtcNow.AddMinutes(-minutes), HasActiveSession = !pending && !suspended && minutes < 720, InvitationSentAtUtc = pending ? DateTime.UtcNow.AddHours(-4) : null });
    private void AddSeedAudit(int actor, string module, string action, int minutes) => _audit.Add(new() { ActorName = _members[actor].Name, ActorRole = Role(_members[actor].RoleId).Name, Module = module, Action = action, AtUtc = DateTime.UtcNow.AddMinutes(-minutes) });
    public Task<IReadOnlyList<StaffMemberRow>> GetMembersAsync() => Task.FromResult<IReadOnlyList<StaffMemberRow>>(_members.ToArray());
    public Task<IReadOnlyList<RoleProfileCard>> GetRolesAsync() => Task.FromResult<IReadOnlyList<RoleProfileCard>>(_roles.ToArray());
    public Task<IReadOnlyList<ActivityAuditRow>> GetAuditAsync() => Task.FromResult<IReadOnlyList<ActivityAuditRow>>(_audit.OrderByDescending(x => x.AtUtc).ToArray());
    public Task<AccessKpis> GetKpisAsync() => Task.FromResult(new AccessKpis(_members.Count(x => x.Active), _members.Count, _roles.Count, _members.Count(x => x.AccessEnabled && x.InvitationPending), _members.Count(x => x.Active && x.HasActiveSession && x.LastAccessAtUtc?.ToLocalTime().Date == DateTime.Today)));
    public Task SaveMemberAsync(InviteMemberRequest request)
    {
        var draft = request.Member;
        var saved = draft with { Name = InputSanitizer.PersonName(draft.Name, 100) ?? "", Email = draft.Email.Trim().ToLowerInvariant(), Phone = InputSanitizer.Text(draft.Phone, 30) ?? "", Pin = draft.Pin.Trim() };
        if (saved.Name.Length == 0 || !new EmailAddressAttribute().IsValid(saved.Email) || !MailAddress.TryCreate(saved.Email, out var parsed) || parsed.Address != saved.Email || !parsed.Host.Contains('.')) throw new InvalidOperationException("Escribe un nombre y un correo electrónico válido.");
        if (saved.Phone.Length > 0 && (!Regex.IsMatch(saved.Phone, "^\\+?[0-9 ()-]{7,30}$") || InputSanitizer.Digits(saved.Phone).Length is < 7 or > 15)) throw new InvalidOperationException("Indica un teléfono válido de 7 a 15 dígitos o deja el campo vacío.");
        if (saved.Pin.Length > 0 && !Regex.IsMatch(saved.Pin, "^[0-9]{4}$")) throw new InvalidOperationException("El PIN rápido debe contener exactamente 4 dígitos.");
        if (_members.Any(x => x.Id != saved.Id && x.Email == saved.Email)) throw new InvalidOperationException("Ya existe un miembro con ese correo electrónico.");
        var role = Role(saved.RoleId);
        var index = _members.FindIndex(x => x.Id == saved.Id);
        if (index < 0)
        {
            saved = saved with { IsOwner = false, IsCurrent = false, InvitationPending = true, HasActiveSession = false, LastAccessAtUtc = null, InvitationSentAtUtc = request.SendInvitation ? DateTime.UtcNow : null };
            _members.Add(saved);
            Audit("Usuarios", $"{(request.SendInvitation ? "Invitó" : "Registró una invitación pendiente")} a {saved.Name} con rol {role.Name} (simulado)");
        }
        else
        {
            var previous = _members[index];
            if (previous.Protected && (!saved.AccessEnabled || saved.RoleId != previous.RoleId)) throw new InvalidOperationException("La cuenta principal no puede suspenderse ni cambiar de rol.");
            saved = saved with { IsOwner = previous.IsOwner, IsCurrent = previous.IsCurrent, InvitationPending = previous.InvitationPending, InvitationSentAtUtc = previous.InvitationSentAtUtc, LastAccessAtUtc = previous.LastAccessAtUtc, HasActiveSession = previous.HasActiveSession && saved.AccessEnabled && saved.RoleId == previous.RoleId };
            _members[index] = saved;
            Audit("Usuarios", $"Editó a {saved.Name} · Rol: {role.Name}{(saved.AccessEnabled != previous.AccessEnabled ? saved.AccessEnabled ? " · Reactivó el acceso" : " · Suspendió el acceso" : "")}");
        }
        return Task.CompletedTask;
    }
    public Task SetAccessAsync(Guid id, bool enabled)
    {
        var member = Member(id);
        if (member.Protected && !enabled) throw new InvalidOperationException("No puedes suspender tu propia cuenta ni la del propietario principal.");
        if (member.AccessEnabled == enabled) return Task.CompletedTask;
        member.AccessEnabled = enabled; if (!enabled) member.HasActiveSession = false;
        Audit("Usuarios", $"{(enabled ? "Reactivó" : "Suspendió")} el acceso de {member.Name} (simulado)");
        return Task.CompletedTask;
    }
    public Task DeleteMemberAsync(Guid id)
    {
        var member = Member(id);
        if (member.Protected) throw new InvalidOperationException("La cuenta principal está protegida y no puede eliminarse.");
        _members.Remove(member); Audit("Usuarios", $"Eliminó del equipo a {member.Name} (simulado)"); return Task.CompletedTask;
    }
    public Task ResendInvitationAsync(Guid id)
    {
        var member = Member(id);
        if (!member.InvitationPending || !member.AccessEnabled) throw new InvalidOperationException("Solo puedes reenviar invitaciones pendientes con el acceso habilitado.");
        member.InvitationSentAtUtc = DateTime.UtcNow; Audit("Usuarios", $"Reenvió invitación a {member.Name} (simulado)"); return Task.CompletedTask;
    }
    public Task ResetPasswordAsync(Guid id)
    {
        var member = Member(id);
        if (!member.Active) throw new InvalidOperationException("El restablecimiento requiere un usuario activo.");
        Audit("Usuarios", $"Solicitó restablecer clave de {member.Name} (simulado)"); return Task.CompletedTask;
    }
    public Task<RoleProfileCard> SaveRoleAsync(SaveRoleRequest request)
    {
        var draft = request.Role;
        var saved = draft.Copy() with { Name = InputSanitizer.Text(draft.Name, 70) ?? "", Description = InputSanitizer.Text(draft.Description, 180) ?? "" };
        if (saved.Name.Length == 0 || saved.Description.Length == 0 || !AccessCatalog.Colors.Any(x => x.Key == saved.Color)) throw new InvalidOperationException("Completa nombre, descripción y color del rol.");
        if (_roles.Any(x => x.Id != saved.Id && x.Name.Equals(saved.Name, StringComparison.OrdinalIgnoreCase))) throw new InvalidOperationException("Ya existe un rol con ese nombre.");
        var index = _roles.FindIndex(x => x.Id == saved.Id);
        if (index >= 0)
        {
            if (_roles[index].Protected) throw new InvalidOperationException("El rol Administrador está protegido.");
            saved = saved with { Protected = false, Permissions = _roles[index].Permissions.Select(x => x with { }).ToList() }; _roles[index] = saved;
            Audit("Usuarios", $"Editó el perfil del rol {saved.Name}");
        }
        else
        {
            saved = saved with { Protected = false, Permissions = request.BaseRoleId.HasValue ? Role(request.BaseRoleId.Value).Permissions.Select(x => x with { }).ToList() : AccessCatalog.Modules.Select(x => new ModuleGrantRow(x.Key)).ToList() };
            _roles.Add(saved); Audit("Usuarios", $"Creó el rol {saved.Name}{(request.BaseRoleId.HasValue ? $" a partir de {Role(request.BaseRoleId.Value).Name}" : " en blanco")}");
        }
        return Task.FromResult(saved);
    }
    public Task SavePermissionsAsync(Guid roleId, IReadOnlyList<ModuleGrantRow> permissions)
    {
        var role = Role(roleId);
        if (role.Protected) throw new InvalidOperationException("Administrador tiene acceso completo protegido.");
        if (permissions.Count != AccessCatalog.Modules.Length || permissions.Select(x => x.Module).Distinct().Count() != AccessCatalog.Modules.Length || permissions.Any(x => !AccessCatalog.Modules.Any(m => m.Key == x.Module))) throw new InvalidOperationException("La matriz debe incluir todos los módulos, sin duplicados.");
        if (permissions.Any(x => !x.View && (x.Edit || x.Critical))) throw new InvalidOperationException("Habilita Ver antes de conceder edición o acciones críticas.");
        role.Permissions = permissions.Select(x => x with { }).ToList();
        Audit("Usuarios", $"Modificó permisos del rol {role.Name} · {role.Permissions.Count(x => x.View)} módulos visibles");
        return Task.CompletedTask;
    }
    public Task DeleteRoleAsync(Guid id)
    {
        var role = Role(id);
        if (role.Protected) throw new InvalidOperationException("El rol Administrador está protegido.");
        if (_members.Any(x => x.RoleId == id)) throw new InvalidOperationException("Reasigna primero a los usuarios de este rol, incluidos los invitados y suspendidos.");
        _roles.Remove(role); Audit("Usuarios", $"Eliminó el rol {role.Name}"); return Task.CompletedTask;
    }
    public static string GeneratePin() => RandomNumberGenerator.GetInt32(0, 10000).ToString("0000");
    private void Audit(string module, string action)
    {
        var actor = _members.First(x => x.IsCurrent);
        _audit.Insert(0, new() { ActorName = actor.Name, ActorRole = Role(actor.RoleId).Name, Module = module, Action = action });
    }
    private RoleProfileCard Role(Guid id) => _roles.FirstOrDefault(x => x.Id == id) ?? throw new InvalidOperationException("Selecciona un rol disponible.");
    private StaffMemberRow Member(Guid id) => _members.FirstOrDefault(x => x.Id == id) ?? throw new InvalidOperationException("El usuario ya no está disponible.");
}
