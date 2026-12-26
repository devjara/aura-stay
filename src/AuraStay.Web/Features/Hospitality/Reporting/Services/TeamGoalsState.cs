using AuraStay.Web.Common.Ui.Empty;
using AuraStay.Web.Features.Hospitality.Reporting.Models;

namespace AuraStay.Web.Features.Hospitality.Reporting.Services;

/// <summary>
/// Lo que la pantalla de Metas del personal tiene cargado: equipo, metas del
/// mes y permisos de la sesión.
/// </summary>
public sealed class TeamGoalsState(StaffGoalService service, ILogger<TeamGoalsState> log)
{
    public IReadOnlyList<TeamMember> Members { get; private set; } = [];
    public List<StaffGoal> Goals { get; } = [];
    public StaffGoalAccess Access { get; private set; } = new(null, false, false);
    public DateOnly ActiveMonth { get; private set; } = FirstOf(DateOnly.FromDateTime(DateTime.Today));
    public bool Loaded { get; private set; }
    public LoadFailure? Failure { get; private set; }

    public static IReadOnlyList<GoalMetric> Metrics => StaffGoalCatalog.Metrics;
    public static IEnumerable<GoalMetric> TemplateMetrics(TeamArea area) => StaffGoalCatalog.Template(area);

    public TeamMember? Member(Guid id) => Members.FirstOrDefault(m => m.Id == id);

    /// <summary>Relee equipo, metas del mes y permisos.</summary>
    public async Task LoadAsync(DateOnly? month = null)
    {
        if (month is { } m) ActiveMonth = FirstOf(m);
        try
        {
            Access = await service.AccessAsync();
            Members = await service.MembersAsync();
            var goals = await service.GoalsAsync(ActiveMonth);
            Goals.Clear();
            Goals.AddRange(goals);
            Failure = null;
        }
        catch (Exception ex) { Failure = log.ReportLoad(ex, "las metas"); }
        Loaded = true;
    }

    public StaffGoal Draft(Guid memberId, DateOnly month) => new()
    {
        Id = Guid.CreateVersion7(),
        MemberId = memberId,
        Origin = GoalOrigin.Custom,
        Start = FirstOf(month),
        End = FirstOf(month).AddMonths(1).AddDays(-1)
    };

    public async Task<string?> SaveAsync(StaffGoal goal)
    {
        try
        {
            await service.SaveAsync(goal);
            await LoadAsync();
            return null;
        }
        catch (InvalidOperationException ex) when (ex.IsExplained())
        {
            if (ex.Message == StaffGoalStore.ConcurrencyMessage) await LoadAsync();
            return ex.Message;
        }
        catch (Exception ex) { return log.ReportAction(ex, "No se pudo guardar la meta. Reintenta en un momento."); }
    }

    public async Task<(int Added, string? Error)> ApplyTemplateAsync(TeamArea area, DateOnly month)
    {
        try
        {
            var added = await service.ApplyTemplateAsync(area, month);
            await LoadAsync();
            return (added, null);
        }
        catch (InvalidOperationException ex) when (ex.IsExplained()) { return (0, ex.Message); }
        catch (Exception ex) { return (0, log.ReportAction(ex, "No se pudo aplicar la plantilla. Reintenta en un momento.")); }
    }

    /// <summary>La nota del mes, o <c>null</c> si no se pudo leer: así no se confunde con una nota vacía.</summary>
    public async Task<string?> NotesAsync(Guid memberId, DateOnly month)
    {
        if (!Access.IsOwner) return "";
        try { return await service.NoteAsync(memberId, month); }
        catch (Exception ex) { log.ReportAction(ex); return null; }
    }

    public async Task<string?> SaveNotesAsync(Guid memberId, DateOnly month, string value)
    {
        try { await service.SaveNoteAsync(memberId, month, value); return null; }
        catch (InvalidOperationException ex) when (ex.IsExplained()) { return ex.Message; }
        catch (Exception ex) { return log.ReportAction(ex, "No se pudo guardar la nota. Reintenta en un momento."); }
    }

    public async Task<string?> SetAreaAsync(Guid memberId, TeamArea area)
    {
        try { await service.SetAreaAsync(memberId, area); await LoadAsync(); return null; }
        catch (InvalidOperationException ex) when (ex.IsExplained()) { return ex.Message; }
        catch (Exception ex) { return log.ReportAction(ex, "No se pudo cambiar el área. Reintenta en un momento."); }
    }

    private static DateOnly FirstOf(DateOnly day) => new(day.Year, day.Month, 1);
}
