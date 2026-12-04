using System.Data;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Reporting.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Hospitality.Reporting.Services;

/// <summary>Quien hace el cambio, ya comprobado por el servicio.</summary>
/// <param name="IsOwner">Admin o SuperAdmin: puede tocar sus propias metas y las notas privadas.</param>
public sealed record StaffGoalActor(Guid UserId, string Name, string Role, bool IsOwner);

/// <summary>
/// Metas del personal contra SQL Server.
/// </summary>
/// <remarks>
/// <para>
/// Recibe la propiedad y quien actúa de forma explícita: así se prueba contra
/// la base sin sesión. Los permisos los decide <see cref="StaffGoalService"/>;
/// aquí se sostiene lo que no depende de quién pregunta —que la persona sea
/// de la propiedad, que no haya dos veces el mismo indicador en una vigencia,
/// que nadie pise el cambio de otro— y que nadie se asigne o actualice sus
/// propias metas si no es Admin o Dueño.
/// </para>
/// <para>
/// Cada escritura deja una línea en <c>auth.AuditEntries</c>, módulo
/// <c>reports</c>: quién cambió qué meta de quién.
/// </para>
/// <para>
/// <b>Un contexto propio por operación</b>, de la fábrica: comparte pantalla con
/// los reportes, que usan el contexto del circuito, y dos consultas a la vez
/// sobre el mismo contexto es justo el error que Reportes ya tuvo.
/// </para>
/// </remarks>
public sealed class StaffGoalStore(IDbContextFactory<AppDbContext> factory)
{
    private const string AuditModule = "reports";
    private static readonly int[] Duplicate = [2601, 2627];

    public const string DuplicateMessage =
        "Este indicador ya está asignado a esa persona en esa vigencia. Puedes editar su objetivo desde el expediente.";

    public const string ConcurrencyMessage =
        "Otra persona cambió esta meta mientras la editabas. Se recargó con sus datos: revisa y vuelve a guardar.";

    public const string SelfMessage =
        "Tus propias metas las asigna y actualiza tu superior.";

    // ─────────────────────────────── lecturas ───────────────────────────────

    /// <summary>
    /// El equipo: usuarios activos de la propiedad, con el área de su puesto.
    /// </summary>
    public async Task<IReadOnlyList<TeamMember>> MembersAsync(Guid propertyId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await (
            from u in db.Users.AsNoTracking().IgnoreQueryFilters()
            where u.PropertyId == propertyId && u.IsActive
            join r in db.AccessRoles.AsNoTracking().IgnoreQueryFilters() on u.AccessRoleId equals r.Id into roles
            from r in roles.DefaultIfEmpty()
            orderby u.FullName
            select new { u.Id, u.FullName, u.Role, u.TeamArea, Profile = r != null ? r.Name : null })
            .ToListAsync(ct);

        return [.. rows.Select(x => new TeamMember(
            x.Id,
            x.FullName,
            x.Profile ?? RoleLabel(x.Role),
            x.TeamArea ?? DefaultArea(x.Role)))];
    }

    /// <summary>Las metas que tocan el mes: las mensuales de ese mes y las trimestrales que lo cubren.</summary>
    public async Task<IReadOnlyList<StaffGoal>> GoalsAsync(Guid propertyId, DateOnly month, CancellationToken ct = default)
    {
        var first = FirstOfMonth(month);
        var last = first.AddMonths(1).AddDays(-1);

        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.StaffGoals.AsNoTracking().IgnoreQueryFilters()
            .Where(g => g.PropertyId == propertyId && g.StartDate <= last && g.EndDate >= first)
            .OrderBy(g => g.CreatedAtUtc)
            .ToListAsync(ct);

        return [.. rows.Select(ToModel)];
    }

    public async Task<string> NoteAsync(Guid propertyId, Guid userId, DateOnly month, CancellationToken ct = default)
    {
        var first = FirstOfMonth(month);
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.StaffGoalNotes.AsNoTracking().IgnoreQueryFilters()
            .Where(n => n.PropertyId == propertyId && n.UserId == userId && n.Month == first)
            .Select(n => n.Body)
            .FirstOrDefaultAsync(ct) ?? "";
    }

    // ─────────────────────────────── escrituras ──────────────────────────────

    /// <summary>Asigna una meta nueva o guarda los cambios de una existente.</summary>
    /// <returns>La meta como quedó, con su versión nueva.</returns>
    public async Task<StaffGoal> SaveAsync(Guid propertyId, StaffGoal goal, StaffGoalActor actor, CancellationToken ct = default)
    {
        var member = await MemberAsync(propertyId, goal.MemberId, ct);
        if (member.Id == actor.UserId && !actor.IsOwner)
            throw new InvalidOperationException(SelfMessage);

        var draft = Normalized(goal);
        if (TeamGoalRules.Validate(draft, member) is { } error)
            throw new InvalidOperationException(error);

        var now = DateTime.UtcNow;
        await using var db = await factory.CreateDbContextAsync(ct);
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

            var existing = await db.StaffGoals.IgnoreQueryFilters()
                .FirstOrDefaultAsync(g => g.Id == draft.Id && g.PropertyId == propertyId, ct);

            if (existing is null && draft.Version is not null)
                throw new InvalidOperationException("Esa meta ya no existe. Recarga el expediente.");

            if (existing is not null && (existing.UserId != draft.MemberId || existing.Origin != draft.Origin || existing.MetricKey != draft.MetricKey))
                throw new InvalidOperationException("Una meta no cambia de persona ni de indicador: asigna una nueva.");

            if (draft.MetricKey is not null && await db.StaffGoals.IgnoreQueryFilters().AnyAsync(g =>
                    g.PropertyId == propertyId && g.Id != draft.Id && g.UserId == draft.MemberId &&
                    g.MetricKey == draft.MetricKey && g.StartDate <= draft.End && g.EndDate >= draft.Start, ct))
                throw new InvalidOperationException(DuplicateMessage);

            string action;
            if (existing is null)
            {
                existing = new E.StaffGoal
                {
                    Id = draft.Id,
                    PropertyId = propertyId,
                    UserId = draft.MemberId,
                    Origin = draft.Origin,
                    MetricKey = draft.MetricKey,
                    CreatedByUserId = actor.UserId,
                    CreatedAtUtc = now
                };
                db.StaffGoals.Add(existing);
                action = $"Asignó la meta «{draft.Title}» a {member.Name}";
            }
            else
            {
                // La versión con la que se abrió: si otro guardó entretanto, falla.
                db.Entry(existing).Property(x => x.RowVersion).OriginalValue = draft.Version ?? [];
                action = existing.Actual != draft.Actual && existing.Target == draft.Target
                    ? $"Actualizó el avance de «{draft.Title}» de {member.Name}: {TeamGoalRules.Number(existing.Actual, draft.Unit)} → {TeamGoalRules.Number(draft.Actual, draft.Unit)}"
                    : $"Editó la meta «{draft.Title}» de {member.Name}";
            }

            existing.Title = draft.Title;
            existing.Unit = draft.Unit;
            existing.Rule = draft.Rule;
            existing.Target = draft.Target;
            existing.Actual = draft.Actual;
            existing.Priority = draft.Priority;
            existing.StartDate = draft.Start;
            existing.EndDate = draft.End;
            existing.Quarterly = draft.Quarterly;
            existing.UpdatedByUserId = actor.UserId;
            existing.UpdatedAtUtc = now;

            Audit(db, propertyId, actor, action, now);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return ToModel(existing);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new InvalidOperationException(ConcurrencyMessage);
        }
        catch (DbUpdateException ex) when (IsDuplicate(ex))
        {
            db.ChangeTracker.Clear();
            throw new InvalidOperationException(DuplicateMessage);
        }
        catch
        {
            db.ChangeTracker.Clear();
            throw;
        }
    }

    /// <summary>
    /// Asigna las tres metas de la plantilla a cada persona del área, sin
    /// repetir lo que ya tienen en la vigencia.
    /// </summary>
    /// <returns>Cuántas metas se asignaron.</returns>
    public async Task<int> ApplyTemplateAsync(Guid propertyId, TeamArea area, DateOnly month, StaffGoalActor actor,
        CancellationToken ct = default)
    {
        var start = FirstOfMonth(month);
        var end = start.AddMonths(1).AddDays(-1);
        var metrics = StaffGoalCatalog.Template(area).ToArray();
        var keys = metrics.Select(m => m.Key).ToArray();

        // Quien aplica no se asigna metas a sí mismo, salvo Admin o Dueño.
        var members = (await MembersAsync(propertyId, ct))
            .Where(m => m.Area == area && (m.Id != actor.UserId || actor.IsOwner))
            .ToArray();
        if (members.Length == 0) return 0;

        var ids = members.Select(m => m.Id).ToArray();
        var now = DateTime.UtcNow;
        await using var db = await factory.CreateDbContextAsync(ct);
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

            var taken = await db.StaffGoals.IgnoreQueryFilters()
                .Where(g => g.PropertyId == propertyId && ids.Contains(g.UserId) && g.MetricKey != null &&
                            keys.Contains(g.MetricKey) && g.StartDate <= end && g.EndDate >= start)
                .Select(g => new { g.UserId, g.MetricKey })
                .ToListAsync(ct);

            var added = 0;
            foreach (var member in members)
            foreach (var metric in metrics)
            {
                if (taken.Any(t => t.UserId == member.Id && t.MetricKey == metric.Key)) continue;

                db.StaffGoals.Add(new E.StaffGoal
                {
                    Id = Guid.CreateVersion7(),
                    PropertyId = propertyId,
                    UserId = member.Id,
                    Title = metric.Title,
                    Origin = GoalOrigin.Catalog,
                    MetricKey = metric.Key,
                    Unit = metric.Unit,
                    Rule = metric.Rule,
                    Target = metric.Target,
                    Actual = 0,
                    Priority = GoalPriority.Normal,
                    StartDate = start,
                    EndDate = end,
                    CreatedByUserId = actor.UserId,
                    CreatedAtUtc = now,
                    UpdatedByUserId = actor.UserId,
                    UpdatedAtUtc = now
                });
                added++;
            }

            if (added == 0) return 0;

            Audit(db, propertyId, actor, $"Aplicó la plantilla de {TeamGoalRules.AreaLabel(area)} ({start:yyyy-MM}): {added} metas", now);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return added;
        }
        catch (DbUpdateException ex) when (IsDuplicate(ex))
        {
            db.ChangeTracker.Clear();
            throw new InvalidOperationException("Otra persona aplicó la misma plantilla a la vez. Recarga y vuelve a intentarlo.");
        }
        catch
        {
            db.ChangeTracker.Clear();
            throw;
        }
    }

    /// <summary>Guarda la nota privada del mes. Vacía la borra.</summary>
    public async Task SaveNoteAsync(Guid propertyId, Guid userId, DateOnly month, string body, StaffGoalActor actor,
        CancellationToken ct = default)
    {
        var member = await MemberAsync(propertyId, userId, ct);
        var first = FirstOfMonth(month);
        var text = body.Trim();
        if (text.Length > 2000) throw new InvalidOperationException("La nota admite hasta 2,000 caracteres.");

        await using var db = await factory.CreateDbContextAsync(ct);
        var note = await db.StaffGoalNotes.IgnoreQueryFilters()
            .FirstOrDefaultAsync(n => n.PropertyId == propertyId && n.UserId == userId && n.Month == first, ct);

        var now = DateTime.UtcNow;
        if (note is null && text.Length == 0) return;
        if (note is null)
        {
            db.StaffGoalNotes.Add(new E.StaffGoalNote
            {
                Id = Guid.CreateVersion7(), PropertyId = propertyId, UserId = userId, Month = first,
                Body = text, UpdatedByUserId = actor.UserId, UpdatedAtUtc = now
            });
        }
        else if (text.Length == 0) db.StaffGoalNotes.Remove(note);
        else
        {
            note.Body = text;
            note.UpdatedByUserId = actor.UserId;
            note.UpdatedAtUtc = now;
        }

        // Sin el texto de la nota: la bitácora la leen más perfiles que la nota.
        Audit(db, propertyId, actor, $"Guardó la nota privada de {member.Name} ({first:yyyy-MM})", now);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsDuplicate(ex))
        {
            db.ChangeTracker.Clear();
            throw new InvalidOperationException("Otra persona guardó esta nota a la vez. Recarga el expediente.");
        }
    }

    /// <summary>Fija el área del puesto de una persona, que decide su plantilla.</summary>
    public async Task SetAreaAsync(Guid propertyId, Guid userId, TeamArea area, StaffGoalActor actor,
        CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var user = await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == userId && u.PropertyId == propertyId && u.IsActive, ct)
            ?? throw new InvalidOperationException("Esa persona no es parte del equipo de la propiedad.");

        if (user.TeamArea == area) return;
        user.TeamArea = area;
        Audit(db, propertyId, actor, $"Cambió el área de {user.FullName} a {TeamGoalRules.AreaLabel(area)}", DateTime.UtcNow);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new InvalidOperationException("La cuenta de esa persona cambió mientras tanto. Recarga y vuelve a intentarlo.");
        }
    }

    // ─────────────────────────────── interno ───────────────────────────────

    private async Task<TeamMember> MemberAsync(Guid propertyId, Guid userId, CancellationToken ct) =>
        (await MembersAsync(propertyId, ct)).FirstOrDefault(m => m.Id == userId)
        ?? throw new InvalidOperationException("Selecciona un colaborador activo de la propiedad.");

    /// <summary>
    /// Lo que el servidor fija por su cuenta: título y unidad del catálogo,
    /// inicio el día 1 y fin según la vigencia.
    /// </summary>
    private static StaffGoal Normalized(StaffGoal goal)
    {
        var draft = goal.Copy();
        draft.Title = draft.Title.Trim();
        draft.Start = FirstOfMonth(draft.Start);
        draft.End = draft.Start.AddMonths(draft.Quarterly ? 3 : 1).AddDays(-1);

        if (draft.Origin == GoalOrigin.Catalog && StaffGoalCatalog.Find(draft.MetricKey) is { } metric)
        {
            draft.Title = metric.Title;
            draft.Unit = metric.Unit;
        }
        else if (draft.Origin == GoalOrigin.Custom)
        {
            draft.MetricKey = null;
        }

        return draft;
    }

    private static void Audit(AppDbContext db, Guid propertyId, StaffGoalActor actor, string action, DateTime now) =>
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

    private static StaffGoal ToModel(E.StaffGoal row) => new()
    {
        Id = row.Id,
        MemberId = row.UserId,
        Title = row.Title,
        Origin = row.Origin,
        MetricKey = row.MetricKey,
        Unit = row.Unit,
        Rule = row.Rule,
        Target = row.Target,
        Actual = row.Actual,
        Priority = row.Priority,
        Start = row.StartDate,
        End = row.EndDate,
        Quarterly = row.Quarterly,
        Version = row.RowVersion
    };

    private static DateOnly FirstOfMonth(DateOnly day) => new(day.Year, day.Month, 1);

    private static TeamArea DefaultArea(UserRole role) =>
        role is UserRole.Admin or UserRole.SuperAdmin ? TeamArea.Management : TeamArea.Reception;

    private static string RoleLabel(UserRole role) => role switch
    {
        UserRole.SuperAdmin => "Dueño",
        UserRole.Admin => "Administración",
        _ => "Personal"
    };

    private static bool IsDuplicate(DbUpdateException ex) =>
        ex.InnerException is SqlException sql && Duplicate.Contains(sql.Number);
}
