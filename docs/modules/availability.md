# Disponibilidad y calendario

Consultar ocupación, reservas y bloqueos por unidad en calendario; navegar periodos y abrir el detalle o crear desde un segmento disponible.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/hospitality/availability` | [src/AuraStay.Web/Features/Hospitality/Availability/Availability.razor](../../src/AuraStay.Web/Features/Hospitality/Availability/Availability.razor) |

`ViewBookings`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

Reservas y bloqueos de core.Bookings y core.ManualBlocks, inventario de core.Units; AvailabilityService arma los datos de la vista.

La vista de calendario no sustituye la comprobación de concurrencia al guardar. La salida no ocupa otra noche.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Cambiar periodo o vista por unidad | La ventana de fechas y las barras se ajustan al rango solicitado. |
| 2 | Filtrar canales o unidades | Se muestran los segmentos correspondientes sin alterar las reservas. |
| 3 | Abrir un segmento | Se distingue reserva de bloqueo y se abre el detalle adecuado. |
| 4 | Crear desde una zona libre | La acción usa las fechas elegidas y el guardado vuelve a validar disponibilidad. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Usar estancias que cruzan los límites de la ventana y entradas el día de otra salida. |
| UAT | Preparar dos reservas y un bloqueo propios de UAT; contrastar el calendario con sus fechas guardadas. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Availability/AvailabilityDateWindowTests.cs](../../tests/AuraStay.Tests/Availability/AvailabilityDateWindowTests.cs)
- [tests/AuraStay.Tests/Availability/AvailabilityMockServiceTests.cs](../../tests/AuraStay.Tests/Availability/AvailabilityMockServiceTests.cs)
- [tests/AuraStay.Tests/Availability/TapeChartGeometryTests.cs](../../tests/AuraStay.Tests/Availability/TapeChartGeometryTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Hospitality/Availability](../../src/AuraStay.Web/Features/Hospitality/Availability)
- [src/AuraStay.Web/Features/Hospitality/Availability/Services/AvailabilityService.cs](../../src/AuraStay.Web/Features/Hospitality/Availability/Services/AvailabilityService.cs)
- [src/AuraStay.Web/Features/Hospitality/Availability/Services/ManualBlockStore.cs](../../src/AuraStay.Web/Features/Hospitality/Availability/Services/ManualBlockStore.cs)
- [src/AuraStay.Web/Features/Hospitality/Availability/Services/TapeChartBuilder.cs](../../src/AuraStay.Web/Features/Hospitality/Availability/Services/TapeChartBuilder.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/availability.md)

[Volver al índice](README.md)
