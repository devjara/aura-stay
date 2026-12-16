# KPI, reportes y metas

Consultar métricas financieras y operativas por periodo, canales y categorías; revisar gráficas y reportes y administrar metas del personal.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/operation/reporting` | [src/AuraStay.Web/Features/Hospitality/Reporting/Reports.razor](../../src/AuraStay.Web/Features/Hospitality/Reporting/Reports.razor) |
| `/hospitality/reporting` (compatibilidad) | Misma página |
| `/operacion/reportes` | [src/AuraStay.Web/Features/Hospitality/Reporting/Reports.razor](../../src/AuraStay.Web/Features/Hospitality/Reporting/Reports.razor) |

`ViewReports`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

ReportingService consulta reservas, unidades y pagos; StaffGoalStore persiste ops.StaffGoals y ops.StaffGoalNotes.

Las metas del personal son distintas de las gráficas de propiedad. Nadie administra sus propias metas salvo Admin o SuperAdmin. El permiso de consulta no habilita edición.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Cambiar periodo y filtros | Indicadores, series y comparaciones usan el mismo alcance de datos. |
| 2 | Consultar detalle o exportación disponible | Las cifras corresponden al conjunto filtrado, con formato monetario coherente. |
| 3 | Asignar metas o registrar avance | Se validan métrica, objetivo y permisos sobre esa persona. |
| 4 | Consultar notas privadas o área | Solo Admin o SuperAdmin administra esos datos. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Usar periodos con y sin movimientos y distintas categorías para verificar divisiones y comparaciones. |
| UAT | Registrar operaciones de aceptación y contrastar indicadores contra sus folios; crear metas para usuarios reales de UAT. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Reporting/ReportModelTests.cs](../../tests/AuraStay.Tests/Reporting/ReportModelTests.cs)
- [tests/AuraStay.Tests/Reporting/ReportFilterTests.cs](../../tests/AuraStay.Tests/Reporting/ReportFilterTests.cs)
- [tests/AuraStay.Tests/Reporting/ReportingConcurrencySqlTests.cs](../../tests/AuraStay.Tests/Reporting/ReportingConcurrencySqlTests.cs)
- [tests/AuraStay.Tests/Reporting/TeamGoalsTests.cs](../../tests/AuraStay.Tests/Reporting/TeamGoalsTests.cs)
- [tests/AuraStay.Tests/Reporting/StaffGoalStoreSqlTests.cs](../../tests/AuraStay.Tests/Reporting/StaffGoalStoreSqlTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Hospitality/Reporting](../../src/AuraStay.Web/Features/Hospitality/Reporting)
- [src/AuraStay.Web/Features/Hospitality/Reporting/Services/ReportingService.cs](../../src/AuraStay.Web/Features/Hospitality/Reporting/Services/ReportingService.cs)
- [src/AuraStay.Web/Features/Hospitality/Reporting/Services/ReportWorkbook.cs](../../src/AuraStay.Web/Features/Hospitality/Reporting/Services/ReportWorkbook.cs)
- [src/AuraStay.Web/Features/Hospitality/Reporting/Services/StaffGoalService.cs](../../src/AuraStay.Web/Features/Hospitality/Reporting/Services/StaffGoalService.cs)
- [src/AuraStay.Web/Features/Hospitality/Reporting/Services/StaffGoalStore.cs](../../src/AuraStay.Web/Features/Hospitality/Reporting/Services/StaffGoalStore.cs)
- [src/AuraStay.Web/Features/Hospitality/Reporting/Services/TeamGoalsState.cs](../../src/AuraStay.Web/Features/Hospitality/Reporting/Services/TeamGoalsState.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/reporting.md)

[Volver al índice](README.md)
