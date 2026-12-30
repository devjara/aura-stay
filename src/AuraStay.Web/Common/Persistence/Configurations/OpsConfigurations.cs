using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuraStay.Web.Common.Persistence.Configurations;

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

public sealed class WristbandAssignmentConfiguration : IEntityTypeConfiguration<WristbandAssignment>
{
    public void Configure(EntityTypeBuilder<WristbandAssignment> b)
    {
        b.ToTable("WristbandAssignments", "ops", t =>
            t.HasCheckConstraint(
                "CK_WristbandAssignments_Returned",
                "[ReturnedAtUtc] IS NULL OR [ReturnedAtUtc] >= [AssignedAtUtc]"));

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.AssignedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.ReturnedAtUtc).HasColumnType("datetime2(3)");

        b.HasIndex(x => x.LuggageTagId)
            .IsUnique()
            .HasFilter("[ReturnedAtUtc] IS NULL");

        b.HasIndex(x => new { x.BookingId, x.ReturnedAtUtc });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Tag).WithMany().HasForeignKey(x => x.LuggageTagId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Guest).WithMany().HasForeignKey(x => x.BookingGuestId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.AssignedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ReturnedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class UnitCleaningConfiguration : IEntityTypeConfiguration<UnitCleaning>
{
    public void Configure(EntityTypeBuilder<UnitCleaning> b)
    {
        b.ToTable("UnitCleanings", "ops", t =>
            t.HasCheckConstraint(
                "CK_UnitCleanings_Order",
                "([StartedAtUtc] IS NULL OR [StartedAtUtc] >= [DirtyAtUtc]) AND ([ReadyAtUtc] IS NULL OR [ReadyAtUtc] >= [DirtyAtUtc])"));

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.DirtyAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.StartedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.ReadyAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.RowVersion).IsRowVersion();

        b.HasIndex(x => x.UnitId, "IX_UnitCleanings_Open")
            .IsUnique()
            .HasFilter("[ReadyAtUtc] IS NULL");

        b.HasIndex(x => new { x.PropertyId, x.ReadyAtUtc });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Unit>().WithMany().HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.StartedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ReadyByUserId).OnDelete(DeleteBehavior.Restrict);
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

        b.HasIndex(x => new { x.PropertyId, x.Code }).IsUnique();

        b.Property(x => x.Kind).HasConversion(EnumMaps.TagKind).HasMaxLength(20).IsRequired().HasDefaultValue(TagKind.Luggage).HasSentinel((TagKind)(-1));
        b.Property(x => x.Condition).HasConversion(EnumMaps.TagCondition).HasMaxLength(20).IsRequired().HasDefaultValue(TagCondition.Ok).HasSentinel((TagCondition)(-1));
        b.Property(x => x.Uid).HasMaxLength(32);
        b.Property(x => x.Material).HasMaxLength(60).IsRequired().HasDefaultValue("");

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

        b.HasOne(x => x.Booking)
            .WithMany()
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasOne<User>().WithMany().HasForeignKey(x => x.ReceivedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.DeliveredByUserId).OnDelete(DeleteBehavior.Restrict);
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

        b.HasIndex(x => new { x.LuggageTicketId, x.Tag }).IsUnique();

        b.HasIndex(x => x.Tag);

        b.ToTable("LuggagePieces", "ops");

        b.HasOne(x => x.Ticket)
            .WithMany(x => x.Pieces)
            .HasForeignKey(x => x.LuggageTicketId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class LostItemConfiguration : IEntityTypeConfiguration<LostItem>
{
    public void Configure(EntityTypeBuilder<LostItem> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Description).HasMaxLength(120).IsRequired();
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

        b.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Subcategory).WithMany().HasForeignKey(x => x.SubcategoryId).OnDelete(DeleteBehavior.SetNull);

        b.HasIndex(x => new { x.PropertyId, x.FoundAtUtc })
            .HasFilter("[ClaimedAtUtc] IS NULL AND [DisposedAtUtc] IS NULL");

        b.ToTable("LostItems", "ops", t =>
        {
            t.HasCheckConstraint("CK_LostItems_Retention", "[RetentionDays] IN (30, 60, 90)");

            t.HasCheckConstraint("CK_LostItems_Place",
                "([UnitId] IS NULL AND [Area] IS NOT NULL) OR ([UnitId] IS NOT NULL AND [Area] IS NULL)");

            t.HasCheckConstraint("CK_LostItems_Closed",
                "[ClaimedAtUtc] IS NULL OR [DisposedAtUtc] IS NULL");

            t.HasCheckConstraint("CK_LostItems_Claim",
                "[ClaimedAtUtc] IS NULL OR ([ReceivedBy] IS NOT NULL AND [ReceiverIdentification] IS NOT NULL AND [DeliveryMethod] IS NOT NULL)");
            t.HasCheckConstraint("CK_LostItems_Disposal",
                "[DisposedAtUtc] IS NULL OR [DisposalReason] IS NOT NULL");
        });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Unit)
            .WithMany()
            .HasForeignKey(x => x.UnitId)
            .OnDelete(DeleteBehavior.Restrict);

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
        b.ToTable("LostItemPhotos", "ops", t =>
            t.HasCheckConstraint("CK_LostItemPhotos_Stored", "[Data] IS NOT NULL OR [PublicId] IS NOT NULL"));

        b.HasKey(x => x.LostItemId);
        b.Property(x => x.ContentType).HasMaxLength(40).IsRequired();
        b.Property(x => x.PublicId).HasMaxLength(255);

        b.HasOne(x => x.Item)
            .WithOne(x => x.Photo)
            .HasForeignKey<LostItemPhoto>(x => x.LostItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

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

public sealed class SupplyItemConfiguration : IEntityTypeConfiguration<SupplyItem>
{
    public void Configure(EntityTypeBuilder<SupplyItem> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Sku).HasMaxLength(30).IsRequired();
        b.Property(x => x.Measure).HasConversion(EnumMaps.StockMeasure).HasMaxLength(20).IsRequired();
        b.Property(x => x.Place).HasConversion(EnumMaps.StockPlace).HasMaxLength(20).IsRequired();
        b.Property(x => x.Supplier).HasMaxLength(120).IsRequired();

        b.Property(x => x.Stock).HasPrecision(12, 3);
        b.Property(x => x.Minimum).HasPrecision(12, 3);
        b.Property(x => x.UnitCost).HasPrecision(12, 2);

        b.Property(x => x.Version).IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)");

        b.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Subcategory).WithMany().HasForeignKey(x => x.SubcategoryId).OnDelete(DeleteBehavior.SetNull);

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
        b.Property(x => x.ItemCategory).HasMaxLength(80).IsRequired();
        b.Property(x => x.ItemCategoryTone).HasConversion(EnumMaps.CategoryTone).HasMaxLength(10).IsRequired();
        b.Property(x => x.ItemMeasure).HasConversion(EnumMaps.StockMeasure).HasMaxLength(20).IsRequired();

        b.Property(x => x.PurchaseUnitCost).HasPrecision(12, 2);
        b.Property(x => x.PreviousUnitCost).HasPrecision(12, 2);
        b.Property(x => x.Payment).HasConversion(EnumMaps.StockPayment).HasMaxLength(20);

        b.HasIndex(x => new { x.PropertyId, x.AtUtc });
        b.HasIndex(x => x.SupplyItemId);

        b.ToTable("SupplyMovements", "ops", t =>
        {
            t.HasCheckConstraint("CK_SupplyMovements_Balance", "[Before] >= 0 AND [After] >= 0 AND [After] <= 1000000");

            t.HasCheckConstraint("CK_SupplyMovements_Direction",
                "([Type] = 'entry' AND [After] > [Before]) OR ([Type] = 'exit' AND [After] < [Before]) OR ([Type] = 'count' AND [After] <> [Before])");

            t.HasCheckConstraint("CK_SupplyMovements_Purchase",
                "([Payment] IS NULL AND [PurchaseUnitCost] IS NULL AND [PreviousUnitCost] IS NULL) OR " +
                "([Payment] IS NOT NULL AND [Type] = 'entry' AND [PurchaseUnitCost] >= 0 AND [PurchaseUnitCost] <= 1000000 AND ([Payment] <> 'courtesy' OR [PurchaseUnitCost] = 0))");

            t.HasCheckConstraint("CK_SupplyMovements_Unit", "[UnitId] IS NULL OR ([Type] = 'exit' AND [Area] = 'units')");
        });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Item)
            .WithMany()
            .HasForeignKey(x => x.SupplyItemId)
            .OnDelete(DeleteBehavior.Restrict);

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
            t.HasCheckConstraint("CK_GuestMessages_Internal", "[IsInternal] = 0 OR [Author] = 'staff'");
            t.HasCheckConstraint("CK_GuestMessages_Staff", "[StaffUserId] IS NULL OR [Author] = 'staff'");
        });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);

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

        b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
    }
}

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

        b.HasIndex(x => new { x.PropertyId, x.Code }).IsUnique();
        b.HasIndex(x => new { x.PropertyId, x.BookingId, x.CommandId }).IsUnique();

        b.HasIndex(x => new { x.BookingId, x.CreatedAtUtc });
        b.HasIndex(x => new { x.PropertyId, x.State });

        b.ToTable("ServiceOrders", "ops", t =>
        {
            t.HasCheckConstraint("CK_ServiceOrders_Total", "[Total] >= 0");

            t.HasCheckConstraint("CK_ServiceOrders_Charge",
                "[ChargeReference] IS NULL OR [State] IN ('delivered', 'reversed')");

            t.HasCheckConstraint("CK_ServiceOrders_Cancel",
                "([State] = 'cancelled' AND [CancelReason] IS NOT NULL AND [CancelledAtUtc] IS NOT NULL) "
                + "OR ([State] <> 'cancelled' AND [CancelReason] IS NULL AND [CancelledAtUtc] IS NULL)");

            t.HasCheckConstraint("CK_ServiceOrders_Delivered",
                "([State] IN ('delivered', 'reversed') AND [DeliveredAtUtc] IS NOT NULL) "
                + "OR ([State] NOT IN ('delivered', 'reversed') AND [DeliveredAtUtc] IS NULL)");

            t.HasCheckConstraint("CK_ServiceOrders_Payment",
                "[PaymentId] IS NULL OR [State] IN ('delivered', 'reversed')");

            t.HasCheckConstraint("CK_ServiceOrders_Reversed",
                "([State] = 'reversed' AND [ReverseReason] IS NOT NULL AND [ReversedAtUtc] IS NOT NULL AND [ReversedByUserId] IS NOT NULL) "
                + "OR ([State] <> 'reversed' AND [ReverseReason] IS NULL AND [ReversedAtUtc] IS NULL AND [ReversedByUserId] IS NULL AND [RefundPaymentId] IS NULL)");
        });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);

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
        b.Property(x => x.Category).HasMaxLength(80).IsRequired();
        b.Property(x => x.CategoryTone).HasConversion(EnumMaps.CategoryTone).HasMaxLength(10).IsRequired();
        b.Property(x => x.Area).HasMaxLength(80).IsRequired();
        b.Property(x => x.UnitPrice).HasPrecision(12, 2);
        b.Property(x => x.LineTotal).HasPrecision(12, 2);

        b.HasIndex(x => x.ServiceOrderId);

        b.ToTable("ServiceOrderLines", "ops", t =>
        {
            t.HasCheckConstraint("CK_ServiceOrderLines_Quantity", "[Quantity] BETWEEN 1 AND 20");
            t.HasCheckConstraint("CK_ServiceOrderLines_Price", "[UnitPrice] >= 0 AND [LineTotal] >= 0");
        });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Order).WithMany(x => x.Lines).HasForeignKey(x => x.ServiceOrderId).OnDelete(DeleteBehavior.Cascade);

        b.HasOne<User>().WithMany().HasForeignKey(x => x.AssignedToUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ServiceCatalogItemConfiguration : IEntityTypeConfiguration<ServiceCatalogItem>
{
    public void Configure(EntityTypeBuilder<ServiceCatalogItem> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Description).HasMaxLength(300);
        b.Property(x => x.Area).HasMaxLength(80).IsRequired();
        b.Property(x => x.Price).HasPrecision(12, 2);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Subcategory).WithMany().HasForeignKey(x => x.SubcategoryId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.AreaCategory).WithMany().HasForeignKey(x => x.AreaId).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.PropertyId, x.Name }).IsUnique();

        b.ToTable("ServiceCatalogItems", "ops", t =>
        {
            t.HasCheckConstraint("CK_ServiceCatalogItems_Price", "[Price] >= 0");
        });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
    }
}
