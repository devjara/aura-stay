# Notas técnicas del código

Aquí viven las explicaciones que antes estaban como comentarios dentro del código. La regla, desde el 6 de diciembre de 2026, es:

- **En el código solo queda el `<summary>`** de cada tipo y miembro, en castellano. Dice *qué* es.
- **Todo lo demás va aquí:** el porqué de una decisión, las advertencias, los parámetros con matices, los detalles de implementación y las notas de las pruebas. Nada de `<remarks>`, `<param>`, `//` ni `@* *@` en el código.

Cada documento sigue el mismo orden: **Código** y después **Pruebas**. Dentro de cada sección hay un apartado por archivo, con enlace al fuente, y debajo el miembro (clase, método, propiedad) al que acompañaba cada nota. Las notas que estaban dentro del cuerpo de un método llevan delante la línea de código junto a la que estaban, en la forma «En `línea`:».

## Transversal

| Documento | Cubre |
|---|---|
| [Program.cs y arranque](app/program.md) | `Program.cs`: servicios, autenticación, Data Protection, `--setup` |
| [Components y layout](app/components.md) | `Components/`, layout, menú y `_Imports` de `Features` |
| [Services transversales](app/services.md) | `Services/` |
| [Common/Documents](common/documents.md) | Archivos PDF escritos sin biblioteca |
| [Common/Domain](common/domain.md) | Enumeraciones y reglas del dominio |
| [Common/Email](common/email.md) | Correo por Resend: bandeja de salida, remitente por propiedad, dominios propios y avisos de entrega |
| [Common/Images](common/images.md) | Imágenes en Cloudinary, sus rutas y la subida de las que seguían en la base |
| [Common/Input](common/input.md) | Saneado de entradas y teléfonos |
| [Common/Modules](common/modules.md) | Módulos contratados por propiedad y su caché |
| [Common/Persistence](common/persistence.md) | `AppDbContext`, entidades, configuraciones, interceptores e instalación |
| [Common/Security](common/security.md) | Permisos, sesión y políticas |
| [Common/Ui](common/ui.md) | Formularios, diálogos, paginación, pestañas y acciones |
| [Common/Validation](common/validation.md) | Validación compartida |
| [Infraestructura de pruebas](testing.md) | `SqlTestDatabase` y soporte de la suite |

## Por módulo

Cada uno tiene el mismo nombre que su [referencia funcional](../modules/README.md).

| Módulo | Notas técnicas | Funcional |
|---|---|---|
| Panel de inicio | [dashboard](modules/dashboard.md) | [→](../modules/dashboard.md) |
| Autenticación y sesión | [authentication](modules/authentication.md) | [→](../modules/authentication.md) |
| Usuarios, roles y bitácora | [users-and-roles](modules/users-and-roles.md) | [→](../modules/users-and-roles.md) |
| Módulos contratados | [contracted-modules](modules/contracted-modules.md) | [→](../modules/contracted-modules.md) |
| Apariencia | [appearance](modules/appearance.md) | [→](../modules/appearance.md) |
| Categorías y subcategorías | [categories](modules/categories.md) | [→](../modules/categories.md) |
| Dispositivos, placas y tags | [devices](modules/devices.md) | [→](../modules/devices.md) |
| Agenda de actividades | [event-agenda](modules/event-agenda.md) | [→](../modules/event-agenda.md) |
| Solicitudes de eventos | [event-leads](modules/event-leads.md) | [→](../modules/event-leads.md) |
| Propiedad y configuración | [properties](modules/properties.md) | [→](../modules/properties.md) |
| Unidades y galerías | [units](modules/units.md) | [→](../modules/units.md) |
| Reservaciones | [bookings](modules/bookings.md) | [→](../modules/bookings.md) |
| Limpieza | [cleaning](modules/cleaning.md) | [→](../modules/cleaning.md) |
| Pulseras de estancia | [wristbands](modules/wristbands.md) | [→](../modules/wristbands.md) |
| Disponibilidad | [availability](modules/availability.md) | [→](../modules/availability.md) |
| Oportunidades | [opportunities](modules/opportunities.md) | [→](../modules/opportunities.md) |
| Tu zona | [zone](modules/zone.md) | [→](../modules/zone.md) |
| Reglas de tarifa | [rate-rules](modules/rate-rules.md) | [→](../modules/rate-rules.md) |
| Simulador de precios | [pricing](modules/pricing.md) | [→](../modules/pricing.md) |
| Extras | [addons](modules/addons.md) | [→](../modules/addons.md) |
| Cupones | [coupons](modules/coupons.md) | [→](../modules/coupons.md) |
| Bloqueos manuales | [manual-blocks](modules/manual-blocks.md) | [→](../modules/manual-blocks.md) |
| Pagos y caja | [payments](modules/payments.md) | [→](../modules/payments.md) |
| Facturación | [invoicing](modules/invoicing.md) | [→](../modules/invoicing.md) |
| Sincronización iCal | [ical-sync](modules/ical-sync.md) | [→](../modules/ical-sync.md) |
| Automatización con n8n | [automation](modules/automation.md) | — |
| KPI y reportes | [reporting](modules/reporting.md) | [→](../modules/reporting.md) |
| Insumos | [supplies](modules/supplies.md) | [→](../modules/supplies.md) |
| Objetos perdidos | [lost-property](modules/lost-property.md) | [→](../modules/lost-property.md) |
| Guardaequipaje | [luggage-storage](modules/luggage-storage.md) | [→](../modules/luggage-storage.md) |
| Notificaciones | [notifications](modules/notifications.md) | [→](../modules/notifications.md) |
| Restaurantes y cartas | [restaurant-menus](modules/restaurant-menus.md) | [→](../modules/restaurant-menus.md) |
| Reservas de mesa | [table-bookings](modules/table-bookings.md) | [→](../modules/table-bookings.md) |
| Servicio de mesa, cuentas y propinas | [table-service](modules/table-service.md) | — |
| Catálogo de servicios | [service-catalog](modules/service-catalog.md) | [→](../modules/service-catalog.md) |
| Atención al huésped | [guest-care](modules/guest-care.md) | [→](../modules/guest-care.md) |

CMS cuenta con [notas del editor de secciones en memoria](modules/cms.md); su integración con SQL y el sitio público sigue pendiente.

## Al escribir código nuevo

1. Un `<summary>` corto en castellano en cada tipo y miembro público que lo merezca.
2. Si hay un porqué que contar, va al documento de su módulo (o de `Common`), bajo el archivo y el miembro, no en el fuente.
3. Si se renombra o mueve un archivo, se actualiza su apartado aquí.
