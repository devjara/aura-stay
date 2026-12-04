using AuraStay.Web.Features.Hospitality.Reporting.Models;

namespace AuraStay.Web.Features.Hospitality.Reporting.Services;

/// <summary>
/// Lo que la pantalla de Metas del personal tiene cargado: equipo, metas del
/// mes y permisos de la sesión.
/// </summary>
/// <remarks>
/// <para>
/// Antes era una demostración en memoria con cinco personas de ejemplo y
/// valores «automáticos» simulados. Ahora es una copia de lo que hay en SQL,
/// que se relee después de cada cambio: lo que se ve es lo que quedó escrito.
/// </para>
/// <para>
/// Los métodos de escritura devuelven el mensaje de error para el usuario, o
/// <c>null</c>. Los permisos los decide el servidor; <see cref="Access"/> solo
/// sirve para no ofrecer botones que van a fallar.
/// </para>
/// </remarks>
public sealed class TeamGoalsState(StaffGoalService service)
{
    public IReadOnlyList<TeamMember> Members { get; private set; } = [];
    public List<StaffGoal> Goals { get; } = [];
    public StaffGoalAccess Access { get; private set; } = new(null, false, false);
    public DateOnly ActiveMonth { get; private set; } = FirstOf(DateOnly.FromDateTime(DateTime.Today));
    public bool Loaded { get; private set; }
    public string? LoadError { get; private set; }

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
            LoadError = null;
        }
        catch (InvalidOperationException ex) { LoadError = ex.Message; }
        catch (Exception) { LoadError = "No se pudieron leer las metas. Recarga la página."; }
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
        catch (InvalidOperationException ex)
        {
            // Si otro la cambió, se relee para que el formulario muestre lo vigente.
            if (ex.Message == StaffGoalStore.ConcurrencyMessage) await LoadAsync();
            return ex.Message;
        }
        catch (Exception) { return "No se pudo guardar la meta. Reintenta en un momento."; }
    }

    public async Task<(int Added, string? Error)> ApplyTemplateAsync(TeamArea area, DateOnly month)
    {
        try
        {
            var added = await service.ApplyTemplateAsync(area, month);
            await LoadAsync();
            return (added, null);
        }
        catch (InvalidOperationException ex) { return (0, ex.Message); }
        catch (Exception) { return (0, "No se pudo aplicar la plantilla. Reintenta en un momento."); }
    }

    public async Task<string> NotesAsync(Guid memberId, DateOnly month)
    {
        if (!Access.IsOwner) return "";
        try { return await service.NoteAsync(memberId, month); }
        catch (Exception) { return ""; }
    }

    public async Task<string?> SaveNotesAsync(Guid memberId, DateOnly month, string value)
    {
        try { await service.SaveNoteAsync(memberId, month, value); return null; }
        catch (InvalidOperationException ex) { return ex.Message; }
        catch (Exception) { return "No se pudo guardar la nota. Reintenta en un momento."; }
    }

    public async Task<string?> SetAreaAsync(Guid memberId, TeamArea area)
    {
        try { await service.SetAreaAsync(memberId, area); await LoadAsync(); return null; }
        catch (InvalidOperationException ex) { return ex.Message; }
        catch (Exception) { return "No se pudo cambiar el área. Reintenta en un momento."; }
    }

    private static DateOnly FirstOf(DateOnly day) => new(day.Year, day.Month, 1);
}
