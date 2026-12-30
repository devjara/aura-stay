using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Restaurant.TableBookings.Models;

/// <summary>Si a una hora se puede reservar.</summary>
public enum ClockLevel
{
    Free,
    Tight,
    Full,
    Closed
}

/// <summary>Lo que el reloj enseña de una hora: el color y por qué.</summary>
public sealed record ClockReading(ClockLevel Level, string Hint)
{
    public bool CanPick => Level is ClockLevel.Free or ClockLevel.Tight;
}

/// <summary>Una vuelta del reloj: un servicio, o doce horas de uno más largo.</summary>
public sealed record ClockFace(string Key, string Name, CategoryTag Service, TimeOnly First, TimeOnly Last)
{
    /// <summary>Cada cuántos minutos hay una marca.</summary>
    public const int MinuteStep = 5;

    private const int HoursPerTurn = 12;

    public bool Contains(TimeOnly time) => time >= First && time <= Last;

    public IEnumerable<int> Hours => Enumerable.Range(First.Hour, Last.Hour - First.Hour + 1);

    /// <summary>Las marcas de una hora, de cinco en cinco minutos.</summary>
    public static IEnumerable<TimeOnly> MarksOf(int hour) =>
        Enumerable.Range(0, 60 / MinuteStep).Select(i => new TimeOnly(hour, i * MinuteStep));

    /// <summary>Las vueltas que hacen falta para enseñar esos servicios sin que dos horas caigan en el mismo punto.</summary>
    public static IReadOnlyList<ClockFace> Of(IReadOnlyList<ArrivalWindow> windows)
    {
        var faces = new List<ClockFace>();

        foreach (var window in windows)
        {
            var isAmbiguous = window.Last.Hour - window.First.Hour >= HoursPerTurn
                || windows.Count(w => w.Service.Id == window.Service.Id) > 1;

            for (var hour = window.First.Hour; hour <= window.Last.Hour; hour += HoursPerTurn)
            {
                var first = hour == window.First.Hour ? window.First : new TimeOnly(hour, 0);
                var end = hour + HoursPerTurn - 1;
                var last = end >= window.Last.Hour ? window.Last : new TimeOnly(end, 59);
                var name = isAmbiguous ? $"{window.Service.Name} {first:HH}–{last:HH} h" : window.Service.Name;

                faces.Add(new ClockFace($"{window.Service.Id:N}-{first:HHmm}", name, window.Service, first, last));
            }
        }

        return faces;
    }
}
