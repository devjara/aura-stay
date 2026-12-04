using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuraStay.Web.Common.Persistence.Configurations;

// ─────────────────────── ops: metas del personal ───────────────────────

public sealed class StaffGoalConfiguration : IEntityTypeConfiguration<StaffGoal>
{
    public void Configure(EntityTypeBuilder<StaffGoal> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Title).HasMaxLength(120).IsRequired();
        b.Property(x => x.Origin).HasConversion(EnumMaps.GoalOrigin).HasMaxLength(10).IsRequired();
        b.Property(x => x.MetricKey).HasMaxLength(40);
        b.Property(x => x.Unit).HasMaxLength(10).IsRequired();
        b.Property(x => x.Rule).HasConversion(EnumMaps.GoalRule).HasMaxLength(10).IsRequired();
        b.Property(x => x.Priority).HasConversion(EnumMaps.GoalPriority).HasMaxLength(10).IsRequired();
        b.Property(x => x.Target).HasPrecision(14, 2);
        b.Property(x => x.Actual).HasPrecision(14, 2);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.RowVersion).IsRowVersion();

        b.HasIndex(x => new { x.PropertyId, x.StartDate, x.EndDate });
        b.HasIndex(x => new { x.PropertyId, x.UserId });

        // Dos asignaciones del mismo indicador que empiezan el mismo mes, por
        // dos pestañas a la vez: el índice gana la carrera que la comprobación
        // de traslape no puede ganar sola.
        b.HasIndex(x => new { x.PropertyId, x.UserId, x.MetricKey, x.StartDate })
            .IsUnique()
            .HasFilter("[MetricKey] IS NOT NULL")
            .HasDatabaseName("UX_StaffGoals_MetricStart");

        b.ToTable("StaffGoals", "ops", t =>
        {
            t.HasCheckConstraint("CK_StaffGoals_Amounts",
                "[Target] >= 0 AND [Target] <= 100000000 AND [Actual] >= 0 AND [Actual] <= 100000000");
            t.HasCheckConstraint("CK_StaffGoals_Percent",
                "[Unit] <> N'%' OR ([Target] <= 100 AND [Actual] <= 100)");
            t.HasCheckConstraint("CK_StaffGoals_Unit",
                "[Unit] IN (N'%', N'$', N'#', N'Sí/No', N'min')");
            t.HasCheckConstraint("CK_StaffGoals_Period",
                "[EndDate] >= [StartDate] AND DAY([StartDate]) = 1");

            // De catálogo con su clave; personalizada sin ella.
            t.HasCheckConstraint("CK_StaffGoals_Origin",
                "([Origin] = N'catalog' AND [MetricKey] IS NOT NULL) OR ([Origin] = N'custom' AND [MetricKey] IS NULL)");
        });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UpdatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StaffGoalNoteConfiguration : IEntityTypeConfiguration<StaffGoalNote>
{
    public void Configure(EntityTypeBuilder<StaffGoalNote> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Body).HasMaxLength(2000).IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.RowVersion).IsRowVersion();

        // Una nota por persona y mes.
        b.HasIndex(x => new { x.PropertyId, x.UserId, x.Month }).IsUnique();

        b.ToTable("StaffGoalNotes", "ops", t =>
            t.HasCheckConstraint("CK_StaffGoalNotes_Month", "DAY([Month]) = 1"));

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UpdatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
