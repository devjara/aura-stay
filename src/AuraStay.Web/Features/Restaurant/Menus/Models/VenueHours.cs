using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Restaurant.Menus.Models;

/// <summary>Si el restaurante está abierto en este momento, y cómo se dice.</summary>
public sealed record VenueStatus(bool IsOpen, string Text);

/// <summary>
/// Lo que se deduce de los turnos de un restaurante: si está abierto y cuándo vuelve a abrir.
/// </summary>
public static class VenueHours
{
    public static VenueStatus StatusAt(Venue venue, DateTime now)
    {
        if (!venue.IsActive) return new(false, "Inactivo: no admite reservas");
        if (venue.Schedules.All(s => s.Days.Count == 0)) return new(false, "Sin horarios");

        var time = TimeOnly.FromDateTime(now);
        var today = On(venue, now.DayOfWeek);

        if (today.FirstOrDefault(s => s.OpenTime <= time && time < s.CloseTime) is { } open)
            return new(true, $"Abierto: {open.Service.Name.ToLowerInvariant()} hasta las {open.CloseTime:HH\\:mm}");

        if (today.FirstOrDefault(s => s.OpenTime > time) is { } later)
            return new(false, $"Abre hoy a las {later.OpenTime:HH\\:mm}");

        var next = Enumerable.Range(1, 7).First(offset => On(venue, now.AddDays(offset).DayOfWeek).Count > 0);
        var day = now.AddDays(next).DayOfWeek;
        var when = next == 1 ? "Mañana" : $"El {WeekDays.Name(day)}";
        return new(false, $"{(today.Count == 0 ? "Hoy no abre" : "Cerró por hoy")}. {when}, desde las {On(venue, day)[0].OpenTime:HH\\:mm}");
    }

    /// <summary>Los turnos de un día, por hora de apertura.</summary>
    public static IReadOnlyList<VenueSchedule> On(Venue venue, DayOfWeek day) =>
        [.. venue.Schedules.Where(s => s.OpensOn(day)).OrderBy(s => s.OpenTime)];

    /// <summary>Los horarios de un día en una línea: «Hoy, 13:00–16:30 y 18:30–23:00».</summary>
    public static string Today(Venue venue, DayOfWeek day)
    {
        if (venue.Schedules.All(s => s.Days.Count == 0)) return "Consulta el horario en recepción";
        var shifts = On(venue, day).Select(s => $"{s.OpenTime:HH\\:mm}–{s.CloseTime:HH\\:mm}").ToArray();
        return shifts.Length switch
        {
            0 => "Hoy no abre",
            1 => $"Hoy, {shifts[0]}",
            _ => $"Hoy, {string.Join(", ", shifts[..^1])} y {shifts[^1]}"
        };
    }

    /// <summary>«Todos los días», «Cierra lunes y martes» o «Abre viernes y sábado».</summary>
    public static string DescribeDays(IReadOnlyList<DayOfWeek> days)
    {
        var closed = WeekDays.MondayFirst.Where(d => !days.Contains(d)).ToArray();
        return closed.Length switch
        {
            0 => "Todos los días",
            7 => "Sin días",
            <= 3 => $"Cierra {Join(closed)}",
            _ => $"Abre {Join([.. WeekDays.MondayFirst.Where(days.Contains)])}"
        };
    }

    private static string Join(IReadOnlyList<DayOfWeek> days)
    {
        var names = days.Select(WeekDays.Name).ToArray();
        return names.Length == 1 ? names[0] : $"{string.Join(", ", names[..^1])} y {names[^1]}";
    }
}

/// <summary>
/// El color y la mesa que acompañan a cada restaurante, según su lugar en la lista completa.
/// </summary>
public sealed record VenueLook(string Tone, string Art)
{
    private static readonly string[] Tones = ["peach", "sage", "lilac", "honey"];
    private static readonly string[] Arts = ["square", "round", "long"];

    public static VenueLook Of(Venue venue, IReadOnlyList<Venue> catalog)
    {
        var position = Math.Max(0, catalog.ToList().FindIndex(v => v.Id == venue.Id));
        return new(Tones[position % Tones.Length], $"/assets/images/restaurant/table-{Arts[position % Arts.Length]}.webp");
    }
}
