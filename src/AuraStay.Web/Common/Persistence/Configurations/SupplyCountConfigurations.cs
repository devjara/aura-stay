using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuraStay.Web.Common.Persistence.Configurations;

// ─────────────────────── ops: conteos físicos de insumos ───────────────────────

public sealed class SupplyCountConfiguration : IEntityTypeConfiguration<SupplyCount>
{
    public void Configure(EntityTypeBuilder<SupplyCount> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.CounterName).HasMaxLength(120).IsRequired();
        b.Property(x => x.RecordedByName).HasMaxLength(120).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");

        // El folio y el comando: lo que sostiene la idempotencia y el orden.
        b.HasIndex(x => new { x.PropertyId, x.Code }).IsUnique();
        b.HasIndex(x => new { x.PropertyId, x.CommandId }).IsUnique();
        b.HasIndex(x => new { x.PropertyId, x.CreatedAtUtc });

        b.ToTable("SupplyCounts", "ops");

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CounterUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SupplyCountLineConfiguration : IEntityTypeConfiguration<SupplyCountLine>
{
    public void Configure(EntityTypeBuilder<SupplyCountLine> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.ItemName).HasMaxLength(120).IsRequired();
        b.Property(x => x.ItemSku).HasMaxLength(30).IsRequired();
        b.Property(x => x.ItemMeasure).HasConversion(EnumMaps.StockMeasure).HasMaxLength(20).IsRequired();
        b.Property(x => x.ItemPlace).HasConversion(EnumMaps.StockPlace).HasMaxLength(20).IsRequired();
        b.Property(x => x.SystemStock).HasPrecision(12, 3);
        b.Property(x => x.Counted).HasPrecision(12, 3);
        b.Property(x => x.UnitCost).HasPrecision(12, 2);
        b.Property(x => x.Reason).HasMaxLength(500).IsRequired();

        // Una partida por insumo y conteo.
        b.HasIndex(x => new { x.SupplyCountId, x.SupplyItemId }).IsUnique();
        b.HasIndex(x => x.SupplyItemId);

        b.ToTable("SupplyCountLines", "ops", t =>
        {
            t.HasCheckConstraint("CK_SupplyCountLines_Amounts",
                "[SystemStock] >= 0 AND [Counted] >= 0 AND [Counted] <= 1000000");

            // Sin diferencia no hay ajuste, y con diferencia tiene que haberlo.
            t.HasCheckConstraint("CK_SupplyCountLines_Adjustment",
                "([Counted] = [SystemStock] AND [SupplyMovementId] IS NULL) "
                + "OR ([Counted] <> [SystemStock] AND [SupplyMovementId] IS NOT NULL)");
        });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Count).WithMany(x => x.Lines).HasForeignKey(x => x.SupplyCountId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<SupplyItem>().WithMany().HasForeignKey(x => x.SupplyItemId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<SupplyMovement>().WithMany().HasForeignKey(x => x.SupplyMovementId).OnDelete(DeleteBehavior.Restrict);
    }
}
