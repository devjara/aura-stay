# Bloqueos manuales

Retirar de venta una o varias unidades durante un intervalo por mantenimiento u otros motivos operativos.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/hospitality/manual-blocks` | [src/AuraStay.Web/Features/Hospitality/ManualBlocks/ManualBlocks.razor](../../src/AuraStay.Web/Features/Hospitality/ManualBlocks/ManualBlocks.razor) |

`ViewBookings`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

core.ManualBlocks; ManualBlockService y ManualBlockStore validan y persisten por propiedad.

Los bloqueos importados por iCal se gestionan desde su integración; no se presentan como bloqueos manuales editables.

Al crear o editar, el selector de fechas muestra puntos en las noches ocupadas
por reservas, bloqueos y retenciones web de las unidades elegidas. No permite
guardar un intervalo que los cruce. Una sola noche libre entre dos reservas
sí puede bloquearse: la fecha final indica liberación y no cuenta como noche
ocupada por el nuevo bloqueo. Al seleccionar varias unidades, todas deben estar
libres durante el periodo. El bloqueo que se edita no choca consigo mismo.

La disponibilidad se consulta al abrir el formulario y puede actualizarse con
«Actualizar disponibilidad». Si la consulta falla, se impide guardar hasta
recuperarla. El servidor vuelve a verificar los conflictos al guardar.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Crear un bloqueo individual o por lote | Se validan unidades, intervalo y motivo antes de guardar. |
| 2 | Consultar vigentes e históricos | Los filtros distinguen alcance y fase del bloqueo. |
| 3 | Liberar un bloqueo | Se ajusta o retira según sus fechas, conservando el sentido de las noches pasadas. |
| 4 | Intentar un intervalo inválido o conflictivo | El servicio rechaza la operación sin dejar un lote parcial. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Comprobar lotes con unidades libres y ocupadas, y fechas pasadas y futuras. |
| UAT | Crear un bloqueo de aceptación y contrastar que deje de ofrecerse la noche en Disponibilidad y Reservas. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/ManualBlocks/ManualBlockStoreSqlTests.cs](../../tests/AuraStay.Tests/ManualBlocks/ManualBlockStoreSqlTests.cs)
- [tests/AuraStay.Tests/ManualBlocks/ManualBlockRulesTests.cs](../../tests/AuraStay.Tests/ManualBlocks/ManualBlockRulesTests.cs)
- [tests/AuraStay.Tests/ManualBlocks/ManualBlockModelTests.cs](../../tests/AuraStay.Tests/ManualBlocks/ManualBlockModelTests.cs)
- [tests/AuraStay.Tests/ManualBlocks/ManualBlockFilterTests.cs](../../tests/AuraStay.Tests/ManualBlocks/ManualBlockFilterTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Hospitality/ManualBlocks](../../src/AuraStay.Web/Features/Hospitality/ManualBlocks)
- [src/AuraStay.Web/Features/Hospitality/ManualBlocks/Services/ManualBlockRules.cs](../../src/AuraStay.Web/Features/Hospitality/ManualBlocks/Services/ManualBlockRules.cs)
- [src/AuraStay.Web/Features/Hospitality/ManualBlocks/Services/ManualBlockService.cs](../../src/AuraStay.Web/Features/Hospitality/ManualBlocks/Services/ManualBlockService.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/manual-blocks.md)

[Volver al índice](README.md)
