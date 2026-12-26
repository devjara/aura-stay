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
/// El servicio del guardaequipaje contra SQL Server. Cada prueba deshace lo que escribe.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class LuggageServiceSqlTests(SqlTestDatabase database)
{
    private static StoragePiece Piece(string tag) => new(Guid.NewGuid(), tag, LuggagePieceKind.Suitcase, false, null);

    private LuggageService Service() =>
        new(new SqlContextFactory(database), new Tenant(), TestSession.For(null), TestGuard.Allow, NullLogger<LuggageService>.Instance);

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }

    /// <summary>
    /// El siguiente tag libre salta los que ya están en uso.
    /// </summary>
    [Fact]
    public async Task The_next_free_tag_skips_the_ones_in_use()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();

        await store.TagPoolAsync();
        var free = store.NextFreeTag();

        Assert.NotNull(free);
        Assert.Null(await store.TicketByTagAsync(free!));
    }

    /// <summary>
    /// Dos taps seguidos no devuelven el mismo tag.
    /// </summary>
    [Fact]
    public async Task Two_taps_in_a_row_do_not_hand_out_the_same_tag()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();

        await store.TagPoolAsync();
        var first = store.NextFreeTag();
        var second = store.NextFreeTag([first!]);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotEqual(first, second);
    }

    /// <summary>
    /// Un tag que ya tiene dueño no se puede volver a asignar.
    /// </summary>
    [Fact]
    public async Task A_tag_already_in_use_cannot_be_assigned_again()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var racks = await store.RacksAsync();

        var draft = new StorageTicket(
            Guid.NewGuid(), "", "Noa Medina", racks[0].Id,
            StorageMoment.PreCheckIn, store.Now,
            [Piece("TAG-01")]);

        var error = await store.CreateAsync(draft);

        Assert.NotNull(error);
        Assert.Contains("TAG-01", error);
    }

    /// <summary>
    /// El mismo tag dos veces en el mismo folio tampoco pasa.
    /// </summary>
    [Fact]
    public async Task The_same_tag_twice_in_one_ticket_is_rejected()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var racks = await store.RacksAsync();
        await store.TagPoolAsync();
        var free = store.NextFreeTag()!;

        var draft = new StorageTicket(
            Guid.NewGuid(), "", "Noa Medina", racks[0].Id,
            StorageMoment.PreCheckIn, store.Now,
            [Piece(free), Piece(free)]);

        var error = await store.CreateAsync(draft);

        Assert.NotNull(error);
        Assert.Contains("repetido", error);
    }

    /// <summary>
    /// Un folio sin piezas no se guarda.
    /// </summary>
    [Fact]
    public async Task A_ticket_with_no_pieces_is_rejected()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var racks = await store.RacksAsync();

        var draft = new StorageTicket(
            Guid.NewGuid(), "", "Noa Medina", racks[0].Id,
            StorageMoment.PreCheckIn, store.Now, []);

        Assert.NotNull(await store.CreateAsync(draft));
    }

    /// <summary>
    /// Al entregar, los tags del folio vuelven al pool.
    /// </summary>
    [Fact]
    public async Task Delivering_returns_the_tags_to_the_pool()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();

        var ticket = await store.TicketByTagAsync("TAG-01");
        Assert.NotNull(ticket);

        foreach (var piece in ticket!.Pieces)
            await store.VerifyPieceAsync(ticket.Id, piece.Tag);

        Assert.Null(await store.DeliverAsync(ticket.Id));

        var pool = await store.TagPoolAsync();

        Assert.All(ticket.Tags, tag =>
            Assert.True(pool.First(s => s.Code == tag).IsFree));
    }

    /// <summary>
    /// Un folio incompleto no se cierra sin motivo escrito.
    /// </summary>
    [Fact]
    public async Task An_incomplete_ticket_will_not_close_without_a_reason()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var ticket = (await store.TicketByTagAsync("TAG-01"))!;

        await store.VerifyPieceAsync(ticket.Id, "TAG-01");

        var error = await store.DeliverAsync(ticket.Id);

        Assert.NotNull(error);
        Assert.Contains("parcial", error);
    }

    /// <summary>
    /// Con motivo, la excepción se autoriza y queda escrita.
    /// </summary>
    [Fact]
    public async Task With_a_reason_the_partial_handover_is_recorded()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var ticket = (await store.TicketByTagAsync("TAG-01"))!;

        Assert.Null(await store.DeliverAsync(ticket.Id, "Se lleva solo las maletas"));

        var after = (await store.TicketAsync(ticket.Id))!;

        Assert.True(after.IsDelivered);
        Assert.Equal("Se lleva solo las maletas", after.PartialReason);
    }

    /// <summary>
    /// Una entrega completa no guarda motivo aunque se le pase uno.
    /// </summary>
    [Fact]
    public async Task A_complete_handover_records_no_exception()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var ticket = (await store.TicketByTagAsync("TAG-01"))!;

        foreach (var piece in ticket.Pieces)
            await store.VerifyPieceAsync(ticket.Id, piece.Tag);

        Assert.Null(await store.DeliverAsync(ticket.Id, "sobra"));

        Assert.Null((await store.TicketAsync(ticket.Id))!.PartialReason);
    }

    /// <summary>
    /// Un folio ya entregado no se entrega dos veces.
    /// </summary>
    [Fact]
    public async Task A_delivered_ticket_cannot_be_delivered_again()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var ticket = (await store.TicketByTagAsync("TAG-01"))!;

        await store.DeliverAsync(ticket.Id, "motivo");

        Assert.NotNull(await store.DeliverAsync(ticket.Id, "otro"));
    }

    /// <summary>
    /// Un tag ajeno al folio no verifica nada.
    /// </summary>
    [Fact]
    public async Task A_tag_from_another_ticket_verifies_nothing()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var ticket = (await store.TicketByTagAsync("TAG-01"))!;

        Assert.Null(await store.VerifyPieceAsync(ticket.Id, "TAG-09"));
        Assert.Equal(0, (await store.TicketAsync(ticket.Id))!.VerifiedCount);
    }

    /// <summary>
    /// Leer dos veces el mismo tag no cuenta la pieza dos veces.
    /// </summary>
    [Fact]
    public async Task Scanning_the_same_tag_twice_counts_once()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var ticket = (await store.TicketByTagAsync("TAG-01"))!;

        Assert.NotNull(await store.VerifyPieceAsync(ticket.Id, "TAG-01"));
        Assert.Null(await store.VerifyPieceAsync(ticket.Id, "TAG-01"));

        Assert.Equal(1, (await store.TicketAsync(ticket.Id))!.VerifiedCount);
    }

    /// <summary>
    /// El tag se lee sin distinguir mayúsculas.
    /// </summary>
    [Fact]
    public async Task Tags_are_read_regardless_of_case()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var ticket = (await store.TicketByTagAsync("TAG-01"))!;

        Assert.NotNull(await store.VerifyPieceAsync(ticket.Id, "tag-01"));
    }

    /// <summary>
    /// Deshacer una verificación devuelve la pieza a pendiente.
    /// </summary>
    [Fact]
    public async Task Undoing_a_scan_puts_the_piece_back_as_pending()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var ticket = (await store.TicketByTagAsync("TAG-01"))!;

        var verified = (await store.VerifyPieceAsync(ticket.Id, "TAG-01"))!;
        await store.UnverifyPieceAsync(ticket.Id, verified.Id);

        Assert.Equal(0, (await store.TicketAsync(ticket.Id))!.VerifiedCount);
    }

    /// <summary>
    /// Los bultos en resguardo no cuentan los ya verificados.
    /// </summary>
    [Fact]
    public async Task Pieces_in_storage_exclude_the_ones_already_handed_over()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var before = (await store.KpisAsync()).PiecesInStorage;

        var ticket = (await store.TicketByTagAsync("TAG-01"))!;
        await store.VerifyPieceAsync(ticket.Id, "TAG-01");

        Assert.Equal(before - 1, (await store.KpisAsync()).PiecesInStorage);
    }

    /// <summary>
    /// Una entrega parcial no cuenta como entrega verificada del día.
    /// </summary>
    [Fact]
    public async Task A_partial_handover_is_not_a_verified_delivery()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var before = (await store.KpisAsync()).DeliveredToday;

        var ticket = (await store.TicketByTagAsync("TAG-01"))!;
        await store.DeliverAsync(ticket.Id, "El huésped vuelve mañana");

        Assert.Equal(before, (await store.KpisAsync()).DeliveredToday);
    }

    /// <summary>
    /// Las alertas suman frágiles y olvidados, que son dos cosas distintas.
    /// </summary>
    [Fact]
    public async Task Alerts_add_fragile_pieces_and_forgotten_tickets()
    {
        var kpis = await Service().KpisAsync();

        Assert.Equal(kpis.FragilePieces + kpis.OverdueTickets, kpis.Alerts);
    }

    /// <summary>
    /// Los tags libres y los usados suman los que sirven: un tag dañado o perdido no cuenta.
    /// </summary>
    [Fact]
    public async Task Free_and_used_tags_add_up_to_the_usable_pool()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var kpis = await store.KpisAsync();

        await using var db = database.CreateContext();
        var usable = await db.LuggageTags.CountAsync(t => t.Kind == TagKind.Luggage && t.Condition == TagCondition.Ok);

        Assert.InRange(usable, 1, LuggageSeed.TagPoolSize - 1);
        Assert.Equal(usable, kpis.TagsInUse + kpis.TagsFree);
    }

    /// <summary>
    /// El buscador encuentra por código de tag, no solo por nombre.
    /// </summary>
    [Fact]
    public async Task The_search_finds_a_ticket_by_its_tag()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();

        var rows = await store.QueryAsync(new LuggageFilter
        {
            Search = "TAG-06",
            Scope = TicketScope.All
        });

        Assert.Single(rows);
        Assert.Equal("EQ-0048", rows[0].Code);
    }

    /// <summary>
    /// El buscador también encuentra por reserva y por pulsera.
    /// </summary>
    [Theory]
    [InlineData("AUR-2026-0087")]
    [InlineData("W-204")]
    [InlineData("camila")]
    public async Task The_search_also_finds_by_stay_wristband_and_name(string term)
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();

        var rows = await store.QueryAsync(new LuggageFilter { Search = term, Scope = TicketScope.All });

        Assert.Contains(rows, t => t.Code == "EQ-0048");
    }

    /// <summary>
    /// El ámbito por defecto deja fuera lo ya entregado.
    /// </summary>
    [Fact]
    public async Task The_default_scope_hides_what_is_already_delivered()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();

        var rows = await store.QueryAsync(new LuggageFilter());

        Assert.All(rows, t => Assert.False(t.IsDelivered));
    }

    /// <summary>
    /// El filtro de frágiles deja solo folios con alguna pieza frágil.
    /// </summary>
    [Fact]
    public async Task The_fragile_filter_keeps_only_tickets_with_fragile_pieces()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();

        var rows = await store.QueryAsync(new LuggageFilter
        {
            Kind = TicketKindFilter.Fragile,
            Scope = TicketScope.All
        });

        Assert.NotEmpty(rows);
        Assert.All(rows, t => Assert.True(t.HasFragile));
    }

    /// <summary>
    /// Los folios olvidados salen arriba, por encima de los recientes.
    /// </summary>
    [Fact]
    public async Task Forgotten_tickets_sort_to_the_top()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();

        var rows = await store.QueryAsync(new LuggageFilter());

        Assert.True(rows[0].IsOverdue(store.Now));
    }

    /// <summary>
    /// La ocupación de una bodega cuenta bultos, no folios.
    /// </summary>
    [Fact]
    public async Task Rack_occupancy_counts_pieces_and_not_tickets()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();

        var principal = (await store.OccupancyAsync())
            .First(r => r.Rack.Area == "Bodega Principal");

        Assert.True(principal.Pieces > principal.Tickets);
    }

    /// <summary>
    /// Entregar un folio vacía su sitio en la bodega.
    /// </summary>
    [Fact]
    public async Task Delivering_frees_up_room_in_the_rack()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var ticket = (await store.TicketByTagAsync("TAG-01"))!;

        var before = (await store.OccupancyAsync()).First(r => r.Rack.Id == ticket.RackId).Pieces;

        await store.DeliverAsync(ticket.Id, "fin de la prueba");

        var after = (await store.OccupancyAsync()).First(r => r.Rack.Id == ticket.RackId).Pieces;

        Assert.Equal(before - ticket.PieceCount, after);
    }

    /// <summary>
    /// El folio nuevo sigue al último, no repite ni salta.
    /// </summary>
    [Fact]
    public async Task A_new_ticket_takes_the_next_code()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var racks = await store.RacksAsync();
        await store.TagPoolAsync();
        var free = store.NextFreeTag()!;

        var draft = new StorageTicket(
            Guid.NewGuid(), "", "Noa Medina", racks[0].Id,
            StorageMoment.PreCheckIn, store.Now, [Piece(free)]);

        Assert.Null(await store.CreateAsync(draft));

        var saved = (await store.TicketAsync(draft.Id))!;

        Assert.Equal("EQ-0049", saved.Code);
    }
}
