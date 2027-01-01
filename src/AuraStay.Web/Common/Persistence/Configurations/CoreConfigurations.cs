using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuraStay.Web.Common.Persistence.Configurations;

public sealed class PropertyConfiguration : IEntityTypeConfiguration<Property>
{
    public void Configure(EntityTypeBuilder<Property> b)
    {
        b.ToTable("Properties", "core", t =>
        {
            t.HasCheckConstraint("CK_Properties_LongStay",
                "[LongStayPercent] >= 0 AND [LongStayPercent] <= 50 AND [LongStayMinNights] BETWEEN 2 AND 365");

            t.HasCheckConstraint("CK_Properties_BookingCodeLetters",
                "LEN([BookingCodeLetters]) >= 2 AND [BookingCodeLetters] COLLATE Latin1_General_BIN2 NOT LIKE '%[^A-Z0-9]%'");

            t.HasCheckConstraint("CK_Properties_LodgingTax",
                "([LodgingTaxMode] = 'none' AND [LodgingTaxPercent] = 0) OR ([LodgingTaxMode] IN ('included', 'added') AND [LodgingTaxPercent] > 0 AND [LodgingTaxPercent] <= 100)");

            t.HasCheckConstraint("CK_Properties_MealsPerGuestNight", "[MealsPerGuestNight] > 0");

            t.HasCheckConstraint("CK_Properties_BrandColor",
                "[BrandColor] IS NULL OR [BrandColor] COLLATE Latin1_General_BIN2 LIKE '#[0-9A-F][0-9A-F][0-9A-F][0-9A-F][0-9A-F][0-9A-F]'");
        });

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(100).IsRequired();
        b.Property(x => x.ThemeKey).HasMaxLength(50).IsRequired();
        b.Property(x => x.MarketArea).HasMaxLength(80);
        b.Property(x => x.WebsiteUrl).HasMaxLength(300);
        b.Property(x => x.DefaultCurrency).HasMaxLength(3).IsFixedLength().IsRequired();
        b.Property(x => x.DefaultLanguage).HasMaxLength(2).IsFixedLength().IsRequired();
        b.Property(x => x.BookingCodeLetters).HasMaxLength(5).IsRequired();
        b.Property(x => x.TaxRatePercent).HasPrecision(5, 2);
        b.Property(x => x.LodgingTaxMode).HasConversion(EnumMaps.LodgingTaxMode).HasMaxLength(10).IsRequired().HasDefaultValue(Domain.LodgingTaxMode.None);
        b.Property(x => x.LodgingTaxPercent).HasPrecision(5, 2).HasDefaultValue(0m);
        b.Property(x => x.MealsPerGuestNight).HasPrecision(12, 2);
        b.Property(x => x.DepositPercent).HasPrecision(5, 2);

        b.Property(x => x.LongStayMinNights).HasDefaultValue(7).HasSentinel(-1);
        b.Property(x => x.LongStayPercent).HasPrecision(5, 2).HasDefaultValue(8m).HasSentinel(-1m);
        b.Property(x => x.WhatsAppNumber).HasMaxLength(30);
        b.Property(x => x.BrandColor).HasMaxLength(7).IsFixedLength();

        b.HasIndex(x => x.Slug).IsUnique();
    }
}

public sealed class PropertyLogoConfiguration : IEntityTypeConfiguration<PropertyLogo>
{
    public void Configure(EntityTypeBuilder<PropertyLogo> b)
    {
        b.HasKey(x => new { x.PropertyId, x.Variant });
        b.Property(x => x.Variant).HasConversion(EnumMaps.LogoVariant).HasMaxLength(10);

        b.Property(x => x.ContentType).HasMaxLength(20).IsRequired();
        b.Property(x => x.Content).HasColumnType("varbinary(max)");
        b.Property(x => x.PublicId).HasMaxLength(255);
        b.Property(x => x.UploadedAtUtc).HasColumnType("datetime2(3)");

        b.ToTable("PropertyLogos", "core", t =>
        {
            t.HasCheckConstraint("CK_PropertyLogos_Size",
                "[SizeBytes] > 0 AND ([SizeBytes] <= 1048576 OR ([Variant] = 'cover' AND [SizeBytes] <= 4194304))");

            t.HasCheckConstraint("CK_PropertyLogos_ContentType",
                "[ContentType] IN ('image/png', 'image/jpeg', 'image/webp')");

            t.HasCheckConstraint("CK_PropertyLogos_Stored", "[Content] IS NOT NULL OR [PublicId] IS NOT NULL");
        });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UploadedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PropertyBrandSettingsConfiguration : IEntityTypeConfiguration<PropertyBrandSettings>
{
    public void Configure(EntityTypeBuilder<PropertyBrandSettings> b)
    {
        b.HasKey(x => x.PropertyId);

        b.Property(x => x.LoginCover).HasMaxLength(12).IsRequired();
        b.Property(x => x.LoginTitle).HasMaxLength(120).IsRequired();
        b.Property(x => x.LoginSubtitle).HasMaxLength(180).IsRequired();
        b.Property(x => x.PortalWelcome).HasMaxLength(220).IsRequired();
        b.Property(x => x.TicketBusinessName).HasMaxLength(80).IsRequired();
        b.Property(x => x.TicketContact).HasMaxLength(140).IsRequired();
        b.Property(x => x.TicketFooter).HasMaxLength(240).IsRequired();
        b.Property(x => x.QrFrameText).HasMaxLength(40).IsRequired();
        b.Property(x => x.MenuPhrase).HasMaxLength(120).IsRequired();
        b.Property(x => x.WifiName).HasMaxLength(32).IsRequired();
        b.Property(x => x.WifiPassword).HasMaxLength(63).IsRequired();
        b.PrimitiveCollection(x => x.PortalQuickMessages).IsRequired();
        b.OwnsMany(x => x.PortalPhones, phones => phones.ToJson());
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)");

        b.ToTable("PropertyBrandSettings", "core", t =>
        {
            t.HasCheckConstraint("CK_PropertyBrandSettings_LoginCover", "[LoginCover] IN ('resort', 'forest', 'boutique', 'custom')");
            t.HasCheckConstraint("CK_PropertyBrandSettings_TicketWidth", "[TicketWidthMm] IN (58, 80)");
        });

        b.HasOne<Property>().WithOne().HasForeignKey<PropertyBrandSettings>(x => x.PropertyId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UpdatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PropertyModuleConfiguration : IEntityTypeConfiguration<PropertyModule>
{
    public void Configure(EntityTypeBuilder<PropertyModule> b)
    {
        b.ToTable("PropertyModules", "core");

        b.HasKey(x => new { x.PropertyId, x.ModuleKey });
        b.Property(x => x.ModuleKey).HasMaxLength(40);

        b.HasOne(x => x.Property)
            .WithMany(p => p.Modules)
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.ToTable("Categories", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(80).IsRequired();
        b.Property(x => x.Catalog).HasConversion(EnumMaps.CategoryCatalog).HasMaxLength(20).IsRequired();
        b.Property(x => x.Tone).HasConversion(EnumMaps.CategoryTone).HasMaxLength(10).IsRequired();
        b.Property(x => x.DoorStyle).HasConversion(EnumMaps.DoorStyle).HasMaxLength(10);

        b.HasIndex(x => new { x.PropertyId, x.Catalog, x.Name }).IsUnique();

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SubcategoryConfiguration : IEntityTypeConfiguration<Subcategory>
{
    public void Configure(EntityTypeBuilder<Subcategory> b)
    {
        b.ToTable("Subcategories", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(80).IsRequired();

        b.HasIndex(x => new { x.CategoryId, x.Name }).IsUnique();

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Category)
            .WithMany(x => x.Subcategories)
            .HasForeignKey(x => x.CategoryId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class UnitConfiguration : IEntityTypeConfiguration<Unit>
{
    public void Configure(EntityTypeBuilder<Unit> b)
    {
        b.ToTable("Units", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(150).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1500);
        b.Property(x => x.BasePrice).HasPrecision(12, 2);
        b.Property(x => x.MinPrice).HasPrecision(12, 2);
        b.Property(x => x.MaxPrice).HasPrecision(12, 2);
        b.Property(x => x.Status).HasConversion(EnumMaps.UnitStatus).HasMaxLength(20).IsRequired();
        b.Property(x => x.IcalExportToken).HasMaxLength(64);
        b.Property(x => x.RowVersion).IsRowVersion();

        b.HasIndex(x => new { x.PropertyId, x.Slug }).IsUnique();

        b.HasIndex(x => x.IcalExportToken)
            .IsUnique()
            .HasFilter("[IcalExportToken] IS NOT NULL");

        b.ToTable("Units", "core", t =>
        {
            t.HasCheckConstraint("CK_Units_Capacity", "[MaxAdults] >= 1 AND [MaxChildren] >= 0");
            t.HasCheckConstraint("CK_Units_BasePrice", "[BasePrice] >= 0");
            t.HasCheckConstraint("CK_Units_PriceLimits", "([MinPrice] IS NULL OR [MinPrice] > 0) AND ([MaxPrice] IS NULL OR [MaxPrice] > 0) AND ([MinPrice] IS NULL OR [MaxPrice] IS NULL OR [MinPrice] <= [MaxPrice])");
        });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Category)
            .WithMany()
            .HasForeignKey(x => x.UnitCategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Subcategory)
            .WithMany()
            .HasForeignKey(x => x.SubcategoryId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class UnitImageConfiguration : IEntityTypeConfiguration<UnitImage>
{
    public void Configure(EntityTypeBuilder<UnitImage> b)
    {
        b.ToTable("UnitImages", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.ImageUrl).HasMaxLength(500).IsRequired();
        b.Property(x => x.AltText).HasMaxLength(150);

        b.HasIndex(x => new { x.UnitId, x.SortOrder });

        b.HasOne<Unit>()
            .WithMany(u => u.Images)
            .HasForeignKey(x => x.UnitId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class AmenityConfiguration : IEntityTypeConfiguration<Amenity>
{
    public void Configure(EntityTypeBuilder<Amenity> b)
    {
        b.ToTable("Amenities", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(80).IsRequired();
        b.Property(x => x.IconKey).HasMaxLength(50);

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class UnitAmenityConfiguration : IEntityTypeConfiguration<UnitAmenity>
{
    public void Configure(EntityTypeBuilder<UnitAmenity> b)
    {
        b.ToTable("UnitAmenities", "core");

        b.HasKey(x => new { x.UnitId, x.AmenityId });

        b.HasOne(x => x.Unit)
            .WithMany(u => u.Amenities)
            .HasForeignKey(x => x.UnitId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne(x => x.Amenity)
            .WithMany()
            .HasForeignKey(x => x.AmenityId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class LocalEventConfiguration : IEntityTypeConfiguration<LocalEvent>
{
    public void Configure(EntityTypeBuilder<LocalEvent> b)
    {
        b.ToTable("LocalEvents", "core", t => t.HasCheckConstraint("CK_LocalEvents_Span", "[ThroughDate] >= [StartDate]"));

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(80).IsRequired();
        b.Property(x => x.Demand).HasConversion(EnumMaps.DemandLevel).HasMaxLength(10);
        b.Property(x => x.Place).HasMaxLength(120);
        b.Property(x => x.Details).HasMaxLength(200);
        b.Property(x => x.SourceUrl).HasMaxLength(400);
        b.HasIndex(x => new { x.PropertyId, x.StartDate });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CompetitorConfiguration : IEntityTypeConfiguration<Competitor>
{
    public void Configure(EntityTypeBuilder<Competitor> b)
    {
        b.ToTable("Competitors", "core", t => t.HasCheckConstraint("CK_Competitors_Price", "[WeekendPrice] > 0"));

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(80).IsRequired();
        b.Property(x => x.WeekendPrice).HasPrecision(12, 2);
        b.Property(x => x.PriceSeenAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.SourceToken).HasMaxLength(300).IsUnicode(false);
        b.Property(x => x.CheckedAtUtc).HasColumnType("datetime2(3)");
        b.HasIndex(x => x.PropertyId);

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PostPlanMarkConfiguration : IEntityTypeConfiguration<PostPlanMark>
{
    public void Configure(EntityTypeBuilder<PostPlanMark> b)
    {
        b.ToTable("PostPlanMarks", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.SeasonName).HasMaxLength(80).IsRequired();
        b.Property(x => x.Step).HasConversion(EnumMaps.PostStep).HasMaxLength(10);
        b.Property(x => x.DoneAtUtc).HasColumnType("datetime2(3)");
        b.HasIndex(x => new { x.PropertyId, x.SeasonStart, x.SeasonName, x.Step }).IsUnique();

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<LocalEvent>().WithMany().HasForeignKey(x => x.LocalEventId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.DoneByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ZonePostConfiguration : IEntityTypeConfiguration<ZonePost>
{
    public void Configure(EntityTypeBuilder<ZonePost> b)
    {
        b.ToTable("ZonePosts", "core", t => t.HasCheckConstraint("CK_ZonePosts_Author", "[IsOwn] = 0 OR [CompetitorId] IS NULL"));

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Network).HasConversion(EnumMaps.SocialNetwork).HasMaxLength(10);
        b.Property(x => x.Url).HasMaxLength(400).IsUnicode(false).IsRequired();
        b.Property(x => x.Topic).HasMaxLength(40);
        b.Property(x => x.Note).HasMaxLength(200);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.HasIndex(x => new { x.PropertyId, x.Url }).IsUnique();
        b.HasIndex(x => new { x.PropertyId, x.PostedOn });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Competitor>().WithMany().HasForeignKey(x => x.CompetitorId).OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class FollowedSourceConfiguration : IEntityTypeConfiguration<FollowedSource>
{
    public void Configure(EntityTypeBuilder<FollowedSource> b)
    {
        b.ToTable("FollowedSources", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Network).HasConversion(EnumMaps.SocialNetwork).HasMaxLength(10);
        b.Property(x => x.Handle).HasMaxLength(80).IsRequired();
        b.HasIndex(x => new { x.PropertyId, x.Network, x.IsHashtag, x.Handle }).IsUnique();

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PriceDecisionConfiguration : IEntityTypeConfiguration<PriceDecision>
{
    public void Configure(EntityTypeBuilder<PriceDecision> b)
    {
        b.ToTable("PriceDecisions", "core", t =>
        {
            t.HasCheckConstraint("CK_PriceDecisions_Span", "[EndDate] > [StartDate]");
            t.HasCheckConstraint("CK_PriceDecisions_Price", "[PricePerNight] > 0 AND [PreviousAmount] >= 0");
        });

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Kind).HasConversion(EnumMaps.PriceIdeaKind).HasMaxLength(10);
        b.Property(x => x.PreviousAmount).HasPrecision(12, 2);
        b.Property(x => x.PricePerNight).HasPrecision(12, 2);
        b.Property(x => x.DecidedAtUtc).HasColumnType("datetime2(3)");
        b.HasIndex(x => new { x.PropertyId, x.EndDate });

        b.HasOne<Property>().WithMany().HasForeignKey(x => x.PropertyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Unit>().WithMany().HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.DecidedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RateRuleConfiguration : IEntityTypeConfiguration<RateRule>
{
    public void Configure(EntityTypeBuilder<RateRule> b)
    {
        b.ToTable("RateRules", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.PriceOverride).HasPrecision(12, 2);

        b.Property(x => x.DaysOfWeekMask).HasConversion<byte>();

        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => new { x.UnitId, x.StartDate, x.ThroughDate })
            .IncludeProperties(x => new { x.Priority, x.CreatedAtUtc, x.IsActive });

        b.ToTable("RateRules", "core", t =>
        {
            t.HasCheckConstraint("CK_RateRules_Span", "[ThroughDate] >= [StartDate]");

            t.HasCheckConstraint("CK_RateRules_Days", "[DaysOfWeekMask] BETWEEN 1 AND 127");

            t.HasCheckConstraint("CK_RateRules_MinNights", "[MinNights] >= 1");
            t.HasCheckConstraint("CK_RateRules_Price", "[PriceOverride] >= 0");
        });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Unit)
            .WithMany()
            .HasForeignKey(x => x.UnitId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AddonConfiguration : IEntityTypeConfiguration<Addon>
{
    public void Configure(EntityTypeBuilder<Addon> b)
    {
        b.ToTable("Addons", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.Description).HasMaxLength(500);
        b.Property(x => x.Price).HasPrecision(12, 2);
        b.Property(x => x.PricingType).HasConversion(EnumMaps.AddonPricingType).HasMaxLength(20).IsRequired();

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PromoCodeConfiguration : IEntityTypeConfiguration<PromoCode>
{
    public void Configure(EntityTypeBuilder<PromoCode> b)
    {
        b.ToTable("PromoCodes", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Code).HasMaxLength(50).IsRequired();
        b.Property(x => x.DiscountType).HasConversion(EnumMaps.DiscountType).HasMaxLength(20).IsRequired();
        b.Property(x => x.DiscountValue).HasPrecision(12, 2);
        b.Property(x => x.RowVersion).IsRowVersion();

        b.HasIndex(x => new { x.PropertyId, x.Code }).IsUnique();

        b.ToTable("PromoCodes", "core", t =>
        {
            t.HasCheckConstraint("CK_PromoCodes_Span", "[ValidTo] >= [ValidFrom]");
            t.HasCheckConstraint("CK_PromoCodes_Uses", "[CurrentUses] >= 0 AND ([MaxUses] IS NULL OR [CurrentUses] <= [MaxUses])");
        });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class GuestConfiguration : IEntityTypeConfiguration<Guest>
{
    public void Configure(EntityTypeBuilder<Guest> b)
    {
        b.ToTable("Guests", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
        b.Property(x => x.LastName).HasMaxLength(100).IsRequired();
        b.Property(x => x.Email).HasMaxLength(150).IsRequired();
        b.Property(x => x.PhoneNational).HasMaxLength(20);
        b.Property(x => x.PhoneCountryCode).HasMaxLength(2).IsFixedLength();
        b.Property(x => x.NationalityCode).HasMaxLength(2).IsFixedLength();
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => new { x.PropertyId, x.Email });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> b)
    {
        b.ToTable("Bookings", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.BookingCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Source).HasConversion(EnumMaps.BookingSource).HasMaxLength(30).IsRequired();
        b.Property(x => x.Status).HasConversion(EnumMaps.BookingStatus).HasMaxLength(20).IsRequired();
        b.Property(x => x.ExternalUid).HasMaxLength(255);
        b.Property(x => x.Currency).HasMaxLength(3).IsFixedLength().IsRequired();
        b.Property(x => x.SpecialRequests).HasMaxLength(1000);
        b.Property(x => x.LanguageCode).HasMaxLength(2).IsFixedLength();

        foreach (var money in new[] { "SubtotalAmount", "AddonsAmount", "DiscountAmount", "TaxAmount", "ServicesAmount", "TotalAmount", "PaidAmount" })
            b.Property(money).HasPrecision(12, 2);

        b.Property(x => x.LodgingTaxAmount).HasPrecision(12, 2).HasDefaultValue(0m);
        b.Property(x => x.TaxRatePercent).HasPrecision(5, 2);
        b.Property(x => x.LodgingTaxPercent).HasPrecision(5, 2);
        b.Property(x => x.MealsAmount).HasPrecision(12, 2).HasDefaultValue(0m);

        b.Property(x => x.IcalLastSeenAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.RowVersion).IsRowVersion();

        b.HasIndex(x => new { x.UnitId, x.CheckIn, x.CheckOut })
            .HasFilter("[Status] IN ('pending', 'confirmed', 'checked_in')");

        b.HasIndex(x => new { x.PropertyId, x.BookingCode }).IsUnique();

        b.HasIndex(x => new { x.UnitId, x.ExternalUid })
            .IsUnique()
            .HasFilter("[ExternalUid] IS NOT NULL");

        b.ToTable("Bookings", "core", t =>
        {
            t.HasCheckConstraint("CK_Bookings_Stay", "[CheckOut] > [CheckIn]");
            t.HasCheckConstraint("CK_Bookings_Occupancy", "[Adults] >= 1 AND [Children] >= 0");
            t.HasCheckConstraint("CK_Bookings_Amounts",
                "[SubtotalAmount] >= 0 AND [AddonsAmount] >= 0 AND [DiscountAmount] >= 0 AND [TaxAmount] >= 0 AND [ServicesAmount] >= 0 AND [TotalAmount] >= 0 AND [PaidAmount] >= 0");
            t.HasCheckConstraint("CK_Bookings_LodgingTax", "[LodgingTaxAmount] >= 0");
            t.HasCheckConstraint("CK_Bookings_Meals", "[MealsAmount] >= 0");
            t.HasCheckConstraint("CK_Bookings_TaxRates", "[TaxRatePercent] BETWEEN 0 AND 100 AND [LodgingTaxPercent] BETWEEN 0 AND 100");
        });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Unit)
            .WithMany()
            .HasForeignKey(x => x.UnitId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Guest)
            .WithMany()
            .HasForeignKey(x => x.GuestId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<PromoCode>()
            .WithMany()
            .HasForeignKey(x => x.PromoCodeId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class BookingGuestConfiguration : IEntityTypeConfiguration<BookingGuest>
{
    public void Configure(EntityTypeBuilder<BookingGuest> b)
    {
        b.ToTable("BookingGuests", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(150).IsRequired();

        b.HasIndex(x => new { x.BookingId, x.SortOrder });

        b.HasOne<Booking>()
            .WithMany(x => x.Companions)
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class BookingNightlyRateConfiguration : IEntityTypeConfiguration<BookingNightlyRate>
{
    public void Configure(EntityTypeBuilder<BookingNightlyRate> b)
    {
        b.ToTable("BookingNightlyRates", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.RateAmount).HasPrecision(12, 2);
        b.Property(x => x.AppliedRuleName).HasMaxLength(120).IsRequired();

        b.HasIndex(x => new { x.BookingId, x.StayDate }).IsUnique();

        b.HasOne<Booking>()
            .WithMany(x => x.NightlyRates)
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class BookingAddonConfiguration : IEntityTypeConfiguration<BookingAddon>
{
    public void Configure(EntityTypeBuilder<BookingAddon> b)
    {
        b.ToTable("BookingAddons", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.AddonNameSnapshot).HasMaxLength(150).IsRequired();
        b.Property(x => x.UnitPriceSnapshot).HasPrecision(12, 2);
        b.Property(x => x.LineTotal).HasPrecision(12, 2);

        b.ToTable("BookingAddons", "core", t => t.HasCheckConstraint("CK_BookingAddons_Quantity", "[Quantity] >= 1"));

        b.HasOne<Booking>()
            .WithMany(x => x.Addons)
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne<Addon>()
            .WithMany()
            .HasForeignKey(x => x.AddonId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class BookingStatusHistoryConfiguration : IEntityTypeConfiguration<BookingStatusHistory>
{
    public void Configure(EntityTypeBuilder<BookingStatusHistory> b)
    {
        b.ToTable("BookingStatusHistory", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.FromStatus).HasConversion(EnumMaps.BookingStatus).HasMaxLength(20);
        b.Property(x => x.ToStatus).HasConversion(EnumMaps.BookingStatus).HasMaxLength(20).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(300);
        b.Property(x => x.ChangedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => new { x.BookingId, x.ChangedAtUtc });

        b.HasOne<Booking>()
            .WithMany(x => x.StatusHistory)
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.ChangedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class BookingLockConfiguration : IEntityTypeConfiguration<BookingLock>
{
    public void Configure(EntityTypeBuilder<BookingLock> b)
    {
        b.ToTable("BookingLocks", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.SessionId).HasMaxLength(120).IsRequired();
        b.Property(x => x.ExpiresAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => x.ExpiresAtUtc);
        b.HasIndex(x => new { x.UnitId, x.CheckIn, x.CheckOut });

        b.ToTable("BookingLocks", "core", t => t.HasCheckConstraint("CK_BookingLocks_Stay", "[CheckOut] > [CheckIn]"));

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<Unit>()
            .WithMany()
            .HasForeignKey(x => x.UnitId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<Booking>()
            .WithMany()
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ManualBlockConfiguration : IEntityTypeConfiguration<ManualBlock>
{
    public void Configure(EntityTypeBuilder<ManualBlock> b)
    {
        b.ToTable("ManualBlocks", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Reason).HasConversion(EnumMaps.BlockKind).HasMaxLength(30).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.ReleasedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => new { x.UnitId, x.StartDate, x.EndDate });

        b.ToTable("ManualBlocks", "core", t =>
        {
            t.HasCheckConstraint("CK_ManualBlocks_Span", "[EndDate] > [StartDate]");

            t.HasCheckConstraint("CK_ManualBlocks_IcalFeed", "[IcalFeedId] IS NULL OR [Reason] = 'external_ical'");
        });

        b.Property(x => x.ExternalUid).HasMaxLength(255);
        b.HasIndex(x => x.IcalFeedId);

        b.HasOne<IcalFeed>()
            .WithMany()
            .HasForeignKey(x => x.IcalFeedId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Unit)
            .WithMany()
            .HasForeignKey(x => x.UnitId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.ToTable("Payments", "core", t =>
        {
            t.HasCheckConstraint("CK_Payments_Owner", "(CASE WHEN [BookingId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [TableCheckId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [InquiryId] IS NULL THEN 0 ELSE 1 END) = 1");
            t.HasCheckConstraint("CK_Payments_Amount", "[Amount] > 0");
        });

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Provider).HasConversion(EnumMaps.PaymentProvider).HasMaxLength(30).IsRequired();
        b.Property(x => x.PaymentType).HasConversion(EnumMaps.PaymentType).HasMaxLength(20).IsRequired();
        b.Property(x => x.Status).HasConversion(EnumMaps.PaymentStatus).HasMaxLength(20).IsRequired();
        b.Property(x => x.ProviderEventId).HasMaxLength(150);
        b.Property(x => x.ProviderPaymentRef).HasMaxLength(150);
        b.Property(x => x.RefundReason).HasMaxLength(300);
        b.Property(x => x.Amount).HasPrecision(12, 2);
        b.Property(x => x.Currency).HasMaxLength(3).IsFixedLength().IsRequired();
        b.Property(x => x.PaidAtUtc).HasColumnType("datetime2(3)");

        b.HasIndex(x => new { x.Provider, x.ProviderEventId })
            .IsUnique()
            .HasFilter("[ProviderEventId] IS NOT NULL");

        b.HasIndex(x => new { x.PropertyId, x.PaidAtUtc });

        b.HasIndex(x => x.RefundsPaymentId).HasFilter("[RefundsPaymentId] IS NOT NULL");

        b.HasOne<Payment>()
            .WithMany()
            .HasForeignKey(x => x.RefundsPaymentId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<Booking>()
            .WithMany(x => x.Payments)
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.RecordedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.ApprovedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => x.ApprovedByUserId).HasFilter("[ApprovedByUserId] IS NOT NULL");

        b.HasIndex(x => x.CashShiftId).HasFilter("[CashShiftId] IS NOT NULL");
        b.HasIndex(x => x.TableCheckId).HasFilter("[TableCheckId] IS NOT NULL");

        b.HasOne<TableCheck>()
            .WithMany()
            .HasForeignKey(x => x.TableCheckId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => x.InquiryId).HasFilter("[InquiryId] IS NOT NULL");

        b.HasOne<PrivateEventInquiry>()
            .WithMany()
            .HasForeignKey(x => x.InquiryId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<CashShift>()
            .WithMany()
            .HasForeignKey(x => x.CashShiftId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class IcalFeedConfiguration : IEntityTypeConfiguration<IcalFeed>
{
    public void Configure(EntityTypeBuilder<IcalFeed> b)
    {
        b.ToTable("IcalFeeds", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Platform).HasConversion(EnumMaps.IcalPlatform).HasMaxLength(30).IsRequired();
        b.Property(x => x.LastSyncStatus).HasConversion(EnumMaps.SyncStatus).HasMaxLength(20);
        b.Property(x => x.ImportUrl).HasMaxLength(1000);
        b.Property(x => x.ExportToken).HasMaxLength(64).IsRequired();
        b.Property(x => x.LastSyncError).HasMaxLength(500);
        b.Property(x => x.LastEventCount).HasDefaultValue(0);
        b.Property(x => x.LastSyncedAtUtc).HasColumnType("datetime2(3)");

        b.HasIndex(x => x.ExportToken).IsUnique();
        b.HasIndex(x => new { x.UnitId, x.Platform }).IsUnique();

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<Unit>()
            .WithMany()
            .HasForeignKey(x => x.UnitId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
