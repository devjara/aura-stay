using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Luggage.Storage.Models;

namespace AuraStay.Tests.Support.Fixtures;

/// <summary>Las bodegas y los folios que se siembran en la base de pruebas.</summary>
public static class LuggageSeed
{
    public const int TagPoolSize = 40;

    public static readonly IReadOnlyList<RackOption> Racks =
    [
        new(Guid.Parse("a1000000-0000-0000-0000-000000000001"), "Rack A", "Bodega Principal", 20),
        new(Guid.Parse("a1000000-0000-0000-0000-000000000002"), "Mostrador", "Bell Desk", 10),
        new(Guid.Parse("a1000000-0000-0000-0000-000000000003"), "VIP", "Cuarto Frágil", 8)
    ];

    /// <summary>Los folios de la base de pruebas, con las horas contadas desde ese momento.</summary>
    public static IEnumerable<StorageTicket> Tickets(DateTime now)
    {
        var principal = Racks[0].Id;
        var bellDesk = Racks[1].Id;
        var fragile = Racks[2].Id;

        yield return new StorageTicket(
            Guid.Parse("b1000000-0000-0000-0000-000000000001"),
            "EQ-0048",
            "Camila Toledo",
            principal,
            StorageMoment.PreCheckIn,
            now.AddHours(-2).AddMinutes(-15),
            [
                Piece(1, "TAG-01", LuggagePieceKind.Suitcase, false, "Maleta rígida azul"),
                Piece(2, "TAG-02", LuggagePieceKind.Suitcase, false, "Maleta rígida gris"),
                Piece(3, "TAG-03", LuggagePieceKind.Suitcase, false, "Maleta blanda negra"),
                Piece(4, "TAG-04", LuggagePieceKind.Suitcase, true, "Maleta con vinos"),
                Piece(5, "TAG-05", LuggagePieceKind.Bag, false, "Bolsa negra"),
                Piece(6, "TAG-06", LuggagePieceKind.Bag, false, "Mochila gris")
            ])
        {
            Phone = "+52 81 1902 4466",
            BookingCode = "AUR-2026-0087",
            UnitName = "Suite Aura",
            WristbandId = "W-204"
        };

        yield return new StorageTicket(
            Guid.Parse("b1000000-0000-0000-0000-000000000002"),
            "EQ-0047",
            "Familia Lozano",
            bellDesk,
            StorageMoment.PostCheckOut,
            now.AddHours(-4).AddMinutes(-40),
            [
                Piece(7, "TAG-07", LuggagePieceKind.Suitcase, false, "Maleta verde") with
                {
                    VerifiedAt = now.AddMinutes(-9)
                },
                Piece(8, "TAG-08", LuggagePieceKind.Suitcase, false, "Maleta roja") with
                {
                    VerifiedAt = now.AddMinutes(-8)
                },
                Piece(9, "TAG-09", LuggagePieceKind.Bag, false, "Bolsa de playa"),
                Piece(10, "TAG-10", LuggagePieceKind.Box, false, "Carriola plegable")
            ])
        {
            Phone = "+52 55 3131 4141",
            BookingCode = "AUR-2026-0049",
            UnitName = "Cabaña Dunas"
        };

        yield return new StorageTicket(
            Guid.Parse("b1000000-0000-0000-0000-000000000003"),
            "EQ-0046",
            "Giulia Santoro",
            fragile,
            StorageMoment.Temporary,
            now.AddHours(-6),
            [
                Piece(11, "TAG-11", LuggagePieceKind.Box, true, "Caja con cristalería"),
                Piece(12, "TAG-12", LuggagePieceKind.SportsGear, false, "Tabla de surf")
            ])
        {
            Phone = "+39 02 1234 5678"
        };

        yield return new StorageTicket(
            Guid.Parse("b1000000-0000-0000-0000-000000000004"),
            "EQ-0042",
            "Thiago Ferrer",
            principal,
            StorageMoment.PostCheckOut,
            now.AddHours(-29),
            [
                Piece(13, "TAG-13", LuggagePieceKind.Suitcase, false, "Maleta café"),
                Piece(14, "TAG-14", LuggagePieceKind.Bag, false, "Mochila de montaña")
            ])
        {
            Phone = "+54 11 5566 7788",
            BookingCode = "AUR-2026-0031",
            UnitName = "Loft Salina"
        };

        yield return new StorageTicket(
            Guid.Parse("b1000000-0000-0000-0000-000000000005"),
            "EQ-0045",
            "Bruno Zamora",
            bellDesk,
            StorageMoment.PreCheckIn,
            now.AddHours(-8),
            [
                Piece(15, "TAG-15", LuggagePieceKind.Suitcase, false, "Maleta plateada") with
                {
                    VerifiedAt = now.AddHours(-3)
                },
                Piece(16, "TAG-16", LuggagePieceKind.Bag, false, "Bolsa de mano") with
                {
                    VerifiedAt = now.AddHours(-3)
                }
            ])
        {
            Phone = "+52 81 4477 2200",
            BookingCode = "AUR-2026-0066",
            UnitName = "Cabaña Marea",
            DeliveredAt = now.AddHours(-3)
        };
    }

    /// <summary>Una pieza sembrada, con id estable para que no baile entre recargas.</summary>
    private static StoragePiece Piece(
        int seed, string tag, LuggagePieceKind kind, bool isFragile, string description) =>
        new(Guid.Parse($"c1000000-0000-0000-0000-{seed:000000000000}"), tag, kind, isFragile, description);
}
