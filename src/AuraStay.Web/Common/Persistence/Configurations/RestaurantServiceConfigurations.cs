using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuraStay.Web.Common.Persistence.Configurations;

/// <summary>La comanda por silla.</summary>
public sealed class TableOrderLineConfiguration : IEntityTypeConfiguration<TableOrderLine>
{
    public void Configure(EntityTypeBuilder<TableOrderLine> b)
    {
        b.ToTable("TableOrderLines", "restaurant", t =>
        {
            t.HasCheckConstraint("CK_TableOrderLines_Seat", "[Seat] >= 1");
            t.HasCheckConstraint("CK_TableOrderLines_Price", "[UnitPrice] >= 0");
            t.HasCheckConstraint("CK_TableOrderLines_Quantity", "[Quantity] BETWEEN 1 AND 20");
            t.HasCheckConstraint("CK_TableOrderLines_Ready", "[ReadyAtUtc] IS NULL OR [SentAtUtc] IS NOT NULL");
        });

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.UnitPrice).HasPrecision(10, 2);
        b.Property(x => x.State).HasConversion(EnumMaps.TableLineState).HasMaxLength(20).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(200);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.SentAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.ReadyAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.ServedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.CancelledAtUtc).HasColumnType("datetime2(3)");

        b.HasIndex(x => new { x.RestaurantReservationId, x.Seat });
        b.HasIndex(x => x.TableCheckId).HasFilter("[TableCheckId] IS NOT NULL");

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Reservation).WithMany().HasForeignKey(x => x.RestaurantReservationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Dish>().WithMany().HasForeignKey(x => x.DishId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.Check).WithMany(x => x.Lines).HasForeignKey(x => x.TableCheckId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Las cuentas de la mesa.</summary>
public sealed class TableCheckConfiguration : IEntityTypeConfiguration<TableCheck>
{
    public void Configure(EntityTypeBuilder<TableCheck> b)
    {
        b.ToTable("TableChecks", "restaurant", t =>
        {
            t.HasCheckConstraint("CK_TableChecks_Amounts", "[Total] >= 0 AND [TipCard] >= 0 AND [TipCash] >= 0");
            t.HasCheckConstraint("CK_TableChecks_RoomTip", "[Billing] <> 'room' OR [TipCard] = 0");
            t.HasCheckConstraint("CK_TableChecks_CashTip", "[Billing] <> 'cash' OR [TipCard] = 0");
        });

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Label).HasMaxLength(40).IsRequired();
        b.Property(x => x.Total).HasPrecision(12, 2);
        b.Property(x => x.TipCard).HasPrecision(12, 2);
        b.Property(x => x.TipCash).HasPrecision(12, 2);
        b.Property(x => x.Billing).HasConversion(EnumMaps.TableCheckBilling).HasMaxLength(20).IsRequired();
        b.Property(x => x.ChargeReference).HasMaxLength(40);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.ClosedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.RowVersion).IsRowVersion();

        b.HasIndex(x => new { x.PropertyId, x.Code }).IsUnique();
        b.HasIndex(x => x.RestaurantReservationId);
        b.HasIndex(x => new { x.PropertyId, x.ClosedAtUtc });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Reservation).WithMany().HasForeignKey(x => x.RestaurantReservationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Payment>().WithMany().HasForeignKey(x => x.TipPaymentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ClosedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Las alergias y dietas por silla.</summary>
public sealed class ReservationDietFlagConfiguration : IEntityTypeConfiguration<ReservationDietFlag>
{
    public void Configure(EntityTypeBuilder<ReservationDietFlag> b)
    {
        b.ToTable("ReservationDietFlags", "restaurant", t =>
            t.HasCheckConstraint("CK_ReservationDietFlags_Seat", "[Seat] >= 0"));

        b.HasKey(x => new { x.RestaurantReservationId, x.Seat, x.Flag });
        b.Property(x => x.Flag).HasConversion(EnumMaps.DietFlag).HasMaxLength(20).IsRequired();

        b.HasOne<RestaurantReservation>().WithMany().HasForeignKey(x => x.RestaurantReservationId).OnDelete(DeleteBehavior.Cascade);
    }
}

/// <summary>Los repartos de propinas del encargado.</summary>
public sealed class TipPayoutConfiguration : IEntityTypeConfiguration<TipPayout>
{
    public void Configure(EntityTypeBuilder<TipPayout> b)
    {
        b.ToTable("TipPayouts", "restaurant", t =>
            t.HasCheckConstraint("CK_TipPayouts_Total", "[Total] > 0"));

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Method).HasConversion(EnumMaps.TipPayoutMethod).HasMaxLength(20).IsRequired();
        b.Property(x => x.Total).HasPrecision(12, 2);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => new { x.PropertyId, x.CommandId }).IsUnique();
        b.HasIndex(x => new { x.PropertyId, x.ServiceDate });
        b.HasIndex(x => x.CashOutflowId).IsUnique();

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CashOutflow>().WithMany().HasForeignKey(x => x.CashOutflowId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.RegisteredByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Lo que le tocó a cada quien en un reparto.</summary>
public sealed class TipPayoutShareConfiguration : IEntityTypeConfiguration<TipPayoutShare>
{
    public void Configure(EntityTypeBuilder<TipPayoutShare> b)
    {
        b.ToTable("TipPayoutShares", "restaurant", t =>
            t.HasCheckConstraint("CK_TipPayoutShares_Amount", "[Amount] >= 0"));

        b.HasKey(x => new { x.TipPayoutId, x.UserId });
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Amount).HasPrecision(12, 2);

        b.HasOne(x => x.Payout).WithMany(x => x.Shares).HasForeignKey(x => x.TipPayoutId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
