using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Common.Persistence;

/// <summary>
/// Quién está mirando. Lo consumen los filtros globales del
/// <see cref="AppDbContext"/>.
/// </summary>
/// <remarks>
/// Existe antes que la autenticación a propósito: los filtros globales se
/// escriben una sola vez, al crear el modelo, y añadirlos después obligaría a
/// revisar cada consulta ya escrita para ver si se colaba datos de otra
/// propiedad. Lo implementa <see cref="SessionTenantContext"/>, que lee la
/// claim de propiedad de la sesión, y las consultas no han tenido que
/// cambiar al llegar la autenticación.
/// </remarks>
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
/// <remarks>
/// <para>
/// Hereda de <see cref="IdentityUserContext{TUser, TKey}"/> y <b>no</b> de
/// <c>IdentityDbContext</c>: la segunda añadiría <c>AspNetRoles</c> y
/// <c>AspNetUserRoles</c>, dos tablas y un JOIN para guardar un enum de tres
/// valores del dominio. El rol vive como columna en <c>auth.Users</c> y viaja
/// en la sesión como <c>ClaimTypes.Role</c>, así que
/// <c>[Authorize(Roles = …)]</c> funciona igual.
/// </para>
/// <para>
/// Las tablas que sí entran —usuarios, claims, inicios de sesión externos y
/// tokens— se renombran y se mueven al esquema <c>auth</c> en
/// <c>AuthConfigurations</c>.
/// </para>
/// </remarks>
public class AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenant)
    : IdentityUserContext<User, Guid>(options)
{
    private readonly ITenantContext _tenant = tenant;

    // auth
    //
    // `Users` la declara IdentityUserContext, junto con UserClaims,
    // UserLogins y UserTokens.
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AccessRole> AccessRoles => Set<AccessRole>();
    public DbSet<AccessRoleGrant> AccessRoleGrants => Set<AccessRoleGrant>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    // core
    public DbSet<Property> Properties => Set<Property>();
    public DbSet<PropertyModule> PropertyModules => Set<PropertyModule>();
    public DbSet<PropertyLogo> PropertyLogos => Set<PropertyLogo>();
    public DbSet<PropertyBrandSettings> PropertyBrandSettings => Set<PropertyBrandSettings>();
    public DbSet<UnitCategory> UnitCategories => Set<UnitCategory>();
    public DbSet<Unit> Units => Set<Unit>();
    public DbSet<UnitImage> UnitImages => Set<UnitImage>();
    public DbSet<Amenity> Amenities => Set<Amenity>();
    public DbSet<UnitAmenity> UnitAmenities => Set<UnitAmenity>();
    public DbSet<RateRule> RateRules => Set<RateRule>();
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

    // cms
    public DbSet<CmsSection> CmsSections => Set<CmsSection>();
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();

    // events
    public DbSet<ResortActivity> ResortActivities => Set<ResortActivity>();
    public DbSet<PrivateEventInquiry> PrivateEventInquiries => Set<PrivateEventInquiry>();
    public DbSet<InquiryGuest> InquiryGuests => Set<InquiryGuest>();

    // restaurant
    public DbSet<Restaurant> Restaurants => Set<Restaurant>();
    public DbSet<RestaurantSchedule> RestaurantSchedules => Set<RestaurantSchedule>();
    public DbSet<RestaurantReservation> RestaurantReservations => Set<RestaurantReservation>();
    public DbSet<Dish> Dishes => Set<Dish>();
    public DbSet<DishDietTag> DishDietTags => Set<DishDietTag>();
    public DbSet<RestaurantMenuDocument> RestaurantMenuDocuments => Set<RestaurantMenuDocument>();

    // notify
    public DbSet<NotificationTemplate> NotificationTemplates => Set<NotificationTemplate>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<EventRule> EventRules => Set<EventRule>();
    public DbSet<WebhookEndpoint> WebhookEndpoints => Set<WebhookEndpoint>();
    public DbSet<WebhookSubscription> WebhookSubscriptions => Set<WebhookSubscription>();
    public DbSet<WebhookDelivery> WebhookDeliveries => Set<WebhookDelivery>();

    // ops
    public DbSet<StorageRack> StorageRacks => Set<StorageRack>();
    public DbSet<LuggageTag> LuggageTags => Set<LuggageTag>();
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
    /// <remarks>
    /// La lista es <b>explícita y no por reflexión</b>: así se lee de un
    /// vistazo qué tablas están aisladas y qué tablas no, que es exactamente
    /// la pregunta que hay que poder contestar sin dudar en un sistema
    /// multi-cliente.
    ///
    /// Un filtro global solo se pone en entidades con columna
    /// <c>PropertyId</c> propia. Uno que navegara
    /// (<c>r =&gt; r.Unit.PropertyId == …</c>) metería un JOIN en cada
    /// consulta de esa tabla y no se podría indexar; por eso
    /// <see cref="RateRule"/>, <see cref="IcalFeed"/> y
    /// <see cref="BookingLock"/> llevan la columna denormalizada.
    ///
    /// Las hijas que solo se leen a través de su padre —acompañantes, noches,
    /// extras, bitácora, imágenes, horarios— <b>no</b> llevan filtro: el padre
    /// ya está filtrado, y darles la columna sería mantener un dato redundante
    /// para nada.
    /// </remarks>
    private void ApplyGlobalFilters(ModelBuilder b)
    {
        // Catálogos e inventario: propiedad + soft delete.
        b.Entity<UnitCategory>().HasQueryFilter(x => (_tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId) && !x.IsDeleted);
        b.Entity<Unit>().HasQueryFilter(x => (_tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId) && !x.IsDeleted);
        b.Entity<Amenity>().HasQueryFilter(x => (_tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId) && !x.IsDeleted);
        b.Entity<Addon>().HasQueryFilter(x => (_tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId) && !x.IsDeleted);
        b.Entity<PromoCode>().HasQueryFilter(x => (_tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId) && !x.IsDeleted);
        b.Entity<Restaurant>().HasQueryFilter(x => (_tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId) && !x.IsDeleted);
        b.Entity<StorageRack>().HasQueryFilter(x => (_tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId) && !x.IsDeleted);

        // Operativas e historial: solo propiedad. Nada de soft delete en
        // reservas, pagos ni bitácoras.
        b.Entity<RateRule>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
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
        b.Entity<CmsSection>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<MediaAsset>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<ResortActivity>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<PrivateEventInquiry>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<NotificationTemplate>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<Notification>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<EventRule>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<WebhookEndpoint>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<WebhookDelivery>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        // Las suscripciones son la quinta excepción a la regla de no navegar:
        // cuelgan de su endpoint sin PropertyId propio. Sin filtro, un
        // `db.WebhookSubscriptions` suelto —que es como se busca a quién mandar
        // un evento— devolvería los endpoints de otra propiedad.
        b.Entity<WebhookSubscription>().HasQueryFilter(x =>
            _tenant.IsSuperAdmin || x.Endpoint!.PropertyId == _tenant.PropertyId);

        // El pool de tags no lleva soft delete: un tag que se rompe se apaga
        // con IsActive, no se borra, porque los folios viejos siguen
        // nombrándolo. Los folios tampoco, como el resto del historial.
        b.Entity<LuggageTag>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<LuggageTicket>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        // La tabla de unión sí lleva filtro, navegando a sus dos padres.
        //
        // Es la excepción a la regla de no navegar, y tiene motivo: se lee
        // siempre junto con Unit y Amenity, así que el JOIN ya está ahí y el
        // filtro no añade coste. Sin él, una amenidad dada de baja dejaría
        // filas de unión apuntando a un padre que la consulta ya descartó, y
        // la navegación requerida vendría en null.
        b.Entity<UnitAmenity>().HasQueryFilter(x =>
            (_tenant.IsSuperAdmin || x.Unit!.PropertyId == _tenant.PropertyId)
            && !x.Unit!.IsDeleted
            && !x.Amenity!.IsDeleted);

        // Los invitados de un evento son la segunda excepción, y por un motivo
        // distinto: la tabla no tiene PropertyId —cuelga de su solicitud—,
        // pero sí tiene navegación obligatoria al padre. Sin este filtro, un
        // `db.InquiryGuests` suelto devolvería los invitados de solicitudes de
        // otra propiedad, porque el filtro del padre no viaja solo.
        //
        // Es además lo que pide EF Core: sin él avisa con EF10622, y la regla
        // de esta solución es compilar con cero warnings. Un aviso que se deja
        // pasar es el que esconde al siguiente.
        b.Entity<InquiryGuest>().HasQueryFilter(x =>
            _tenant.IsSuperAdmin || x.Inquiry!.PropertyId == _tenant.PropertyId);

        // Las piezas de un folio son la tercera excepción, y por lo mismo que
        // los invitados: no tienen PropertyId —cuelgan de su folio— pero sí
        // navegación obligatoria al padre. Sin este filtro, un
        // `db.LuggagePieces` suelto —que es como se calcula el pool de tags—
        // contaría los bultos de otra propiedad, y el mostrador vería tags
        // ocupados que no son suyos.
        b.Entity<LuggagePiece>().HasQueryFilter(x =>
            _tenant.IsSuperAdmin || x.Ticket!.PropertyId == _tenant.PropertyId);

        // Objetos perdidos: historial, así que sin soft delete. Un objeto
        // devuelto o donado se queda como constancia.
        b.Entity<LostItem>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        // Dispositivos. Sin soft delete: un periférico que se retira se pone
        // en pausa, y una placa que se quita no deja historial que conservar.
        b.Entity<Peripheral>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<FixedPlate>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        // Insumos. Sin soft delete: un insumo que ya no se compra se
        // desactiva, y su historial de movimientos y compras se conserva.
        b.Entity<SupplyItem>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<SupplyMovement>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<SupplyCount>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<SupplyCountLine>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        // Chat de Atención al huésped. El portal del huésped no tiene sesión
        // de personal: sus consultas usan IgnoreQueryFilters y acotan por la
        // reserva que resolvió el PIN, nunca por un id que mande el cliente.
        b.Entity<GuestConversation>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<GuestMessage>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<GuestConversationArchive>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<GuestPortalAccess>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        // Pedidos de servicio. El portal los lee igual que el chat: sin sesión
        // de personal, con IgnoreQueryFilters y acotando por la reserva que
        // resolvió el PIN.
        b.Entity<ServiceOrder>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<ServiceOrderLine>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        // Metas del personal: cada propiedad ve solo las suyas.
        b.Entity<StaffGoal>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<StaffGoalNote>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        // Turnos y cortes de caja.
        b.Entity<CashShift>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<CashOutflow>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<CashCut>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<CashCutDenomination>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<CashCutOutflow>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        // Perfiles de acceso y bitácora del equipo.
        b.Entity<AccessRole>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);
        b.Entity<AuditEntry>().HasQueryFilter(x => _tenant.IsSuperAdmin || x.PropertyId == _tenant.PropertyId);

        // La matriz es la sexta excepción a la regla de no navegar: cuelga de
        // su perfil sin PropertyId propio. La comprobación de permisos no pasa
        // por aquí: lee con IgnoreQueryFilters y el id del usuario, porque se
        // ejecuta en un ámbito propio sin sesión.
        b.Entity<AccessRoleGrant>().HasQueryFilter(x =>
            _tenant.IsSuperAdmin || x.Role!.PropertyId == _tenant.PropertyId);

        // Las fotos son la cuarta excepción a la regla de no navegar, por lo
        // mismo que las piezas: cuelgan de su objeto sin PropertyId propio, y
        // sin filtro EF Core avisa con EF10622.
        b.Entity<LostItemPhoto>().HasQueryFilter(x =>
            _tenant.IsSuperAdmin || x.Item!.PropertyId == _tenant.PropertyId);

        // ── Sin filtro global, a propósito ──
        //
        // `auth.Users`: el login busca por correo **antes** de saber de qué
        // propiedad es el usuario, así que un filtro por PropertyId no
        // encontraría a nadie; y un SuperAdmin, que tiene PropertyId null,
        // sería invisible para siempre. El listado de usuarios del panel
        // filtra explícitamente en su propia consulta, que es donde el
        // alcance se conoce. Esto quita además el aviso EF10622 sobre
        // RefreshTokens, que son el extremo requerido de esa relación.
        //
        // `Properties` y `PropertyModules`: son la raíz, y el selector de
        // propiedad del SuperAdmin tiene que verlas todas.
        //
        // Las demás hijas (acompañantes, invitados de evento, noches, extras,
        // bitácora, imágenes, horarios, tokens): solo se leen a través de su
        // padre, que ya está filtrado.
    }
}
