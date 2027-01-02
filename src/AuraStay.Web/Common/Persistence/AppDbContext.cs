using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Common.Persistence;

/// <summary>
/// Quién está mirando. Lo consumen los filtros globales del
/// <see cref="AppDbContext"/>.
/// </summary>
public interface ITenantContext
{
    /// <summary>Propiedad activa. <c>null</c> cuando es un SuperAdmin.</summary>
    Guid? PropertyId { get; }

    /// <summary>Ve todas las propiedades: los filtros no aplican.</summary>
    bool IsSuperAdmin { get; }
}

/// <summary>
/// Contexto de datos de AuraStay. Multi-esquema: <c>auth</c>, <c>core</c>,
/// <c>cms</c>, <c>events</c>, <c>restaurant</c>, <c>notify</c> y <c>ops</c>.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenant)
    : IdentityUserContext<User, Guid>(options)
{
    private readonly ITenantContext _tenant = tenant;

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AccessRole> AccessRoles => Set<AccessRole>();
    public DbSet<AccessRoleGrant> AccessRoleGrants => Set<AccessRoleGrant>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<UserAccessException> UserAccessExceptions => Set<UserAccessException>();

    public DbSet<Property> Properties => Set<Property>();
    public DbSet<PropertyModule> PropertyModules => Set<PropertyModule>();
    public DbSet<PropertyLogo> PropertyLogos => Set<PropertyLogo>();
    public DbSet<PropertyBrandSettings> PropertyBrandSettings => Set<PropertyBrandSettings>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Subcategory> Subcategories => Set<Subcategory>();
    public DbSet<Unit> Units => Set<Unit>();
    public DbSet<UnitImage> UnitImages => Set<UnitImage>();
    public DbSet<Amenity> Amenities => Set<Amenity>();
    public DbSet<UnitAmenity> UnitAmenities => Set<UnitAmenity>();
    public DbSet<RateRule> RateRules => Set<RateRule>();
    public DbSet<LocalEvent> LocalEvents => Set<LocalEvent>();
    public DbSet<Competitor> Competitors => Set<Competitor>();
    public DbSet<ZonePost> ZonePosts => Set<ZonePost>();
    public DbSet<FollowedSource> FollowedSources => Set<FollowedSource>();
    public DbSet<PostPlanMark> PostPlanMarks => Set<PostPlanMark>();
    public DbSet<PriceDecision> PriceDecisions => Set<PriceDecision>();
    public DbSet<Addon> Addons => Set<Addon>();
    public DbSet<PromoCode> PromoCodes => Set<PromoCode>();
    public DbSet<Guest> Guests => Set<Guest>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<BookingGuest> BookingGuests => Set<BookingGuest>();
    public DbSet<BookingNightlyRate> BookingNightlyRates => Set<BookingNightlyRate>();
    public DbSet<BookingAddon> BookingAddons => Set<BookingAddon>();
    public DbSet<BookingStatusHistory> BookingStatusHistory => Set<BookingStatusHistory>();
    public DbSet<BookingLock> BookingLocks => Set<BookingLock>();
    public DbSet<ManualBlock> ManualBlocks => Set<ManualBlock>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<IcalFeed> IcalFeeds => Set<IcalFeed>();
    public DbSet<PropertyBilling> PropertyBilling => Set<PropertyBilling>();
    public DbSet<PropertySeal> PropertySeals => Set<PropertySeal>();
    public DbSet<PropertyPlatform> PropertyPlatforms => Set<PropertyPlatform>();
    public DbSet<InvoiceAddenda> InvoiceAddendas => Set<InvoiceAddenda>();
    public DbSet<InvoiceCustomerData> InvoiceCustomerData => Set<InvoiceCustomerData>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLineRow> InvoiceLines => Set<InvoiceLineRow>();
    public DbSet<InvoiceStamp> InvoiceStamps => Set<InvoiceStamp>();
    public DbSet<InvoiceCancellation> InvoiceCancellations => Set<InvoiceCancellation>();

    public DbSet<CmsPage> CmsPages => Set<CmsPage>();
    public DbSet<CmsBlock> CmsBlocks => Set<CmsBlock>();
    public DbSet<CmsBlockContent> CmsBlockContents => Set<CmsBlockContent>();
    public DbSet<CmsBlockReference> CmsBlockReferences => Set<CmsBlockReference>();
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();

    public DbSet<ResortActivity> ResortActivities => Set<ResortActivity>();
    public DbSet<ActivitySignup> ActivitySignups => Set<ActivitySignup>();
    public DbSet<PrivateEventInquiry> PrivateEventInquiries => Set<PrivateEventInquiry>();
    public DbSet<InquiryGuest> InquiryGuests => Set<InquiryGuest>();
    public DbSet<InquiryUnit> InquiryUnits => Set<InquiryUnit>();
    public DbSet<InquiryTask> InquiryTasks => Set<InquiryTask>();
    public DbSet<EventTypeRule> EventTypeRules => Set<EventTypeRule>();

    public DbSet<Restaurant> Restaurants => Set<Restaurant>();
    public DbSet<RestaurantSchedule> RestaurantSchedules => Set<RestaurantSchedule>();
    public DbSet<RestaurantReservation> RestaurantReservations => Set<RestaurantReservation>();
    public DbSet<Dish> Dishes => Set<Dish>();
    public DbSet<DishDietTag> DishDietTags => Set<DishDietTag>();
    public DbSet<DishCustomTag> DishCustomTags => Set<DishCustomTag>();
    public DbSet<RestaurantMenuDocument> RestaurantMenuDocuments => Set<RestaurantMenuDocument>();
    public DbSet<TableOrderLine> TableOrderLines => Set<TableOrderLine>();
    public DbSet<TableCheck> TableChecks => Set<TableCheck>();
    public DbSet<ReservationDietFlag> ReservationDietFlags => Set<ReservationDietFlag>();
    public DbSet<TipPayout> TipPayouts => Set<TipPayout>();
    public DbSet<TipPayoutShare> TipPayoutShares => Set<TipPayoutShare>();

    public DbSet<NotificationTemplate> NotificationTemplates => Set<NotificationTemplate>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationRead> NotificationReads => Set<NotificationRead>();
    public DbSet<EventRule> EventRules => Set<EventRule>();
    public DbSet<WebhookEndpoint> WebhookEndpoints => Set<WebhookEndpoint>();
    public DbSet<WebhookSubscription> WebhookSubscriptions => Set<WebhookSubscription>();
    public DbSet<WebhookDelivery> WebhookDeliveries => Set<WebhookDelivery>();
    public DbSet<PublishedEvent> PublishedEvents => Set<PublishedEvent>();
    public DbSet<EmailMessage> EmailMessages => Set<EmailMessage>();
    public DbSet<GuestEmailRule> GuestEmailRules => Set<GuestEmailRule>();
    public DbSet<EmailSuppression> EmailSuppressions => Set<EmailSuppression>();
    public DbSet<PropertyEmailSettings> PropertyEmailSettings => Set<PropertyEmailSettings>();

    public DbSet<StorageRack> StorageRacks => Set<StorageRack>();
    public DbSet<LuggageTag> LuggageTags => Set<LuggageTag>();
    public DbSet<WristbandAssignment> WristbandAssignments => Set<WristbandAssignment>();
    public DbSet<UnitCleaning> UnitCleanings => Set<UnitCleaning>();
    public DbSet<LuggageTicket> LuggageTickets => Set<LuggageTicket>();
    public DbSet<LuggagePiece> LuggagePieces => Set<LuggagePiece>();
    public DbSet<LostItem> LostItems => Set<LostItem>();
    public DbSet<LostItemPhoto> LostItemPhotos => Set<LostItemPhoto>();
    public DbSet<Peripheral> Peripherals => Set<Peripheral>();
    public DbSet<FixedPlate> FixedPlates => Set<FixedPlate>();
    public DbSet<SupplyItem> SupplyItems => Set<SupplyItem>();
    public DbSet<SupplyMovement> SupplyMovements => Set<SupplyMovement>();
    public DbSet<GuestConversation> GuestConversations => Set<GuestConversation>();
    public DbSet<GuestMessage> GuestMessages => Set<GuestMessage>();
    public DbSet<GuestConversationArchive> GuestConversationArchives => Set<GuestConversationArchive>();
    public DbSet<GuestPortalAccess> GuestPortalAccess => Set<GuestPortalAccess>();
    public DbSet<ServiceOrder> ServiceOrders => Set<ServiceOrder>();
    public DbSet<ServiceOrderLine> ServiceOrderLines => Set<ServiceOrderLine>();
    public DbSet<ServiceCatalogItem> ServiceCatalogItems => Set<ServiceCatalogItem>();
    public DbSet<SupplyCount> SupplyCounts => Set<SupplyCount>();
    public DbSet<SupplyCountLine> SupplyCountLines => Set<SupplyCountLine>();
    public DbSet<StaffGoal> StaffGoals => Set<StaffGoal>();
    public DbSet<StaffGoalNote> StaffGoalNotes => Set<StaffGoalNote>();
    public DbSet<CashShift> CashShifts => Set<CashShift>();
    public DbSet<CashOutflow> CashOutflows => Set<CashOutflow>();
    public DbSet<CashCut> CashCuts => Set<CashCut>();
    public DbSet<PropertyCashSettings> PropertyCashSettings => Set<PropertyCashSettings>();
    public DbSet<CashCutDenomination> CashCutDenominations => Set<CashCutDenomination>();
    public DbSet<CashCutOutflow> CashCutOutflows => Set<CashCutOutflow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        ApplyGlobalFilters(modelBuilder);
    }

    /// <summary>
    /// Aislamiento multi-propiedad y soft delete.
    /// </summary>
    private void ApplyGlobalFilters(ModelBuilder b)
    {
        b.Entity<Category>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<Subcategory>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<Unit>().HasQueryFilter(x => (_tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId) && !x.IsDeleted);
        b.Entity<Amenity>().HasQueryFilter(x => (_tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId) && !x.IsDeleted);
        b.Entity<Addon>().HasQueryFilter(x => (_tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId) && !x.IsDeleted);
        b.Entity<PromoCode>().HasQueryFilter(x => (_tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId) && !x.IsDeleted);
        b.Entity<Restaurant>().HasQueryFilter(x => (_tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId) && !x.IsDeleted);
        b.Entity<StorageRack>().HasQueryFilter(x => (_tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId) && !x.IsDeleted);

        b.Entity<RateRule>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<LocalEvent>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<Competitor>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<ZonePost>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<PostPlanMark>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<FollowedSource>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<PriceDecision>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<Dish>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<RestaurantMenuDocument>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<PropertyLogo>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<PropertyBrandSettings>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<ServiceCatalogItem>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<Guest>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<Booking>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<BookingLock>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<ManualBlock>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<Payment>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<IcalFeed>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<CmsPage>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<CmsBlock>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.Page!.PropertyId == _tenant.PropertyId);
        b.Entity<CmsBlockContent>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.Block!.Page!.PropertyId == _tenant.PropertyId);
        b.Entity<CmsBlockReference>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.Content!.Block!.Page!.PropertyId == _tenant.PropertyId);
        b.Entity<MediaAsset>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<ResortActivity>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<ActivitySignup>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<PrivateEventInquiry>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<NotificationTemplate>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<Notification>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<NotificationRead>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.Notification!.PropertyId == _tenant.PropertyId);
        b.Entity<EventRule>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<WebhookEndpoint>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<WebhookDelivery>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<PublishedEvent>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<EmailMessage>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<GuestEmailRule>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<PropertyEmailSettings>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        b.Entity<WebhookSubscription>().HasQueryFilter(x =>
            _tenant.IsSuperAdmin || x.Endpoint!.PropertyId == _tenant.PropertyId);

        b.Entity<PropertyBilling>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<PropertySeal>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<PropertyPlatform>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<InvoiceAddenda>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<InvoiceCustomerData>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<Invoice>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<InvoiceStamp>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<InvoiceCancellation>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<InvoiceLineRow>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.Invoice!.PropertyId == _tenant.PropertyId);

        b.Entity<LuggageTag>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<WristbandAssignment>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<UnitCleaning>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<LuggageTicket>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        b.Entity<UnitAmenity>().HasQueryFilter(x =>
            (_tenant.IsSuperAdmin || x.Unit!.PropertyId == _tenant.PropertyId)
            && !x.Unit!.IsDeleted
            && !x.Amenity!.IsDeleted);

        b.Entity<InquiryGuest>().HasQueryFilter(x =>
            _tenant.IsSuperAdmin || x.Inquiry!.PropertyId == _tenant.PropertyId);

        b.Entity<InquiryUnit>().HasQueryFilter(x =>
            _tenant.IsSuperAdmin || x.Inquiry!.PropertyId == _tenant.PropertyId);

        b.Entity<InquiryTask>().HasQueryFilter(x =>
            _tenant.IsSuperAdmin || x.Inquiry!.PropertyId == _tenant.PropertyId);

        b.Entity<EventTypeRule>().HasQueryFilter(x =>
            _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        b.Entity<LuggagePiece>().HasQueryFilter(x =>
            _tenant.IsSuperAdmin || x.Ticket!.PropertyId == _tenant.PropertyId);

        b.Entity<LostItem>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        b.Entity<Peripheral>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<FixedPlate>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        b.Entity<SupplyItem>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<SupplyMovement>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<SupplyCount>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<SupplyCountLine>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        b.Entity<GuestConversation>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<GuestMessage>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<GuestConversationArchive>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<GuestPortalAccess>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        b.Entity<ServiceOrder>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<ServiceOrderLine>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        b.Entity<TableOrderLine>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<TableCheck>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<TipPayout>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<TipPayoutShare>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.Payout!.PropertyId == _tenant.PropertyId);

        b.Entity<StaffGoal>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<StaffGoalNote>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        b.Entity<CashShift>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<CashOutflow>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<CashCut>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<PropertyCashSettings>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<CashCutDenomination>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<CashCutOutflow>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        b.Entity<AccessRole>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<AuditEntry>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<UserAccessException>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        b.Entity<AccessRoleGrant>().HasQueryFilter(x =>
            _tenant.IsSuperAdmin || x.Role!.PropertyId == _tenant.PropertyId);

        b.Entity<LostItemPhoto>().HasQueryFilter(x =>
            _tenant.IsSuperAdmin || x.Item!.PropertyId == _tenant.PropertyId);

    }
}
