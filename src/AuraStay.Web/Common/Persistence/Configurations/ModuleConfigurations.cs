using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuraStay.Web.Common.Persistence.Configurations;

public sealed class CmsPageConfiguration : IEntityTypeConfiguration<CmsPage>
{
    public void Configure(EntityTypeBuilder<CmsPage> b)
    {
        b.ToTable("Pages", "cms");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.PageKey).HasMaxLength(80).IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => new { x.PropertyId, x.PageKey }).IsUnique();

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CmsBlockConfiguration : IEntityTypeConfiguration<CmsBlock>
{
    public void Configure(EntityTypeBuilder<CmsBlock> b)
    {
        b.ToTable("Blocks", "cms");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.BlockKey).HasMaxLength(80).IsRequired();
        b.Property(x => x.BlockType).HasMaxLength(60).IsRequired();
        b.Property(x => x.Name).HasMaxLength(80).IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => new { x.PageId, x.BlockKey }).IsUnique();

        b.HasOne(x => x.Page)
            .WithMany(x => x.Blocks)
            .HasForeignKey(x => x.PageId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CmsBlockContentConfiguration : IEntityTypeConfiguration<CmsBlockContent>
{
    public void Configure(EntityTypeBuilder<CmsBlockContent> b)
    {
        b.ToTable("BlockContents", "cms", t =>
        {
            t.HasCheckConstraint("CK_BlockContents_Draft", "ISJSON([DraftJson]) = 1");
            t.HasCheckConstraint("CK_BlockContents_Published", "[PublishedJson] IS NULL OR ISJSON([PublishedJson]) = 1");
            t.HasCheckConstraint("CK_BlockContents_Schema", "[SchemaVersion] >= 1");
        });

        b.HasKey(x => new { x.BlockId, x.LanguageCode });

        b.Property(x => x.LanguageCode).HasMaxLength(2).IsFixedLength();
        b.Property(x => x.DraftJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.PublishedJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.PublishedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.RowVersion).IsRowVersion();

        b.HasOne(x => x.Block)
            .WithMany(x => x.Contents)
            .HasForeignKey(x => x.BlockId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UpdatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CmsBlockReferenceConfiguration : IEntityTypeConfiguration<CmsBlockReference>
{
    public void Configure(EntityTypeBuilder<CmsBlockReference> b)
    {
        b.ToTable("BlockReferences", "cms", t =>
            t.HasCheckConstraint("CK_BlockReferences_Kind", "[RefKind] IN ('media', 'unit', 'addon')"));

        b.HasKey(x => new { x.BlockId, x.LanguageCode, x.RefKind, x.RefId });

        b.Property(x => x.LanguageCode).HasMaxLength(2).IsFixedLength();
        b.Property(x => x.RefKind).HasMaxLength(20);

        b.HasIndex(x => new { x.RefKind, x.RefId });

        b.HasOne(x => x.Content)
            .WithMany(x => x.References)
            .HasForeignKey(x => new { x.BlockId, x.LanguageCode })
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class MediaAssetConfiguration : IEntityTypeConfiguration<MediaAsset>
{
    public void Configure(EntityTypeBuilder<MediaAsset> b)
    {
        b.ToTable("MediaAssets", "cms", t =>
        {
            t.HasCheckConstraint("CK_MediaAssets_Size", "[SizeBytes] > 0 AND [SizeBytes] <= 4194304");
            t.HasCheckConstraint("CK_MediaAssets_ContentType", "[ContentType] IN ('image/png', 'image/jpeg', 'image/webp')");
            t.HasCheckConstraint("CK_MediaAssets_Dimensions", "[Width] > 0 AND [Height] > 0");
        });

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.FileName).HasMaxLength(200).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(20).IsRequired();
        b.Property(x => x.PublicId).HasMaxLength(255).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => new { x.PropertyId, x.CreatedAtUtc });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UploadedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ResortActivityConfiguration : IEntityTypeConfiguration<ResortActivity>
{
    public void Configure(EntityTypeBuilder<ResortActivity> b)
    {
        b.ToTable("ResortActivities", "events");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Title).HasMaxLength(150).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.Location).HasMaxLength(120);

        b.HasIndex(x => new { x.PropertyId, x.ActivityDate });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ActivitySignupConfiguration : IEntityTypeConfiguration<ActivitySignup>
{
    public void Configure(EntityTypeBuilder<ActivitySignup> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");

        b.HasIndex(x => new { x.ActivityId, x.BookingId }).IsUnique();

        b.ToTable("ActivitySignups", "events", t => t.HasCheckConstraint("CK_ActivitySignups_People", "[People] >= 1"));

        b.HasOne(x => x.Activity).WithMany(x => x.Signups).HasForeignKey(x => x.ActivityId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PrivateEventInquiryConfiguration : IEntityTypeConfiguration<PrivateEventInquiry>
{
    public void Configure(EntityTypeBuilder<PrivateEventInquiry> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.EventType).HasConversion(EnumMaps.PrivateEventType).HasMaxLength(30).IsRequired();
        b.Property(x => x.Status).HasConversion(EnumMaps.InquiryStatus).HasMaxLength(20).IsRequired();
        b.Property(x => x.CustomTypeName).HasMaxLength(60);
        b.Property(x => x.AssignedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.Title).HasMaxLength(180).IsRequired();
        b.Property(x => x.ClientName).HasMaxLength(150).IsRequired();
        b.Property(x => x.ClientEmail).HasMaxLength(150).IsRequired();
        b.Property(x => x.ClientPhone).HasMaxLength(40);
        b.Property(x => x.Notes).HasMaxLength(1500);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.Property(x => x.Nights).HasDefaultValue(1).ValueGeneratedNever();
        b.Property(x => x.VenueFee).HasPrecision(12, 2);
        b.Property(x => x.TaxRatePercent).HasPrecision(5, 2);
        b.Property(x => x.ConfirmedAtUtc).HasColumnType("datetime2(3)");

        b.HasIndex(x => new { x.PropertyId, x.DesiredDate }, "IX_PrivateEventInquiries_Agenda");

        b.HasIndex(x => new { x.PropertyId, x.DesiredDate }, "UX_PrivateEventInquiries_OneWeddingPerDay")
            .IsUnique()
            .HasFilter("[BlocksWeddingDate] = 1 AND [Status] = 'confirmed'");

        b.ToTable("PrivateEventInquiries", "events", t =>
        {
            t.HasCheckConstraint("CK_PrivateEventInquiries_Guests", "[EstimatedGuests] >= 1");
            t.HasCheckConstraint("CK_PrivateEventInquiries_Nights", "[Nights] BETWEEN 0 AND 30");
            t.HasCheckConstraint("CK_PrivateEventInquiries_Venue", "[VenueFee] >= 0");
            t.HasCheckConstraint("CK_PrivateEventInquiries_Tax", "[TaxRatePercent] BETWEEN 0 AND 100");
        });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.AssignedToUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InquiryUnitConfiguration : IEntityTypeConfiguration<InquiryUnit>
{
    public void Configure(EntityTypeBuilder<InquiryUnit> b)
    {
        b.ToTable("InquiryUnits", "events", t => t.HasCheckConstraint("CK_InquiryUnits_Amount", "[StayAmount] >= 0"));

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.StayAmount).HasPrecision(12, 2);
        b.HasIndex(x => new { x.InquiryId, x.UnitId }).IsUnique();

        b.HasOne(x => x.Inquiry)
            .WithMany(x => x.Units)
            .HasForeignKey(x => x.InquiryId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne<Unit>()
            .WithMany()
            .HasForeignKey(x => x.UnitId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<ManualBlock>()
            .WithMany()
            .HasForeignKey(x => x.ManualBlockId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class InquiryTaskConfiguration : IEntityTypeConfiguration<InquiryTask>
{
    public void Configure(EntityTypeBuilder<InquiryTask> b)
    {
        b.ToTable("InquiryTasks", "events");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.HasIndex(x => new { x.InquiryId, x.SortOrder });

        b.HasOne(x => x.Inquiry)
            .WithMany(x => x.Tasks)
            .HasForeignKey(x => x.InquiryId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class EventTypeRuleConfiguration : IEntityTypeConfiguration<EventTypeRule>
{
    public void Configure(EntityTypeBuilder<EventTypeRule> b)
    {
        b.ToTable("EventTypeRules", "events", t =>
        {
            t.HasCheckConstraint("CK_EventTypeRules_Guests", "[MaxGuests] IS NULL OR [MaxGuests] >= 1");
            t.HasCheckConstraint("CK_EventTypeRules_Deposit", "[DamageDeposit] IS NULL OR [DamageDeposit] >= 0");
        });

        b.HasKey(x => new { x.PropertyId, x.EventType });
        b.Property(x => x.EventType).HasConversion(EnumMaps.PrivateEventType).HasMaxLength(30);
        b.Property(x => x.MusicUntil).HasColumnType("time(0)");
        b.Property(x => x.DamageDeposit).HasPrecision(12, 2);

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InquiryGuestConfiguration : IEntityTypeConfiguration<InquiryGuest>
{
    public void Configure(EntityTypeBuilder<InquiryGuest> b)
    {
        b.ToTable("InquiryGuests", "events", t =>
            t.HasCheckConstraint("CK_InquiryGuests_Company", "[ExtraAdults] BETWEEN 0 AND 20 AND [ExtraMinors] BETWEEN 0 AND 20 AND ([Kind] = 'adult' OR [ExtraAdults] + [ExtraMinors] = 0)"));

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.Kind).HasConversion(EnumMaps.EventGuestKind).HasMaxLength(20).IsRequired();
        b.Property(x => x.ExtraAdults).HasDefaultValue(0);
        b.Property(x => x.ExtraMinors).HasDefaultValue(0);
        b.Property(x => x.Notes).HasMaxLength(200);

        b.HasIndex(x => new { x.InquiryId, x.SortOrder });

        b.HasOne(x => x.Inquiry)
            .WithMany(x => x.Guests)
            .HasForeignKey(x => x.InquiryId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class RestaurantConfiguration : IEntityTypeConfiguration<Restaurant>
{
    public void Configure(EntityTypeBuilder<Restaurant> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.CuisineType).HasMaxLength(80).IsRequired();
        b.Property(x => x.DressCode).HasMaxLength(80);
        b.Property(x => x.MenuPdfUrl).HasMaxLength(500);

        b.HasIndex(x => new { x.PropertyId, x.Name })
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");

        b.ToTable("Restaurants", "restaurant", t =>
            t.HasCheckConstraint("CK_Restaurants_Capacity", "[MaxCapacityPerSlot] >= 1"));

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RestaurantScheduleConfiguration : IEntityTypeConfiguration<RestaurantSchedule>
{
    public void Configure(EntityTypeBuilder<RestaurantSchedule> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.HasIndex(x => new { x.RestaurantId, x.DayOfWeek, x.CategoryId }).IsUnique();

        b.ToTable("RestaurantSchedules", "restaurant", t =>
        {
            t.HasCheckConstraint("CK_RestaurantSchedules_Day", "[DayOfWeek] BETWEEN 0 AND 6");
            t.HasCheckConstraint("CK_RestaurantSchedules_Hours", "[CloseTime] > [OpenTime]");
        });

        b.HasOne<Restaurant>()
            .WithMany(r => r.Schedules)
            .HasForeignKey(x => x.RestaurantId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne(x => x.Category)
            .WithMany()
            .HasForeignKey(x => x.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DishConfiguration : IEntityTypeConfiguration<Dish>
{
    public void Configure(EntityTypeBuilder<Dish> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Description).HasMaxLength(500).IsRequired();
        b.Property(x => x.Price).HasPrecision(10, 2);
        b.Property(x => x.PhotoUrl).HasMaxLength(500);
        b.Property(x => x.PhotoPublicId).HasMaxLength(255);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => new { x.RestaurantId, x.Name }).IsUnique();
        b.HasIndex(x => x.PropertyId);

        b.ToTable("Dishes", "restaurant", t =>
            t.HasCheckConstraint("CK_Dishes_Price", "[Price] >= 0"));

        b.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Subcategory).WithMany().HasForeignKey(x => x.SubcategoryId).OnDelete(DeleteBehavior.SetNull);

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<Restaurant>()
            .WithMany()
            .HasForeignKey(x => x.RestaurantId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class DishDietTagConfiguration : IEntityTypeConfiguration<DishDietTag>
{
    public void Configure(EntityTypeBuilder<DishDietTag> b)
    {
        b.HasKey(x => new { x.DishId, x.Tag });
        b.Property(x => x.Tag).HasConversion(EnumMaps.DietTag).HasMaxLength(20).IsRequired();

        b.ToTable("DishDietTags", "restaurant");

        b.HasOne<Dish>()
            .WithMany(d => d.Tags)
            .HasForeignKey(x => x.DishId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class DishCustomTagConfiguration : IEntityTypeConfiguration<DishCustomTag>
{
    public void Configure(EntityTypeBuilder<DishCustomTag> b)
    {
        b.HasKey(x => new { x.DishId, x.Label });
        b.Property(x => x.Label).HasMaxLength(30).IsRequired();

        b.ToTable("DishCustomTags", "restaurant");

        b.HasOne<Dish>()
            .WithMany(d => d.CustomTags)
            .HasForeignKey(x => x.DishId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class RestaurantMenuDocumentConfiguration : IEntityTypeConfiguration<RestaurantMenuDocument>
{
    public void Configure(EntityTypeBuilder<RestaurantMenuDocument> b)
    {
        b.HasKey(x => x.RestaurantId);
        b.Property(x => x.RestaurantId).ValueGeneratedNever();

        b.Property(x => x.FileName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Content).HasColumnType("varbinary(max)").IsRequired();
        b.Property(x => x.UploadedAtUtc).HasColumnType("datetime2(3)");

        b.HasIndex(x => x.PropertyId);

        b.ToTable("RestaurantMenuDocuments", "restaurant", t =>
            t.HasCheckConstraint("CK_RestaurantMenuDocuments_Size", "[SizeBytes] > 0 AND [SizeBytes] <= 10485760"));

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Restaurant>().WithOne().HasForeignKey<RestaurantMenuDocument>(x => x.RestaurantId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UploadedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RestaurantReservationConfiguration : IEntityTypeConfiguration<RestaurantReservation>
{
    public void Configure(EntityTypeBuilder<RestaurantReservation> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Status).HasConversion(EnumMaps.TableStatus).HasMaxLength(20).IsRequired();
        b.Property(x => x.GuestName).HasMaxLength(150).IsRequired();
        b.Property(x => x.GuestEmail).HasMaxLength(150);
        b.Property(x => x.GuestPhone).HasMaxLength(40);
        b.Property(x => x.DietaryNotes).HasMaxLength(500);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => new { x.RestaurantId, x.ReservationDate, x.TimeSlot });

        b.Property(x => x.TableSizes).HasMaxLength(60);

        b.HasIndex(x => x.JoinedIntoId).HasFilter("[JoinedIntoId] IS NOT NULL");

        b.ToTable("RestaurantReservations", "restaurant", t =>
        {
            t.HasCheckConstraint("CK_RestaurantReservations_Party", "[PartySize] >= 1");
            t.HasCheckConstraint("CK_RestaurantReservations_Joined",
                "([JoinedIntoId] IS NULL AND [JoinedFirstSeat] IS NULL) OR ([JoinedIntoId] <> [Id] AND [JoinedFirstSeat] >= 1)");
        });

        b.HasOne<RestaurantReservation>()
            .WithMany()
            .HasForeignKey(x => x.JoinedIntoId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<Restaurant>()
            .WithMany()
            .HasForeignKey(x => x.RestaurantId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<Booking>()
            .WithMany()
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class NotificationTemplateConfiguration : IEntityTypeConfiguration<NotificationTemplate>
{
    public void Configure(EntityTypeBuilder<NotificationTemplate> b)
    {
        b.ToTable("NotificationTemplates", "notify");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.EventType).HasMaxLength(60).IsRequired();
        b.Property(x => x.Channel).HasConversion(EnumMaps.NotifyChannel).HasMaxLength(20).IsRequired();
        b.Property(x => x.LanguageCode).HasMaxLength(2).IsFixedLength().IsRequired();
        b.Property(x => x.Subject).HasMaxLength(200);
        b.Property(x => x.BodyTemplate).HasColumnType("nvarchar(max)").IsRequired();

        b.HasIndex(x => new { x.PropertyId, x.EventType, x.Channel, x.LanguageCode }).IsUnique();

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.ToTable("Notifications", "notify");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Channel).HasConversion(EnumMaps.NotifyChannel).HasMaxLength(20).IsRequired();
        b.Property(x => x.Status).HasConversion(EnumMaps.NotifyStatus).HasMaxLength(20).IsRequired();
        b.Property(x => x.EventType).HasMaxLength(60).IsRequired();
        b.Property(x => x.Recipient).HasMaxLength(200).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.MessageBody).HasMaxLength(2000).IsRequired();
        b.Property(x => x.ErrorMessage).HasMaxLength(500);
        b.Property(x => x.ReadAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => new { x.PropertyId, x.Channel, x.CreatedAtUtc })
            .HasFilter("[ReadAtUtc] IS NULL")
            .HasDatabaseName("IX_Notifications_Unread");

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.TargetUserId)
            .OnDelete(DeleteBehavior.Restrict);

        b.Property(x => x.ReferenceCode).HasMaxLength(40);
    }
}

public sealed class NotificationReadConfiguration : IEntityTypeConfiguration<NotificationRead>
{
    public void Configure(EntityTypeBuilder<NotificationRead> b)
    {
        b.ToTable("NotificationReads", "notify");

        b.HasKey(x => new { x.NotificationId, x.UserId });
        b.Property(x => x.ReadAtUtc).HasColumnType("datetime2(3)");

        b.HasOne(x => x.Notification)
            .WithMany(x => x.Reads)
            .HasForeignKey(x => x.NotificationId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class EventRuleConfiguration : IEntityTypeConfiguration<EventRule>
{
    public void Configure(EntityTypeBuilder<EventRule> b)
    {
        b.ToTable("EventRules", "notify");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.EventType).HasMaxLength(60).IsRequired();

        b.HasIndex(x => new { x.PropertyId, x.EventType }).IsUnique();

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class WebhookEndpointConfiguration : IEntityTypeConfiguration<WebhookEndpoint>
{
    public void Configure(EntityTypeBuilder<WebhookEndpoint> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Url).HasMaxLength(500).IsRequired();
        b.Property(x => x.ProtectedSecret).HasMaxLength(1000).IsRequired();
        b.Property(x => x.LastTriggeredAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.ToTable("WebhookEndpoints", "notify", t =>
            t.HasCheckConstraint("CK_WebhookEndpoints_Https", "[Url] LIKE 'https://%'"));

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class WebhookSubscriptionConfiguration : IEntityTypeConfiguration<WebhookSubscription>
{
    public void Configure(EntityTypeBuilder<WebhookSubscription> b)
    {
        b.ToTable("WebhookSubscriptions", "notify");

        b.HasKey(x => new { x.WebhookEndpointId, x.EventType });
        b.Property(x => x.EventType).HasMaxLength(60).IsRequired();

        b.HasIndex(x => x.EventType);

        b.HasOne(x => x.Endpoint)
            .WithMany(x => x.Subscriptions)
            .HasForeignKey(x => x.WebhookEndpointId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class PublishedEventConfiguration : IEntityTypeConfiguration<PublishedEvent>
{
    public void Configure(EntityTypeBuilder<PublishedEvent> b)
    {
        b.HasKey(x => new { x.EventType, x.SourceId });
        b.Property(x => x.EventType).HasMaxLength(60);
        b.Property(x => x.PublishedAtUtc).HasColumnType("datetime2(3)");
        b.HasIndex(x => new { x.PropertyId, x.PublishedAtUtc });
        b.ToTable("PublishedEvents", "notify");

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class WebhookDeliveryConfiguration : IEntityTypeConfiguration<WebhookDelivery>
{
    public void Configure(EntityTypeBuilder<WebhookDelivery> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.EndpointName).HasMaxLength(120).IsRequired();
        b.Property(x => x.EventType).HasMaxLength(60).IsRequired();
        b.Property(x => x.Payload).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.ErrorMessage).HasMaxLength(500);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.RetriedAtUtc).HasColumnType("datetime2(3)");

        b.HasIndex(x => new { x.PropertyId, x.CreatedAtUtc });

        b.ToTable("WebhookDeliveries", "notify", t =>
            t.HasCheckConstraint("CK_WebhookDeliveries_Attempts", "[Attempts] >= 1"));

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<WebhookEndpoint>()
            .WithMany()
            .HasForeignKey(x => x.WebhookEndpointId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class EmailMessageConfiguration : IEntityTypeConfiguration<EmailMessage>
{
    public void Configure(EntityTypeBuilder<EmailMessage> b)
    {
        b.ToTable("EmailMessages", "notify", t =>
            t.HasCheckConstraint("CK_EmailMessages_Attempts", "[Attempts] >= 0"));

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Kind).HasMaxLength(60).IsRequired();
        b.Property(x => x.ToAddress).HasMaxLength(254).IsRequired();
        b.Property(x => x.ToName).HasMaxLength(150);
        b.Property(x => x.FromAddress).HasMaxLength(320).IsRequired();
        b.Property(x => x.ReplyTo).HasMaxLength(254);
        b.Property(x => x.Subject).HasMaxLength(200).IsRequired();
        b.Property(x => x.HtmlBody).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.TextBody).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Status).HasConversion(EnumMaps.EmailStatus).HasMaxLength(20).IsRequired();
        b.Property(x => x.ProviderMessageId).HasMaxLength(100);
        b.Property(x => x.LastError).HasMaxLength(500);
        b.Property(x => x.NextAttemptAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.SentAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.DeliveredAtUtc).HasColumnType("datetime2(3)");

        b.HasIndex(x => x.NextAttemptAtUtc)
            .HasFilter("[Status] = N'queued'")
            .HasDatabaseName("IX_EmailMessages_Due");

        b.HasIndex(x => x.ProviderMessageId)
            .IsUnique()
            .HasFilter("[ProviderMessageId] IS NOT NULL");

        b.Property(x => x.DedupKey).HasMaxLength(100);
        b.HasIndex(x => x.DedupKey)
            .IsUnique()
            .HasFilter("[DedupKey] IS NOT NULL");

        b.HasIndex(x => new { x.PropertyId, x.CreatedAtUtc });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class GuestEmailRuleConfiguration : IEntityTypeConfiguration<GuestEmailRule>
{
    public void Configure(EntityTypeBuilder<GuestEmailRule> b)
    {
        b.ToTable("GuestEmailRules", "notify", t =>
            t.HasCheckConstraint("CK_GuestEmailRules_DaysBefore", "[DaysBefore] IS NULL OR [DaysBefore] BETWEEN 1 AND 30"));

        b.HasKey(x => new { x.PropertyId, x.Kind });
        b.Property(x => x.Kind).HasMaxLength(60);
        b.Property(x => x.EnabledSinceUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UpdatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class EmailSuppressionConfiguration : IEntityTypeConfiguration<EmailSuppression>
{
    public void Configure(EntityTypeBuilder<EmailSuppression> b)
    {
        b.ToTable("EmailSuppressions", "notify");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Address).HasMaxLength(254).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(20).IsRequired();
        b.Property(x => x.ProviderMessageId).HasMaxLength(100);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => x.Address).IsUnique();
    }
}

public sealed class PropertyEmailSettingsConfiguration : IEntityTypeConfiguration<PropertyEmailSettings>
{
    public void Configure(EntityTypeBuilder<PropertyEmailSettings> b)
    {
        b.ToTable("PropertyEmailSettings", "notify");

        b.HasKey(x => x.PropertyId);
        b.Property(x => x.PropertyId).ValueGeneratedNever();

        b.Property(x => x.SenderName).HasMaxLength(100);
        b.Property(x => x.ReplyTo).HasMaxLength(254);
        b.Property(x => x.CustomDomain).HasMaxLength(253);
        b.Property(x => x.CustomLocalPart).HasMaxLength(64).IsRequired();
        b.Property(x => x.ProviderDomainId).HasMaxLength(100);
        b.Property(x => x.DomainStatus).HasConversion(EnumMaps.EmailDomainStatus).HasMaxLength(20);
        b.Property(x => x.DnsRecordsJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.DomainCheckedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.DomainVerifiedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => x.CustomDomain)
            .IsUnique()
            .HasFilter("[CustomDomain] IS NOT NULL");

        b.HasOne<Property>()
            .WithOne()
            .HasForeignKey<PropertyEmailSettings>(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
