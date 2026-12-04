using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuraStay.Web.Common.Persistence.Configurations;

// ─────────────────────────── cms ───────────────────────────

public sealed class CmsSectionConfiguration : IEntityTypeConfiguration<CmsSection>
{
    public void Configure(EntityTypeBuilder<CmsSection> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.PageSlug).HasMaxLength(80).IsRequired();
        b.Property(x => x.SectionKey).HasMaxLength(80).IsRequired();
        b.Property(x => x.LanguageCode).HasMaxLength(2).IsFixedLength().IsRequired();
        b.Property(x => x.ContentJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => new { x.PropertyId, x.PageSlug, x.SectionKey, x.LanguageCode }).IsUnique();

        b.ToTable("CmsSections", "cms", t =>
            t.HasCheckConstraint("CK_CmsSections_Json", "ISJSON([ContentJson]) = 1"));

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MediaAssetConfiguration : IEntityTypeConfiguration<MediaAsset>
{
    public void Configure(EntityTypeBuilder<MediaAsset> b)
    {
        b.ToTable("MediaAssets", "cms");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.FileName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Url).HasMaxLength(500).IsRequired();
        b.Property(x => x.MimeType).HasMaxLength(60).IsRequired();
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

// ────────────────────────── events ──────────────────────────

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

public sealed class PrivateEventInquiryConfiguration : IEntityTypeConfiguration<PrivateEventInquiry>
{
    public void Configure(EntityTypeBuilder<PrivateEventInquiry> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.EventType).HasConversion(EnumMaps.PrivateEventType).HasMaxLength(30).IsRequired();
        b.Property(x => x.Status).HasConversion(EnumMaps.InquiryStatus).HasMaxLength(20).IsRequired();
        b.Property(x => x.Title).HasMaxLength(180).IsRequired();
        b.Property(x => x.ClientName).HasMaxLength(150).IsRequired();
        b.Property(x => x.ClientEmail).HasMaxLength(150).IsRequired();
        b.Property(x => x.ClientPhone).HasMaxLength(40);
        b.Property(x => x.Notes).HasMaxLength(1500);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        // Dos índices sobre las mismas columnas, así que llevan nombre
        // explícito: sin él, EF Core los fusiona en uno y el plano se pierde.
        b.HasIndex(x => new { x.PropertyId, x.DesiredDate }, "IX_PrivateEventInquiries_Agenda");

        // Una boda confirmada por día. La columna BlocksWeddingDate era un
        // dato, no una restricción: dos coordinadores confirmando la misma
        // fecha a la vez pasaban los dos.
        b.HasIndex(x => new { x.PropertyId, x.DesiredDate }, "UX_PrivateEventInquiries_OneWeddingPerDay")
            .IsUnique()
            .HasFilter("[BlocksWeddingDate] = 1 AND [Status] = 'confirmed'");

        b.ToTable("PrivateEventInquiries", "events", t =>
            t.HasCheckConstraint("CK_PrivateEventInquiries_Guests", "[EstimatedGuests] >= 1"));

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

public sealed class InquiryGuestConfiguration : IEntityTypeConfiguration<InquiryGuest>
{
    public void Configure(EntityTypeBuilder<InquiryGuest> b)
    {
        b.ToTable("InquiryGuests", "events");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.Kind).HasConversion(EnumMaps.EventGuestKind).HasMaxLength(20).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(200);

        // El orden de captura es el que se enseña, así que el índice es el que
        // sirve la ficha entera de una solicitud.
        b.HasIndex(x => new { x.InquiryId, x.SortOrder });

        // Cascade, como los acompañantes de una reserva: sin su solicitud, un
        // invitado no significa nada. Y al revés que la bitácora o los pagos,
        // aquí no hay nada que auditar: es una lista de trabajo.
        b.HasOne(x => x.Inquiry)
            .WithMany(x => x.Guests)
            .HasForeignKey(x => x.InquiryId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

// ──────────────────────── restaurant ────────────────────────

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

        // Un nombre por propiedad entre los vivos: uno borrado no ocupa el
        // nombre, para poder volver a dar de alta «Olivo».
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

        b.Property(x => x.MealPeriod).HasConversion(EnumMaps.MealPeriod).HasMaxLength(20).IsRequired();

        b.HasIndex(x => new { x.RestaurantId, x.DayOfWeek, x.MealPeriod }).IsUnique();

        b.ToTable("RestaurantSchedules", "restaurant", t =>
        {
            // Convenio de .NET en esta tabla: 0 = domingo. Es un día suelto,
            // no la máscara de RateRules (que pone el lunes en el bit 0).
            t.HasCheckConstraint("CK_RestaurantSchedules_Day", "[DayOfWeek] BETWEEN 0 AND 6");
            t.HasCheckConstraint("CK_RestaurantSchedules_Hours", "[CloseTime] > [OpenTime]");
        });

        b.HasOne<Restaurant>()
            .WithMany(r => r.Schedules)
            .HasForeignKey(x => x.RestaurantId)
            .OnDelete(DeleteBehavior.Cascade);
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
        b.Property(x => x.Category).HasConversion(EnumMaps.DishCategory).HasMaxLength(20).IsRequired();
        b.Property(x => x.Price).HasPrecision(10, 2);
        b.Property(x => x.PhotoUrl).HasMaxLength(500);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        // Un nombre por carta: dos «Pulpo a las brasas» en el mismo
        // restaurante no se distinguen en la comanda.
        b.HasIndex(x => new { x.RestaurantId, x.Name }).IsUnique();
        b.HasIndex(x => x.PropertyId);

        b.ToTable("Dishes", "restaurant", t =>
            t.HasCheckConstraint("CK_Dishes_Price", "[Price] >= 0"));

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        // Cascade: un platillo no vive sin su restaurante. Los pedidos que lo
        // nombran copian nombre y precio, así que no pierden nada.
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

        b.ToTable("RestaurantReservations", "restaurant", t =>
            t.HasCheckConstraint("CK_RestaurantReservations_Party", "[PartySize] >= 1"));

        b.HasOne<Restaurant>()
            .WithMany()
            .HasForeignKey(x => x.RestaurantId)
            .OnDelete(DeleteBehavior.Restrict);

        // SetNull: si se desvincula la habitación, la reserva de mesa sigue en pie.
        b.HasOne<Booking>()
            .WithMany()
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

// ────────────────────────── notify ──────────────────────────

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

        // La campana de Vyzor solo pregunta por las no leídas.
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

        // Al buscar a quién mandar un evento se pregunta por el evento, no
        // por el endpoint.
        b.HasIndex(x => x.EventType);

        // Cascade: una suscripción no significa nada sin su endpoint.
        b.HasOne(x => x.Endpoint)
            .WithMany(x => x.Subscriptions)
            .HasForeignKey(x => x.WebhookEndpointId)
            .OnDelete(DeleteBehavior.Cascade);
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

        // El historial se lee de lo más reciente hacia atrás, y los KPI cuentan
        // las últimas 24 horas.
        b.HasIndex(x => new { x.PropertyId, x.CreatedAtUtc });

        b.ToTable("WebhookDeliveries", "notify", t =>
            t.HasCheckConstraint("CK_WebhookDeliveries_Attempts", "[Attempts] >= 1"));

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        // SetNull: borrar el endpoint no borra lo que se le envió.
        b.HasOne<WebhookEndpoint>()
            .WithMany()
            .HasForeignKey(x => x.WebhookEndpointId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
