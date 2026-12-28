using System.Globalization;
using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Hospitality.Opportunities.Models;

/// <summary>Una unidad con sus límites de precio.</summary>
public sealed record UnitLimits(Guid Id, string Name, decimal BasePrice, decimal? MinPrice, decimal? MaxPrice)
{
    public bool IsSet => MinPrice is not null && MaxPrice is not null;
}

/// <summary>Una fecha con más demanda: un festivo o una feria. <c>To</c> es el día de salida.</summary>
public sealed record StrongDate(string Name, DateOnly From, DateOnly To, DemandLevel Demand, Guid? LocalEventId = null)
{
    public bool IsHoliday => LocalEventId is null;

    public string DemandLabel => Demand == DemandLevel.High ? "demanda alta" : "demanda media";
}

/// <summary>Un competidor y lo que cobra una noche de fin de semana.</summary>
public sealed record CompetitorPrice(string Name, decimal Price, DateTime SeenAtUtc, string? SourceToken = null, Guid Id = default);

/// <summary>Lo que identifica una idea mientras se decide.</summary>
public sealed record IdeaKey(Guid UnitId, PriceIdeaKind Kind, DateOnly From, DateOnly To);

/// <summary>Una propuesta de precio para unas noches libres de una unidad.</summary>
public sealed record PriceIdea(IdeaKey Key, string UnitName, string Title, string Why, decimal CurrentAmount, decimal Price, decimal Floor,
    decimal Ceiling, decimal Step)
{
    public int Nights => Key.To.DayNumber - Key.From.DayNumber;

    public decimal CurrentPerNight => Math.Round(CurrentAmount / Nights, 2);

    /// <summary>Lo que entra si se vende una noche vacía, o lo que se gana de más al subir.</summary>
    public decimal GainAt(decimal price) => OpportunityText.Gain(Key.Kind, price, Nights, CurrentAmount);

    /// <summary>El precio movido un paso, sin salir de los límites.</summary>
    public decimal Move(decimal price, int steps) => Math.Clamp(price + steps * Step, Floor, Ceiling);
}

/// <summary>Una idea ya aprobada o descartada.</summary>
public sealed record DecidedIdea(Guid Id, IdeaKey Key, string UnitName, bool IsApproved, decimal Price, decimal PreviousAmount, DateOnly DecidedOn)
{
    public decimal Gain => OpportunityText.Gain(Key.Kind, Price, Key.To.DayNumber - Key.From.DayNumber, PreviousAmount);
}

/// <summary>Los precios de la zona frente al propio, para el próximo fin de semana.</summary>
public sealed record MarketView(IReadOnlyList<CompetitorPrice> Competitors, decimal? Typical, decimal? Own, DateOnly From, DateOnly To, int Occupancy)
{
    /// <summary>Cuántos competidores hacen falta para que el precio típico diga algo.</summary>
    public const int Needed = 3;
}

/// <summary>Todo lo de la pantalla de Oportunidades.</summary>
public sealed record OpportunityBoard(DateOnly Today, IReadOnlyList<UnitLimits> Units, IReadOnlyList<PriceIdea> Ideas, IReadOnlyList<DecidedIdea> Decided,
    IReadOnlyList<StrongDate> Dates, MarketView Market, decimal Earned, int EarnedNights)
{
    public IEnumerable<DecidedIdea> ApprovedToday => Decided.Where(d => d.IsApproved && d.DecidedOn == Today);

    public int UnitsWithoutLimits => Units.Count(u => !u.IsSet);
}

/// <summary>Una feria tal como se teclea. <c>Through</c> es el último día.</summary>
public sealed record LocalEventDraft(string Name, DateOnly From, DateOnly Through, DemandLevel Demand, string? Place = null, string? Details = null,
    string? SourceUrl = null);

/// <summary>Un renglón de la lista de competidores tal como se teclea.</summary>
public sealed record CompetitorDraft(string Name, decimal WeekendPrice, string? SourceToken = null);

/// <summary>Cómo se dicen las ideas y sus fechas.</summary>
public static class OpportunityText
{
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-MX");

    public static string Label(PriceIdeaKind kind) => kind switch
    {
        PriceIdeaKind.Gap => "Noche vacía",
        PriceIdeaKind.Market => "Precio del mercado",
        _ => "Fecha fuerte"
    };

    public static string Icon(PriceIdeaKind kind) => kind switch
    {
        PriceIdeaKind.Gap => "ti ti-moon",
        PriceIdeaKind.Market => "ti ti-chart-bar",
        _ => "ti ti-flag"
    };

    public static string Tone(PriceIdeaKind kind) => kind switch
    {
        PriceIdeaKind.Gap => "blue",
        PriceIdeaKind.Market => "purple",
        _ => "orange"
    };

    /// <summary>«3 al 7 de enero» o «30 de enero al 1 de febrero».</summary>
    public static string Span(DateOnly from, DateOnly to) => from.Month == to.Month && from.Year == to.Year
        ? $"{from.Day} al {to.ToString("d 'de' MMMM", Culture)}"
        : $"{from.ToString("d 'de' MMMM", Culture)} al {to.ToString("d 'de' MMMM", Culture)}";

    /// <summary>De dónde salió el precio de un competidor y cuándo se vio.</summary>
    public static string Seen(CompetitorPrice competitor) =>
        $"{(competitor.SourceToken is null ? "Escrito a mano" : "Se actualiza solo · visto")} el {competitor.SeenAtUtc.ToLocalTime().ToString("d MMM", Culture).TrimEnd('.')}";

    internal static decimal Gain(PriceIdeaKind kind, decimal price, int nights, decimal currentAmount) =>
        kind == PriceIdeaKind.Gap ? price * nights : price * nights - currentAmount;
}
