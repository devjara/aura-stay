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
