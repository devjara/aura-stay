# Sincronización iCal

Importar ocupación de calendarios externos como bloqueos y exportar un calendario de unidad mediante enlace con token.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/operation/ical-sync` | [src/AuraStay.Web/Features/Hospitality/IcalSync/IcalSync.razor](../../src/AuraStay.Web/Features/Hospitality/IcalSync/IcalSync.razor) |
| `/hospitality/ical-sync` (compatibilidad) | Misma página |

`ViewIcal`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

La exportación pública usa `/api/ical/{unitId:guid}/{token}.ics`, registrada en [Program.cs](../../src/AuraStay.Web/Program.cs); el token determina el acceso al calendario de esa unidad.

core.IcalFeeds, core.ManualBlocks y tokens de exportación de core.Units; IcalFeedSync realiza la descarga y IcalAlerts informa los resultados.

iCal representa ocupación, no una integración de tarifas con OTA. Los enlaces de exportación contienen un secreto. Los fallos no deben inventar una sincronización correcta.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Registrar y probar un feed | Se valida el destino y se informa el resultado real de acceso al calendario. |
| 2 | Sincronizar o reintentar un fallo | Se reemplazan los bloqueos importados conforme al contenido válido y se informa el estado. |
| 3 | Copiar el enlace de exportación | La unidad dispone de un calendario .ics protegido por token. |
| 4 | Rotar token | El enlace anterior deja de servir como acceso vigente. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | La sincronización automática viene desactivada; usar una fuente controlada para el recorrido manual. |
| UAT | La sincronización automática está habilitada por defecto: revisión cada cinco minutos de feeds con al menos quince minutos sin sincronizar. Confirmar acceso saliente desde el servidor. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/IcalSync/IcalCalendarTests.cs](../../tests/AuraStay.Tests/IcalSync/IcalCalendarTests.cs)
- [tests/AuraStay.Tests/IcalSync/IcalSyncSqlTests.cs](../../tests/AuraStay.Tests/IcalSync/IcalSyncSqlTests.cs)
- [tests/AuraStay.Tests/IcalSync/IcalFrontendTests.cs](../../tests/AuraStay.Tests/IcalSync/IcalFrontendTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Hospitality/IcalSync](../../src/AuraStay.Web/Features/Hospitality/IcalSync)
- [src/AuraStay.Web/Features/Hospitality/IcalSync/Services/IcalAlerts.cs](../../src/AuraStay.Web/Features/Hospitality/IcalSync/Services/IcalAlerts.cs)
- [src/AuraStay.Web/Features/Hospitality/IcalSync/Services/IcalAutoSyncService.cs](../../src/AuraStay.Web/Features/Hospitality/IcalSync/Services/IcalAutoSyncService.cs)
- [src/AuraStay.Web/Features/Hospitality/IcalSync/Services/IcalCalendar.cs](../../src/AuraStay.Web/Features/Hospitality/IcalSync/Services/IcalCalendar.cs)
- [src/AuraStay.Web/Features/Hospitality/IcalSync/Services/IcalFeedSync.cs](../../src/AuraStay.Web/Features/Hospitality/IcalSync/Services/IcalFeedSync.cs)
- [src/AuraStay.Web/Features/Hospitality/IcalSync/Services/IcalSyncService.cs](../../src/AuraStay.Web/Features/Hospitality/IcalSync/Services/IcalSyncService.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/ical-sync.md)

[Volver al índice](README.md)
