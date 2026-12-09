# Panel de inicio · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/dashboard.md).

## Código

### [`Features/Dashboard/Services/DashboardService.cs`](../../../src/AuraStay.Web/Features/Dashboard/Services/DashboardService.cs)

#### `DashboardService`

Una sola llamada, `GetAsync`, para toda la pantalla. Lo que ya tenía dueño se pide a su servicio y no se vuelve a calcular: ingresos a `ReportingService` (los mismos números que Reportes), avisos a `NotificationCenterService.GetBellAsync`, equipaje a `LuggageService.KpisAsync`, insumos a `SupplyService.GetSnapshotAsync` (la regla de mínimo es `SupplyItemCard.Low`) y caja a `CashShiftService.GetSnapshotAsync`. Recepción, semana, atención al huésped y objetos perdidos son consultas propias y ligeras.

Esos servicios se piden a `IServiceProvider` y solo cuando el usuario tiene permiso del bloque: así no se construye, por ejemplo, la caja para quien no la puede ver.

Las consultas propias filtran por `PropertyId` de forma explícita, además del filtro global, y usan un contexto propio de `IDbContextFactory`.

#### `DashboardService.GetAsync()`

Los bloques se leen uno tras otro, no con `Task.WhenAll`: varios de los servicios reutilizados comparten el `AppDbContext` del circuito, y EF Core no admite dos consultas a la vez sobre el mismo contexto.

El permiso de cada bloque se comprueba con `IAuthorizationService` y las políticas `module:<módulo>:view`. Esas políticas ya miran si la propiedad contrató el módulo (`ModuleAccessHandler`), así que un módulo no contratado tampoco sale.

#### `DashboardService.SafeAsync()`

Solo envuelve los bloques que dependen de otro servicio. Si uno falla (una caja sin datos, un servicio no registrado), se registra con `LogError` y su tarjeta no sale.

#### `DashboardService.Today`

El reloj local del servidor, igual que Reportes (`DateTime.Now`) y Caja. La propiedad todavía no tiene zona horaria propia.

## Pruebas

### [`tests/Dashboard/DashboardServiceSqlTests.cs`](../../../tests/AuraStay.Tests/Dashboard/DashboardServiceSqlTests.cs)

Trabajan sobre un día a 300 días de hoy, fuera del rango de los datos de prueba (−60/+75 días), y borran sus reservas y bloqueos al terminar. El `IAuthorizationService` de prueba deja pasar solo las políticas que cada prueba nombra.

`A_failing_block_does_not_take_the_dashboard_down` da permiso de Equipaje sin registrar `LuggageService`: el bloque falla y el resto sale.
