# Funcionalidad por módulo

Referencia funcional consolidada al 6 de diciembre de 2026 para desarrollo y aceptación en UAT. Cada documento reúne propósito, rutas, datos, reglas, casos de uso, preparación de ambientes y pruebas relacionadas. Las decisiones funcionales quedan reunidas aquí. Las técnicas, que antes eran comentarios en el código, están en [las notas técnicas](../technical/README.md); en el código solo queda el `<summary>`.

La implementación y las pruebas son la evidencia del comportamiento actual. Las bitácoras conservan el historial; sus estados antiguos no sustituyen esta referencia. Los casos de aceptación documentados no equivalen a recorridos ejecutados ahora.

| Módulo | Código | Estado |
|---|---|---|
| [Panel de inicio](dashboard.md) | `Features/Dashboard` | Backend listo; pantalla pendiente (Codex) |
| [Autenticación y sesión](authentication.md) | `Features/Auth` | Implementado; ver límites y dependencias del módulo |
| [Usuarios, roles y bitácora](users-and-roles.md) | `Features/Admin/Roles` | Implementado; ver límites y dependencias del módulo |
| [Módulos contratados](contracted-modules.md) | `Features/Admin/Modules` | Implementado: sitio web (CMS) por propiedad, solo SuperAdmin |
| [Apariencia](appearance.md) | `Features/Configuration/Appearance` | Implementado; ver límites y dependencias del módulo |
| [Categorías y subcategorías](categories.md) | `Features/Configuration/Categories` | Implementado para los seis catálogos |
| [Dispositivos, placas y tags](devices.md) | `Features/Devices/Registry` | Implementado; ver límites y dependencias del módulo |
| [Agenda de actividades](event-agenda.md) | `Features/Events/Agenda` | Implementado; ver límites y dependencias del módulo |
| [Solicitudes de eventos e invitados](event-leads.md) | `Features/Events/Leads` | Implementado; ver límites y dependencias del módulo |
| [Propiedad y configuración](properties.md) | `Features/Hospitality/Properties` | Implementado; ver límites y dependencias del módulo |
| [Unidades y galerías](units.md) | `Features/Hospitality/Units` | Implementado; ver límites y dependencias del módulo |
| [Reservaciones y padrón activo](bookings.md) | `Features/Hospitality/Bookings` | Implementado; ver límites y dependencias del módulo |
| [Limpieza](cleaning.md) | `Features/Hospitality/Cleaning` | Implementado; pestaña de Inicio |
| [Pulseras de estancia](wristbands.md) | `Features/Hospitality/Wristbands` | Implementado; una por persona, menores incluidos |
| [Disponibilidad y calendario](availability.md) | `Features/Hospitality/Availability` | Implementado; ver límites y dependencias del módulo |
| [Oportunidades](opportunities.md) | `Features/Hospitality/Opportunities` | Implementado; los precios de la zona se anotan a mano |
| [Tu zona](zone.md) | `Features/Hospitality/Zone` | Implementada la primera parte; las redes no se leen solas |
| [Reglas de tarifa](rate-rules.md) | `Features/Hospitality/RateRules` | Implementado; ver límites y dependencias del módulo |
| [Simulador de precios](pricing.md) | `Features/Hospitality/Pricing` | Implementado; ver límites y dependencias del módulo |
| [Extras y servicios premium de la reserva](addons.md) | `Features/Hospitality/Addons` | Implementado; ver límites y dependencias del módulo |
| [Cupones promocionales](coupons.md) | `Features/Hospitality/Coupons` | Implementado; ver límites y dependencias del módulo |
| [Bloqueos manuales](manual-blocks.md) | `Features/Hospitality/ManualBlocks` | Implementado; ver límites y dependencias del módulo |
| [Pagos, reembolsos y caja](payments.md) | `Features/Hospitality/Payments` | Implementado; ver límites y dependencias del módulo |
| [Facturación](invoicing.md) | `Features/Invoicing` | En modo de prueba, solo México; nada se emite |
| [Sincronización iCal](ical-sync.md) | `Features/Hospitality/IcalSync` | Implementado; ver límites y dependencias del módulo |
| [KPI, reportes y metas](reporting.md) | `Features/Hospitality/Reporting` | Implementado; ver límites y dependencias del módulo |
| [Insumos, compras y conteos](supplies.md) | `Features/Hospitality/Supplies` | Implementado; ver límites y dependencias del módulo |
| [Objetos perdidos](lost-property.md) | `Features/Luggage/LostProperty` | Implementado; ver límites y dependencias del módulo |
| [Guardaequipaje](luggage-storage.md) | `Features/Luggage/Storage` | Implementado; ver límites y dependencias del módulo |
| [Notificaciones y campana](notifications.md) | `Features/Notifications/Center` | Implementado; ver límites y dependencias del módulo |
| [Restaurantes, cartas y carta pública](restaurant-menus.md) | `Features/Restaurant/Menus` | Implementado; ver límites y dependencias del módulo |
| [Reservas de mesa](table-bookings.md) | `Features/Restaurant/TableBookings` | Implementado; ver límites y dependencias del módulo |
| [Catálogo de servicios del huésped](service-catalog.md) | `Features/Services/Catalog` | Implementado; ver límites y dependencias del módulo |
| [Atención al huésped, pedidos y portal](guest-care.md) | `Features/Services/GuestCare` | Implementado; ver límites y dependencias del módulo |
| [CMS · secciones y medios](cms.md) | `Features/Cms` | Implementado sobre SQL Server: borrador y publicado por idioma y biblioteca de imágenes; sitio público pendiente |

## Reglas comunes

- Los nombres del código y de los archivos se escriben en inglés; documentación, comentarios y textos de interfaz, en castellano.
- Las páginas coordinan servicios y componentes; los componentes presentacionales reciben datos y emiten eventos.
- La propiedad de la sesión delimita los datos; los permisos diferencian consulta, edición y acciones críticas. La ausencia de alcance no debe abrir datos de otra propiedad.
- La persistencia de una pantalla no implica integración externa completa: correo, hardware, redes y calendarios tienen límites propios documentados.
- No quedan servicios Mock, tampoco en las pruebas: los datos de la base de pruebas están en ficheros Seed y las pruebas usan los servicios reales.

## Ambientes y entrega

Consultar [Dev, UAT y preparación de CI/CD](../environments.md) para configuración, aislamiento, SQL de pruebas, migraciones, publicación y evidencia de esta revisión. El CI/CD con GitHub Actions se explica en [CI/CD y versionado](../cicd.md).

## Límites transversales

- Falta escaneo físico de QR con Android/iPhone, en pantalla y en impresiones térmicas de 58/80 mm.
- La placa /guest/agenda espera decisión de destino. CMS guarda en SQL Server; falta el sitio público que lea lo publicado.
- No hay emisor de correo configurado. El chat en tiempo real distribuye eventos dentro de un solo proceso.
