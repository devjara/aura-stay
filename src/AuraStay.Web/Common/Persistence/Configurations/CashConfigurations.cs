using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuraStay.Web.Common.Persistence.Configurations;

public sealed class CashShiftConfiguration : IEntityTypeConfiguration<CashShift>
{
    public void Configure(EntityTypeBuilder<CashShift> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Status).HasConversion(EnumMaps.CashShiftStatus).HasMaxLength(10).IsRequired();
        b.Property(x => x.OpeningFloat).HasPrecision(12, 2);
        b.Property(x => x.FloatSource).HasConversion(EnumMaps.CashFloatSource).HasMaxLength(10);
        b.Property(x => x.OpenedByName).HasMaxLength(120).IsRequired();
        b.Property(x => x.OpenedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.ClosedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.RowVersion).IsRowVersion();

        b.HasIndex(x => new { x.PropertyId, x.Code }).IsUnique();
        b.HasIndex(x => new { x.PropertyId, x.CommandId }).IsUnique();

        b.HasIndex(x => new { x.PropertyId, x.OpenedByUserId }).IsUnique().HasFilter("[Status] = 'open'")
            .HasDatabaseName("UX_CashShifts_OneOpen");

        b.ToTable("CashShifts", "ops", t =>
        {
            t.HasCheckConstraint("CK_CashShifts_Float", "[OpeningFloat] >= 0");

            t.HasCheckConstraint("CK_CashShifts_Closed",
                "([Status] = 'closed' AND [ClosedAtUtc] IS NOT NULL) OR ([Status] = 'open' AND [ClosedAtUtc] IS NULL)");
        });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.OpenedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CashOutflowConfiguration : IEntityTypeConfiguration<CashOutflow>
{
    public void Configure(EntityTypeBuilder<CashOutflow> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Concept).HasMaxLength(200).IsRequired();
        b.Property(x => x.Amount).HasPrecision(12, 2);
        b.Property(x => x.RegisteredByName).HasMaxLength(120).IsRequired();
        b.Property(x => x.AtUtc).HasColumnType("datetime2(3)");

        b.HasIndex(x => new { x.PropertyId, x.CommandId }).IsUnique();
        b.HasIndex(x => new { x.CashShiftId, x.AtUtc });

        b.ToTable("CashOutflows", "ops", t => t.HasCheckConstraint("CK_CashOutflows_Amount", "[Amount] > 0"));

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Shift).WithMany(x => x.Outflows).HasForeignKey(x => x.CashShiftId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.RegisteredByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ApprovedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CashCutConfiguration : IEntityTypeConfiguration<CashCut>
{
    public void Configure(EntityTypeBuilder<CashCut> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Type).HasConversion(EnumMaps.CashCutType).HasMaxLength(10).IsRequired();

        foreach (var amount in new[]
                 {
                     nameof(CashCut.OpeningFloat), nameof(CashCut.CashReceipts), nameof(CashCut.CashRefunds),
                     nameof(CashCut.OutflowsTotal), nameof(CashCut.ExpectedCash), nameof(CashCut.CountedCash),
                     nameof(CashCut.RetainedFloat), nameof(CashCut.TransferExpected), nameof(CashCut.TransferConfirmed),
                     nameof(CashCut.PosExpected), nameof(CashCut.PosConfirmed), nameof(CashCut.StripeExpected),
                     nameof(CashCut.MercadoPagoExpected)
                 })
        {
            b.Property<decimal>(amount).HasPrecision(14, 2);
        }

        b.Property(x => x.CountedByName).HasMaxLength(120).IsRequired();
        b.Property(x => x.ReceivedByName).HasMaxLength(120);
        b.Property(x => x.RecordedByName).HasMaxLength(120).IsRequired();
        b.Property(x => x.IdentitySource).HasMaxLength(120).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(1000).IsRequired();
        b.Property(x => x.DiscrepancyLimit).HasPrecision(12, 2);
        b.Property(x => x.ReviewedByName).HasMaxLength(120);
        b.Property(x => x.ReviewedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.ReviewNote).HasMaxLength(300);
        b.HasIndex(x => new { x.PropertyId, x.IsFlagged }).HasFilter("[IsFlagged] = 1");
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");

        b.HasIndex(x => new { x.PropertyId, x.Code }).IsUnique();
        b.HasIndex(x => new { x.PropertyId, x.CommandId }).IsUnique();
        b.HasIndex(x => new { x.PropertyId, x.CreatedAtUtc });

        b.HasIndex(x => x.CashShiftId).IsUnique().HasFilter("[Type] = 'final'").HasDatabaseName("UX_CashCuts_OneFinal");

        b.ToTable("CashCuts", "ops", t =>
        {
            t.HasCheckConstraint("CK_CashCuts_Amounts",
                "[CountedCash] >= 0 AND [RetainedFloat] >= 0 AND [RetainedFloat] <= [CountedCash]");

            t.HasCheckConstraint("CK_CashCuts_Receiver",
                "[Type] = 'partial' OR [ReceivedByUserId] IS NOT NULL");

            t.HasCheckConstraint("CK_CashCuts_DistinctReceiver",
                "[ReceivedByUserId] IS NULL OR [ReceivedByUserId] <> [CountedByUserId]");
        });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Shift).WithMany(x => x.Cuts).HasForeignKey(x => x.CashShiftId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CountedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ReceivedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CashCutDenominationConfiguration : IEntityTypeConfiguration<CashCutDenomination>
{
    public void Configure(EntityTypeBuilder<CashCutDenomination> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Value).HasPrecision(8, 2);

        b.HasIndex(x => new { x.CashCutId, x.Value, x.IsBill }).IsUnique();

        b.ToTable("CashCutDenominations", "ops", t =>
            t.HasCheckConstraint("CK_CashCutDenominations_Quantity", "[Quantity] BETWEEN 0 AND 1000000"));

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Cut).WithMany(x => x.Denominations).HasForeignKey(x => x.CashCutId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CashCutOutflowConfiguration : IEntityTypeConfiguration<CashCutOutflow>
{
    public void Configure(EntityTypeBuilder<CashCutOutflow> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Concept).HasMaxLength(200).IsRequired();
        b.Property(x => x.Amount).HasPrecision(12, 2);
        b.Property(x => x.RegisteredByName).HasMaxLength(120).IsRequired();
        b.Property(x => x.AtUtc).HasColumnType("datetime2(3)");

        b.HasIndex(x => x.CashCutId);

        b.ToTable("CashCutOutflows", "ops");

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Cut).WithMany(x => x.Outflows).HasForeignKey(x => x.CashCutId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class PropertyCashSettingsConfiguration : IEntityTypeConfiguration<PropertyCashSettings>
{
    public void Configure(EntityTypeBuilder<PropertyCashSettings> b)
    {
        b.ToTable("PropertyCashSettings", "ops", t =>
            t.HasCheckConstraint("CK_PropertyCashSettings_Amounts",
                "[DiscrepancyLimit] >= 0 AND [OutflowLimit] >= 0 AND [DefaultFloat] >= 0"));

        b.HasKey(x => x.PropertyId);
        b.Property(x => x.DiscrepancyLimit).HasPrecision(12, 2);
        b.Property(x => x.OutflowLimit).HasPrecision(12, 2);
        b.Property(x => x.DefaultFloat).HasPrecision(12, 2);
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)");

        b.HasOne<Property>().WithOne().HasForeignKey<PropertyCashSettings>(x => x.PropertyId).OnDelete(DeleteBehavior.Cascade);
    }
}
