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
            // Más de la mitad ya no es un descuento por estancia larga, es un error de dedo.
            t.HasCheckConstraint("CK_Properties_LongStay",
                "[LongStayPercent] >= 0 AND [LongStayPercent] <= 50 AND [LongStayMinNights] BETWEEN 2 AND 365");

            // Siempre #RRGGBB en mayúsculas: lo normaliza BrandRules antes de
            // guardar, y la base no acepta otra forma.
            t.HasCheckConstraint("CK_Properties_BrandColor",
                "[BrandColor] IS NULL OR [BrandColor] COLLATE Latin1_General_BIN2 LIKE '#[0-9A-F][0-9A-F][0-9A-F][0-9A-F][0-9A-F][0-9A-F]'");
        });

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(100).IsRequired();
        b.Property(x => x.ThemeKey).HasMaxLength(50).IsRequired();
        b.Property(x => x.DefaultCurrency).HasMaxLength(3).IsFixedLength().IsRequired();
        b.Property(x => x.DefaultLanguage).HasMaxLength(2).IsFixedLength().IsRequired();
        b.Property(x => x.TaxRatePercent).HasPrecision(5, 2);
        b.Property(x => x.DepositPercent).HasPrecision(5, 2);

        // Por defecto, lo que el código cobraba antes de ser configurable: las
        // propiedades existentes no cambian de precio con la migración.
        // El centinela −1 hace que EF mande siempre el valor al insertar: sin él,
        // un 0 (descuento apagado) se tomaría por «sin valor» y la base pondría 8.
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
        // Un logo por forma: subir otro lo sustituye.
        b.HasKey(x => new { x.PropertyId, x.Variant });
        b.Property(x => x.Variant).HasConversion(EnumMaps.LogoVariant).HasMaxLength(10);

        b.Property(x => x.ContentType).HasMaxLength(20).IsRequired();
        b.Property(x => x.Content).HasColumnType("varbinary(max)").IsRequired();
        b.Property(x => x.UploadedAtUtc).HasColumnType("datetime2(3)");

        b.ToTable("PropertyLogos", "core", t =>
        {
            // 1 MB: un logo pesa decenas de KB, y se sirve en cada página. La
            // portada es una foto a pantalla completa: 4 MB.
            t.HasCheckConstraint("CK_PropertyLogos_Size",
                "[SizeBytes] > 0 AND ([SizeBytes] <= 1048576 OR ([Variant] = 'cover' AND [SizeBytes] <= 4194304))");

            // El monocromático va a una impresora térmica: solo PNG, que
            // conserva el fondo transparente.
            t.HasCheckConstraint("CK_PropertyLogos_ContentType",
                "[ContentType] IN ('image/png', 'image/jpeg', 'image/webp') AND ([Variant] <> 'monochrome' OR [ContentType] = 'image/png')");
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

        b.Property(x => x.Typography).HasMaxLength(12).IsRequired();
        b.Property(x => x.LoginCover).HasMaxLength(12).IsRequired();
        b.Property(x => x.LoginTitle).HasMaxLength(120).IsRequired();
        b.Property(x => x.LoginSubtitle).HasMaxLength(180).IsRequired();
        b.Property(x => x.PortalWelcome).HasMaxLength(220).IsRequired();
        b.Property(x => x.TicketBusinessName).HasMaxLength(80).IsRequired();
        b.Property(x => x.TicketContact).HasMaxLength(140).IsRequired();
        b.Property(x => x.TicketFooter).HasMaxLength(240).IsRequired();
        b.Property(x => x.QrFrameText).HasMaxLength(40).IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)");

        // Las mismas listas que BrandRules: si alguien escribe a mano en la
        // base, tampoco pasa un valor que la pantalla no sabría pintar.
        b.ToTable("PropertyBrandSettings", "core", t =>
        {
            t.HasCheckConstraint("CK_PropertyBrandSettings_Radius", "[Radius] IN (2, 8, 14)");
            t.HasCheckConstraint("CK_PropertyBrandSettings_Typography", "[Typography] IN ('modern', 'editorial', 'geometric')");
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

public sealed class UnitCategoryConfiguration : IEntityTypeConfiguration<UnitCategory>
{
    public void Configure(EntityTypeBuilder<UnitCategory> b)
    {
        b.ToTable("UnitCategories", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(80).IsRequired();

        b.HasIndex(x => new { x.PropertyId, x.SortOrder });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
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
        b.Property(x => x.Status).HasConversion(EnumMaps.UnitStatus).HasMaxLength(20).IsRequired();
        b.Property(x => x.IcalExportToken).HasMaxLength(64);
        b.Property(x => x.RowVersion).IsRowVersion();

        b.HasIndex(x => new { x.PropertyId, x.Slug }).IsUnique();

        // Índice filtrado: el token es único entre los que existen, pero casi
        // todas las unidades lo tienen a null hasta que alguien pide su
        // enlace, y un único normal trataría esos nulos como colisión.
        b.HasIndex(x => x.IcalExportToken)
            .IsUnique()
            .HasFilter("[IcalExportToken] IS NOT NULL");

        b.ToTable("Units", "core", t =>
        {
            t.HasCheckConstraint("CK_Units_Capacity", "[MaxAdults] >= 1 AND [MaxChildren] >= 0");
            t.HasCheckConstraint("CK_Units_BasePrice", "[BasePrice] >= 0");
        });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict: no se borra una categoría que tiene unidades.
        b.HasOne(x => x.Category)
            .WithMany()
            .HasForeignKey(x => x.UnitCategoryId)
            .OnDelete(DeleteBehavior.Restrict);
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

public sealed class RateRuleConfiguration : IEntityTypeConfiguration<RateRule>
{
    public void Configure(EntityTypeBuilder<RateRule> b)
    {
        b.ToTable("RateRules", "core");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.PriceOverride).HasPrecision(12, 2);

        // tinyint. La máscara pone el lunes en el bit 0; ver RuleDaysMask.
        b.Property(x => x.DaysOfWeekMask).HasConversion<byte>();

        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        // Por aquí entra la resolución de precio: rango por unidad, y el
        // desempate (Priority, CreatedAtUtc) de vuelta en el índice para no
        // tocar la tabla.
        b.HasIndex(x => new { x.UnitId, x.StartDate, x.ThroughDate })
            .IncludeProperties(x => new { x.Priority, x.CreatedAtUtc, x.IsActive });

        b.ToTable("RateRules", "core", t =>
        {
            // >= y no >: la vigencia es inclusiva, así que una regla de un solo
            // día tiene los dos extremos iguales.
            t.HasCheckConstraint("CK_RateRules_Span", "[ThroughDate] >= [StartDate]");

            // Una máscara en cero es una regla que no cobra ninguna noche.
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

        foreach (var money in new[] { "SubtotalAmount", "AddonsAmount", "DiscountAmount", "TaxAmount", "ServicesAmount", "TotalAmount", "PaidAmount" })
            b.Property(money).HasPrecision(12, 2);

        b.Property(x => x.IcalLastSeenAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.RowVersion).IsRowVersion();

        // El índice que hace instantánea la disponibilidad: solo las reservas
        // que de verdad ocupan inventario.
        b.HasIndex(x => new { x.UnitId, x.CheckIn, x.CheckOut })
            .HasFilter("[Status] IN ('pending', 'confirmed', 'checked_in')");

        // Único por propiedad, no global: dos resorts pueden generar la misma
        // serie de folios.
        b.HasIndex(x => new { x.PropertyId, x.BookingCode }).IsUnique();

        // Idempotencia de la importación iCal.
        b.HasIndex(x => new { x.UnitId, x.ExternalUid })
            .IsUnique()
            .HasFilter("[ExternalUid] IS NOT NULL");

        b.ToTable("Bookings", "core", t =>
        {
            t.HasCheckConstraint("CK_Bookings_Stay", "[CheckOut] > [CheckIn]");
            t.HasCheckConstraint("CK_Bookings_Occupancy", "[Adults] >= 1 AND [Children] >= 0");
        });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        // Una unidad con historial usa soft delete, así que nunca cascada.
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

        // Sin CHECK que ate el número de filas a la ocupación: la lista puede
        // estar incompleta a propósito, y es el caso normal.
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

        // Restrict: un extra ya vendido no se borra del catálogo.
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

        // Restrict, igual que los pagos: la bitácora no se borra en cascada.
        // Una reserva con historial no se elimina, se cancela.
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

        // El barrido de expirados corre seguido y es lo único que mira.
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

        // Cascade: el lock es efímero y solo vive mientras el checkout está en
        // curso. SetNull dejaría locks huérfanos reteniendo inventario hasta
        // que expiren.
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

        // La otra mitad de la disponibilidad: sin este índice, el de Bookings
        // sirve de poco, porque toda consulta lee las dos tablas.
        b.HasIndex(x => new { x.UnitId, x.StartDate, x.EndDate });

        b.ToTable("ManualBlocks", "core", t =>
        {
            t.HasCheckConstraint("CK_ManualBlocks_Span", "[EndDate] > [StartDate]");

            // Lo que trae un feed es siempre «Calendario de OTA»: si no, se
            // podría editar o liberar a mano y la siguiente vuelta lo
            // volvería a poner sin avisar.
            t.HasCheckConstraint("CK_ManualBlocks_IcalFeed", "[IcalFeedId] IS NULL OR [Reason] = 'external_ical'");
        });

        b.Property(x => x.ExternalUid).HasMaxLength(255);
        b.HasIndex(x => x.IcalFeedId);

        // Sin cascada: SQL Server rechaza dos caminos de borrado hasta la
        // misma tabla (Unidad → Bloqueos y Unidad → Feeds → Bloqueos). El
        // servicio borra los bloqueos del feed antes de borrar el feed.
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
        b.ToTable("Payments", "core");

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

        // Idempotencia estricta del webhook: el mismo evento no se aplica dos
        // veces aunque el proveedor lo reintente.
        b.HasIndex(x => new { x.Provider, x.ProviderEventId })
            .IsUnique()
            .HasFilter("[ProviderEventId] IS NOT NULL");

        b.HasIndex(x => new { x.PropertyId, x.PaidAtUtc });

        // Lo consulta el corte de caja para saber cuanto se ha devuelto ya de
        // un cobro antes de dejar reembolsarlo otra vez.
        b.HasIndex(x => x.RefundsPaymentId).HasFilter("[RefundsPaymentId] IS NOT NULL");

        // Autorreferencia: un reembolso apunta al cobro que revierte. Restrict
        // por lo mismo que las demás: una fila de pago no se borra nunca.
        b.HasOne<Payment>()
            .WithMany()
            .HasForeignKey(x => x.RefundsPaymentId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        // Los registros de pago jamás se eliminan en cascada.
        b.HasOne<Booking>()
            .WithMany(x => x.Payments)
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.RecordedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // El corte suma por turno: es la consulta que más se repite del monitor.
        b.HasIndex(x => x.CashShiftId).HasFilter("[CashShiftId] IS NOT NULL");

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
