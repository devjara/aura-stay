using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Luggage.Storage.Models;
using AuraStay.Web.Features.Luggage.Storage.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Luggage;

/// <summary>
/// El equipaje se vincula a reservas reales, contra SQL Server.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class LuggageStaysSqlTests(SqlTestDatabase database)
{
    /// <summary>El desplegable ofrece a quien está, llega o sale hoy, y a nadie más.</summary>
    [Fact]
    public async Task The_choices_are_the_stays_of_today_in_the_database()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        await using var db = database.CreateContext();
        var expected = await db.Bookings.IgnoreQueryFilters()
            .Where(b => b.PropertyId == SeedIds.Property
                && (b.Status == BookingStatus.CheckedIn || (b.Status != BookingStatus.Cancelled && b.CheckIn <= today && b.CheckOut >= today)))
            .Select(b => b.BookingCode).ToListAsync();

        var stays = await Service().StaysAsync();

        Assert.NotEmpty(stays);
        Assert.Equal(expected.Order(), stays.Select(s => s.Code).Order());
        Assert.All(stays, s => Assert.NotEmpty(s.GuestName));
    }

    /// <summary>El folio queda unido a la reserva elegida; con una que no existe, no se guarda.</summary>
    [Fact]
    public async Task A_ticket_is_linked_to_a_real_booking_or_not_saved()
    {
        var service = Service();
        var stay = (await service.StaysAsync())[0];
        var rack = (await service.RacksAsync())[0].Id;
        var draft = await DraftAsync(service, rack, stay.Code);
        var unknown = await DraftAsync(service, rack, "AUR-0000-0000");

        try
        {
            Assert.Contains("AUR-0000-0000", await service.CreateAsync(unknown));
            Assert.Null(await service.CreateAsync(draft));

            await using var db = database.CreateContext();
            Assert.False(await db.LuggageTickets.IgnoreQueryFilters().AnyAsync(t => t.Id == unknown.Id));
            Assert.Equal(stay.Code, await db.LuggageTickets.IgnoreQueryFilters().Where(t => t.Id == draft.Id).Select(t => t.Booking!.BookingCode).SingleAsync());
        }
        finally
        {
            await using var db = database.CreateContext();
            await db.LuggagePieces.IgnoreQueryFilters().Where(p => p.LuggageTicketId == draft.Id).ExecuteDeleteAsync();
            await db.LuggageTickets.IgnoreQueryFilters().Where(t => t.Id == draft.Id).ExecuteDeleteAsync();
        }
    }

    private static async Task<StorageTicket> DraftAsync(LuggageService service, Guid rack, string booking)
    {
        await service.TagPoolAsync();
        return new StorageTicket(Guid.NewGuid(), "", "Huésped de prueba", rack, StorageMoment.PreCheckIn, DateTime.Now,
            [new StoragePiece(Guid.NewGuid(), service.NextFreeTag()!, LuggagePieceKind.Suitcase, false, null)]) { BookingCode = booking };
    }

    private LuggageService Service() =>
        new(new SqlContextFactory(database), new Tenant(), TestGuard.Allow, NullLogger<LuggageService>.Instance);

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
