# Insumos, compras y conteos

Administrar artículos de almacén, entradas, salidas y compras; capturar conteos físicos con historial y hoja imprimible.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/hospitality/supplies` | [src/AuraStay.Web/Features/Hospitality/Supplies/Supplies.razor](../../src/AuraStay.Web/Features/Hospitality/Supplies/Supplies.razor) |
| `/hospitality/inventario/insumos` | [src/AuraStay.Web/Features/Hospitality/Supplies/Supplies.razor](../../src/AuraStay.Web/Features/Hospitality/Supplies/Supplies.razor) |

`ViewUnits`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

ops.SupplyItems, ops.SupplyMovements, ops.SupplyCounts y ops.SupplyCountLines; las compras en efectivo se integran con caja.

Conteos y caja ya están conectados a SQL; las notas históricas sobre mocks no describen el estado actual. Un conteo imprimible no demuestra la impresión física.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Dar de alta un insumo | Se valida SKU, unidad, categoría y niveles de inventario. |
| 2 | Registrar entrada, salida o compra | Se actualiza existencia con control de versión y queda el movimiento. |
| 3 | Aplicar conteo físico | Se guardan cantidades y diferencias con su historial en SQL. |
| 4 | Pagar una compra en efectivo | La salida se refleja en la caja correspondiente sin duplicarse. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Usar artículos con existencias altas, bajas y agotadas, y simular cambios de versión concurrentes. |
| UAT | Preparar catálogo y turno de aceptación; contrastar compras, existencia y efectivo esperado. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Hospitality/SupplyTests.cs](../../tests/AuraStay.Tests/Hospitality/SupplyTests.cs)
- [tests/AuraStay.Tests/Hospitality/SupplyRulesTests.cs](../../tests/AuraStay.Tests/Hospitality/SupplyRulesTests.cs)
- [tests/AuraStay.Tests/Hospitality/SupplyPurchaseTests.cs](../../tests/AuraStay.Tests/Hospitality/SupplyPurchaseTests.cs)
- [tests/AuraStay.Tests/Hospitality/SupplyCountTests.cs](../../tests/AuraStay.Tests/Hospitality/SupplyCountTests.cs)
- [tests/AuraStay.Tests/Hospitality/SupplyCountStoreSqlTests.cs](../../tests/AuraStay.Tests/Hospitality/SupplyCountStoreSqlTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Hospitality/Supplies](../../src/AuraStay.Web/Features/Hospitality/Supplies)
- [src/AuraStay.Web/Features/Hospitality/Supplies/Services/SupplyCountService.cs](../../src/AuraStay.Web/Features/Hospitality/Supplies/Services/SupplyCountService.cs)
- [src/AuraStay.Web/Features/Hospitality/Supplies/Services/SupplyCountStore.cs](../../src/AuraStay.Web/Features/Hospitality/Supplies/Services/SupplyCountStore.cs)
- [src/AuraStay.Web/Features/Hospitality/Supplies/Services/SupplyMockService.Counts.cs](../../src/AuraStay.Web/Features/Hospitality/Supplies/Services/SupplyMockService.Counts.cs)
- [src/AuraStay.Web/Features/Hospitality/Supplies/Services/SupplyRules.cs](../../src/AuraStay.Web/Features/Hospitality/Supplies/Services/SupplyRules.cs)
- [src/AuraStay.Web/Features/Hospitality/Supplies/Services/SupplyService.cs](../../src/AuraStay.Web/Features/Hospitality/Supplies/Services/SupplyService.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/supplies.md)

[Volver al índice](README.md)
