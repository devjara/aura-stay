# Atención al huésped, pedidos y portal

Atender conversaciones por estancia, notas internas y pedidos; ofrecer al huésped un portal móvil con PIN, catálogo y seguimiento.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/guest/{UnitSlug}` | [src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestPortal.razor](../../src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestPortal.razor) |
| `/guest/{PropertySlug}/{UnitSlug}` | [src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestPortal.razor](../../src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestPortal.razor) |
| `/services/guest-care` | [src/AuraStay.Web/Features/Services/GuestCare/GuestCare.razor](../../src/AuraStay.Web/Features/Services/GuestCare/GuestCare.razor) |
| `/modulos/atencion-huesped` | [src/AuraStay.Web/Features/Services/GuestCare/GuestCare.razor](../../src/AuraStay.Web/Features/Services/GuestCare/GuestCare.razor) |

`ViewBookings`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

ops.GuestConversations, ops.GuestMessages, ops.GuestConversationArchives, ops.GuestPortalAccess, ops.ServiceOrders y ops.ServiceOrderLines; cargos y pagos se integran con el folio.

El PIN no verifica identidad; el PIN usado como aclaración de entrega no se guarda. La bienvenida, la foto, el Wi-Fi, los mensajes rápidos y los teléfonos los pone cada negocio en Configuración › Apariencia; el Wi-Fi se ve solo después del PIN. El broadcaster es en memoria de un proceso: escalar a varias instancias requiere resolver distribución.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Entrar al portal con PIN de una estancia activa | Solo se accede a la estancia resuelta; se respeta revocación y vigencia. |
| 2 | Enviar mensaje o nota interna | Los mensajes se guardan por fila; el huésped no ve notas internas. |
| 3 | Pedir y entregar un servicio | El pedido persiste con sus líneas; según el modo se carga al folio o se cobra al entregar. |
| 4 | Anular una entrega cargada o salir de la estancia | La reversión sigue las reglas y permisos; una estancia salida desaparece del inbox activo. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Usar estancias activas y salidas, repetir comandos de pedido y comparar el saldo del folio. |
| UAT | Preparar una estancia vigente, su PIN y servicios propios; probar desde otra sesión o móvil, y revisar campana y comprobante. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Services/GuestCareChatTests.cs](../../tests/AuraStay.Tests/Services/GuestCareChatTests.cs)
- [tests/AuraStay.Tests/Services/GuestCareAlertsTests.cs](../../tests/AuraStay.Tests/Services/GuestCareAlertsTests.cs)
- [tests/AuraStay.Tests/Services/ChatAbuseTests.cs](../../tests/AuraStay.Tests/Services/ChatAbuseTests.cs)
- [tests/AuraStay.Tests/Services/GuestOrderStoreSqlTests.cs](../../tests/AuraStay.Tests/Services/GuestOrderStoreSqlTests.cs)
- [tests/AuraStay.Tests/Services/ServiceOrderRulesTests.cs](../../tests/AuraStay.Tests/Services/ServiceOrderRulesTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Services/GuestCare](../../src/AuraStay.Web/Features/Services/GuestCare)
- [src/AuraStay.Web/Features/Services/GuestCare/Chat/ChatArchiveService.cs](../../src/AuraStay.Web/Features/Services/GuestCare/Chat/ChatArchiveService.cs)
- [src/AuraStay.Web/Features/Services/GuestCare/Chat/ChatBroadcaster.cs](../../src/AuraStay.Web/Features/Services/GuestCare/Chat/ChatBroadcaster.cs)
- [src/AuraStay.Web/Features/Services/GuestCare/Chat/ChatContentFilter.cs](../../src/AuraStay.Web/Features/Services/GuestCare/Chat/ChatContentFilter.cs)
- [src/AuraStay.Web/Features/Services/GuestCare/Chat/ChatRules.cs](../../src/AuraStay.Web/Features/Services/GuestCare/Chat/ChatRules.cs)
- [src/AuraStay.Web/Features/Services/GuestCare/Chat/ChatThrottle.cs](../../src/AuraStay.Web/Features/Services/GuestCare/Chat/ChatThrottle.cs)
- [src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestCareAlerts.cs](../../src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestCareAlerts.cs)
- [src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestCareAlertService.cs](../../src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestCareAlertService.cs)
- [src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestCareChatService.cs](../../src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestCareChatService.cs)
- [src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestPortal.razor.cs](../../src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestPortal.razor.cs)
- [src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestPortalService.cs](../../src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestPortalService.cs)
- [src/AuraStay.Web/Features/Services/GuestCare/Chat/IChatMessageStore.cs](../../src/AuraStay.Web/Features/Services/GuestCare/Chat/IChatMessageStore.cs)
- [src/AuraStay.Web/Features/Services/GuestCare/Chat/SqlChatMessageStore.cs](../../src/AuraStay.Web/Features/Services/GuestCare/Chat/SqlChatMessageStore.cs)
- [src/AuraStay.Web/Features/Services/GuestCare/Models/GuestCareViews.cs](../../src/AuraStay.Web/Features/Services/GuestCare/Models/GuestCareViews.cs)
- [src/AuraStay.Web/Features/Services/GuestCare/Services/GuestCareCatalog.cs](../../src/AuraStay.Web/Features/Services/GuestCare/Services/GuestCareCatalog.cs)
- [src/AuraStay.Web/Features/Services/GuestCare/Services/GuestOrderService.cs](../../src/AuraStay.Web/Features/Services/GuestCare/Services/GuestOrderService.cs)
- [src/AuraStay.Web/Features/Services/GuestCare/Services/GuestOrderStore.cs](../../src/AuraStay.Web/Features/Services/GuestCare/Services/GuestOrderStore.cs)
- [src/AuraStay.Web/Features/Services/GuestCare/Services/ServiceOrderMapping.cs](../../src/AuraStay.Web/Features/Services/GuestCare/Services/ServiceOrderMapping.cs)
- [src/AuraStay.Web/Features/Services/GuestCare/Services/ServiceOrderRules.cs](../../src/AuraStay.Web/Features/Services/GuestCare/Services/ServiceOrderRules.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/guest-care.md)

[Volver al índice](README.md)

## Registrar pedido y responsables · 29 de diciembre de 2026

- **Un solo botón.** «Registrar pedido / llamada» y «Cargar servicio» hacían lo mismo. Queda «Registrar pedido», para lo que se pide por teléfono o en recepción.
- **Lo pedido por teléfono no entra al chat** ni aparece en el portal como mensaje. En el chat quedan solo los pedidos que el huésped hizo desde su portal.
- **Responsable por área:** al registrar, o después en el detalle, se elige quién se hace cargo de cada área. Puede quedar sin asignar.
- A esa persona le llega un aviso con su parte, aunque su perfil no abra Atención al huésped. Quien se asigna a sí mismo no se avisa.
- Entregado o cancelado, el responsable ya no cambia.
