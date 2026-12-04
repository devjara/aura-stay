/// <summary>
/// Menú lateral de AuraStay. Refleja 1:1 los módulos y vertical slices del SPEC.
///
/// Convención de <c>type</c> en este proyecto:
///   "sub"   -> agrupador desplegable (usa Children)
///   "link"  -> vista ya implementada; navega a Path
///   "empty" -> vista todavía no construida; se muestra pero no navega
///
/// Al construir una vista: cambiar su type de "empty" a "link". El Path ya está
/// definido, así que no hay que tocar nada más.
///
/// Pendiente del SPEC: el sidebar debe filtrarse por `enabled_modules`
/// (ver Common/Modules/EnabledModulesGuard). Hoy se muestran todos los módulos.
/// </summary>
public class MenuDataService
{
    private List<MainMenuItems> MenuData = new List<MainMenuItems>()
    {
        // ─────────────────────────────── PRINCIPAL ───────────────────────────────
        new MainMenuItems(menuTitle: "Principal"),

        new MainMenuItems(
            type: "link",
            title: "Dashboard",
            path: "/index",
            icon: "ti ti-smart-home"
        ),

        // ──────────────── HOSPITALITY · módulo core, siempre activo ───────────────
        new MainMenuItems(menuTitle: "Hospitality"),

        new MainMenuItems(
            type: "sub",
            title: "Reservas",
            icon: "ti ti-calendar-check",
            children: new MainMenuItems[]
            {
                // Features/Hospitality/Bookings · BookingLifecycleService
                new MainMenuItems(
                    type: "link",
                    title: "Reservas",
                    path: "/hospitality/bookings",
                    icon: "ti ti-calendar-event"
                ),
                // Features/Hospitality/Availability · AvailabilityService (sp_getapplock)
                new MainMenuItems(
                    type: "link",
                    title: "Disponibilidad",
                    path: "/hospitality/availability",
                    icon: "ti ti-calendar-stats"
                ),
                // Features/Hospitality/ManualBlocks
                new MainMenuItems(
                    type: "link",
                    title: "Bloqueos manuales",
                    path: "/hospitality/manual-blocks",
                    icon: "ti ti-lock-open"
                )
            }
        ),

        new MainMenuItems(
            type: "sub",
            title: "Tarifas",
            icon: "ti ti-tag",
            children: new MainMenuItems[]
            {
                // Features/Hospitality/RateRules
                new MainMenuItems(
                    type: "link",
                    title: "Reglas de tarifa",
                    path: "/hospitality/rate-rules",
                    icon: "ti ti-percentage"
                ),
                // Features/Hospitality/Pricing · PricingEngine
                new MainMenuItems(
                    type: "link",
                    title: "Motor de precios",
                    path: "/hospitality/pricing",
                    icon: "ti ti-report-money"
                ),
                // Features/Hospitality/Coupons · Coupons
                new MainMenuItems(
                    type: "link",
                    title: "Cupones",
                    path: "/hospitality/promo-codes",
                    icon: "ti ti-discount-2"
                ),
                // Features/Hospitality/Addons
                new MainMenuItems(
                    type: "link",
                    title: "Servicios premium",
                    path: "/hospitality/addons",
                    icon: "ti ti-armchair"
                )
            }
        ),

        new MainMenuItems(
            type: "sub",
            title: "Inventario",
            icon: "ti ti-building-community",
            children: new MainMenuItems[]
            {
                // Features/Hospitality/Properties
                //
                // En singular: es UNA fila de core.Properties, la de la sesion,
                // y no hay lista ni alta. "Propiedades" prometia un listado que
                // la pantalla no tiene. La ruta se respeta como estaba, igual
                // que con /hospitality/promo-codes.
                new MainMenuItems(
                    type: "link",
                    title: "Propiedad",
                    path: "/hospitality/properties",
                    icon: "ti ti-building-community"
                ),
                // Features/Hospitality/Units
                //
                // La ruta se queda en ingles, como las otras nueve del modulo.
                // El SPEC de la vista pedia /hospitality/inventario/unidades,
                // pero mezclar idiomas en una ruta rompe el patron justo donde
                // mas se ve, que es la barra de direcciones.
                new MainMenuItems(
                    type: "link",
                    title: "Unidades",
                    path: "/hospitality/units",
                    icon: "ti ti-bed"
                ),
                new MainMenuItems(
                    type: "link",
                    title: "Insumos y almacén",
                    path: "/hospitality/supplies",
                    icon: "ri-archive-line"
                )
            }
        ),

        // ── Siguen siendo slices de Features/Hospitality, pero no cuelgan de ningún
        //    agrupador, así que llevan su propio subtítulo para no quedar sueltos.
        new MainMenuItems(menuTitle: "Operación"),

        // Features/Hospitality/Payments · PaymentService + Webhooks
        // La ruta se queda en inglés como las otras diez del módulo, aunque
        // el grupo del menú se lea «Operación».
        new MainMenuItems(
            type: "link",
            title: "Pagos",
            path: "/hospitality/payments",
            icon: "ti ti-credit-card"
        ),

        // Features/Hospitality/IcalSync · IcalSyncService + BackgroundService
        new MainMenuItems(
            type: "link",
            title: "Sincronización iCal",
            path: "/hospitality/ical-sync",
            icon: "ti ti-refresh"
        ),

        // Features/Hospitality/Reporting · ReportingService + PDF Llegadas
        new MainMenuItems(
            type: "link",
            title: "KPI y Reportes",
            path: "/hospitality/reporting",
            icon: "ti ti-file-analytics"
        ),

        // ──────────────────── MÓDULOS ACTIVABLES (enabled_modules) ────────────────
        new MainMenuItems(menuTitle: "Módulos"),

        new MainMenuItems(
            type: "sub",
            title: "Servicios",
            icon: "ri-customer-service-2-line",
            children: new MainMenuItems[]
            {
                new MainMenuItems(
                    type: "link",
                    title: "Atención al huésped",
                    path: "/services/guest-care",
                    icon: "ri-chat-heart-line"
                ),
                new MainMenuItems(
                    type: "link",
                    title: "Catálogo de servicios",
                    path: "/services/catalog",
                    icon: "ri-list-check-2"
                )
            }
        ),

        // Features/Cms
        new MainMenuItems(
            type: "sub",
            title: "CMS",
            icon: "ti ti-layout-board",
            children: new MainMenuItems[]
            {
                new MainMenuItems(
                    type: "empty",
                    title: "Secciones",
                    path: "/cms/sections",
                    icon: "ti ti-layout-board"
                ),
                new MainMenuItems(
                    type: "empty",
                    title: "Multimedia",
                    path: "/cms/media",
                    icon: "ti ti-photo"
                )
            }
        ),

        // Features/Events
        new MainMenuItems(
            type: "sub",
            title: "Eventos",
            icon: "ti ti-confetti",
            children: new MainMenuItems[]
            {
                new MainMenuItems(
                    type: "link",
                    title: "Agenda del resort",
                    path: "/events/agenda",
                    icon: "ti ti-calendar-event"
                ),
                new MainMenuItems(
                    type: "link",
                    title: "Solicitudes privadas",
                    path: "/events/leads",
                    icon: "ti ti-users"
                )
            }
        ),

        // Features/Restaurant
        new MainMenuItems(
            type: "sub",
            title: "Restaurante",
            icon: "ti ti-tools-kitchen-2",
            children: new MainMenuItems[]
            {
                new MainMenuItems(
                    type: "link",
                    title: "Restaurantes y menús",
                    path: "/restaurant/menus",
                    icon: "ti ti-tools-kitchen-2"
                ),
                new MainMenuItems(
                    type: "link",
                    title: "Reservas de mesa",
                    path: "/restaurant/table-bookings",
                    icon: "ti ti-armchair"
                )
            }
        ),

        // Features/Luggage
        new MainMenuItems(
            type: "sub",
            title: "Equipaje",
            icon: "ti ti-luggage",
            children: new MainMenuItems[]
            {
                new MainMenuItems(
                    type: "link",
                    title: "Guardaequipaje NFC/QR",
                    path: "/luggage/storage",
                    icon: "ti ti-luggage"
                ),
                new MainMenuItems(
                    type: "link",
                    title: "Objetos Perdidos",
                    path: "/luggage/lost-property",
                    icon: "ti ti-search"
                )
            }
        ),

        // ──────────────────────────── CONFIGURACIÓN ────────────────────────────
        new MainMenuItems(menuTitle: "Configuración"),

        // Features/Notifications · NotificationService + SignalR Hub
        new MainMenuItems(
            type: "link",
            title: "Notificaciones",
            path: "/configuration/notifications",
            icon: "ti ti-bell"
        ),

        new MainMenuItems(
            type: "link",
            title: "Dispositivos",
            path: "/configuration/devices",
            icon: "ti ti-devices"
        ),

        new MainMenuItems(
            type: "link",
            title: "Usuarios y Roles",
            path: "/configuration/users-and-roles",
            icon: "ti ti-user-shield"
        ),

        new MainMenuItems(
            type: "link",
            title: "Local Offline",
            path: "/configuration/offline",
            icon: "ti ti-server-2"
        )
    };

    public List<MainMenuItems> GetMenuData()
    {
        return MenuData;
    }
}
