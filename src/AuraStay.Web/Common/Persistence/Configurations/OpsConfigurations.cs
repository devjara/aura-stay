using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuraStay.Web.Common.Persistence.Configurations;

// ─────────────────────── ops: guardaequipaje ───────────────────────

public sealed class StorageRackConfiguration : IEntityTypeConfiguration<StorageRack>
{
    public void Configure(EntityTypeBuilder<StorageRack> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Area).HasMaxLength(80).IsRequired();
        b.Property(x => x.Name).HasMaxLength(80).IsRequired();

        b.HasIndex(x => new { x.PropertyId, x.Area, x.Name }).IsUnique();

        b.ToTable("StorageRacks", "ops", t =>
            t.HasCheckConstraint("CK_StorageRacks_Capacity", "[Capacity] >= 1"));

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class LuggageTagConfiguration : IEntityTypeConfiguration<LuggageTag>
{
    public void Configure(EntityTypeBuilder<LuggageTag> b)
    {
        b.ToTable("LuggageTags", "ops");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Code).HasMaxLength(32).IsRequired();

        // Único por propiedad y no global: dos hoteles pueden tener cada uno
        // su TAG-01 grabado, y lo normal es que los tengan.
        b.HasIndex(x => new { x.PropertyId, x.Code }).IsUnique();

        b.Property(x => x.Kind).HasConversion(EnumMaps.TagKind).HasMaxLength(20).IsRequired().HasDefaultValue(TagKind.Luggage).HasSentinel((TagKind)(-1));
        b.Property(x => x.Condition).HasConversion(EnumMaps.TagCondition).HasMaxLength(20).IsRequired().HasDefaultValue(TagCondition.Ok).HasSentinel((TagCondition)(-1));
        b.Property(x => x.Uid).HasMaxLength(32);
        b.Property(x => x.Material).HasMaxLength(60).IsRequired().HasDefaultValue("");

        // Un chip no puede estar grabado en dos tags. Filtrado porque un lote
        // recién dado de alta tiene todos los UID en null.
        b.HasIndex(x => new { x.PropertyId, x.Uid })
            .IsUnique()
            .HasFilter("[Uid] IS NOT NULL");

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class LuggageTicketConfiguration : IEntityTypeConfiguration<LuggageTicket>
{
    public void Configure(EntityTypeBuilder<LuggageTicket> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.GuestName).HasMaxLength(150).IsRequired();
        b.Property(x => x.GuestPhone).HasMaxLength(40);
        b.Property(x => x.WristbandId).HasMaxLength(32);
        b.Property(x => x.PartialReason).HasMaxLength(300);

        b.Property(x => x.Moment).HasConversion(EnumMaps.StorageMoment).HasMaxLength(20).IsRequired();

        b.Property(x => x.ReceivedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.DeliveredAtUtc).HasColumnType("datetime2(3)");

        b.HasIndex(x => new { x.PropertyId, x.Code }).IsUnique();

        // La bandeja con la que se abre el turno es «lo que sigue en bodega»,
        // y es casi toda la carga de la pantalla: un índice filtrado por los
        // no entregados la resuelve sin recorrer el histórico, que es lo que
        // crece sin parar.
        b.HasIndex(x => new { x.PropertyId, x.ReceivedAtUtc })
            .HasFilter("[DeliveredAtUtc] IS NULL");

        b.ToTable("LuggageTickets", "ops", t =>
            t.HasCheckConstraint(
                "CK_LuggageTickets_Delivered",
                "[DeliveredAtUtc] IS NULL OR [DeliveredAtUtc] >= [ReceivedAtUtc]"));

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<StorageRack>()
            .WithMany()
            .HasForeignKey(x => x.StorageRackId)
            .OnDelete(DeleteBehavior.Restrict);

        // SetNull, igual que en las reservas de mesa: borrar una reserva no
        // puede llevarse por delante el registro de unas maletas que están
        // físicamente en la bodega.
        b.HasOne(x => x.Booking)
            .WithMany()
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class LuggagePieceConfiguration : IEntityTypeConfiguration<LuggagePiece>
{
    public void Configure(EntityTypeBuilder<LuggagePiece> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Tag).HasMaxLength(32).IsRequired();
        b.Property(x => x.Kind).HasConversion(EnumMaps.LuggagePieceKind).HasMaxLength(20).IsRequired();
        b.Property(x => x.Description).HasMaxLength(120);
        b.Property(x => x.VerifiedAtUtc).HasColumnType("datetime2(3)");

        // Un tag no se repite dentro del mismo folio: pasaría si alguien
        // acerca dos veces la misma maleta al lector.
        b.HasIndex(x => new { x.LuggageTicketId, x.Tag }).IsUnique();

        // De aquí sale el pool: «qué folio tiene tomado este tag» se pregunta
        // en cada lectura de la consola del mostrador.
        b.HasIndex(x => x.Tag);

        b.ToTable("LuggagePieces", "ops");

        // Cascade y no Restrict, al revés que el resto: una pieza no existe
        // sin su folio, y no hay ningún caso en que se quiera conservar la
        // fila de un bulto cuyo folio se borró.
        b.HasOne(x => x.Ticket)
            .WithMany(x => x.Pieces)
            .HasForeignKey(x => x.LuggageTicketId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

// ─────────────────────── ops: objetos perdidos ───────────────────────

public sealed class LostItemConfiguration : IEntityTypeConfiguration<LostItem>
{
    public void Configure(EntityTypeBuilder<LostItem> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Description).HasMaxLength(120).IsRequired();
        b.Property(x => x.Category).HasConversion(EnumMaps.LostItemCategory).HasMaxLength(20).IsRequired();
        b.Property(x => x.Area).HasMaxLength(60);
        b.Property(x => x.FoundBy).HasMaxLength(80).IsRequired();
        b.Property(x => x.StorageLocation).HasMaxLength(120).IsRequired();

        b.Property(x => x.NotifyChannel).HasConversion(EnumMaps.NotifyChannel).HasMaxLength(20);
        b.Property(x => x.NotificationMessage).HasMaxLength(2000);
        b.Property(x => x.DeliveryMethod).HasConversion(EnumMaps.LostItemDelivery).HasMaxLength(20);
        b.Property(x => x.ReceivedBy).HasMaxLength(100);
        b.Property(x => x.ReceiverIdentification).HasMaxLength(100);
        b.Property(x => x.ClaimNotes).HasMaxLength(1000);
        b.Property(x => x.DisposalReason).HasMaxLength(1000);

        b.Property(x => x.FoundAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.NotifiedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.ClaimedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.DisposedAtUtc).HasColumnType("datetime2(3)");

        b.HasIndex(x => new { x.PropertyId, x.Code }).IsUnique();

        // La bandeja abre en «en resguardo», que es lo único que se mueve; el
        // histórico de devueltos y donados solo crece. Mismo recurso que los
        // folios del guardaequipaje.
        b.HasIndex(x => new { x.PropertyId, x.FoundAtUtc })
            .HasFilter("[ClaimedAtUtc] IS NULL AND [DisposedAtUtc] IS NULL");

        b.ToTable("LostItems", "ops", t =>
        {
            t.HasCheckConstraint("CK_LostItems_Retention", "[RetentionDays] IN (30, 60, 90)");

            // Exactamente un lugar: o una unidad o un área común. Ninguno
            // sería un hallazgo sin sitio; los dos, uno que no se sabe dónde
            // fue.
            t.HasCheckConstraint("CK_LostItems_Place",
                "([UnitId] IS NULL AND [Area] IS NOT NULL) OR ([UnitId] IS NOT NULL AND [Area] IS NULL)");

            // Un objeto se devuelve o se descarta, no las dos cosas.
            t.HasCheckConstraint("CK_LostItems_Closed",
                "[ClaimedAtUtc] IS NULL OR [DisposedAtUtc] IS NULL");

            // Cada cierre lleva su justificante: sin él, la fila no explica
            // dónde está el objeto.
            t.HasCheckConstraint("CK_LostItems_Claim",
                "[ClaimedAtUtc] IS NULL OR ([ReceivedBy] IS NOT NULL AND [ReceiverIdentification] IS NOT NULL AND [DeliveryMethod] IS NOT NULL)");
            t.HasCheckConstraint("CK_LostItems_Disposal",
                "[DisposedAtUtc] IS NULL OR [DisposalReason] IS NOT NULL");
        });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict: las unidades no se borran, se dan de baja con soft delete.
        b.HasOne(x => x.Unit)
            .WithMany()
            .HasForeignKey(x => x.UnitId)
            .OnDelete(DeleteBehavior.Restrict);

        // SetNull, como el guardaequipaje: borrar una reserva no puede hacer
        // desaparecer un objeto que está físicamente en el almacén.
        b.HasOne(x => x.Booking)
            .WithMany()
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class LostItemPhotoConfiguration : IEntityTypeConfiguration<LostItemPhoto>
{
    public void Configure(EntityTypeBuilder<LostItemPhoto> b)
    {
        b.ToTable("LostItemPhotos", "ops");

        b.HasKey(x => x.LostItemId);
        b.Property(x => x.ContentType).HasMaxLength(40).IsRequired();
        b.Property(x => x.Data).IsRequired();

        // Cascade: una foto no significa nada sin su objeto.
        b.HasOne(x => x.Item)
            .WithOne(x => x.Photo)
            .HasForeignKey<LostItemPhoto>(x => x.LostItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

// ─────────────────────── ops: dispositivos ───────────────────────

public sealed class PeripheralConfiguration : IEntityTypeConfiguration<Peripheral>
{
    public void Configure(EntityTypeBuilder<Peripheral> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Model).HasMaxLength(80).IsRequired();
        b.Property(x => x.Kind).HasConversion(EnumMaps.DeviceKind).HasMaxLength(20).IsRequired();
        b.Property(x => x.Connection).HasConversion(EnumMaps.DeviceConnection).HasMaxLength(20).IsRequired();
        b.Property(x => x.IpAddress).HasMaxLength(45);
        b.Property(x => x.Station).HasMaxLength(40).IsRequired();
        b.Property(x => x.LastHeartbeatAtUtc).HasColumnType("datetime2(3)");

        b.ToTable("Peripherals", "ops", t =>
        {
            // Un equipo de red sin dirección no se puede probar ni usar.
            t.HasCheckConstraint("CK_Peripherals_Network",
                "[Connection] <> 'network' OR ([IpAddress] IS NOT NULL AND [Port] BETWEEN 1 AND 65535)");
            t.HasCheckConstraint("CK_Peripherals_Usage", "[UsageCount] >= 0");
        });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FixedPlateConfiguration : IEntityTypeConfiguration<FixedPlate>
{
    public void Configure(EntityTypeBuilder<FixedPlate> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Code).HasMaxLength(24).IsRequired();
        b.Property(x => x.Action).HasConversion(EnumMaps.PlateAction).HasMaxLength(20).IsRequired();
        b.Property(x => x.LocationKind).HasConversion(EnumMaps.PlateLocation).HasMaxLength(20).IsRequired();
        b.Property(x => x.Location).HasMaxLength(120).IsRequired();
        b.Property(x => x.TargetPath).HasMaxLength(500).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => new { x.PropertyId, x.Code }).IsUnique();

        b.ToTable("FixedPlates", "ops");

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

// ─────────────────────── ops: insumos y almacén ───────────────────────

public sealed class SupplyItemConfiguration : IEntityTypeConfiguration<SupplyItem>
{
    public void Configure(EntityTypeBuilder<SupplyItem> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Sku).HasMaxLength(30).IsRequired();
        b.Property(x => x.Category).HasConversion(EnumMaps.StockCategory).HasMaxLength(20).IsRequired();
        b.Property(x => x.Measure).HasConversion(EnumMaps.StockMeasure).HasMaxLength(20).IsRequired();
        b.Property(x => x.Place).HasConversion(EnumMaps.StockPlace).HasMaxLength(20).IsRequired();
        b.Property(x => x.Supplier).HasMaxLength(120).IsRequired();

        // Hasta 1,000,000 con tres decimales (litros y kilos), y los importes
        // con dos. El total de una compra no se guarda: se calcula, así que no
        // hay columna que pueda desbordarse con cantidad × costo.
        b.Property(x => x.Stock).HasPrecision(12, 3);
        b.Property(x => x.Minimum).HasPrecision(12, 3);
        b.Property(x => x.UnitCost).HasPrecision(12, 2);

        b.Property(x => x.Version).IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)");

        b.HasIndex(x => new { x.PropertyId, x.Sku }).IsUnique();

        b.ToTable("SupplyItems", "ops", t =>
        {
            t.HasCheckConstraint("CK_SupplyItems_Stock", "[Stock] >= 0 AND [Stock] <= 1000000");
            t.HasCheckConstraint("CK_SupplyItems_Minimum", "[Minimum] >= 0 AND [Minimum] <= 1000000");
            t.HasCheckConstraint("CK_SupplyItems_UnitCost", "[UnitCost] IS NULL OR ([UnitCost] >= 0 AND [UnitCost] <= 1000000)");
        });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SupplyMovementConfiguration : IEntityTypeConfiguration<SupplyMovement>
{
    public void Configure(EntityTypeBuilder<SupplyMovement> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Type).HasConversion(EnumMaps.StockMovementType).HasMaxLength(20).IsRequired();
        b.Property(x => x.Area).HasConversion(EnumMaps.StockArea).HasMaxLength(20).IsRequired();
        b.Property(x => x.AtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.Before).HasPrecision(12, 3);
        b.Property(x => x.After).HasPrecision(12, 3);
        b.Property(x => x.Reference).HasMaxLength(160).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(500).IsRequired();
        b.Property(x => x.StaffName).HasMaxLength(120).IsRequired();

        b.Property(x => x.ItemName).HasMaxLength(120).IsRequired();
        b.Property(x => x.ItemSku).HasMaxLength(30).IsRequired();
        b.Property(x => x.ItemCategory).HasConversion(EnumMaps.StockCategory).HasMaxLength(20).IsRequired();
        b.Property(x => x.ItemMeasure).HasConversion(EnumMaps.StockMeasure).HasMaxLength(20).IsRequired();

        b.Property(x => x.PurchaseUnitCost).HasPrecision(12, 2);
        b.Property(x => x.PreviousUnitCost).HasPrecision(12, 2);
        b.Property(x => x.Payment).HasConversion(EnumMaps.StockPayment).HasMaxLength(20);

        // El historial y las compras se leen por fecha, más recientes primero.
        b.HasIndex(x => new { x.PropertyId, x.AtUtc });
        b.HasIndex(x => x.SupplyItemId);

        b.ToTable("SupplyMovements", "ops", t =>
        {
            t.HasCheckConstraint("CK_SupplyMovements_Balance", "[Before] >= 0 AND [After] >= 0 AND [After] <= 1000000");

            // Cada tipo mueve el saldo en su sentido. Un conteo puede subir o
            // bajar, pero no quedarse igual: sin diferencia no hay ajuste.
            t.HasCheckConstraint("CK_SupplyMovements_Direction",
                "([Type] = 'entry' AND [After] > [Before]) OR ([Type] = 'exit' AND [After] < [Before]) OR ([Type] = 'count' AND [After] <> [Before])");

            // Solo una entrada puede ser compra, y una compra lleva costo y
            // pago a la vez. Una cortesía, costo cero.
            t.HasCheckConstraint("CK_SupplyMovements_Purchase",
                "([Payment] IS NULL AND [PurchaseUnitCost] IS NULL AND [PreviousUnitCost] IS NULL) OR " +
                "([Payment] IS NOT NULL AND [Type] = 'entry' AND [PurchaseUnitCost] >= 0 AND [PurchaseUnitCost] <= 1000000 AND ([Payment] <> 'courtesy' OR [PurchaseUnitCost] = 0))");

            // Solo una salida a unidades nombra una unidad.
            t.HasCheckConstraint("CK_SupplyMovements_Unit", "[UnitId] IS NULL OR ([Type] = 'exit' AND [Area] = 'units')");
        });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict: un insumo con historial no se borra, se desactiva.
        b.HasOne(x => x.Item)
            .WithMany()
            .HasForeignKey(x => x.SupplyItemId)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict: las unidades se dan de baja con soft delete, no se borran.
        b.HasOne(x => x.Unit)
            .WithMany()
            .HasForeignKey(x => x.UnitId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.StaffUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

// ─────────────────────── ops: chat de Atención al huésped ───────────────────────

public sealed class GuestConversationConfiguration : IEntityTypeConfiguration<GuestConversation>
{
    public void Configure(EntityTypeBuilder<GuestConversation> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.LastMessageAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.StaffReadAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.GuestReadAtUtc).HasColumnType("datetime2(3)");

        // Una conversación por estancia: dos pestañas que abren a la vez la
        // misma no pueden crear dos.
        b.HasIndex(x => x.BookingId).IsUnique();
        b.HasIndex(x => new { x.PropertyId, x.LastMessageAtUtc });

        b.ToTable("GuestConversations", "ops");

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class GuestMessageConfiguration : IEntityTypeConfiguration<GuestMessage>
{
    public void Configure(EntityTypeBuilder<GuestMessage> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Author).HasConversion(EnumMaps.ChatAuthor).HasMaxLength(20).IsRequired();
        b.Property(x => x.StaffName).HasMaxLength(120).IsRequired();
        b.Property(x => x.Body).HasMaxLength(1000).IsRequired();
        b.Property(x => x.SentAtUtc).HasColumnType("datetime2(3)");

        b.HasIndex(x => new { x.ConversationId, x.SentAtUtc });

        b.ToTable("GuestMessages", "ops", t =>
        {
            // Solo el personal escribe notas internas, y solo el personal
            // lleva usuario.
            t.HasCheckConstraint("CK_GuestMessages_Internal", "[IsInternal] = 0 OR [Author] = 'staff'");
            t.HasCheckConstraint("CK_GuestMessages_Staff", "[StaffUserId] IS NULL OR [Author] = 'staff'");
        });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);

        // Cascade: al archivar se borra la conversación y sus mensajes con ella.
        b.HasOne(x => x.Conversation).WithMany(x => x.Messages).HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.StaffUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class GuestConversationArchiveConfiguration : IEntityTypeConfiguration<GuestConversationArchive>
{
    public void Configure(EntityTypeBuilder<GuestConversationArchive> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.OpenedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.ClosedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.Transcript).IsRequired();

        // Un histórico por estancia: archivar dos veces no duplica.
        b.HasIndex(x => x.BookingId).IsUnique();

        b.ToTable("GuestConversationArchives", "ops");

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class GuestPortalAccessConfiguration : IEntityTypeConfiguration<GuestPortalAccess>
{
    public void Configure(EntityTypeBuilder<GuestPortalAccess> b)
    {
        b.HasKey(x => x.BookingId);
        b.Property(x => x.PinHash).HasMaxLength(200).IsRequired();
        b.Property(x => x.IssuedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.LockedUntilUtc).HasColumnType("datetime2(3)");

        b.ToTable("GuestPortalAccess", "ops", t =>
            t.HasCheckConstraint("CK_GuestPortalAccess_Attempts", "[FailedAttempts] >= 0"));

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);

        // Cascade: el acceso no significa nada sin su reserva.
        b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
    }
}

// ─────────────────── ops: pedidos de servicio a la unidad ───────────────────

public sealed class ServiceOrderConfiguration : IEntityTypeConfiguration<ServiceOrder>
{
    public void Configure(EntityTypeBuilder<ServiceOrder> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Channel).HasConversion(EnumMaps.ServiceOrderChannel).HasMaxLength(20).IsRequired();
        b.Property(x => x.Billing).HasConversion(EnumMaps.ServiceOrderBilling).HasMaxLength(20).IsRequired();
        b.Property(x => x.State).HasConversion(EnumMaps.ServiceOrderState).HasMaxLength(20).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(500).IsRequired();
        b.Property(x => x.CancelReason).HasMaxLength(300);
        b.Property(x => x.ReverseReason).HasMaxLength(300);
        b.Property(x => x.ReversedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.ChargeReference).HasMaxLength(40);
        b.Property(x => x.Total).HasPrecision(12, 2);

        b.Property(x => x.ScheduledAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.DeliveredAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.CancelledAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.RowVersion).IsRowVersion();

        // El folio no se repite en una propiedad, y el comando del cliente no
        // crea dos pedidos de la misma estancia: los dos índices son lo que
        // sostiene la idempotencia, no la comprobación en C#, que pierde la
        // carrera entre dos envíos simultáneos.
        b.HasIndex(x => new { x.PropertyId, x.Code }).IsUnique();
        b.HasIndex(x => new { x.PropertyId, x.BookingId, x.CommandId }).IsUnique();

        // La bandeja lee por estancia y por fecha; el tablero, lo que sigue
        // abierto en la propiedad.
        b.HasIndex(x => new { x.BookingId, x.CreatedAtUtc });
        b.HasIndex(x => new { x.PropertyId, x.State });

        b.ToTable("ServiceOrders", "ops", t =>
        {
            t.HasCheckConstraint("CK_ServiceOrders_Total", "[Total] >= 0");

            // Un pedido entregado con cargo a la estancia tiene que decir a
            // qué folio se cargó: es la prueba del cargo. Una entrega anulada
            // la conserva, porque el cargo existió y se retiró después.
            t.HasCheckConstraint("CK_ServiceOrders_Charge",
                "[ChargeReference] IS NULL OR [State] IN ('delivered', 'reversed')");

            // Lo cancelado lleva motivo, y lo que no está cancelado no lo
            // lleva: un motivo suelto en un pedido vivo es un dato huérfano
            // que alguien acabará enseñando.
            t.HasCheckConstraint("CK_ServiceOrders_Cancel",
                "([State] = 'cancelled' AND [CancelReason] IS NOT NULL AND [CancelledAtUtc] IS NOT NULL) "
                + "OR ([State] <> 'cancelled' AND [CancelReason] IS NULL AND [CancelledAtUtc] IS NULL)");

            // Entregado lleva hora de entrega, y solo lo entregado la lleva;
            // una entrega anulada se entregó, así que también.
            t.HasCheckConstraint("CK_ServiceOrders_Delivered",
                "([State] IN ('delivered', 'reversed') AND [DeliveredAtUtc] IS NOT NULL) "
                + "OR ([State] NOT IN ('delivered', 'reversed') AND [DeliveredAtUtc] IS NULL)");

            // El cobro al entregar solo existe si se entregó.
            t.HasCheckConstraint("CK_ServiceOrders_Payment",
                "[PaymentId] IS NULL OR [State] IN ('delivered', 'reversed')");

            // La anulación lleva motivo, hora y autor, y solo la anulación.
            t.HasCheckConstraint("CK_ServiceOrders_Reversed",
                "([State] = 'reversed' AND [ReverseReason] IS NOT NULL AND [ReversedAtUtc] IS NOT NULL AND [ReversedByUserId] IS NOT NULL) "
                + "OR ([State] <> 'reversed' AND [ReverseReason] IS NULL AND [ReversedAtUtc] IS NULL AND [ReversedByUserId] IS NULL AND [RefundPaymentId] IS NULL)");
        });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);

        // Restrict: una reserva con pedidos entregados es un folio con
        // cargos. No se borra por detrás de la contabilidad.
        b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Payment).WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Payment>().WithMany().HasForeignKey(x => x.RefundPaymentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ClosedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ReversedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ServiceOrderLineConfiguration : IEntityTypeConfiguration<ServiceOrderLine>
{
    public void Configure(EntityTypeBuilder<ServiceOrderLine> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.CatalogKey).HasMaxLength(60).IsRequired();
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Category).HasConversion(EnumMaps.ServiceCategory).HasMaxLength(20).IsRequired();
        b.Property(x => x.Area).HasMaxLength(60).IsRequired();
        b.Property(x => x.UnitPrice).HasPrecision(12, 2);
        b.Property(x => x.LineTotal).HasPrecision(12, 2);

        b.HasIndex(x => x.ServiceOrderId);

        b.ToTable("ServiceOrderLines", "ops", t =>
        {
            t.HasCheckConstraint("CK_ServiceOrderLines_Quantity", "[Quantity] BETWEEN 1 AND 20");
            t.HasCheckConstraint("CK_ServiceOrderLines_Price", "[UnitPrice] >= 0 AND [LineTotal] >= 0");
        });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);

        // Cascade: una línea no significa nada sin su pedido.
        b.HasOne(x => x.Order).WithMany(x => x.Lines).HasForeignKey(x => x.ServiceOrderId).OnDelete(DeleteBehavior.Cascade);
    }
}

// ─────────────────────── ops: catálogo de servicios ───────────────────────

public sealed class ServiceCatalogItemConfiguration : IEntityTypeConfiguration<ServiceCatalogItem>
{
    public void Configure(EntityTypeBuilder<ServiceCatalogItem> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Description).HasMaxLength(300);
        b.Property(x => x.Category).HasConversion(EnumMaps.ServiceCategory).HasMaxLength(20).IsRequired();
        b.Property(x => x.Area).HasMaxLength(60).IsRequired();
        b.Property(x => x.Price).HasPrecision(12, 2);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        // El huésped no distingue dos «Toallas»: el nombre es único en la propiedad.
        b.HasIndex(x => new { x.PropertyId, x.Name }).IsUnique();

        b.ToTable("ServiceCatalogItems", "ops", t =>
        {
            t.HasCheckConstraint("CK_ServiceCatalogItems_Price", "[Price] >= 0");

            // Los alimentos son de la carta del restaurante.
            t.HasCheckConstraint("CK_ServiceCatalogItems_Category", "[Category] <> 'food'");
        });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
    }
}
