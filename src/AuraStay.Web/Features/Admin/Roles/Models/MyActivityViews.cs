using AuraStay.Web.Common.Ui.Kpis;
using AuraStay.Web.Features.Hospitality.Reporting.Models;

namespace AuraStay.Web.Features.Admin.Roles.Models;

/// <summary>De qué es un registro de «Mi actividad».</summary>
public enum MyActivityKind { Payments, Cash, Bookings, Orders, Luggage, Tables, Supplies, Counts, Approvals, Changes }

/// <summary>Un renglón de «Lo que registraste».</summary>
public sealed record MyActivityEvent(DateTimeOffset At, MyActivityKind Kind, string Icon, string What, string Reference, decimal? Amount = null)
{
    /// <summary>Si cuenta como cobro: ni reembolso, ni propina, ni un pago que no pasó.</summary>
    public bool IsCharge { get; init; }

    public DateOnly Day => DateOnly.FromDateTime(At.DateTime);
}

/// <summary>Un corte propio con bandera roja al que todavía le falta el motivo.</summary>
public sealed record MyPendingCut(Guid Id, string Code, decimal Difference);

/// <summary>Lo que le tocó en un reparto de propinas.</summary>
public sealed record MyTip(DateOnly ServiceDate, decimal Amount);

/// <summary>Las propinas propias: lo del mes y los últimos repartos.</summary>
public sealed record MyTips(decimal MonthTotal, IReadOnlyList<MyTip> Last);

/// <summary>Un indicador de la página, ya en palabras.</summary>
public sealed record MyActivityKpi(string Key, string Label, string Value, string Icon, KpiTone Tone, string Period, string Caption,
    string? Suffix = null);

/// <summary>Todo lo que enseña «Mi actividad» a su dueño o dueña.</summary>
public sealed record MyActivityData(
    StaffCard Card,
    DateOnly Today,
    IReadOnlyList<MyActivityEvent> Events,
    IReadOnlyList<MyPendingCut> PendingCuts,
    IReadOnlyList<StaffGoal> Goals,
    MyTips Tips,
    int CountsThisMonth)
{
    /// <summary>Lo que autorizó a otras personas en el mes.</summary>
    public int ApprovalsThisMonth { get; init; }

    /// <summary>Los cortes de otras personas que revisó en el mes.</summary>
    public int ReviewsThisMonth { get; init; }
}

/// <summary>La ficha de una persona: sus permisos y lo que registró en un día, desde que existe su cuenta.</summary>
public sealed record StaffSheet(StaffCard Card, DateOnly Day, DateOnly Since, DateOnly Today, IReadOnlyList<MyActivityEvent> Events);

/// <summary>El motivo que la persona deja para un corte suyo.</summary>
public sealed record CutExplanation(Guid CutId, string Note);
