using System.Globalization;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Common.Ui.Kpis;
using AuraStay.Web.Features.Admin.Roles.Models;
using AuraStay.Web.Features.Hospitality.Reporting.Models;

namespace AuraStay.Web.Features.Admin.Roles.Services;

/// <summary>
/// Las reglas puras de «Mi actividad» y de la ficha de cada persona: qué indicadores tocan a cada quien y cómo se lee cada registro.
/// </summary>
public static class MyActivityRules
{
    /// <summary>Los días que se consultan, contando hoy.</summary>
    public const int DaysShown = 7;

    public const int MaxKpis = 4;

    private static readonly CultureInfo Mexico = CultureInfo.GetCultureInfo("es-MX");

    /// <summary>Si esta persona cobra y lleva caja.</summary>
    public static bool HandlesCash(StaffCard card) => CanEdit(card, ModuleAccess.Payments);

    /// <summary>
    /// Si es de gerencia: su perfil trae el permiso crítico de Pagos. Una excepción temporal no cuenta.
    /// </summary>
    public static bool IsManagement(StaffCard card) =>
        card.AllAccess || card.Modules.Any(m => m is { Key: ModuleAccess.Payments, ProfileCritical: true });

    /// <summary>
    /// Qué le falta a su PIN y a quién acudir, o <c>null</c> si está en orden.
    /// </summary>
    public static (string Title, string Text)? PinWarning(StaffCard card)
    {
        if (card.Person.PinLocked)
            return ("Tu PIN está bloqueado", card.AllAccess ? "Pide a otro administrador que lo desbloquee."
                : IsManagement(card) ? "Pide al Administrador que lo desbloquee."
                : "Pide a quien administra Usuarios que lo desbloquee.");

        if (card.Person.HasPin)
            return null;

        return ("Todavía no tienes PIN", card.AllAccess ? "Sin él no puedes autorizar operaciones de caja. Asígnate uno en Usuarios y roles."
            : IsManagement(card) ? "Sin él no puedes autorizar operaciones de caja. Te lo asigna el Administrador."
            : "Sin él no puedes pedir autorizaciones de caja. Te lo asigna quien administra Usuarios.");
    }

    /// <summary>Si la página le enseña su caja: porque cobra, o porque ya tuvo una. A gerencia, nunca.</summary>
    public static bool ShowsBox(StaffCard card) =>
        !IsManagement(card) && (HandlesCash(card) || card.Money.BoxOpen || card.Cash.LastCuts.Count > 0);

    public static bool CanEdit(StaffCard card, string module) =>
        card.AllAccess || card.Modules.Any(m => m.Key == module && m.EffectiveEdit);

    /// <summary>
    /// Hasta cuatro indicadores según lo que hace cada quien. Las metas, si las hay, siempre van al final.
    /// </summary>
    public static IReadOnlyList<MyActivityKpi> Kpis(MyActivityData data)
    {
        var card = data.Card;
        var today = data.Events.Where(e => e.Day == data.Today).ToList();
        var result = new List<MyActivityKpi>();

        if (IsManagement(card))
            return WithGoals(data, ManagementKpis(data, today));

        if (HandlesCash(card))
        {
            var charges = today.Where(e => e.IsCharge).ToList();
            result.Add(new("charges", "Cobros", Number(charges.Count), "ti ti-credit-card", KpiTone.Info, "Hoy", Last(charges, "Todavía ninguno")));
            result.Add(new("box", "Tu caja", card.Money.BoxOpen ? "Abierta" : "Cerrada", "ti ti-cash", KpiTone.Primary, "Ahora",
                card.Money.BoxOpenedAt is { } opened ? $"Desde las {opened:HH:mm}" : $"Abre con {Money(card.Cash.Float)} de fondo"));
        }

        if (CanEdit(card, ModuleAccess.Restaurant))
        {
            var checks = today.Where(e => e.Kind == MyActivityKind.Tables).ToList();
            result.Add(new("tables", "Cuentas cerradas", Number(checks.Count), "ti ti-receipt", KpiTone.Orange, "Hoy", Last(checks, "Todavía ninguna")));
        }

        if (CanEdit(card, ModuleAccess.Bookings))
        {
            var bookings = today.Where(e => e is { Kind: MyActivityKind.Bookings, Icon: BookingIcon }).ToList();
            result.Add(new("bookings", "Reservas creadas", Number(bookings.Count), BookingIcon, KpiTone.Success, "Hoy", Last(bookings, "Todavía ninguna")));
        }

        if (CanEdit(card, ModuleAccess.Supplies))
        {
            var moves = today.Where(e => e.Kind == MyActivityKind.Supplies).ToList();
            result.Add(new("supplies", "Movimientos de insumos", Number(moves.Count), "ti ti-box", KpiTone.Orange, "Hoy", Last(moves, "Todavía ninguno")));
            result.Add(new("counts", "Conteos", Number(data.CountsThisMonth), "ti ti-list-check", KpiTone.Success, "Este mes",
                data.CountsThisMonth == 0 ? "Todavía ninguno" : "Conteos físicos hechos"));
        }

        if (result.Count == 0)
            result.Add(new("records", "Registros", Number(today.Count), "ti ti-list-check", KpiTone.Primary, "Hoy", Last(today, "Todavía ninguno")));

        return WithGoals(data, result);
    }

    private static List<MyActivityKpi> ManagementKpis(MyActivityData data, IReadOnlyCollection<MyActivityEvent> today) =>
    [
        new("approvals", "Autorizaciones", Number(data.ApprovalsThisMonth), "ti ti-shield-check", KpiTone.Primary, "Este mes",
            data.ApprovalsThisMonth == 0 ? "Todavía ninguna" : "Que diste con tu PIN"),
        new("reviews", "Cortes revisados", Number(data.ReviewsThisMonth), "ti ti-clipboard-check", KpiTone.Info, "Este mes",
            data.ReviewsThisMonth == 0 ? "Todavía ninguno" : "Con bandera roja"),
        new("records", "Registros", Number(today.Count), "ti ti-list-check", KpiTone.Success, "Hoy", Last(today, "Todavía ninguno"))
    ];

    private static IReadOnlyList<MyActivityKpi> WithGoals(MyActivityData data, List<MyActivityKpi> result)
    {
        if (data.Goals.Count == 0)
            return [.. result.Take(MaxKpis)];

        var achieved = data.Goals.Count(g => g.Status == GoalStatus.Achieved);
        return
        [
            .. result.Take(MaxKpis - 1),
            new("goals", "Metas cumplidas", Number(achieved), "ti ti-target", KpiTone.Purple, "Este mes",
                achieved == data.Goals.Count ? "Todas al día" : "Míralas abajo", $"de {data.Goals.Count}")
        ];
    }

    public const string BookingIcon = "ti ti-calendar-event";

    /// <summary>El primer día que se puede consultar: el de su cuenta. Sin una fecha creíble, solo hoy.</summary>
    public static DateOnly Since(DateTimeOffset created, DateOnly today)
    {
        var day = DateOnly.FromDateTime(created.DateTime);
        return day.Year < 2000 || day > today ? today : day;
    }

    /// <summary>
    /// El módulo de un registro, con el nombre y el tono que llevan los permisos. Un cambio trae el suyo en la referencia.
    /// </summary>
    public static (string Key, string Name) EventModule(MyActivityEvent item)
    {
        var key = item.Kind switch
        {
            MyActivityKind.Payments or MyActivityKind.Cash or MyActivityKind.Approvals => ModuleAccess.Payments,
            MyActivityKind.Bookings or MyActivityKind.Orders => ModuleAccess.Bookings,
            MyActivityKind.Luggage => ModuleAccess.Luggage,
            MyActivityKind.Tables => ModuleAccess.Restaurant,
            MyActivityKind.Supplies or MyActivityKind.Counts => ModuleAccess.Supplies,
            _ => null
        };

        var module = AccessCatalog.Modules.FirstOrDefault(m => key is null ? m.ShortName == item.Reference : m.Key == key);
        return module is null ? ("devices", item.Reference) : (module.Key, module.ShortName);
    }

    /// <summary>«1 pieza», «3 piezas» o, si faltó alguna, «2 de 3 piezas».</summary>
    public static string PiecesText(int handled, int total) =>
        $"{(handled == total ? "" : $"{handled} de ")}{total} {(total == 1 ? "pieza" : "piezas")}";

    /// <summary>El nombre del filtro de cada tipo.</summary>
    public static string KindLabel(MyActivityKind kind) => kind switch
    {
        MyActivityKind.Payments => "Cobros",
        MyActivityKind.Cash => "Caja",
        MyActivityKind.Bookings => "Reservas",
        MyActivityKind.Orders => "Pedidos",
        MyActivityKind.Luggage => "Equipaje",
        MyActivityKind.Tables => "Restaurante",
        MyActivityKind.Supplies => "Insumos",
        MyActivityKind.Counts => "Conteos",
        MyActivityKind.Approvals => "Autorizaciones",
        _ => "Cambios"
    };

    /// <summary>El tono pastel del módulo, el mismo que usa el menú.</summary>
    public static string KindTone(MyActivityKind kind) => kind switch
    {
        MyActivityKind.Payments => "payments",
        MyActivityKind.Cash => "home",
        MyActivityKind.Bookings => "bookings",
        MyActivityKind.Orders => "events",
        MyActivityKind.Luggage => "luggage",
        MyActivityKind.Tables => "restaurant",
        MyActivityKind.Supplies => "pricing",
        MyActivityKind.Counts => "supplies",
        MyActivityKind.Approvals => "home",
        _ => "reports"
    };

    /// <summary>Un pago dicho a quien lo registró.</summary>
    public static string PaymentText(PaymentType type, PaymentProvider provider, PaymentStatus status)
    {
        var what = type switch
        {
            PaymentType.Refund => "Registraste un reembolso",
            PaymentType.Tip => "Registraste una propina",
            _ => "Cobraste"
        };

        var how = provider switch
        {
            PaymentProvider.Cash => "en efectivo",
            PaymentProvider.PosTerminal => "con terminal",
            PaymentProvider.Transfer => "por transferencia",
            PaymentProvider.Stripe => "con Stripe",
            _ => "con Mercado Pago"
        };

        return $"{what} {how}{(status == PaymentStatus.Failed ? " · no pasó" : "")}";
    }

    /// <summary>
    /// El mismo registro contado de otra persona: «Cobraste» pasa a «Cobró». Un texto que no empieza así queda igual.
    /// </summary>
    public static string InThirdPerson(string what)
    {
        var end = what.IndexOf(' ');
        var verb = end < 0 ? what : what[..end];
        var rest = end < 0 ? "" : what[end..].Replace(" tu ", " su ");

        var third = verb switch
        {
            "Hiciste" => "Hizo",
            "Pusiste" => "Puso",
            _ when verb.EndsWith("aste") => verb[..^4] + "ó",
            _ when verb.EndsWith("iste") => verb[..^4] + "ió",
            _ => null
        };

        return third is null ? what : third + rest;
    }

    /// <summary>La reserva con su unidad y sus noches.</summary>
    public static string BookingText(string code, string? unit, int nights) =>
        string.Join(" · ", new[] { code, unit, nights > 0 ? $"{nights} {(nights == 1 ? "noche" : "noches")}" : null }.OfType<string>());

    public static string SupplyText(StockMovementType type) => type switch
    {
        StockMovementType.Entry => "Registraste una entrada",
        StockMovementType.Exit => "Registraste una salida",
        _ => "Ajustaste una existencia"
    };

    /// <summary>El nombre corto del módulo de un cambio, venga guardado como clave o como nombre.</summary>
    public static string ChangeModule(string module) =>
        AccessCatalog.Modules.FirstOrDefault(m => m.Key == module)?.ShortName ?? (module == "services" ? "Servicios" : module);

    /// <summary>«14 de 20», o «4 min · máximo 5 min» cuando la meta es un tope.</summary>
    public static string GoalText(StaffGoal goal)
    {
        var actual = TeamGoalRules.Number(goal.Actual, goal.Unit);
        var target = TeamGoalRules.Number(goal.Target, goal.Unit);
        return goal.Rule == GoalRule.Maximum ? $"{actual} · máximo {target}" : goal.Unit == "Sí/No" ? $"{actual} · se espera {target}" : $"{actual} de {target}";
    }

    public static string DayLabel(DateOnly day, DateOnly today) =>
        day == today ? "Hoy" : day == today.AddDays(-1) ? "Ayer" : LongDay(day);

    public static string LongDay(DateOnly day) => day.ToString("dddd d 'de' MMMM", Mexico);

    public static string Month(DateOnly day) => day.ToString("MMMM", Mexico);

    public static string Money(decimal value) => value.ToString(value % 1 == 0 ? "C0" : "C2", Mexico);

    /// <summary>Un importe con su signo menos; el más solo si <paramref name="plus"/> lo pide.</summary>
    public static string Signed(decimal value, bool plus = false) =>
        value < 0 ? $"−{Money(-value)}" : plus && value > 0 ? $"+{Money(value)}" : Money(value);

    private static string Number(int value) => value.ToString(Mexico);

    private static string Last(IReadOnlyCollection<MyActivityEvent> events, string none) =>
        events.Count == 0 ? none : $"Lo último, a las {events.Max(e => e.At):HH:mm}";
}
