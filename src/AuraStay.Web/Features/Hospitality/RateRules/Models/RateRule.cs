using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.RateRules.Models;

/// <summary>
/// Días de la semana a los que se aplica una regla.
/// </summary>
/// <remarks>
/// Máscara de bits y no una lista: la pregunta que se hace mil veces por
/// pantalla es "¿cubre esta noche?", y con una máscara es una comparación.
///
/// Los dos atajos del formulario llevan el rango en el nombre
/// (<see cref="FridayToSunday"/>, <see cref="MondayToThursday"/>) en vez de
/// llamarse "fin de semana" y "entre semana": dónde empieza el fin de semana
/// cambia por hotel y por país, y un nombre genérico invita a asumir el
/// propio. El motor de precios de la demo, por ejemplo, encarece viernes y
/// sábado pero no domingo.
/// </remarks>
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
/// <remarks>
/// Habla solo del <b>rango de fechas</b>, no de si la regla aplica esta noche:
/// una regla de solo viernes está "Vigente" un martes de su temporada aunque
/// esa noche no toque el precio. Para lo segundo está
/// <see cref="RateRule.AppliesOn"/>, y la tira de KPIs usa esa y no esta.
/// Confundirlas haría que "Vigentes hoy" contara reglas que hoy no cobran.
/// </remarks>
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
/// <remarks>
/// <b>La vigencia es inclusiva por los dos extremos</b>, y por eso el segundo
/// extremo se llama <see cref="Through"/> y no <c>To</c>. En el resto del
/// dominio —reservas, bloqueos— el <c>To</c> es exclusivo porque marca una
/// salida: quien se va el 12 no durmió el 12. Una temporada no es una
/// estancia: "del 18 de diciembre al 5 de enero" incluye la noche del 5, y es
/// así como lo dicta gerencia y como lo lee cualquiera en la tabla.
///
/// Mantener el mismo nombre con otro significado habría sido la forma más
/// rápida de cobrar una noche de más o de menos sin que nadie lo notara, así
/// que el nombre distinto es deliberado: obliga a pensar en el punto de uso.
/// </remarks>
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
    /// <remarks>
    /// Número y no enumeración: el hotel inventa escalones que nadie previó
    /// ("puente", "congreso", "fin de año"), y con una enumeración cada uno
    /// obliga a tocar código. El formulario orienta con 1 / 5 / 10 sin
    /// impedir los de en medio.
    /// </remarks>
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
    /// <remarks>
    /// Mirar solo las fechas daría falsos positivos a diario: una regla de
    /// viernes a domingo y otra de lunes a jueves pueden cubrir el mismo
    /// trimestre sin tocarse ni una noche. Un aviso que salta siempre deja de
    /// leerse, y entonces el traslape que sí importa pasa desapercibido.
    ///
    /// Por eso hacen falta las dos condiciones: que los rangos se crucen
    /// <i>y</i> que las máscaras de días compartan algún bit.
    /// </remarks>
    public bool Overlaps(RateRule other) =>
        UnitName == other.UnitName
        && From <= other.Through
        && other.From <= Through
        && (Days & other.Days) != RuleDays.None;

    /// <summary>
    /// Diferencia porcentual contra la tarifa base de la unidad, redondeada.
    /// </summary>
    /// <remarks>
    /// Es el dato que convierte "$4,370" en una decisión: un número sin
    /// referencia no dice si la temporada alta está bien puesta. Devuelve null
    /// si no hay base con la que comparar, para no inventar un 0% que parecería
    /// "igual que la base".
    /// </remarks>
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
    /// <remarks>
    /// <c>DayOfWeek</c> de .NET empieza en domingo, así que recorrerlo tal cual
    /// pintaría los chips en el orden equivocado para quien lee la tabla.
    /// </remarks>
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
    /// <remarks>
    /// Tres escalones y no un color por número: lo que hay que ver de un
    /// vistazo es si un festivo está por encima de un fin de semana, no si es
    /// P10 u P11. Los umbrales siguen la guía del formulario (1 normal,
    /// 5 fin de semana, 10 festivo).
    /// </remarks>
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
    /// <remarks>
    /// Verde para encima y azul para debajo, como pide el diseño: una tarifa
    /// más baja no es un error que haya que pintar en rojo, es una promoción.
    /// </remarks>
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
