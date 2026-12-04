using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Reporting.Models;
using AuraStay.Web.Features.Hospitality.Reporting.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Reporting;

/// <summary>
/// Metas del personal contra SQL Server.
/// </summary>
/// <remarks>
/// Cada prueba crea sus propias personas y usa un mes propio, lejos del
/// presente, para no chocar con la semilla ni con otra prueba: la plantilla
/// se aplica a toda el área de la propiedad.
/// </remarks>
[Collection(SqlCollection.Name)]
public sealed class StaffGoalStoreSqlTests(SqlTestDatabase database)
{
    private static readonly Guid Property = SeedIds.Property;

    private StaffGoalStore Store => new(new Factory(database));

    /// <summary>
    /// Una meta asignada queda en SQL, se lee en su mes y deja rastro en la bitácora.
    /// </summary>
    [Fact]
    public async Task An_assigned_goal_is_stored_read_back_and_audited()
    {
        var month = new DateOnly(2031, 1, 1);
        var boss = await UserAsync(UserRole.Admin);
        var clerk = await UserAsync(UserRole.Staff, TeamArea.Reception);

        var saved = await Store.SaveAsync(Property, Catalog(clerk, "chat", month), Actor(boss));

        Assert.NotNull(saved.Version);
        var goals = await Store.GoalsAsync(Property, month);
        var goal = Assert.Single(goals, g => g.MemberId == clerk);
        Assert.Equal("Tiempo máximo de respuesta en chat", goal.Title);
        Assert.Equal("min", goal.Unit);
        Assert.Equal(month.AddMonths(1).AddDays(-1), goal.End);
        Assert.Empty(await Store.GoalsAsync(Property, month.AddMonths(1)));

        await using var db = database.CreateContext();
        Assert.True(await db.AuditEntries.AnyAsync(a => a.ActorUserId == boss && a.Module == "reports" && a.Action.Contains("Asignó")));
    }

    /// <summary>
    /// El mismo indicador no se asigna dos veces a la misma persona en vigencias que se cruzan.
    /// </summary>
    /// <remarks>
    /// La segunda empieza un mes después, dentro de la trimestral: el índice
    /// único no la ve —otro inicio—, la comprobación de traslape sí.
    /// </remarks>
    [Fact]
    public async Task The_same_metric_is_refused_inside_an_overlapping_period()
    {
        var month = new DateOnly(2031, 2, 1);
        var boss = await UserAsync(UserRole.Admin);
        var clerk = await UserAsync(UserRole.Staff, TeamArea.Reception);

        var quarterly = Catalog(clerk, "upsell", month);
        quarterly.Quarterly = true;
        await Store.SaveAsync(Property, quarterly, Actor(boss));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Store.SaveAsync(Property, Catalog(clerk, "upsell", month.AddMonths(1)), Actor(boss)));
        Assert.Equal(StaffGoalStore.DuplicateMessage, error.Message);

        // Pasada la trimestral, sí.
        await Store.SaveAsync(Property, Catalog(clerk, "upsell", month.AddMonths(3)), Actor(boss));
    }

    /// <summary>
    /// Un indicador de otro puesto se rechaza en el servidor, no solo en el formulario.
    /// </summary>
    [Fact]
    public async Task A_metric_from_another_area_is_refused()
    {
        var boss = await UserAsync(UserRole.Admin);
        var clerk = await UserAsync(UserRole.Staff, TeamArea.Reception);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Store.SaveAsync(Property, Catalog(clerk, "revpar", new DateOnly(2031, 3, 1)), Actor(boss)));
    }

    /// <summary>
    /// Las metas vienen de arriba: quien no es Admin no se asigna ni se califica a sí mismo.
    /// </summary>
    [Fact]
    public async Task Staff_cannot_assign_or_grade_their_own_goals()
    {
        var month = new DateOnly(2031, 4, 1);
        var boss = await UserAsync(UserRole.Admin);
        var supervisor = await UserAsync(UserRole.Staff, TeamArea.Reception);

        var own = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Store.SaveAsync(Property, Catalog(supervisor, "chat", month), Actor(supervisor)));
        Assert.Equal(StaffGoalStore.SelfMessage, own.Message);

        // Asignada por gerencia, tampoco puede subir su propio avance.
        var goal = await Store.SaveAsync(Property, Catalog(supervisor, "chat", month), Actor(boss));
        goal.Actual = 3;
        await Assert.ThrowsAsync<InvalidOperationException>(() => Store.SaveAsync(Property, goal, Actor(supervisor)));

        // Un Admin sí puede llevar las suyas (sin área fijada, cuenta como Gerencia).
        await Store.SaveAsync(Property, Catalog(boss, "revpar", month), Actor(boss));
    }

    /// <summary>
    /// Dos personas con el mismo expediente abierto: la segunda no pisa a la primera.
    /// </summary>
    [Fact]
    public async Task A_stale_version_does_not_overwrite_a_newer_change()
    {
        var month = new DateOnly(2031, 5, 1);
        var boss = await UserAsync(UserRole.Admin);
        var clerk = await UserAsync(UserRole.Staff, TeamArea.Operations);

        var opened = await Store.SaveAsync(Property, Catalog(clerk, "counts", month), Actor(boss));
        var first = opened.Copy();
        var second = opened.Copy();

        first.Actual = 3;
        await Store.SaveAsync(Property, first, Actor(boss));

        second.Actual = 1;
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Store.SaveAsync(Property, second, Actor(boss)));
        Assert.Equal(StaffGoalStore.ConcurrencyMessage, error.Message);

        var stored = Assert.Single(await Store.GoalsAsync(Property, month), g => g.Id == opened.Id);
        Assert.Equal(3, stored.Actual);
    }

    /// <summary>
    /// La plantilla asigna las tres metas a cada persona del área y, repetida, no duplica nada.
    /// </summary>
    [Fact]
    public async Task A_template_assigns_three_goals_per_member_once()
    {
        var month = new DateOnly(2031, 6, 1);
        var boss = await UserAsync(UserRole.Admin);
        var first = await UserAsync(UserRole.Staff, TeamArea.Operations);
        var second = await UserAsync(UserRole.Staff, TeamArea.Operations);

        Assert.True(await Store.ApplyTemplateAsync(Property, TeamArea.Operations, month, Actor(boss)) >= 6);
        Assert.Equal(0, await Store.ApplyTemplateAsync(Property, TeamArea.Operations, month, Actor(boss)));

        var goals = await Store.GoalsAsync(Property, month);
        foreach (var member in new[] { first, second })
        {
            var keys = goals.Where(g => g.MemberId == member).Select(g => g.MetricKey!).OrderBy(k => k).ToArray();
            Assert.Equal(["counts", "delivery", "inventory"], keys);
        }
    }

    /// <summary>
    /// Una persona de otra propiedad no recibe metas de esta.
    /// </summary>
    [Fact]
    public async Task A_member_of_another_property_is_refused()
    {
        var boss = await UserAsync(UserRole.Admin);
        var clerk = await UserAsync(UserRole.Staff, TeamArea.Reception);
        var elsewhere = Guid.CreateVersion7();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Store.SaveAsync(elsewhere, Catalog(clerk, "chat", new DateOnly(2031, 7, 1)), Actor(boss)));
        Assert.Empty(await Store.GoalsAsync(elsewhere, new DateOnly(2031, 7, 1)));
        Assert.DoesNotContain(await Store.MembersAsync(elsewhere), m => m.Id == clerk);
    }

    /// <summary>
    /// La nota privada es de una persona y un mes; vacía se borra.
    /// </summary>
    [Fact]
    public async Task Private_notes_are_per_member_and_month()
    {
        var month = new DateOnly(2031, 8, 1);
        var boss = await UserAsync(UserRole.Admin);
        var clerk = await UserAsync(UserRole.Staff, TeamArea.Reception);
        var other = await UserAsync(UserRole.Staff, TeamArea.Reception);

        await Store.SaveNoteAsync(Property, clerk, month, "  Acuerdo del mes  ", Actor(boss));
        await Store.SaveNoteAsync(Property, clerk, month, "Acuerdo corregido", Actor(boss));

        Assert.Equal("Acuerdo corregido", await Store.NoteAsync(Property, clerk, month));
        Assert.Equal("", await Store.NoteAsync(Property, other, month));
        Assert.Equal("", await Store.NoteAsync(Property, clerk, month.AddMonths(1)));

        await Store.SaveNoteAsync(Property, clerk, month, "", Actor(boss));
        await using var db = database.CreateContext();
        Assert.False(await db.StaffGoalNotes.AnyAsync(n => n.UserId == clerk));
    }

    /// <summary>
    /// El área del puesto queda en la cuenta y decide qué indicadores le tocan.
    /// </summary>
    [Fact]
    public async Task Changing_the_area_changes_the_allowed_metrics()
    {
        var month = new DateOnly(2031, 9, 1);
        var boss = await UserAsync(UserRole.Admin);
        var clerk = await UserAsync(UserRole.Staff);

        Assert.Equal(TeamArea.Reception, (await Store.MembersAsync(Property)).Single(m => m.Id == clerk).Area);

        await Store.SetAreaAsync(Property, clerk, TeamArea.Operations, Actor(boss));

        Assert.Equal(TeamArea.Operations, (await Store.MembersAsync(Property)).Single(m => m.Id == clerk).Area);
        await Store.SaveAsync(Property, Catalog(clerk, "inventory", month), Actor(boss));
    }

    // ─────────────────────────────── apoyo ───────────────────────────────

    private static StaffGoal Catalog(Guid member, string key, DateOnly month)
    {
        var metric = StaffGoalCatalog.Find(key)!;
        return new StaffGoal
        {
            Id = Guid.CreateVersion7(),
            MemberId = member,
            Origin = GoalOrigin.Catalog,
            MetricKey = key,
            Title = metric.Title,
            Unit = metric.Unit,
            Rule = metric.Rule,
            Target = metric.Target,
            Start = month,
            End = month.AddMonths(1).AddDays(-1)
        };
    }

    // Quien actúa es Admin si la cuenta lo es; se resuelve al crearla.
    private readonly HashSet<Guid> _owners = [];

    private StaffGoalActor Actor(Guid id) => new(id, "Prueba", _owners.Contains(id) ? "Admin" : "Staff", _owners.Contains(id));

    private async Task<Guid> UserAsync(UserRole role, TeamArea? area = null)
    {
        var id = Guid.CreateVersion7();
        var name = $"goal-{id:N}@aura.test";
        await using var db = database.CreateContext();
        db.Users.Add(new E.User
        {
            Id = id,
            PropertyId = Property,
            FullName = $"Persona {id.ToString()[..8]}",
            Role = role,
            TeamArea = area,
            UserName = name,
            NormalizedUserName = name.ToUpperInvariant(),
            Email = name,
            NormalizedEmail = name.ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString()
        });
        await db.SaveChangesAsync();
        if (role is UserRole.Admin or UserRole.SuperAdmin) _owners.Add(id);
        return id;
    }

    private sealed class Factory(SqlTestDatabase database) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => database.CreateContext();
    }
}
