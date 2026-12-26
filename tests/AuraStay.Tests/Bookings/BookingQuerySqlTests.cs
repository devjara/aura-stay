using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Bookings;

/// <summary>La lista de reservas leída de SQL Server: lo que se guardó es lo que se ve.</summary>
[Collection(SqlCollection.Name)]
public sealed class BookingQuerySqlTests(SqlTestDatabase database)
{
    [Fact]
    public async Task Every_seeded_booking_comes_back_as_it_was_written()
    {
        var seed = new BookingSeed();
        var read = (await QueryAsync(seed, f => f)).ToDictionary(b => b.Code);

        Assert.All(seed.Bookings, expected =>
        {
            var actual = read[expected.Code];
            Assert.Equal((expected.UnitName, expected.CheckIn, expected.CheckOut), (actual.UnitName, actual.CheckIn, actual.CheckOut));
            Assert.Equal((expected.GuestName, expected.GuestPhone, expected.GuestPhoneCountry), (actual.GuestName, actual.GuestPhone, actual.GuestPhoneCountry));
            Assert.Equal((expected.Adults, expected.Children, expected.Companions.Count), (actual.Adults, actual.Children, actual.Companions.Count));
            Assert.Equal((expected.Source, expected.AddonsTotal), (actual.Source, actual.AddonsTotal));
        });
    }

    [Fact]
    public async Task Filters_combine_unit_source_status_and_guest()
    {
        var seed = new BookingSeed();
        var target = (await QueryAsync(seed, f => f)).First(b => b.Status == BookingStatus.Pending);

        var rows = await QueryAsync(seed, f => f with
        {
            Status = target.Status, Source = target.Source, UnitName = target.UnitName, Search = target.GuestName
        });

        Assert.Contains(rows, b => b.Id == target.Id);
        Assert.All(rows, b => Assert.Equal((target.Status, target.Source, target.UnitName, target.GuestName), (b.Status, b.Source, b.UnitName, b.GuestName)));
    }

    private Task<IReadOnlyList<Booking>> QueryAsync(BookingSeed seed, Func<BookingFilter, BookingFilter> narrow)
    {
        var filter = new BookingFilter { Preset = DateRangePreset.Custom, CustomFrom = seed.Today.AddDays(-90), CustomTo = seed.Today.AddDays(90) };
        return new BookingService(new SqlContextFactory(database), new Tenant(), StaffMailFixture.Session(SeedIds.Management),
            TestGuard.Allow, NullLogger<BookingService>.Instance).QueryAsync(narrow(filter));
    }

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
