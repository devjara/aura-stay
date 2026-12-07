using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.RateRules.Models;

/// <summary>
/// Días de la semana a los que se aplica una regla.
/// </summary>
[Flags]
public enum RuleDays
{
    None = 0,

    Monday = 1 << 0,
    Tuesday = 1 << 1,
    Wednesday = 1 << 2,
    Thursday = 1 << 3,
    Friday = 1 << 4,
    Saturday = 1 << 5,
    Sunday = 1 << 6,

    MondayToThursday = Monday | Tuesday | Wednesday | Thursday,
    FridayToSunday = Friday | Saturday | Sunday,

    All = MondayToThursday | FridayToSunday
}

/// <summary>
/// Dónde cae la vigencia de una regla respecto de hoy.
/// </summary>
public enum RulePhase
{
    Upcoming = 0,
    Current = 1,
    Expired = 2
}

/// <summary>
/// Una regla de tarifa: qué precio por noche se cobra en una unidad, en unas
/// fechas y unos días de la semana.
/// </summary>
public sealed record RateRule
{
    public required Guid Id { get; init; }

    /// <summary>Nombre con el que gerencia la reconoce: "Temporada Alta Invierno".</summary>
    public required string Name { get; init; }

    public required string UnitName { get; init; }

    /// <summary>Primera noche cubierta.</summary>
    public required DateOnly From { get; init; }

    /// <summary>Última noche cubierta, <b>incluida</b>.</summary>
    public required DateOnly Through { get; init; }

    public RuleDays Days { get; init; } = RuleDays.All;

    /// <summary>Tarifa que sustituye a la base de la unidad.</summary>
    public required decimal RatePerNight { get; init; }

    public int MinNights { get; init; } = 1;

    /// <summary>
    /// Quién gana en un traslape. Más alto, manda.
    /// </summary>
    public int Priority { get; init; } = 1;

    public bool IsActive { get; init; } = true;

    public DateOnly CreatedOn { get; init; }

    public string CreatedBy { get; init; } = "";

    /// <summary>Noches del calendario que abarca la vigencia, inclusiva.</summary>
    public int SpanNights => Math.Max(0, Through.DayNumber - From.DayNumber + 1);

    /// <summary>Cuántos de los siete días de la semana están marcados.</summary>
    public int DayCount => Days.Count();

    /// <summary>Noches que de verdad cobra: la vigencia, cribada por los días.</summary>
    public int CoveredNights
    {
        get
        {
            var nights = 0;

            for (var day = From; day <= Through; day = day.AddDays(1))
            {
                if (Days.Includes(day.DayOfWeek))
                    nights++;
            }

            return nights;
        }
    }

    /// <summary>La vigencia contiene esa fecha, sin mirar los días de la semana.</summary>
    public bool SpanContains(DateOnly date) => From <= date && date <= Through;

    /// <summary>
    /// La regla fija el precio de esa noche: está en vigencia, el día de la
    /// semana está marcado y la regla está encendida.
    /// </summary>
    public bool AppliesOn(DateOnly night) =>
        IsActive && SpanContains(night) && Days.Includes(night.DayOfWeek);

    public RulePhase Phase(DateOnly today) =>
        Through < today ? RulePhase.Expired
      : From > today ? RulePhase.Upcoming
      : RulePhase.Current;

    /// <summary>
    /// Dos reglas se pisan si comparten al menos una noche.
    /// </summary>
    public bool Overlaps(RateRule other) =>
        UnitName == other.UnitName
        && From <= other.Through
        && other.From <= Through
        && (Days & other.Days) != RuleDays.None;

    /// <summary>
    /// Diferencia porcentual contra la tarifa base de la unidad, redondeada.
    /// </summary>
    public int? PercentVsBase(decimal baseRate) => baseRate <= 0m
        ? null
        : (int)Math.Round((RatePerNight - baseRate) / baseRate * 100m);
}

/// <summary>Operaciones sobre la máscara de días y traducción a etiquetas.</summary>
public static class RuleDaysExtensions
{
    /// <summary>
    /// Los siete días en el orden de la semana española, de lunes a domingo.
    /// </summary>
    public static readonly (RuleDays Flag, DayOfWeek Day, string Initial, string Name)[] Week =
    [
        (RuleDays.Monday, DayOfWeek.Monday, "L", "lunes"),
        (RuleDays.Tuesday, DayOfWeek.Tuesday, "M", "martes"),
        (RuleDays.Wednesday, DayOfWeek.Wednesday, "X", "miércoles"),
        (RuleDays.Thursday, DayOfWeek.Thursday, "J", "jueves"),
        (RuleDays.Friday, DayOfWeek.Friday, "V", "viernes"),
        (RuleDays.Saturday, DayOfWeek.Saturday, "S", "sábado"),
        (RuleDays.Sunday, DayOfWeek.Sunday, "D", "domingo")
    ];

    public static RuleDays ToFlag(this DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => RuleDays.Monday,
        DayOfWeek.Tuesday => RuleDays.Tuesday,
        DayOfWeek.Wednesday => RuleDays.Wednesday,
        DayOfWeek.Thursday => RuleDays.Thursday,
        DayOfWeek.Friday => RuleDays.Friday,
        DayOfWeek.Saturday => RuleDays.Saturday,
        _ => RuleDays.Sunday
    };

    public static bool Includes(this RuleDays days, DayOfWeek day) =>
        (days & day.ToFlag()) != RuleDays.None;

    public static int Count(this RuleDays days) =>
        Week.Count(d => (days & d.Flag) != RuleDays.None);

    public static RuleDays Toggle(this RuleDays days, RuleDays flag) =>
        (days & flag) != RuleDays.None ? days & ~flag : days | flag;

    /// <summary>
    /// Etiqueta corta para el resumen: "Toda la semana", "Vie–Dom", o los
    /// iniciales sueltos cuando la combinación no tiene nombre.
    /// </summary>
    public static string Label(this RuleDays days) => days switch
    {
        RuleDays.None => "Ningún día",
        RuleDays.All => "Toda la semana",
        RuleDays.FridayToSunday => "Vie–Dom",
        RuleDays.MondayToThursday => "Lun–Jue",
        _ => string.Join(" ", Week.Where(d => (days & d.Flag) != RuleDays.None).Select(d => d.Initial))
    };
}

/// <summary>Traducción a etiquetas y clases del tema para esta vista.</summary>
public static class RateRuleDisplay
{
    public static string Label(this RulePhase phase) => phase switch
    {
        RulePhase.Current => "Vigente",
        RulePhase.Upcoming => "Próxima",
        RulePhase.Expired => "Expirada",
        _ => phase.ToString()
    };

    public static string PillClass(this RulePhase phase) => phase switch
    {
        RulePhase.Current => "bg-success-transparent text-success",
        RulePhase.Upcoming => "bg-info-transparent text-info",
        _ => "bg-light text-muted"
    };

    public static string Icon(this RulePhase phase) => phase switch
    {
        RulePhase.Current => "ti ti-player-record",
        RulePhase.Upcoming => "ti ti-clock",
        _ => "ti ti-history-off"
    };

    /// <summary>
    /// Color de la pill de prioridad por escalón.
    /// </summary>
    public static string PriorityClass(this int priority) => priority switch
    {
        >= 10 => "bg-danger-transparent text-danger",
        >= 5 => "bg-primary-transparent text-primary",
        _ => "bg-light text-muted"
    };

    public static string PriorityHint(this int priority) => priority switch
    {
        >= 10 => "Festivo o temporada alta",
        >= 5 => "Fin de semana",
        _ => "Normal"
    };

    /// <summary>
    /// Clase del micro-dato comparativo frente a la tarifa base.
    /// </summary>
    public static string DeltaClass(int percent) => percent switch
    {
        > 0 => "text-success",
        < 0 => "text-info",
        _ => "text-muted"
    };

    public static string DeltaLabel(int percent) => percent switch
    {
        > 0 => $"+{percent}% vs base",
        < 0 => $"{percent}% vs base",
        _ => "igual que la base"
    };

    /// <summary>Tarifa base de la unidad, o 0 si la unidad ya no existe.</summary>
    public static decimal BaseRateOf(this IReadOnlyList<Unit> units, string unitName) =>
        units.FirstOrDefault(u => u.Name == unitName)?.BaseRate ?? 0m;
}
