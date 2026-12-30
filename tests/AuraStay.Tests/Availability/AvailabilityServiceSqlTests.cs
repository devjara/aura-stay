using System.Security.Claims;
using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Availability.Models;
using AuraStay.Web.Features.Hospitality.Availability.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using BlockKind = AuraStay.Web.Features.Hospitality.Availability.Models.BlockKind;
using BookingStatus = AuraStay.Web.Features.Hospitality.Bookings.Models.BookingStatus;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Availability;

/// <summary>La cinta de disponibilidad contra SQL Server. Los bloqueos se guardan en su propia transacción, así que la prueba que crea uno lo quita.</summary>
[Collection(SqlCollection.Name)]

public sealed class AvailabilityServiceSqlTests(SqlTestDatabase database)
{
    private async Task<(AvailabilityService Store, BookingService Bookings)> BuildAsync()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString()),
            new Claim(ClaimTypes.Role, nameof(UserRole.Admin)),
            new Claim(AuthClaims.PropertyId, SeedIds.Property.ToString())
        ], "test"));
        var provider = new ServiceCollection().AddScoped(_ => database.CreateContext()).BuildServiceProvider();
        var principal = new PrincipalAccessor(new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } }, provider, NullLogger<PrincipalAccessor>.Instance);
        var session = new SessionUser(principal);
        var factory = new SqlContextFactory(database);
        var bookings = new BookingService(factory, new Tenant(), session, TestGuard.Allow, NullLogger<BookingService>.Instance);
        var store = new AvailabilityService(bookings, new ManualBlockStore(factory), new Tenant(), session, principal,
            new AccessGrantCache(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<AccessGrantCache>.Instance));
        await store.LoadAsync();
        return (store, bookings);
    }

    private static AvailabilityFilter Window(AvailabilityService store, WindowSize size = WindowSize.Fortnight) =>
        new() { Anchor = store.Today, Size = size };

    [Theory]
    [InlineData(WindowSize.Week)]
    [InlineData(WindowSize.Fortnight)]
    [InlineData(WindowSize.Month)]
    public async Task The_grid_brings_one_column_per_day(WindowSize size)
    {
        var (store, _) = await BuildAsync();
        var data = await store.BuildChartAsync(Window(store, size));

        Assert.Equal((int)size, data.Days.Count);
        Assert.Equal(store.Today, data.Days[0].Date);
        Assert.Equal(store.Today.AddDays((int)size - 1), data.Days[^1].Date);
    }

    [Fact]
    public async Task There_is_one_row_per_unit_and_today_column_is_marked()
    {
        var (store, _) = await BuildAsync();
        var data = await store.BuildChartAsync(Window(store));

        Assert.Equal(store.Units.Count, data.Rows.Count);
        Assert.Single(data.Days, d => d.IsToday);
        Assert.All(data.Rows, r => Assert.Equal(store.Units.Count, data.Rows.Count));
    }

    [Fact]
    public async Task Within_a_row_no_bar_overlaps_another()
    {
        var (store, _) = await BuildAsync();

        foreach (var size in new[] { WindowSize.Week, WindowSize.Fortnight, WindowSize.Month })
        {
            foreach (var shift in new[] { -30, 0, 30 })
            {
                var filter = Window(store, size) with { Anchor = store.Today.AddDays(shift) };
                var data = await store.BuildChartAsync(filter);

                foreach (var row in data.Rows)
                {
                    var ordered = row.Segments.OrderBy(s => s.Offset).ToList();

                    for (var i = 1; i < ordered.Count; i++)
                    {
                        var previous = ordered[i - 1];
                        var current = ordered[i];

                        Assert.True(
                            previous.Offset + previous.Width <= current.Offset + 1e-9,
                            $"{row.Unit.Name}: '{previous.Label}' acaba en "
                            + $"{previous.Offset + previous.Width} y '{current.Label}' "
                            + $"empieza en {current.Offset}.");
                    }
                }
            }
        }
    }

    [Fact]
    public async Task Cancelled_bookings_do_not_occupy_the_unit()
    {
        using var scope = SqlTestDatabase.Rollback();
        var (store, bookings) = await BuildAsync();

        var all = await bookings.QueryAsync(new BookingFilter
        {
            Preset = DateRangePreset.Custom,
            CustomFrom = store.Today,
            CustomTo = store.Today.AddDays(13)
        });

        var victim = all.First(b => b.Status is BookingStatus.Pending or BookingStatus.Confirmed
            && store.Units.Any(u => u.Name == b.UnitName));

        var before = await store.BuildChartAsync(Window(store));
        var beforeCount = before.Rows
            .First(r => r.Unit.Name == victim.UnitName)
            .Segments.Count(s => s.SourceId == victim.Id);

        Assert.Equal(1, beforeCount);

        await bookings.TransitionAsync(victim.Id, BookingStatus.Cancelled, reason: "Cancelación de prueba");

        var after = await store.BuildChartAsync(Window(store));
        var afterCount = after.Rows
            .First(r => r.Unit.Name == victim.UnitName)
            .Segments.Count(s => s.SourceId == victim.Id);

        Assert.Equal(0, afterCount);
    }

    [Fact]
    public async Task A_column_occupancy_never_exceeds_the_total()
    {
        var (store, _) = await BuildAsync();
        var data = await store.BuildChartAsync(Window(store, WindowSize.Month));

        Assert.All(data.Days, day =>
        {
            Assert.InRange(day.Occupied, 0, day.Total);
            Assert.InRange(day.OccupancyPercent, 0, 100);
        });
    }

    [Fact]
    public async Task The_category_filter_leaves_only_its_family()
    {
        var (store, _) = await BuildAsync();

        foreach (var family in store.Families)
        {
            var data = await store.BuildChartAsync(Window(store) with { Family = family });

            Assert.NotEmpty(data.Rows);
            Assert.All(data.Rows, r => Assert.Equal(family, r.Family));

            Assert.All(data.Days, d => Assert.Equal(data.Rows.Count, d.Total));
        }
    }

    [Fact]
    public async Task The_seed_leaves_one_maintenance_active_today()
    {
        var (store, _) = await BuildAsync();
        var data = await store.BuildChartAsync(Window(store));

        Assert.Contains(data.Rows, r => r.UnderMaintenance);
    }

    [Fact]
    public async Task A_block_cannot_land_on_a_booking()
    {
        var (store, bookings) = await BuildAsync();

        var victim = (await bookings.QueryAsync(new BookingFilter
        {
            Preset = DateRangePreset.Custom,
            CustomFrom = store.Today,
            CustomTo = store.Today.AddDays(20)
        })).First(b => b.Status is not BookingStatus.Cancelled);

        var conflicts = await store.FindConflictsAsync(victim.UnitName, victim.CheckIn, victim.CheckOut);
        Assert.NotEmpty(conflicts);

        var result = await store.CreateBlocksAsync([victim.UnitName], victim.CheckIn, victim.CheckOut, BlockKind.Maintenance, null, exportToIcal: true);

        Assert.False(result.Succeeded);
        Assert.Empty(result.Created);
    }

    [Fact]
    public async Task Checking_in_the_day_another_checks_out_is_no_conflict()
    {
        var (store, bookings) = await BuildAsync();

        var victim = (await bookings.QueryAsync(new BookingFilter
        {
            Preset = DateRangePreset.Custom,
            CustomFrom = store.Today,
            CustomTo = store.Today.AddDays(30)
        })).First(b => b.Status is not BookingStatus.Cancelled);

        var conflicts = await store.FindConflictsAsync(
            victim.UnitName, victim.CheckOut, victim.CheckOut.AddDays(1));

        Assert.DoesNotContain(conflicts, c => c.Contains(victim.Code, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Free_today_counts_only_what_can_be_sold_today()
    {
        var (store, bookings) = await BuildAsync();
        var data = await store.BuildChartAsync(Window(store));

        var today = store.Today;

        var sold = (await bookings.QueryAsync(new BookingFilter
            {
                Preset = DateRangePreset.Custom,
                CustomFrom = today,
                CustomTo = today
            }))
            .Where(b => b.Status is not BookingStatus.Cancelled && b.CheckIn <= today && today < b.CheckOut)
            .Select(b => b.UnitName)
            .Distinct()
            .Count();

        Assert.InRange(data.Summary.FreeToday, 0, store.Units.Count - sold);
    }

    [Fact]
    public async Task The_period_summary_stays_within_range()
    {
        var (store, _) = await BuildAsync();
        var data = await store.BuildChartAsync(Window(store, WindowSize.Month));

        Assert.InRange(data.Summary.OccupancyPercent, 0, 100);
        Assert.InRange(data.Summary.FreeToday, 0, store.Units.Count);
        Assert.True(data.Summary.ActiveBlocks >= 0);
    }

    [Fact]
    public async Task Booking_bars_point_at_a_booking_that_exists()
    {
        var (store, bookings) = await BuildAsync();
        var data = await store.BuildChartAsync(Window(store, WindowSize.Month));

        var ids = data.Rows
            .SelectMany(r => r.Segments)
            .Where(s => s.Kind == SegmentKind.Booking)
            .Select(s => s.SourceId);

        foreach (var id in ids) Assert.NotNull(await bookings.FindByIdAsync(id));
    }

    [Fact]
    public async Task Each_bar_falls_in_its_own_unit_row()
    {
        var (store, _) = await BuildAsync();
        var data = await store.BuildChartAsync(Window(store, WindowSize.Month));

        foreach (var row in data.Rows)
            Assert.All(row.Segments, s => Assert.Equal(row.Unit.Name, s.UnitName));
    }

    [Fact]
    public async Task A_created_block_shows_on_the_tape_and_vanishes_when_released()
    {
        var (store, _) = await BuildAsync();
        var from = store.Today.AddDays(3300);
        var to = from.AddDays(3);
        var unit = store.Units[0].Name;
        var filter = new AvailabilityFilter { Anchor = from, Size = WindowSize.Week };
        Assert.Empty(await store.FindConflictsAsync(unit, from, to));

        var block = Assert.Single((await store.CreateBlocksAsync([unit], from, to, BlockKind.OwnerUse, "Prueba", exportToIcal: true)).Created);
        try
        {
            var segment = (await store.BuildChartAsync(filter)).Rows.First(r => r.Unit.Name == unit).Segments.Single(s => s.SourceId == block.Id);
            Assert.Equal(SegmentKind.Block, segment.Kind);
            Assert.Equal(0.5, segment.Offset);
            Assert.Equal(3.0, segment.Width);
        }
        finally
        {
            Assert.True(await store.ReleaseBlockAsync(block.Id));
        }

        Assert.DoesNotContain((await store.BuildChartAsync(filter)).Rows.SelectMany(r => r.Segments), s => s.SourceId == block.Id);
    }

    /// <summary>Lo que un huésped está pagando en la web se ve apartado, y deja de verse al caducar.</summary>
    [Fact]
    public async Task A_web_hold_shows_on_the_tape_until_it_expires()
    {
        using var scope = SqlTestDatabase.Rollback();
        var (store, _) = await BuildAsync();
        var from = store.Today.AddDays(3400);
        var filter = new AvailabilityFilter { Anchor = from, Size = WindowSize.Week };
        await using var db = database.CreateContext();
        var hold = new E.BookingLock
        {
            Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, UnitId = await db.Units.Where(u => u.PropertyId == SeedIds.Property && u.Name == store.Units[0].Name).Select(u => u.Id).SingleAsync(),
            SessionId = Guid.NewGuid().ToString("N"), CreatedAtUtc = DateTime.UtcNow, CheckIn = from, CheckOut = from.AddDays(2), ExpiresAtUtc = DateTime.UtcNow.AddMinutes(10)
        };
        db.BookingLocks.Add(hold);
        await db.SaveChangesAsync();
        Assert.Contains((await store.BuildChartAsync(filter)).Rows.SelectMany(r => r.Segments), s => s.SourceId == hold.Id && s.Kind == SegmentKind.Hold);

        hold.ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();
        Assert.DoesNotContain((await store.BuildChartAsync(filter)).Rows.SelectMany(r => r.Segments), s => s.SourceId == hold.Id);
    }

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
