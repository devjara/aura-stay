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
