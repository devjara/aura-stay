using AuraStay.Web.Features.Hospitality.Availability.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Tests.Support.Fixtures;

/// <summary>Los bloqueos manuales que se siembran en la base de pruebas, en huecos libres de las reservas.</summary>
public sealed class ManualBlockSeed(BookingSeed bookings)
{
    public DateOnly Today => bookings.Today;
    public IReadOnlyList<Unit> Units => bookings.Units;
    public IReadOnlyList<ManualBlock> Blocks { get; } = BuildBlocks(bookings.Units, bookings.Bookings, bookings.Today);

    private static List<ManualBlock> BuildBlocks(
        IReadOnlyList<Unit> units,
        IReadOnlyList<Booking> taken,
        DateOnly today)
    {
        if (units.Count == 0)
            return [];

        var blocks = new List<ManualBlock>();

        bool IsFree(string unitName, DateOnly from, DateOnly to) =>
            !taken.Any(b =>
                b.UnitName == unitName &&
                b.Status is not BookingStatus.Cancelled &&
                b.CheckIn < to && from < b.CheckOut) &&
            !blocks.Any(b => b.UnitName == unitName && b.From < to && from < b.To);

        void Place(
            int startOffset,
            int nights,
            BlockKind kind,
            string note,
            int daysCreatedAgo,
            string createdBy,
            bool exportToIcal = true)
        {
            for (var slide = 0; slide < 45; slide++)
            {
                var from = today.AddDays(startOffset + slide);
                var to = from.AddDays(nights);

                foreach (var unit in units)
                {
                    if (!IsFree(unit.Name, from, to))
                        continue;

                    blocks.Add(new ManualBlock
                    {
                        Id = Guid.NewGuid(),
                        UnitName = unit.Name,
                        From = from,
                        To = to,
                        Kind = kind,
                        Note = note,
                        CreatedOn = today.AddDays(-daysCreatedAgo),
                        CreatedBy = createdBy,
                        ExportToIcal = exportToIcal
                    });

                    return;
                }
            }
        }

        void PlaceInPast(
            int startOffset,
            int nights,
            BlockKind kind,
            string note,
            int daysCreatedAgo,
            string createdBy,
            bool exportToIcal = true)
        {
            for (var slide = 0; slide < 40; slide++)
            {
                var from = today.AddDays(startOffset - slide);
                var to = from.AddDays(nights);

                if (to > today)
                    continue;

                foreach (var unit in units)
                {
                    if (!IsFree(unit.Name, from, to))
                        continue;

                    blocks.Add(new ManualBlock
                    {
                        Id = Guid.NewGuid(),
                        UnitName = unit.Name,
                        From = from,
                        To = to,
                        Kind = kind,
                        Note = note,
                        CreatedOn = today.AddDays(-daysCreatedAgo),
                        CreatedBy = createdBy,
                        ExportToIcal = exportToIcal
                    });

                    return;
                }
            }
        }

        void PlaceCoveringToday(BlockKind kind, string note, int daysCreatedAgo, string createdBy)
        {
            (int Start, int Nights)[] candidates =
            [
                (-1, 4), (0, 3), (-2, 4), (0, 2), (-1, 2), (0, 1)
            ];

            foreach (var (start, nights) in candidates)
            {
                var from = today.AddDays(start);
                var to = from.AddDays(nights);

                foreach (var unit in units)
                {
                    if (!IsFree(unit.Name, from, to))
                        continue;

                    blocks.Add(new ManualBlock
                    {
                        Id = Guid.NewGuid(),
                        UnitName = unit.Name,
                        From = from,
                        To = to,
                        Kind = kind,
                        Note = note,
                        CreatedOn = today.AddDays(-daysCreatedAgo),
                        CreatedBy = createdBy,
                        ExportToIcal = true
                    });

                    return;
                }
            }
        }

        PlaceCoveringToday(
            BlockKind.Maintenance,
            "Repintado de terraza y cambio de mosquiteros.",
            6,
            "Marco Ibarra");

        Place(-4, 5, BlockKind.Maintenance, "Fuga en el baño principal.", 9, "Marco Ibarra");

        Place(4, 2, BlockKind.Internal, "Cortesía de prensa.", 2, "Lucía Herrera", exportToIcal: false);

        Place(9, 5, BlockKind.OwnerUse, "Estancia de los propietarios.", 20, "Daniel Ortega");

        Place(14, 2, BlockKind.DeepCleaning, "Lavado de alfombras y colchones.", 3, "Sofía Naranjo");

        Place(21, 3, BlockKind.PrivateEvent, "Boda Rivas-Luna, terraza y suite.", 11, "Daniel Ortega");

        Place(40, 10, BlockKind.SeasonalClosure, "Cierre por temporada baja.", 25, "Daniel Ortega");

        PlaceInPast(-6, 3, BlockKind.Maintenance, "Cambio de minisplit.", 14, "Marco Ibarra");

        return blocks;
    }
}
