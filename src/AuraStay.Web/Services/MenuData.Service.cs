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
/// Es una lista por circuito: <see cref="Restrict"/> poda lo que la sesión no
/// puede abrir sin afectar a otras sesiones.
/// </summary>
public class MenuDataService
{
    private List<MainMenuItems> MenuData = new List<MainMenuItems>()
    {
        new MainMenuItems(menuTitle: "Principal"),

        new MainMenuItems(
            type: "link",
            title: "Dashboard",
            path: "/index",
            icon: "ti ti-smart-home"
        ),

        new MainMenuItems(menuTitle: "Hospitality"),

        new MainMenuItems(
            type: "sub",
            title: "Reservas",
            icon: "ti ti-calendar-check",
            children: new MainMenuItems[]
            {
                new MainMenuItems(
                    type: "link",
                    title: "Reservas",
                    path: "/hospitality/bookings",
                    icon: "ti ti-calendar-event"
                ),
                new MainMenuItems(
                    type: "link",
                    title: "Disponibilidad",
                    path: "/hospitality/availability",
                    icon: "ti ti-calendar-stats"
                ),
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
                new MainMenuItems(
                    type: "link",
                    title: "Reglas de tarifa",
                    path: "/hospitality/rate-rules",
                    icon: "ti ti-percentage"
                ),
                new MainMenuItems(
                    type: "link",
                    title: "Motor de precios",
                    path: "/hospitality/pricing",
                    icon: "ti ti-report-money"
                ),
                new MainMenuItems(
                    type: "link",
                    title: "Cupones",
                    path: "/hospitality/promo-codes",
                    icon: "ti ti-discount-2"
                ),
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
                new MainMenuItems(
                    type: "link",
                    title: "Propiedad",
                    path: "/hospitality/properties",
                    icon: "ti ti-building-community"
                ),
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

        new MainMenuItems(menuTitle: "Operación"),

        new MainMenuItems(
            type: "link",
            title: "Pagos",
            path: "/hospitality/payments",
            icon: "ti ti-credit-card"
        ),

        new MainMenuItems(
            type: "link",
            title: "Sincronización iCal",
            path: "/hospitality/ical-sync",
            icon: "ti ti-refresh"
        ),

        new MainMenuItems(
            type: "link",
            title: "KPI y Reportes",
            path: "/hospitality/reporting",
            icon: "ti ti-file-analytics"
        ),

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

        new MainMenuItems(
            type: "sub",
            title: "CMS",
            icon: "ti ti-layout-board",
            children: new MainMenuItems[]
            {
                new MainMenuItems(
                    type: "link",
                    title: "Secciones",
                    path: "/modulos/cms/secciones",
                    icon: "ri-layout-masonry-line"
                ),
                new MainMenuItems(
                    type: "link",
                    title: "Multimedia",
                    path: "/modulos/cms/medios",
                    icon: "ri-image-2-line"
                )
            }
        ) { PropertyModule = AuraStay.Web.Common.Modules.LicensedModules.Cms },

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
                ),
                new MainMenuItems(
                    type: "link",
                    title: "Servicio",
                    path: "/restaurant/service",
                    icon: "ti ti-clipboard-list"
                ),
                new MainMenuItems(
                    type: "link",
                    title: "Propinas",
                    path: "/restaurant/tips",
                    icon: "ti ti-coins"
                )
            }
        ),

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

        new MainMenuItems(menuTitle: "Configuración"),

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
            title: "Apariencia",
            path: "/configuration/appearance",
            icon: "ti ti-palette"
        ),
        new MainMenuItems(
            type: "link",
            title: "Módulos contratados",
            path: "/admin/modules",
            icon: "ti ti-puzzle"
        ) { SuperAdminOnly = true }
    };

    public List<MainMenuItems> GetMenuData()
    {
        return MenuData;
    }

    /// <summary>
    /// Quita lo que esta sesión no puede abrir: lo reservado a SuperAdmin y los
    /// módulos que su propiedad no tiene contratados. SuperAdmin lo ve todo.
    /// </summary>
    public void Restrict(bool isSuperAdmin, IReadOnlySet<string> enabledModules)
    {
        if (isSuperAdmin)
            return;

        MenuData.RemoveAll(item => item.SuperAdminOnly
            || item.PropertyModule is { } module && !enabledModules.Contains(module));
    }
}
