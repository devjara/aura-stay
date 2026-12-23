# Notificaciones y campana

Consultar avisos, configurar reglas por evento y canales, administrar destinos webhook y revisar sus entregas; la campana conduce al contexto del aviso.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/notifications` | [src/AuraStay.Web/Features/Notifications/Center/NotificationCenter.razor](../../src/AuraStay.Web/Features/Notifications/Center/NotificationCenter.razor) |
| `/configuration/notifications` | [src/AuraStay.Web/Features/Notifications/Center/NotificationCenter.razor](../../src/AuraStay.Web/Features/Notifications/Center/NotificationCenter.razor) |

`ViewNotifications`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

notify.Notifications, notify.EventRules, notify.WebhookEndpoints, notify.WebhookSubscriptions y notify.WebhookDeliveries; WebhookSender realiza envíos firmados.

El canal correo guarda una fila pendiente: no hay emisor configurado. No todos los eventos del catálogo están conectados automáticamente: lo están los de Atención al huésped, Housekeeping, insumos, objetos perdidos, reservas de mesa e iCal, y el botón Probar. Faltan los de reservas de alojamiento, pagos, eventos privados, unidad lista y equipaje. La campana usa un contexto propio para evitar operaciones simultáneas sobre el contexto de la página.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Consultar o marcar un aviso | La lectura y el estado se guardan por propiedad. |
| 2 | Cambiar canales de una regla | Las selecciones se persisten y se usan al publicar ese evento. |
| 3 | Probar un webhook | Se realiza la entrega real al destino configurado y se conserva su resultado. |
| 4 | Abrir campana de chat, pedido o iCal | Se navega al hilo, pedido o feed exacto cuando el aviso dispone de ese contexto. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Usar destinos controlados y eventos de prueba; revisar historial y firma sin enviar datos a receptores ajenos. |
| UAT | Configurar destinos exclusivos de aceptación y comprobar conectividad saliente y enlaces desde la campana. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Notifications/NotificationCenterTests.cs](../../tests/AuraStay.Tests/Notifications/NotificationCenterTests.cs)
- [tests/AuraStay.Tests/Notifications/NotificationRulesTests.cs](../../tests/AuraStay.Tests/Notifications/NotificationRulesTests.cs)
- [tests/AuraStay.Tests/Services/GuestCareAlertsTests.cs](../../tests/AuraStay.Tests/Services/GuestCareAlertsTests.cs)
- [tests/AuraStay.Tests/IcalSync/IcalSyncSqlTests.cs](../../tests/AuraStay.Tests/IcalSync/IcalSyncSqlTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Notifications/Center](../../src/AuraStay.Web/Features/Notifications/Center)
- [src/AuraStay.Web/Features/Notifications/Center/Services/NotificationCatalog.cs](../../src/AuraStay.Web/Features/Notifications/Center/Services/NotificationCatalog.cs)
- [src/AuraStay.Web/Features/Notifications/Center/Services/NotificationCenterService.cs](../../src/AuraStay.Web/Features/Notifications/Center/Services/NotificationCenterService.cs)
- [src/AuraStay.Web/Features/Notifications/Center/Services/NotificationRules.cs](../../src/AuraStay.Web/Features/Notifications/Center/Services/NotificationRules.cs)
- [src/AuraStay.Web/Features/Notifications/Center/Services/WebhookSender.cs](../../src/AuraStay.Web/Features/Notifications/Center/Services/WebhookSender.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/notifications.md)

[Volver al índice](README.md)
