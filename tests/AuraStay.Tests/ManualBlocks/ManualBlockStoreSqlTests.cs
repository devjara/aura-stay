using AuraStay.Tests.Support.Fixtures;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Availability.Models;
using AuraStay.Web.Features.Hospitality.Availability.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;
using D = AuraStay.Web.Common.Domain;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.ManualBlocks;

/// <summary>
/// Bloqueos manuales contra SQL Server: lo que la pantalla promete, ahora en la base.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class ManualBlockStoreSqlTests(SqlTestDatabase database)
{
    private static readonly Guid Property = SeedIds.Property;
    private static readonly BlockActor Actor = new(SeedIds.Management, "Prueba", "Admin");
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
    private static DateOnly Far(int offset) => Today.AddDays(900 + offset);

    private ManualBlockStore Store => new(new Factory(database));

    [Fact]
    public async Task A_single_night_gap_between_bookings_can_be_blocked_without_touching_either_reservation()
    {
        var from = Far(200);
        string unit;
        await using (var db = database.CreateContext())
        {
            var template = await db.Bookings.IgnoreQueryFilters().FirstAsync(b => b.PropertyId == Property && b.Status == D.BookingStatus.Confirmed);
            unit = await db.Units.IgnoreQueryFilters().Where(u => u.Id == template.UnitId).Select(u => u.Name).SingleAsync();
            foreach (var offset in new[] { 0, 3 })
            {
                var row = (E.Booking)db.Entry(template).CurrentValues.ToObject();
                row.Id = Guid.CreateVersion7();
                row.RowVersion = null;
                row.BookingCode = $"GAP-{Guid.NewGuid():N}"[..20];
                row.CheckIn = from.AddDays(offset);
                row.CheckOut = row.CheckIn.AddDays(2);
                db.Bookings.Add(row);
            }
            await db.SaveChangesAsync();
        }
        Assert.Empty(await Store.ConflictsAsync(Property, unit, from.AddDays(2), from.AddDays(3)));
        Assert.False((await Store.CreateManyAsync(Property, [unit], from.AddDays(1), from.AddDays(4), BlockKind.Maintenance, null, true, Actor)).Succeeded);
        var gap = await Store.CreateManyAsync(Property, [unit], from.AddDays(2), from.AddDays(3), BlockKind.Maintenance, null, true, Actor);
        Assert.True(gap.Succeeded);
        Assert.Single(gap.Created);
    }

    [Fact]
    public async Task A_bulk_create_makes_the_same_block_on_every_unit()
    {
        var units = await UnitsAsync(3);
        var from = Far(0);

        var result = await Store.CreateManyAsync(Property, units, from, from.AddDays(2), BlockKind.DeepCleaning,
            "Fumigación general", exportToIcal: true, Actor);

        Assert.True(result.Succeeded);
        Assert.Equal(3, result.Created.Count);
        Assert.All(result.Created, b => Assert.Equal("Prueba", b.CreatedBy));

        await using var db = database.CreateContext();
        Assert.Equal(3, await db.ManualBlocks.IgnoreQueryFilters().CountAsync(b => b.StartDate == from && b.Notes == "Fumigación general"));
        Assert.True(await db.AuditEntries.AnyAsync(a => a.Module == "bookings" && a.Action.Contains("Bloqueó 3 unidades")));
    }

    /// <summary>
    /// Todo o nada. Una fumigación de cuatro cabañas en la que entran tres y
    /// falla una deja la cuarta vendiéndose sin que nadie se dé cuenta.
    /// </summary>
    [Fact]
    public async Task If_one_unit_in_the_batch_clashes_none_is_created()
    {
        var units = await UnitsAsync(3);
        var from = Far(10);
        await Store.CreateManyAsync(Property, [units[1]], from, from.AddDays(3), BlockKind.Maintenance, null, true, Actor);

        var result = await Store.CreateManyAsync(Property, units, from.AddDays(1), from.AddDays(2), BlockKind.OwnerUse, null, true, Actor);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Conflicts, c => c.StartsWith(units[1]));

        await using var db = database.CreateContext();
        Assert.False(await db.ManualBlocks.IgnoreQueryFilters().AnyAsync(b => b.StartDate == from.AddDays(1)));
    }

    [Fact]
    public async Task A_batch_with_no_units_an_invalid_range_or_an_external_reason_creates_nothing()
    {
        var units = await UnitsAsync(1);
        var from = Far(20);

        Assert.False((await Store.CreateManyAsync(Property, [], from, from.AddDays(1), BlockKind.Internal, null, true, Actor)).Succeeded);
        Assert.False((await Store.CreateManyAsync(Property, units, from, from, BlockKind.Internal, null, true, Actor)).Succeeded);
        Assert.False((await Store.CreateManyAsync(Property, units, from, from.AddDays(1), BlockKind.ExternalIcal, null, true, Actor)).Succeeded);
        Assert.False((await Store.CreateManyAsync(Property, ["No existe"], from, from.AddDays(1), BlockKind.Internal, null, true, Actor)).Succeeded);
    }

    /// <summary>Un bloqueo no puede tapar una reserva viva: el conflicto cita su folio.</summary>
    [Fact]
    public async Task A_block_over_a_live_booking_is_refused_with_its_code()
    {
        var (unit, code, checkIn, checkOut) = await LiveBookingAsync();

        var result = await Store.CreateManyAsync(Property, [unit], checkIn, checkOut, BlockKind.Maintenance, null, true, Actor);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Conflicts, c => c.Contains(code));
    }

    /// <summary>Una retención web sin caducar también estorba; una caducada no.</summary>
    [Fact]
    public async Task A_live_web_hold_clashes_and_an_expired_one_does_not()
    {
        var units = await UnitsAsync(2);
        var from = Far(30);
        await HoldAsync(units[0], from, from.AddDays(2), minutes: 10);
        await HoldAsync(units[1], from, from.AddDays(2), minutes: -5);

        Assert.Contains(await Store.ConflictsAsync(Property, units[0], from, from.AddDays(1)), c => c.StartsWith("Retención web"));
        Assert.Empty(await Store.ConflictsAsync(Property, units[1], from, from.AddDays(1)));
    }

    /// <summary>
    /// Un bloqueo siempre solapa consigo mismo. Sin excluirlo no se podría
    /// alargar un día una obra ya registrada.
    /// </summary>
    [Fact]
    public async Task Extending_a_block_does_not_clash_with_itself()
    {
        var units = await UnitsAsync(1);
        var from = Far(40);
        var block = (await Store.CreateManyAsync(Property, units, from, from.AddDays(2), BlockKind.Maintenance, "Obra", true, Actor)).Created[0];

        var result = await Store.UpdateAsync(Property, block.Id, from, from.AddDays(3), BlockKind.Maintenance, "Obra", true, Actor);

        Assert.True(result.Succeeded);
        Assert.Equal(from.AddDays(3), result.Created[0].To);
    }

    [Fact]
    public async Task Editing_changes_reason_note_and_export_without_touching_the_unit()
    {
        var units = await UnitsAsync(1);
        var from = Far(50);
        var block = (await Store.CreateManyAsync(Property, units, from, from.AddDays(2), BlockKind.Maintenance, "Obra", true, Actor)).Created[0];

        var result = await Store.UpdateAsync(Property, block.Id, from, from.AddDays(2), BlockKind.Internal, "Cortesía", false, Actor);

        var updated = Assert.Single(result.Created);
        Assert.Equal(units[0], updated.UnitName);
        Assert.Equal(BlockKind.Internal, updated.Kind);
        Assert.Equal("Cortesía", updated.Note);
        Assert.False(updated.ExportToIcal);
    }

    [Fact]
    public async Task Editing_onto_a_booking_returns_the_code_in_the_conflict()
    {
        var (unit, code, checkIn, _) = await LiveBookingAsync();
        var from = Far(60);
        var block = (await Store.CreateManyAsync(Property, [unit], from, from.AddDays(1), BlockKind.Internal, null, true, Actor)).Created[0];

        var result = await Store.UpdateAsync(Property, block.Id, checkIn, checkIn.AddDays(1), BlockKind.Internal, null, true, Actor);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Conflicts, c => c.Contains(code));
    }

    [Fact]
    public async Task Editing_something_that_does_not_exist_returns_a_reason()
    {
        var result = await Store.UpdateAsync(Property, Guid.CreateVersion7(), Far(70), Far(71), BlockKind.Internal, null, true, Actor);

        Assert.False(result.Succeeded);
        Assert.Contains("ya no existe", Assert.Single(result.Conflicts));
    }

    /// <summary>
    /// Un bloqueo que empezó antes de hoy se acorta, no se borra: esas noches
    /// estuvieron fuera de venta de verdad. Y la unidad se vende esta noche.
    /// </summary>
    [Fact]
    public async Task Releasing_an_in_progress_block_cuts_it_at_today()
    {
        using var scope = SqlTestDatabase.Rollback();
        var id = await RawBlockAsync(Today.AddDays(-2), Today.AddDays(3));

        Assert.True(await Store.ReleaseAsync(Property, id, Today, Actor));

        await using var db = database.CreateContext();
        var row = await db.ManualBlocks.IgnoreQueryFilters().SingleAsync(b => b.Id == id);
        Assert.Equal(Today, row.EndDate);
        Assert.NotNull(row.ReleasedAtUtc);
    }

    [Fact]
    public async Task Releasing_a_block_that_has_not_started_deletes_it()
    {
        var id = await RawBlockAsync(Far(80), Far(82));

        Assert.True(await Store.ReleaseAsync(Property, id, Today, Actor));

        await using var db = database.CreateContext();
        Assert.False(await db.ManualBlocks.IgnoreQueryFilters().AnyAsync(b => b.Id == id));
    }

    [Fact]
    public async Task Releasing_a_finished_block_removes_it_from_the_history()
    {
        var id = await RawBlockAsync(Today.AddDays(-900), Today.AddDays(-898));

        Assert.True(await Store.ReleaseAsync(Property, id, Today, Actor));

        await using var db = database.CreateContext();
        Assert.False(await db.ManualBlocks.IgnoreQueryFilters().AnyAsync(b => b.Id == id));
    }

    [Fact]
    public async Task Releasing_something_that_does_not_exist_does_not_blow_up()
    {
        Assert.False(await Store.ReleaseAsync(Property, Guid.CreateVersion7(), Today, Actor));
    }

    /// <summary>Lo que trae la sincronización iCal no se edita ni se libera a mano.</summary>
    [Fact]
    public async Task External_ical_blocks_cannot_be_edited_or_released()
    {
        var id = await RawBlockAsync(Far(90), Far(92), D.BlockKind.ExternalIcal);

        var edit = await Store.UpdateAsync(Property, id, Far(90), Far(93), BlockKind.Internal, null, true, Actor);
        Assert.Equal(ManualBlockStore.ExternalMessage, Assert.Single(edit.Conflicts));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Store.ReleaseAsync(Property, id, Today, Actor));

        var listed = Assert.Single(await Store.BlocksAsync(Property, Far(90), Far(92)), b => b.Id == id);
        Assert.Equal(BlockKind.ExternalIcal, listed.Kind);
    }

    /// <summary>Otra propiedad no ve ni toca los bloqueos de esta.</summary>
    [Fact]
    public async Task Another_property_neither_sees_nor_releases_these_blocks()
    {
        var id = await RawBlockAsync(Far(100), Far(101));
        var elsewhere = Guid.CreateVersion7();

        Assert.Empty(await Store.BlocksAsync(elsewhere));
        Assert.False(await Store.ReleaseAsync(elsewhere, id, Today, Actor));
    }

    private async Task<string[]> UnitsAsync(int count)
    {
        await using var db = database.CreateContext();
        return await db.Units.IgnoreQueryFilters().Where(u => u.PropertyId == Property)
            .OrderBy(u => u.Name).Select(u => u.Name).Take(count).ToArrayAsync();
    }

    private async Task<(string Unit, string Code, DateOnly CheckIn, DateOnly CheckOut)> LiveBookingAsync()
    {
        await using var db = database.CreateContext();
        var row = await (
            from b in db.Bookings.IgnoreQueryFilters()
            join u in db.Units.IgnoreQueryFilters() on b.UnitId equals u.Id
            where b.PropertyId == Property && b.Status == D.BookingStatus.Confirmed
            orderby b.CheckIn
            select new { u.Name, b.BookingCode, b.CheckIn, b.CheckOut })
            .FirstAsync();
        return (row.Name, row.BookingCode, row.CheckIn, row.CheckOut);
    }

    private async Task<Guid> RawBlockAsync(DateOnly from, DateOnly to, D.BlockKind kind = D.BlockKind.Maintenance)
    {
        await using var db = database.CreateContext();
        var unitId = await db.Units.IgnoreQueryFilters().Where(u => u.PropertyId == Property).OrderByDescending(u => u.Name).Select(u => u.Id).FirstAsync();
        var id = Guid.CreateVersion7();
        db.ManualBlocks.Add(new E.ManualBlock
        {
            Id = id, PropertyId = Property, UnitId = unitId, StartDate = from, EndDate = to, Reason = kind,
            ExportToIcal = kind != D.BlockKind.ExternalIcal, CreatedByUserId = SeedIds.Management, CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        return id;
    }

    private async Task HoldAsync(string unitName, DateOnly from, DateOnly to, int minutes)
    {
        await using var db = database.CreateContext();
        var unitId = await db.Units.IgnoreQueryFilters().Where(u => u.PropertyId == Property && u.Name == unitName).Select(u => u.Id).FirstAsync();
        db.BookingLocks.Add(new E.BookingLock
        {
            Id = Guid.CreateVersion7(), PropertyId = Property, UnitId = unitId, SessionId = Guid.NewGuid().ToString("N"),
            CheckIn = from, CheckOut = to, ExpiresAtUtc = DateTime.UtcNow.AddMinutes(minutes), CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }

    private sealed class Factory(SqlTestDatabase database) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => database.CreateContext();
    }
}
