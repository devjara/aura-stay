using AuraStay.Web.Common.Security;

/// <summary>
/// Menú de AuraStay. Refleja 1:1 los módulos y vertical slices del SPEC.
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
        ) { Hint = "Resumen del día", ShortTitle = "Inicio", IsDaily = true },

        new MainMenuItems(menuTitle: "Hospedaje"),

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
                ) { Hint = "Llegadas, salidas y estancias", IsDaily = true },
                new MainMenuItems(
                    type: "link",
                    title: "Disponibilidad",
                    path: "/hospitality/availability",
                    icon: "ti ti-calendar-stats"
                ) { Hint = "Calendario de unidades" },
                new MainMenuItems(
                    type: "link",
                    title: "Bloqueos manuales",
                    path: "/hospitality/manual-blocks",
                    icon: "ti ti-lock-open"
                ) { Hint = "Fechas fuera de venta", ShortTitle = "Bloqueos" }
            }
        ) { Module = ModuleAccess.Bookings },

        new MainMenuItems(
            type: "sub",
            title: "Tarifas",
            icon: "ti ti-tag",
            children: new MainMenuItems[]
            {
                new MainMenuItems(
                    type: "link",
                    title: "Oportunidades",
                    path: "/hospitality/opportunities",
                    icon: "ti ti-bulb"
                ) { Hint = "Dónde puedes ganar más" },
                new MainMenuItems(
                    type: "link",
                    title: "Reglas de tarifa",
                    path: "/hospitality/rate-rules",
                    icon: "ti ti-percentage"
                ) { Hint = "Precios por temporada", ShortTitle = "Reglas" },
                new MainMenuItems(
                    type: "link",
                    title: "Motor de precios",
                    path: "/hospitality/pricing",
                    icon: "ti ti-report-money"
                ) { Hint = "Cotiza una estancia", ShortTitle = "Precios" },
                new MainMenuItems(
                    type: "link",
                    title: "Cupones",
                    path: "/hospitality/promo-codes",
                    icon: "ti ti-discount-2"
                ) { Hint = "Códigos de descuento" },
                new MainMenuItems(
                    type: "link",
                    title: "Servicios premium",
                    path: "/hospitality/addons",
                    icon: "ti ti-armchair"
                ) { Hint = "Extras de la estancia", ShortTitle = "Extras" }
            }
        ) { Module = ModuleAccess.Pricing },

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
                ) { Module = ModuleAccess.Properties, Hint = "Datos y horarios" },
                new MainMenuItems(
                    type: "link",
                    title: "Unidades",
                    path: "/hospitality/units",
                    icon: "ti ti-bed"
                ) { Module = ModuleAccess.Units, Hint = "Cabañas y su estado", IsDaily = true },
                new MainMenuItems(
                    type: "link",
                    title: "Insumos y almacén",
                    path: "/hospitality/supplies",
                    icon: "ri-archive-line"
                ) { Module = ModuleAccess.Supplies, Hint = "Existencias y movimientos", ShortTitle = "Insumos" }
            }
        ),

        new MainMenuItems(menuTitle: "Operación"),

        new MainMenuItems(
            type: "link",
            title: "Pagos",
            path: "/operation/payments",
            icon: "ti ti-credit-card"
        ) { Module = ModuleAccess.Payments, Hint = "Cobros y cajas", IsDaily = true },

        new MainMenuItems(
            type: "link",
            title: "Sincronización iCal",
            path: "/operation/ical-sync",
            icon: "ti ti-refresh"
        ) { Module = ModuleAccess.Ical, Hint = "Calendarios externos", ShortTitle = "iCal" },

        new MainMenuItems(
            type: "link",
            title: "KPI y Reportes",
            path: "/operation/reporting",
            icon: "ti ti-file-analytics"
        ) { Module = ModuleAccess.Reports, Hint = "Resultados y cortes", ShortTitle = "Reportes" },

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
                ) { Hint = "Peticiones y mensajes", ShortTitle = "Huéspedes", IsDaily = true },
                new MainMenuItems(
                    type: "link",
                    title: "Catálogo de servicios",
                    path: "/services/catalog",
                    icon: "ri-list-check-2"
                ) { Hint = "Lo que puede pedir", ShortTitle = "Servicios" }
            }
        ) { Module = ModuleAccess.Bookings },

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
                ) { Hint = "Contenido del sitio" },
                new MainMenuItems(
                    type: "link",
                    title: "Multimedia",
                    path: "/modulos/cms/medios",
                    icon: "ri-image-2-line"
                ) { Hint = "Imágenes del sitio" }
            }
        ) { Module = ModuleAccess.Cms, PropertyModule = AuraStay.Web.Common.Modules.LicensedModules.Cms },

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
                ) { Hint = "Actividades y horarios", ShortTitle = "Agenda", IsDaily = true },
                new MainMenuItems(
                    type: "link",
                    title: "Solicitudes privadas",
                    path: "/events/leads",
                    icon: "ti ti-users"
                ) { Hint = "Bodas y eventos", ShortTitle = "Solicitudes" }
            }
        ) { Module = ModuleAccess.Events },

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
                ) { Module = ModuleAccess.Luggage, Hint = "Entradas y entregas", ShortTitle = "Equipaje", IsDaily = true },
                new MainMenuItems(
                    type: "link",
                    title: "Objetos Perdidos",
                    path: "/luggage/lost-property",
                    icon: "ti ti-search"
                ) { Module = ModuleAccess.LostProperty, Hint = "Hallazgos y entregas", ShortTitle = "Hallazgos" }
            }
        ),

        new MainMenuItems(menuTitle: "Restaurante"),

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
                ) { Hint = "Carta y platillos", ShortTitle = "Menús" },
                new MainMenuItems(
                    type: "link",
                    title: "Reservas de mesa",
                    path: "/restaurant/table-bookings",
                    icon: "ti ti-armchair"
                ) { Hint = "Quién llega y cuándo", ShortTitle = "Mesas" },
                new MainMenuItems(
                    type: "link",
                    title: "Servicio",
                    path: "/restaurant/service",
                    icon: "ti ti-clipboard-list"
                ) { Hint = "Mesas y comandas", IsDaily = true },
                new MainMenuItems(
                    type: "link",
                    title: "Propinas",
                    path: "/restaurant/tips",
                    icon: "ti ti-coins"
                ) { Hint = "Reparto del turno" }
            }
        ) { Module = ModuleAccess.Restaurant },

        new MainMenuItems(menuTitle: "Facturación"),

        new MainMenuItems(
            type: "link",
            title: "Facturas",
            path: "/invoicing/invoices",
            icon: "ti ti-file-invoice"
        ) { Module = ModuleAccess.Payments, Hint = "Por facturar y preparadas" },

        new MainMenuItems(
            type: "link",
            title: "Datos de facturación",
            path: "/invoicing/settings",
            icon: "ti ti-id-badge-2"
        ) { Module = ModuleAccess.Properties, Hint = "Negocio, reglas y sello", ShortTitle = "Datos" },

        new MainMenuItems(menuTitle: "Configuración"),

        new MainMenuItems(
            type: "link",
            title: "Categorías",
            path: "/configuration/categories",
            icon: "ti ti-category"
        ) { Module = ModuleAccess.Categories, Hint = "Cómo ordenas tus catálogos" },

        new MainMenuItems(
            type: "link",
            title: "Notificaciones",
            path: "/configuration/notifications",
            icon: "ti ti-bell"
        ) { Module = ModuleAccess.Notifications, Hint = "Plantillas y envíos", ShortTitle = "Avisos" },

        new MainMenuItems(
            type: "link",
            title: "Dispositivos",
            path: "/configuration/devices",
            icon: "ti ti-devices"
        ) { Module = ModuleAccess.Devices, Hint = "Equipos conectados" },

        new MainMenuItems(
            type: "link",
            title: "Usuarios y Roles",
            path: "/configuration/users-and-roles",
            icon: "ti ti-user-shield"
        ) { Module = ModuleAccess.Users, Hint = "Equipo y permisos", ShortTitle = "Equipo" },
        new MainMenuItems(
            type: "link",
            title: "Apariencia",
            path: "/configuration/appearance",
            icon: "ti ti-palette"
        ) { Module = ModuleAccess.Appearance, Hint = "Marca y colores" },
        new MainMenuItems(
            type: "link",
            title: "Módulos contratados",
            path: "/admin/modules",
            icon: "ti ti-puzzle"
        ) { Hint = "Qué tiene cada negocio", ShortTitle = "Módulos", SuperAdminOnly = true }
    };

    public List<MainMenuItems> GetMenuData()
    {
        return MenuData;
    }

    /// <summary>
    /// Quita lo que esta sesión no puede abrir: lo reservado a SuperAdmin, los
    /// módulos sin contratar, los que el negocio no usa y los que su perfil no permite consultar. Un título
    /// que se queda sin entradas también se va. SuperAdmin lo ve todo.
    /// </summary>
    public void Restrict(bool isSuperAdmin, IReadOnlySet<string> enabledModules, UserGrants grants, IReadOnlySet<string>? off = null)
    {
        if (isSuperAdmin)
            return;

        MenuData.RemoveAll(item => item.SuperAdminOnly
            || item.PropertyModule is { } contracted && !enabledModules.Contains(contracted)
            || item.Module is { } module && !CanOpen(module));

        foreach (var item in MenuData.Where(i => i.Children is not null))
            item.Children = [.. item.Children!.Where(c => c.Module is not { } own || CanOpen(own))];

        MenuData.RemoveAll(item => item.Children is { Length: 0 });

        for (var i = MenuData.Count - 1; i >= 0; i--)
        {
            var isTitle = !string.IsNullOrEmpty(MenuData[i].MenuTitle);
            var isEmpty = i == MenuData.Count - 1 || !string.IsNullOrEmpty(MenuData[i + 1].MenuTitle);
            if (isTitle && isEmpty)
                MenuData.RemoveAt(i);
        }

        bool CanOpen(string module) => ModuleAccess.Openers(module).Any(m => off?.Contains(m) != true && grants.Allows(m, AccessLevel.View));
    }
}
