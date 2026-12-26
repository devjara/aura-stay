using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Modules;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Admin.Roles.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Admin.Roles.Services;

/// <summary>
/// Usuarios y roles sobre <c>auth.Users</c>, con Identity y no por debajo de él.
/// </summary>
public sealed class StaffAccessService(
    AppDbContext db,
    UserManager<E.User> users,
    ITenantContext tenant,
    SessionUser session,
    PrincipalAccessor principal,
    AccessGrantCache grants,
    PropertyModuleCache modules,
    AuraStay.Web.Features.Auth.Services.PasswordLinkService passwordLinks,
    ILogger<StaffAccessService> log)
{
    public const string AuditModule = "Usuarios";

    public async Task<IReadOnlyList<StaffMemberRow>> GetMembersAsync(CancellationToken ct = default)
    {
        var rows = await MembersQuery().AsNoTracking().OrderBy(u => u.FullName).ToListAsync(ct);
        var systemRoles = await db.AccessRoles.Where(r => r.IsSystem).Select(r => r.Id).ToListAsync(ct);
        var activeAdmins = rows.Count(u => u.IsActive && u.Role == UserRole.Admin);
        var me = session.Id;

        return
        [
            .. rows.Select(u => new StaffMemberRow
            {
                Id = u.Id,
                Name = u.FullName,
                Email = u.Email ?? "",
                Phone = u.PhoneNumber ?? "",
                RoleId = u.AccessRoleId ?? Guid.Empty,
                HasPin = u.PinHash is not null,
                AccessEnabled = u.IsActive,
                InvitationPending = u.LastLoginAtUtc is null,
                IsCurrent = u.Id == me,

                IsOwner = StaffAccessRules.IsProtected(false, u.Role == UserRole.Admin, u.IsActive, activeAdmins),

                HasActiveSession = u.LastLoginAtUtc?.ToLocalTime().Date == DateTime.Today,
                LastAccessAtUtc = Utc(u.LastLoginAtUtc),
                InvitationSentAtUtc = Utc(u.InvitedAtUtc)
            })
        ];
    }

    public async Task<IReadOnlyList<RoleProfileCard>> GetRolesAsync(CancellationToken ct = default)
    {
        var roles = await db.AccessRoles
            .AsNoTracking()
            .Include(r => r.Grants)
            .OrderByDescending(r => r.IsSystem)
            .ThenBy(r => r.CreatedAtUtc)
            .ThenBy(r => r.Name)
            .ToListAsync(ct);

        return [.. roles.Select(ToCard)];
    }

    public async Task<IReadOnlyList<ActivityAuditRow>> GetAuditAsync(CancellationToken ct = default)
    {
        var rows = await db.AuditEntries.AsNoTracking().OrderByDescending(a => a.AtUtc).Take(500).ToListAsync(ct);

        return
        [
            .. rows.Select(a => new ActivityAuditRow
            {
                Id = a.Id,
                AtUtc = Utc(a.AtUtc)!.Value,
                ActorName = a.ActorName,
                ActorRole = a.ActorRole,
                Module = a.Module,
                Action = a.Action,
                Origin = "Panel web"
            })
        ];
    }

    public async Task<AccessKpis> GetKpisAsync(CancellationToken ct = default)
    {
        var members = await GetMembersAsync(ct);
        var roles = await db.AccessRoles.CountAsync(ct);

        return new AccessKpis(
            members.Count(x => x.Active),
            members.Count,
            roles,
            members.Count(x => x.AccessEnabled && x.InvitationPending),
            members.Count(x => x.Active && x.HasActiveSession));
    }

    /// <summary>
    /// Da de alta o edita. Al dar de alta devuelve la contraseña temporal; al editar, <c>null</c>.
    /// </summary>
    public async Task<string?> SaveMemberAsync(InviteMemberRequest request, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit);

        var clean = StaffAccessRules.NormalizeMember(request.Member);
        var role = await RequireRoleAsync(clean.RoleId, ct);
        var normalizedEmail = users.NormalizeEmail(clean.Email);

        if (await db.Users.AnyAsync(u => u.Id != clean.Id && u.NormalizedEmail == normalizedEmail, ct))
            throw new InvalidOperationException("Ya existe una cuenta con ese correo electrónico.");

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == clean.Id && u.PropertyId == PropertyId, ct);
        string? password = null;

        if (user is null)
        {
            if (role.IsSystem)
                RequireAdmin("Solo un administrador puede dar de alta a otro administrador.");

            user = new E.User
            {
                Id = Guid.CreateVersion7(),
                PropertyId = PropertyId,
                FullName = clean.Name,
                UserName = clean.Email,
                Email = clean.Email,
                PhoneNumber = clean.Phone.Length > 0 ? clean.Phone : null,
                Role = role.IsSystem ? UserRole.Admin : UserRole.Staff,
                AccessRoleId = role.Id,
                IsActive = clean.AccessEnabled,
                CreatedAtUtc = DateTime.UtcNow,
                InvitedAtUtc = DateTime.UtcNow
            };

            if (clean.Pin.Length > 0)
                user.PinHash = users.PasswordHasher.HashPassword(user, clean.Pin);

            password = StaffAccessRules.TemporaryPassword();
            Check(await users.CreateAsync(user, password));

            await AuditAsync($"Dio de alta a {user.FullName} con el perfil {role.Name} y contraseña temporal", ct);

            if (request.SendInvitation && await passwordLinks.SendInvitationAsync(user, role.Name, ct))
                await AuditAsync($"Envió por correo la invitación a {user.FullName}", ct);
        }
        else
        {
            var me = user.Id == session.Id;
            var wasAdmin = user.Role == UserRole.Admin;
            var roleChanged = user.AccessRoleId != role.Id;

            if (wasAdmin || role.IsSystem)
                RequireAdmin("Solo un administrador puede editar a otro administrador o nombrar uno.");

            if (me && (roleChanged || !clean.AccessEnabled))
                throw new InvalidOperationException("No puedes cambiar tu propio perfil ni suspender tu propia cuenta.");

            if (me && clean.Pin.Length > 0 && user.PinLockedAtUtc is not null)
                throw new InvalidOperationException("Tu PIN está bloqueado: el PIN nuevo te lo asigna otra persona.");

            if (wasAdmin && (!role.IsSystem || !clean.AccessEnabled) && await ActiveAdminsAsync(ct) <= 1 && user.IsActive)
                throw new InvalidOperationException("Es el único administrador activo: la propiedad se quedaría sin nadie que gestione usuarios.");

            if ((roleChanged || user.IsActive != clean.AccessEnabled) && !me)
                await RequireAsync(AccessLevel.Critical);

            var changes = new List<string>();
            if (roleChanged) changes.Add($"Perfil: {role.Name}");
            if (user.IsActive != clean.AccessEnabled) changes.Add(clean.AccessEnabled ? "Reactivó el acceso" : "Suspendió el acceso");
            if (!string.Equals(user.Email, clean.Email, StringComparison.OrdinalIgnoreCase)) changes.Add($"Correo: {clean.Email}");
            if (clean.Pin.Length > 0) changes.Add("Cambió el PIN");

            user.FullName = clean.Name;
            user.Email = clean.Email;
            user.UserName = clean.Email;
            user.NormalizedEmail = normalizedEmail;
            user.NormalizedUserName = users.NormalizeName(clean.Email);
            user.PhoneNumber = clean.Phone.Length > 0 ? clean.Phone : null;
            user.AccessRoleId = role.Id;
            user.Role = role.IsSystem ? UserRole.Admin : UserRole.Staff;
            user.IsActive = clean.AccessEnabled;

            if (clean.Pin.Length > 0)
            {
                user.PinHash = users.PasswordHasher.HashPassword(user, clean.Pin);
                user.FailedPinAttempts = 0;
                user.PinLockedAtUtc = null;
            }

            Check(await users.UpdateAsync(user));
            await AuditAsync($"Editó a {user.FullName}{(changes.Count > 0 ? " · " + string.Join(" · ", changes) : "")}", ct);
        }

        grants.Invalidate();
        return password;
    }

    /// <summary>
    /// Desbloquea el PIN de mostrador que se bloqueó por intentos fallidos. Pide el permiso crítico de Usuarios y queda en la bitácora.
    /// </summary>
    public async Task UnlockPinAsync(Guid id, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Critical);
        var user = await RequireMemberAsync(id, ct);

        if (user.PinLockedAtUtc is null && user.FailedPinAttempts == 0)
            return;

        if (user.Id == session.Id)
            throw new InvalidOperationException("No puedes desbloquear tu propio PIN: pídeselo a otra persona.");

        if (user.Role == UserRole.Admin)
            RequireAdmin("Solo un administrador puede desbloquear el PIN de otro administrador.");

        user.FailedPinAttempts = 0;
        user.PinLockedAtUtc = null;
        Check(await users.UpdateAsync(user));

        await AuditAsync($"Desbloqueó el PIN de {user.FullName}", ct);
    }

    public async Task SetAccessAsync(Guid id, bool enabled, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Critical);
        var user = await RequireMemberAsync(id, ct);

        if (user.IsActive == enabled)
            return;

        if (user.Id == session.Id)
            throw new InvalidOperationException("No puedes suspender tu propia cuenta.");

        if (user.Role == UserRole.Admin)
        {
            RequireAdmin("Solo un administrador puede suspender o reactivar a otro administrador.");
            if (!enabled && await ActiveAdminsAsync(ct) <= 1)
                throw new InvalidOperationException("Es el único administrador activo: la propiedad se quedaría sin nadie que gestione usuarios.");
        }

        user.IsActive = enabled;
        Check(await users.UpdateAsync(user));
        grants.Invalidate();

        await AuditAsync($"{(enabled ? "Reactivó" : "Suspendió")} el acceso de {user.FullName}", ct);
    }

    /// <summary>
    /// Borra una cuenta que nunca ha entrado. Las demás se suspenden.
    /// </summary>
    public async Task DeleteMemberAsync(Guid id, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Critical);
        var user = await RequireMemberAsync(id, ct);

        if (user.Id == session.Id)
            throw new InvalidOperationException("No puedes borrar tu propia cuenta.");
        if (user.Role == UserRole.Admin)
            RequireAdmin("Solo un administrador puede borrar a otro administrador.");
        if (user.LastLoginAtUtc is not null)
            throw new InvalidOperationException($"{user.FullName} ya ha entrado al panel y su nombre firma parte del historial. Suspende su acceso en vez de borrar la cuenta.");

        var name = user.FullName;

        try
        {
            Check(await users.DeleteAsync(user));
        }
        catch (DbUpdateException ex) when (SqlConflicts.IsReferenced(ex))
        {
            log.LogWarning(ex, "No se pudo borrar la cuenta {UserId}: tiene registros a su nombre.", id);
            throw new InvalidOperationException($"{name} tiene registros a su nombre. Suspende su acceso en vez de borrar la cuenta.");
        }

        grants.Invalidate();
        await AuditAsync($"Borró la cuenta de {name}, que nunca llegó a entrar", ct);
    }

    /// <summary>Una contraseña temporal nueva para quien todavía no ha entrado.</summary>
    public async Task<string> ResendInvitationAsync(Guid id, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit);
        var user = await RequireMemberAsync(id, ct);

        if (user.LastLoginAtUtc is not null || !user.IsActive)
            throw new InvalidOperationException("Solo se genera una clave temporal nueva para cuentas activas que todavía no han entrado.");
        if (user.Role == UserRole.Admin)
            RequireAdmin("Solo un administrador puede generar claves para otro administrador.");

        var password = await SetTemporaryPasswordAsync(user);
        user.InvitedAtUtc = DateTime.UtcNow;
        Check(await users.UpdateAsync(user));

        await AuditAsync($"Generó una clave temporal nueva para {user.FullName}", ct);
        return password;
    }

    /// <summary>
    /// Restablece la clave de una cuenta activa y cierra sus sesiones abiertas.
    /// </summary>
    public async Task<string> ResetPasswordAsync(Guid id, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Critical);
        var user = await RequireMemberAsync(id, ct);

        if (!user.IsActive || user.LastLoginAtUtc is null)
            throw new InvalidOperationException("El restablecimiento requiere un usuario activo.");
        if (user.Id == session.Id)
            throw new InvalidOperationException("Tu propia clave no se restablece desde aquí: te cerraría la sesión.");
        if (user.Role == UserRole.Admin)
            RequireAdmin("Solo un administrador puede restablecer la clave de otro administrador.");

        var password = await SetTemporaryPasswordAsync(user);

        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);

        await AuditAsync($"Restableció la clave de {user.FullName}; sus sesiones abiertas se cierran", ct);
        return password;
    }

    public async Task<RoleProfileCard> SaveRoleAsync(SaveRoleRequest request, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Edit);
        var clean = StaffAccessRules.NormalizeRole(request.Role);

        var names = await db.AccessRoles.Where(r => r.Id != clean.Id).Select(r => r.Name).ToListAsync(ct);
        if (names.Any(n => n.Equals(clean.Name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Ya existe un rol con ese nombre.");

        var role = await db.AccessRoles.Include(r => r.Grants).FirstOrDefaultAsync(r => r.Id == clean.Id, ct);

        if (role is not null)
        {
            if (role.IsSystem)
                throw new InvalidOperationException("El rol Administrador está protegido.");

            role.Name = clean.Name;
            role.Description = clean.Description;
            role.Color = clean.Color;
            await db.SaveChangesAsync(ct);
            await AuditAsync($"Editó el perfil del rol {role.Name}", ct);
        }
        else
        {
            var source = request.BaseRoleId is { } baseId ? await RequireRoleAsync(baseId, ct) : null;

            role = new E.AccessRole
            {
                Id = Guid.CreateVersion7(),
                PropertyId = PropertyId,
                Name = clean.Name,
                Description = clean.Description,
                Color = clean.Color,
                CreatedAtUtc = DateTime.UtcNow
            };

            foreach (var grant in ToCard(source ?? role).Permissions.Where(p => source is not null && p.View))
                role.Grants.Add(new E.AccessRoleGrant { Module = grant.Module, CanView = true, CanEdit = grant.Edit, CanCritical = grant.Critical });

            db.AccessRoles.Add(role);
            await db.SaveChangesAsync(ct);
            await AuditAsync($"Creó el rol {role.Name}{(source is not null ? $" a partir de {source.Name}" : " en blanco")}", ct);
        }

        grants.Invalidate();
        return ToCard(role);
    }

    /// <summary>
    /// Guarda la matriz de un perfil. Surte efecto en todas las sesiones de ese
    /// perfil sin que nadie tenga que volver a entrar.
    /// </summary>
    public async Task SavePermissionsAsync(Guid roleId, IReadOnlyList<ModuleGrantRow> permissions, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Critical);

        var role = await db.AccessRoles.Include(r => r.Grants).FirstOrDefaultAsync(r => r.Id == roleId, ct)
            ?? throw new InvalidOperationException("Selecciona un rol disponible.");

        if (role.IsSystem)
            throw new InvalidOperationException("Administrador tiene acceso completo protegido.");

        StaffAccessRules.ValidatePermissions(permissions);

        foreach (var wanted in permissions)
        {
            var row = role.Grants.FirstOrDefault(g => g.Module == wanted.Module);

            if (!wanted.View)
            {
                if (row is not null)
                    role.Grants.Remove(row);
                continue;
            }

            if (row is null)
            {
                row = new E.AccessRoleGrant { Module = wanted.Module };
                role.Grants.Add(row);
            }

            row.CanView = true;
            row.CanEdit = wanted.Edit;
            row.CanCritical = wanted.Critical;
        }

        await db.SaveChangesAsync(ct);
        grants.Invalidate();

        await AuditAsync($"Modificó permisos del rol {role.Name} · {permissions.Count(x => x.View)} módulos visibles", ct);
    }

    /// <summary>Los módulos que el negocio marcó como «No se usa».</summary>
    public Task<IReadOnlySet<string>> GetModulesOffAsync(CancellationToken ct = default) =>
        PropertyModuleCache.LoadOffAsync(db, PropertyId, ct);

    /// <summary>
    /// Marca un módulo como en uso o no para todo el negocio. No borra datos ni permisos: al volver a usarlo quedan como estaban.
    /// </summary>
    public async Task SetModuleInUseAsync(string module, bool inUse, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Critical);

        if (!ModulesInUse.Optional.Contains(module))
            throw new InvalidOperationException("Ese módulo no se puede apagar: los demás dependen de él.");

        var propertyId = PropertyId;
        var key = ModulesInUse.KeyFor(module);
        var row = await db.PropertyModules.IgnoreQueryFilters().FirstOrDefaultAsync(m => m.PropertyId == propertyId && m.ModuleKey == key, ct);

        if ((row?.IsEnabled ?? true) == inUse)
            return;

        if (row is null)
        {
            row = new E.PropertyModule { PropertyId = propertyId, ModuleKey = key };
            db.PropertyModules.Add(row);
        }

        row.IsEnabled = inUse;
        await db.SaveChangesAsync(ct);
        modules.Invalidate(propertyId);

        await AuditAsync($"Marcó {AccessCatalog.Modules.First(m => m.Key == module).ShortName} como {(inUse ? "en uso" : "no se usa")}", ct);
    }

    public async Task DeleteRoleAsync(Guid id, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Critical);
        var role = await RequireRoleAsync(id, ct);

        if (role.IsSystem)
            throw new InvalidOperationException("El rol Administrador está protegido.");
        if (await db.Users.AnyAsync(u => u.AccessRoleId == id, ct))
            throw new InvalidOperationException("Reasigna primero a los usuarios de este rol, incluidos los invitados y suspendidos.");

        db.AccessRoles.Remove(role);
        await db.SaveChangesAsync(ct);
        grants.Invalidate();

        await AuditAsync($"Eliminó el rol {role.Name}", ct);
    }

    /// <summary>Las excepciones de una persona, vigentes y vencidas, de la más reciente a la más antigua.</summary>
    public async Task<IReadOnlyList<AccessExceptionRow>> GetExceptionsAsync(Guid userId, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.View);
        var propertyId = PropertyId;

        return await db.UserAccessExceptions
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.PropertyId == propertyId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => new AccessExceptionRow(x.Module, x.CanView, x.CanEdit, x.CanCritical, x.Reason,
                x.GrantedByName, x.CreatedAtUtc, x.ExpiresAtUtc))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Da o quita un módulo a una sola persona, encima de su perfil. Si ya tenía excepción en ese módulo, la sustituye.
    /// </summary>
    public async Task SaveExceptionAsync(AccessExceptionRequest request, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Critical);

        var clean = StaffAccessRules.NormalizeException(request, DateOnly.FromDateTime(DateTime.Now));
        var member = await RequireMemberAsync(clean.UserId, ct);

        if (member.Id == session.Id)
            throw new InvalidOperationException("No puedes darte excepciones a ti mismo: pídeselo a otra persona con permiso.");
        if (member.Role == UserRole.Admin)
            throw new InvalidOperationException("El Administrador ya tiene acceso total; no lleva excepciones.");

        if (principal.Current is { } current && StaffAccessRules.CannotGrant(await grants.ForAsync(current), clean) is { } refusal)
            throw new InvalidOperationException(refusal);

        var row = await db.UserAccessExceptions.FirstOrDefaultAsync(x => x.UserId == member.Id && x.Module == clean.Module, ct);

        if (row is null)
        {
            row = new E.UserAccessException { UserId = member.Id, Module = clean.Module, PropertyId = PropertyId };
            db.UserAccessExceptions.Add(row);
        }

        row.CanView = clean.View;
        row.CanEdit = clean.Edit;
        row.CanCritical = clean.Critical;
        row.Reason = clean.Reason;
        row.GrantedByUserId = session.Id;
        row.GrantedByName = session.FullName ?? "Desconocido";
        row.CreatedAtUtc = DateTime.UtcNow;
        row.ExpiresAtUtc = StaffAccessRules.ExpiresAtUtc(clean.ExpiresOn);

        await db.SaveChangesAsync(ct);
        grants.Invalidate();

        var module = AccessCatalog.Modules.First(m => m.Key == clean.Module).ShortName;
        var until = clean.ExpiresOn is { } end ? $" hasta el {end:dd/MM/yyyy}" : "";
        await AuditAsync($"Excepción para {member.FullName} en {module}: {StaffAccessRules.LevelLabel(clean.View, clean.Edit, clean.Critical)}{until} · {clean.Reason}", ct);
    }

    /// <summary>Quita la excepción: la persona vuelve a lo que dice su perfil en ese módulo.</summary>
    public async Task RemoveExceptionAsync(Guid userId, string module, CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.Critical);
        var member = await RequireMemberAsync(userId, ct);

        var row = await db.UserAccessExceptions.FirstOrDefaultAsync(x => x.UserId == member.Id && x.Module == module, ct)
            ?? throw new InvalidOperationException("Esa excepción ya no existe.");

        db.UserAccessExceptions.Remove(row);
        await db.SaveChangesAsync(ct);
        grants.Invalidate();

        var name = AccessCatalog.Modules.FirstOrDefault(m => m.Key == module)?.ShortName ?? module;
        await AuditAsync($"Quitó la excepción de {member.FullName} en {name}", ct);
    }

    /// <summary>
    /// El fondo propio con el que abre su caja una persona; vacío, recibe el del hotel. Es regla de caja: pide el permiso crítico de Pagos.
    /// </summary>
    public async Task SaveCashFloatAsync(Guid userId, decimal? amount, CancellationToken ct = default)
    {
        if (principal.Current is not { } current || !(await grants.ForAsync(current)).Allows(ModuleAccess.Payments, AccessLevel.Critical))
            throw new InvalidOperationException("El fondo de cada persona es de quien tiene el permiso crítico de Pagos.");

        var clean = StaffCardRules.NormalizeFloat(amount);
        var member = await RequireMemberAsync(userId, ct);

        if (member.Id == session.Id)
            throw new InvalidOperationException("Tu propio fondo lo fija otra persona con permiso.");

        member.CashFloat = clean;
        await db.SaveChangesAsync(ct);

        await AuditAsync(clean is { } value
            ? $"Fondo de caja propio para {member.FullName}: {value.ToString("C2", System.Globalization.CultureInfo.GetCultureInfo("es-MX"))}"
            : $"{member.FullName} vuelve al fondo de caja del hotel", ct);
    }

    private Guid PropertyId => tenant.PropertyId ?? throw new InvalidOperationException("Selecciona una propiedad antes de gestionar su equipo.");

    /// <summary>
    /// Las personas de la propiedad. Sin la cuenta técnica «Sistema», que firma lo
    /// que entra por web, iCal o webhook y no es nadie del equipo.
    /// </summary>
    private IQueryable<E.User> MembersQuery() =>
        db.Users.Where(u => u.PropertyId == PropertyId && u.Id != SystemIds.SystemUser && u.Role != UserRole.SuperAdmin);

    private async Task<E.User> RequireMemberAsync(Guid id, CancellationToken ct) =>
        await MembersQuery().FirstOrDefaultAsync(u => u.Id == id, ct)
        ?? throw new InvalidOperationException("El usuario ya no está disponible.");

    private async Task<E.AccessRole> RequireRoleAsync(Guid id, CancellationToken ct) =>
        await db.AccessRoles.Include(r => r.Grants).FirstOrDefaultAsync(r => r.Id == id, ct)
        ?? throw new InvalidOperationException("Selecciona un rol disponible.");

    private Task<int> ActiveAdminsAsync(CancellationToken ct) =>
        MembersQuery().CountAsync(u => u.IsActive && u.Role == UserRole.Admin, ct);

    private async Task RequireAsync(AccessLevel level)
    {
        var current = principal.Current;
        if (current is null || !(await grants.ForAsync(current)).Allows(ModuleAccess.Users, level))
        {
            throw new InvalidOperationException(level switch
            {
                AccessLevel.Critical => "Tu perfil no permite acciones críticas en Usuarios y roles: suspender, borrar, restablecer claves o cambiar permisos.",
                _ => "Tu perfil permite ver Usuarios y roles, pero no editarlos."
            });
        }
    }

    private void RequireAdmin(string message)
    {
        var current = principal.Current;
        if (current is null || !(current.IsInRole(nameof(UserRole.Admin)) || current.IsInRole(nameof(UserRole.SuperAdmin))))
            throw new InvalidOperationException(message);
    }

    private async Task<string> SetTemporaryPasswordAsync(E.User user)
    {
        var password = StaffAccessRules.TemporaryPassword();
        var token = await users.GeneratePasswordResetTokenAsync(user);

        Check(await users.ResetPasswordAsync(user, token, password));
        return password;
    }

    private async Task AuditAsync(string action, CancellationToken ct)
    {
        var actorId = session.Id;
        var actor = actorId is { } id
            ? await db.Users.Where(u => u.Id == id).Select(u => new { Profile = u.AccessRole != null ? u.AccessRole.Name : null, u.Role }).FirstOrDefaultAsync(ct)
            : null;
        var actorRole = actor?.Profile ?? actor?.Role.ToString();

        db.AuditEntries.Add(new E.AuditEntry
        {
            Id = Guid.CreateVersion7(),
            PropertyId = PropertyId,
            ActorUserId = actorId,
            ActorName = session.FullName ?? "Desconocido",
            ActorRole = actorRole ?? "",
            Module = AuditModule,
            Action = action.Length > 500 ? action[..500] : action,
            AtUtc = DateTime.UtcNow
        });

        await db.SaveChangesAsync(ct);
        log.LogInformation("Usuarios y roles: {Action}.", action);
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }

    private static RoleProfileCard ToCard(E.AccessRole role) => new()
    {
        Id = role.Id,
        Name = role.Name,
        Description = role.Description,
        Color = role.Color,
        Protected = role.IsSystem,
        Permissions =
        [
            .. AccessCatalog.Modules.Select(m =>
            {
                var g = role.Grants.FirstOrDefault(x => x.Module == m.Key);
                return new ModuleGrantRow(m.Key)
                {
                    View = role.IsSystem || g?.CanView == true,
                    Edit = role.IsSystem || g?.CanEdit == true,
                    Critical = role.IsSystem || g?.CanCritical == true
                };
            })
        ]
    };

    private static DateTime? Utc(DateTime? value) =>
        value is { } v ? DateTime.SpecifyKind(v, DateTimeKind.Utc) : null;
}
