using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Luggage.Storage.Models;
using AuraStay.Web.Features.Luggage.Storage.Services;
using Xunit;

namespace AuraStay.Tests.Luggage;

/// <summary>
/// El guardaequipaje: folios, piezas, tags y entrega verificada.
/// </summary>
/// <remarks>
/// Lo que se prueba aquí es lo que la pantalla no enseña hasta que ya es
/// tarde: que un tag no se preste dos veces, que un folio a medias no se
/// pueda cerrar sin motivo escrito y que los tags vuelvan al pool. Mirar la
/// pantalla confirma que se ve bien; esto confirma que cuenta bien.
/// </remarks>
public class LuggageStorageTests
{
    private static readonly DateTime Noon = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Unspecified);

    private static StoragePiece Piece(
        string tag,
        LuggagePieceKind kind = LuggagePieceKind.Suitcase,
        bool isFragile = false,
        string? description = null,
        DateTime? verifiedAt = null) =>
        new(Guid.NewGuid(), tag, kind, isFragile, description) { VerifiedAt = verifiedAt };

    private static StorageTicket Ticket(
        params StoragePiece[] pieces) =>
        new(Guid.NewGuid(), "EQ-0001", "Camila Toledo", Guid.NewGuid(),
            StorageMoment.PreCheckIn, Noon.AddHours(-1), pieces);

    // ─────────────────────────── estado del folio ────────────────────────────

    /// <summary>
    /// Sin ninguna pieza leída, el folio está entero en bodega.
    /// </summary>
    [Fact]
    public void A_ticket_with_nothing_scanned_is_in_storage()
    {
        var ticket = Ticket(Piece("TAG-01"), Piece("TAG-02"));

        Assert.Equal(TicketStatus.InStorage, ticket.Status);
        Assert.Equal("En resguardo", ticket.StatusLabel);
    }

    /// <summary>
    /// Una sola pieza leída ya cambia el folio a entrega a medias.
    /// </summary>
    /// <remarks>
    /// Es el estado que avisa de que alguien está retirando: dejarlo en «En
    /// resguardo» hasta la última pieza esconde justo el momento en el que se
    /// puede olvidar un bulto.
    /// </remarks>
    [Fact]
    public void One_scanned_piece_moves_the_ticket_to_verifying()
    {
        var ticket = Ticket(Piece("TAG-01", verifiedAt: Noon), Piece("TAG-02"));

        Assert.Equal(TicketStatus.Verifying, ticket.Status);
    }

    /// <summary>
    /// El estado enseña el avance, no solo la palabra.
    /// </summary>
    /// <remarks>
    /// «Verificando» a secas obliga a abrir el folio para saber si falta una
    /// pieza o cinco.
    /// </remarks>
    [Fact]
    public void The_verifying_label_carries_the_count()
    {
        var ticket = Ticket(
            Piece("TAG-01", verifiedAt: Noon),
            Piece("TAG-02", verifiedAt: Noon),
            Piece("TAG-03"),
            Piece("TAG-04"),
            Piece("TAG-05"),
            Piece("TAG-06"));

        Assert.Equal("Verificando (2/6)", ticket.StatusLabel);
        Assert.Equal(33, ticket.Progress);
    }

    /// <summary>
    /// Verificarlo todo no lo da por entregado por sí solo.
    /// </summary>
    /// <remarks>
    /// <b>Este importa.</b> Leer la última pieza y cerrar el folio son dos
    /// actos distintos: entre uno y otro el recepcionista todavía puede
    /// descubrir que una maleta no es de quien dice. Cerrarlo solo quitaría
    /// esa última oportunidad.
    /// </remarks>
    [Fact]
    public void Scanning_every_piece_does_not_close_the_ticket_by_itself()
    {
        var ticket = Ticket(Piece("TAG-01", verifiedAt: Noon), Piece("TAG-02", verifiedAt: Noon));

        Assert.True(ticket.IsComplete);
        Assert.False(ticket.IsDelivered);
        Assert.Equal(TicketStatus.Verifying, ticket.Status);
    }

    // ──────────────────────────── lo que falta ───────────────────────────────

    /// <summary>
    /// Lo que falta se nombra con tag y descripción, no con un número.
    /// </summary>
    /// <remarks>
    /// «Faltan 2» obliga a ir a mirar cuáles, y en ese momento quien entrega
    /// tiene las manos ocupadas.
    /// </remarks>
    [Fact]
    public void Missing_pieces_name_their_tag_and_description()
    {
        var ticket = Ticket(
            Piece("TAG-04", verifiedAt: Noon),
            Piece("TAG-05", LuggagePieceKind.Bag, description: "Bolsa negra"),
            Piece("TAG-06", LuggagePieceKind.Bag, description: "Mochila gris"));

        Assert.Equal(
            ["TAG-05 · Bolsa negra", "TAG-06 · Mochila gris"],
            ticket.Missing.Select(p => p.ShortLabel));
    }

    /// <summary>
    /// Una pieza sin descripción se nombra por su tipo, no queda en blanco.
    /// </summary>
    [Fact]
    public void A_piece_without_a_description_falls_back_to_its_kind()
    {
        var piece = Piece("TAG-09", LuggagePieceKind.Box);

        Assert.Equal("Caja / Carriola", piece.Title);
        Assert.Equal("TAG-09 · Caja / Carriola", piece.ShortLabel);
    }

    // ──────────────────────────── el desglose ────────────────────────────────

    /// <summary>
    /// El desglose del folio grande: seis piezas, cuatro maletas y dos bolsas.
    /// </summary>
    [Fact]
    public void The_breakdown_groups_pieces_by_kind()
    {
        var ticket = Ticket(
            Piece("TAG-01"), Piece("TAG-02"), Piece("TAG-03"), Piece("TAG-04"),
            Piece("TAG-05", LuggagePieceKind.Bag),
            Piece("TAG-06", LuggagePieceKind.Bag));

        Assert.Equal("6 piezas: 4 maletas · 2 bolsas", ticket.PiecesLabel);
    }

    /// <summary>
    /// Una sola pieza se dice en singular, de las dos maneras.
    /// </summary>
    [Fact]
    public void A_single_piece_reads_in_the_singular()
    {
        Assert.Equal("1 pieza: 1 maleta", Ticket(Piece("TAG-01")).PiecesLabel);
    }

    // ───────────────────────────── el reloj ──────────────────────────────────

    /// <summary>
    /// Un folio de hace más de un día cuenta como olvidado.
    /// </summary>
    /// <remarks>
    /// El huésped ya se fue: nadie va a venir a preguntar por él, así que lo
    /// tiene que decir la pantalla.
    /// </remarks>
    [Theory]
    [InlineData(23, false)]
    [InlineData(25, true)]
    public void A_ticket_older_than_a_day_counts_as_forgotten(int hours, bool expected)
    {
        var ticket = Ticket(Piece("TAG-01")) with { ReceivedAt = Noon.AddHours(-hours) };

        Assert.Equal(expected, ticket.IsOverdue(Noon));
    }

    /// <summary>
    /// Un folio ya entregado no se olvida, por viejo que sea.
    /// </summary>
    /// <remarks>
    /// Sin esto, el indicador de alertas subiría con cada folio cerrado de la
    /// semana pasada y dejaría de significar nada.
    /// </remarks>
    [Fact]
    public void A_delivered_ticket_is_never_forgotten()
    {
        var ticket = Ticket(Piece("TAG-01")) with
        {
            ReceivedAt = Noon.AddDays(-4),
            DeliveredAt = Noon.AddDays(-3)
        };

        Assert.False(ticket.IsOverdue(Noon));
    }

    /// <summary>
    /// El tiempo transcurrido se lee en horas y minutos.
    /// </summary>
    [Fact]
    public void Elapsed_time_reads_in_hours_and_minutes()
    {
        var ticket = Ticket(Piece("TAG-01")) with { ReceivedAt = Noon.AddHours(-2).AddMinutes(-15) };

        Assert.Equal("Hace 2h 15m", ticket.ElapsedLabel(Noon));
    }

    /// <summary>
    /// Recién recibido no dice «Hace 0 min».
    /// </summary>
    [Fact]
    public void A_ticket_just_received_says_so()
    {
        var ticket = Ticket(Piece("TAG-01")) with { ReceivedAt = Noon.AddSeconds(-20) };

        Assert.Equal("Recién ingresado", ticket.ElapsedLabel(Noon));
    }

    // ───────────────────────────── el pool ───────────────────────────────────

    /// <summary>
    /// El siguiente tag libre salta los que ya están en uso.
    /// </summary>
    [Fact]
    public void The_next_free_tag_skips_the_ones_in_use()
    {
        var store = new LuggageMockService();

        // La semilla toma del TAG-01 al TAG-14, menos los del folio entregado.
        var free = store.NextFreeTag();

        Assert.NotNull(free);
        Assert.Null(store.TicketByTag(free!));
    }

    /// <summary>
    /// Dos taps seguidos no devuelven el mismo tag.
    /// </summary>
    /// <remarks>
    /// <b>Este es el que importa del pool.</b> El modal aparta tags que
    /// todavía no se han guardado: sin contarlos, pulsar «Simular tap» seis
    /// veces crearía seis piezas con el mismo código y el folio saldría con
    /// una sola etiqueta repetida.
    /// </remarks>
    [Fact]
    public void Two_taps_in_a_row_do_not_hand_out_the_same_tag()
    {
        var store = new LuggageMockService();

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
        var store = new LuggageMockService();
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
    /// <remarks>
    /// Es distinto del anterior: ahí el tag lo tenía otro folio, aquí el
    /// propio. Pasaría si alguien acerca dos veces la misma maleta.
    /// </remarks>
    [Fact]
    public async Task The_same_tag_twice_in_one_ticket_is_rejected()
    {
        var store = new LuggageMockService();
        var racks = await store.RacksAsync();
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
        var store = new LuggageMockService();
        var racks = await store.RacksAsync();

        var draft = new StorageTicket(
            Guid.NewGuid(), "", "Noa Medina", racks[0].Id,
            StorageMoment.PreCheckIn, store.Now, []);

        Assert.NotNull(await store.CreateAsync(draft));
    }

    /// <summary>
    /// Al entregar, los tags del folio vuelven al pool.
    /// </summary>
    /// <remarks>
    /// <b>Este es el que sostiene el inventario.</b> Con cuarenta tags
    /// físicos, uno que no se libera es uno que desaparece: en una semana el
    /// mostrador no puede recibir equipaje y nadie sabe por qué.
    /// </remarks>
    [Fact]
    public async Task Delivering_returns_the_tags_to_the_pool()
    {
        var store = new LuggageMockService();

        var ticket = store.TicketByTag("TAG-01");
        Assert.NotNull(ticket);

        foreach (var piece in ticket!.Pieces)
            store.VerifyPiece(ticket.Id, piece.Tag);

        Assert.Null(await store.DeliverAsync(ticket.Id));

        var pool = await store.TagPoolAsync();

        Assert.All(ticket.Tags, tag =>
            Assert.True(pool.First(s => s.Code == tag).IsFree));
    }

    // ─────────────────────────── entrega parcial ─────────────────────────────

    /// <summary>
    /// Un folio incompleto no se cierra sin motivo escrito.
    /// </summary>
    [Fact]
    public async Task An_incomplete_ticket_will_not_close_without_a_reason()
    {
        var store = new LuggageMockService();
        var ticket = store.TicketByTag("TAG-01")!;

        store.VerifyPiece(ticket.Id, "TAG-01");

        var error = await store.DeliverAsync(ticket.Id);

        Assert.NotNull(error);
        Assert.Contains("parcial", error);
    }

    /// <summary>
    /// Con motivo, la excepción se autoriza y queda escrita.
    /// </summary>
    /// <remarks>
    /// Guardar el motivo es la mitad del valor: mañana nadie se acuerda de
    /// por qué faltaban dos bultos, y lo que queda es un folio raro sin
    /// explicación.
    /// </remarks>
    [Fact]
    public async Task With_a_reason_the_partial_handover_is_recorded()
    {
        var store = new LuggageMockService();
        var ticket = store.TicketByTag("TAG-01")!;

        Assert.Null(await store.DeliverAsync(ticket.Id, "Se lleva solo las maletas"));

        var after = store.Ticket(ticket.Id)!;

        Assert.True(after.IsDelivered);
        Assert.Equal("Se lleva solo las maletas", after.PartialReason);
    }

    /// <summary>
    /// Una entrega completa no guarda motivo aunque se le pase uno.
    /// </summary>
    /// <remarks>
    /// Si lo guardara, la tabla marcaría «entrega parcial autorizada» en un
    /// folio que salió entero, y el indicador de entregas verificadas lo
    /// dejaría fuera sin razón.
    /// </remarks>
    [Fact]
    public async Task A_complete_handover_records_no_exception()
    {
        var store = new LuggageMockService();
        var ticket = store.TicketByTag("TAG-01")!;

        foreach (var piece in ticket.Pieces)
            store.VerifyPiece(ticket.Id, piece.Tag);

        Assert.Null(await store.DeliverAsync(ticket.Id, "sobra"));

        Assert.Null(store.Ticket(ticket.Id)!.PartialReason);
    }

    /// <summary>
    /// Un folio ya entregado no se entrega dos veces.
    /// </summary>
    [Fact]
    public async Task A_delivered_ticket_cannot_be_delivered_again()
    {
        var store = new LuggageMockService();
        var ticket = store.TicketByTag("TAG-01")!;

        await store.DeliverAsync(ticket.Id, "motivo");

        Assert.NotNull(await store.DeliverAsync(ticket.Id, "otro"));
    }

    // ──────────────────────────── la verificación ────────────────────────────

    /// <summary>
    /// Un tag ajeno al folio no verifica nada.
    /// </summary>
    /// <remarks>
    /// Quien escanea mira la maleta, no la pantalla. Que un tag de otro folio
    /// marcara una pieza como entregada es el peor fallo posible aquí.
    /// </remarks>
    [Fact]
    public void A_tag_from_another_ticket_verifies_nothing()
    {
        var store = new LuggageMockService();
        var ticket = store.TicketByTag("TAG-01")!;

        Assert.Null(store.VerifyPiece(ticket.Id, "TAG-09"));
        Assert.Equal(0, store.Ticket(ticket.Id)!.VerifiedCount);
    }

    /// <summary>
    /// Leer dos veces el mismo tag no cuenta la pieza dos veces.
    /// </summary>
    [Fact]
    public void Scanning_the_same_tag_twice_counts_once()
    {
        var store = new LuggageMockService();
        var ticket = store.TicketByTag("TAG-01")!;

        Assert.NotNull(store.VerifyPiece(ticket.Id, "TAG-01"));
        Assert.Null(store.VerifyPiece(ticket.Id, "TAG-01"));

        Assert.Equal(1, store.Ticket(ticket.Id)!.VerifiedCount);
    }

    /// <summary>
    /// El tag se lee sin distinguir mayúsculas.
    /// </summary>
    /// <remarks>
    /// El lector en modo HID teclea lo que trae grabado el tag, y no todos
    /// los lotes se grabaron igual.
    /// </remarks>
    [Fact]
    public void Tags_are_read_regardless_of_case()
    {
        var store = new LuggageMockService();
        var ticket = store.TicketByTag("TAG-01")!;

        Assert.NotNull(store.VerifyPiece(ticket.Id, "tag-01"));
    }

    /// <summary>
    /// Deshacer una verificación devuelve la pieza a pendiente.
    /// </summary>
    /// <remarks>
    /// Es el respaldo de haber leído la maleta equivocada. Sin él, el único
    /// camino sería cerrar el folio mal.
    /// </remarks>
    [Fact]
    public void Undoing_a_scan_puts_the_piece_back_as_pending()
    {
        var store = new LuggageMockService();
        var ticket = store.TicketByTag("TAG-01")!;

        var verified = store.VerifyPiece(ticket.Id, "TAG-01")!;
        store.UnverifyPiece(ticket.Id, verified.Id);

        Assert.Equal(0, store.Ticket(ticket.Id)!.VerifiedCount);
    }

    // ──────────────────────────── los indicadores ────────────────────────────

    /// <summary>
    /// Los bultos en resguardo no cuentan los ya verificados.
    /// </summary>
    /// <remarks>
    /// Una pieza verificada está en el mostrador, en manos del huésped, no en
    /// la bodega. Contarla infla el número justo mientras se entrega.
    /// </remarks>
    [Fact]
    public async Task Pieces_in_storage_exclude_the_ones_already_handed_over()
    {
        var store = new LuggageMockService();
        var before = (await store.KpisAsync()).PiecesInStorage;

        var ticket = store.TicketByTag("TAG-01")!;
        store.VerifyPiece(ticket.Id, "TAG-01");

        Assert.Equal(before - 1, (await store.KpisAsync()).PiecesInStorage);
    }

    /// <summary>
    /// Una entrega parcial no cuenta como entrega verificada del día.
    /// </summary>
    /// <remarks>
    /// El indicador dice «verificadas» y promete que salieron enteras. Sumar
    /// ahí las excepciones lo convertiría en un simple contador de folios
    /// cerrados.
    /// </remarks>
    [Fact]
    public async Task A_partial_handover_is_not_a_verified_delivery()
    {
        var store = new LuggageMockService();
        var before = (await store.KpisAsync()).DeliveredToday;

        var ticket = store.TicketByTag("TAG-01")!;
        await store.DeliverAsync(ticket.Id, "El huésped vuelve mañana");

        Assert.Equal(before, (await store.KpisAsync()).DeliveredToday);
    }

    /// <summary>
    /// Las alertas suman frágiles y olvidados, que son dos cosas distintas.
    /// </summary>
    [Fact]
    public async Task Alerts_add_fragile_pieces_and_forgotten_tickets()
    {
        var kpis = await new LuggageMockService().KpisAsync();

        Assert.Equal(kpis.FragilePieces + kpis.OverdueTickets, kpis.Alerts);
    }

    /// <summary>
    /// Los tags libres y los usados suman el pool entero.
    /// </summary>
    [Fact]
    public async Task Free_and_used_tags_add_up_to_the_whole_pool()
    {
        var store = new LuggageMockService();
        var kpis = await store.KpisAsync();

        Assert.Equal(LuggageMockService.TagPoolSize, kpis.TagsInUse + kpis.TagsFree);
    }

    // ───────────────────────────── los filtros ───────────────────────────────

    /// <summary>
    /// El buscador encuentra por código de tag, no solo por nombre.
    /// </summary>
    /// <remarks>
    /// En el mostrador lo que se tiene en la mano es la maleta: el tag es el
    /// dato con el que se llega, y el nombre el que se quiere averiguar.
    /// </remarks>
    [Fact]
    public async Task The_search_finds_a_ticket_by_its_tag()
    {
        var store = new LuggageMockService();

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
        var store = new LuggageMockService();

        var rows = await store.QueryAsync(new LuggageFilter { Search = term, Scope = TicketScope.All });

        Assert.Contains(rows, t => t.Code == "EQ-0048");
    }

    /// <summary>
    /// El ámbito por defecto deja fuera lo ya entregado.
    /// </summary>
    /// <remarks>
    /// Es la bandeja con la que se abre el turno: lo que sigue en bodega. El
    /// histórico se pide a propósito.
    /// </remarks>
    [Fact]
    public async Task The_default_scope_hides_what_is_already_delivered()
    {
        var store = new LuggageMockService();

        var rows = await store.QueryAsync(new LuggageFilter());

        Assert.All(rows, t => Assert.False(t.IsDelivered));
    }

    /// <summary>
    /// El filtro de frágiles deja solo folios con alguna pieza frágil.
    /// </summary>
    [Fact]
    public async Task The_fragile_filter_keeps_only_tickets_with_fragile_pieces()
    {
        var store = new LuggageMockService();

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
    /// <remarks>
    /// Es el único que nadie va a venir a reclamar, así que es el que tiene
    /// que estar a la vista sin bajar con la rueda.
    /// </remarks>
    [Fact]
    public async Task Forgotten_tickets_sort_to_the_top()
    {
        var store = new LuggageMockService();

        var rows = await store.QueryAsync(new LuggageFilter());

        Assert.True(rows[0].IsOverdue(store.Now));
    }

    /// <summary>
    /// El estado de arranque no cuenta como filtro puesto.
    /// </summary>
    /// <remarks>
    /// Enseñar el botón de limpiar nada más entrar invita a pulsarlo, y lo
    /// que hace es nada.
    /// </remarks>
    [Fact]
    public void The_opening_state_does_not_count_as_a_filter()
    {
        Assert.False(new LuggageFilter().HasAny);
        Assert.True(new LuggageFilter { Scope = TicketScope.All }.HasAny);
    }

    // ───────────────────────────── las bodegas ───────────────────────────────

    /// <summary>
    /// La ocupación de una bodega cuenta bultos, no folios.
    /// </summary>
    /// <remarks>
    /// Un folio de seis maletas ocupa seis espacios del rack. Contar folios
    /// diría que una bodega de veinte huecos aguanta veinte familias.
    /// </remarks>
    [Fact]
    public async Task Rack_occupancy_counts_pieces_and_not_tickets()
    {
        var store = new LuggageMockService();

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
        var store = new LuggageMockService();
        var ticket = store.TicketByTag("TAG-01")!;

        var before = (await store.OccupancyAsync()).First(r => r.Rack.Id == ticket.RackId).Pieces;

        await store.DeliverAsync(ticket.Id, "fin de la prueba");

        var after = (await store.OccupancyAsync()).First(r => r.Rack.Id == ticket.RackId).Pieces;

        Assert.Equal(before - ticket.PieceCount, after);
    }

    /// <summary>
    /// Una bodega vacía no se pinta como llena.
    /// </summary>
    /// <remarks>
    /// Un porcentaje de cero con la barra verde es lo correcto; el caso que
    /// se cuela es dividir entre cero cuando una bodega no tiene capacidad.
    /// </remarks>
    [Fact]
    public void An_empty_rack_reports_zero_and_does_not_divide_by_zero()
    {
        var rack = new RackOccupancy(new RackOption(Guid.NewGuid(), "A", "Bodega", 0), 0, 0);

        Assert.Equal(0, rack.Percent);
        Assert.True(rack.IsEmpty);
    }

    /// <summary>
    /// El nombre completo junta el área y el rack.
    /// </summary>
    [Fact]
    public void A_rack_reads_as_its_area_and_name()
    {
        Assert.Equal(
            "Bodega Principal · Rack A",
            new RackOption(Guid.NewGuid(), "Rack A", "Bodega Principal", 20).FullName);
    }

    // ──────────────────────────────── el folio ───────────────────────────────

    /// <summary>
    /// El folio nuevo sigue al último, no repite ni salta.
    /// </summary>
    [Fact]
    public async Task A_new_ticket_takes_the_next_code()
    {
        var store = new LuggageMockService();
        var racks = await store.RacksAsync();
        var free = store.NextFreeTag()!;

        var draft = new StorageTicket(
            Guid.NewGuid(), "", "Noa Medina", racks[0].Id,
            StorageMoment.PreCheckIn, store.Now, [Piece(free)]);

        Assert.Null(await store.CreateAsync(draft));

        var saved = store.Ticket(draft.Id)!;

        Assert.Equal("EQ-0049", saved.Code);
    }

    /// <summary>
    /// Un resguardo externo no inventa una estancia.
    /// </summary>
    /// <remarks>
    /// Mucha gente deja equipaje sin estar hospedada. La pantalla lo marca
    /// como externo en vez de enseñar una reserva en blanco.
    /// </remarks>
    [Fact]
    public void A_walk_in_ticket_has_no_stay()
    {
        var ticket = Ticket(Piece("TAG-01"));

        Assert.Null(ticket.StayLabel);
        Assert.False(ticket.IsLinkedToStay);
    }

    /// <summary>
    /// Con reserva, la estancia se lee como unidad y código.
    /// </summary>
    [Fact]
    public void A_linked_ticket_reads_as_unit_and_code()
    {
        var ticket = Ticket(Piece("TAG-01")) with
        {
            BookingCode = "AUR-2026-0087",
            UnitName = "Suite Aura"
        };

        Assert.Equal("Suite Aura · AUR-2026-0087", ticket.StayLabel);
    }
}
