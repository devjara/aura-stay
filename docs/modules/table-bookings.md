# Reservas de mesa

Agendar comensales por restaurante y horario, consultar capacidad y gestionar estados de la reserva de mesa.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/restaurant/table-bookings` | [src/AuraStay.Web/Features/Restaurant/TableBookings/TableBookings.razor](../../src/AuraStay.Web/Features/Restaurant/TableBookings/TableBookings.razor) |

`ViewRestaurant`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

restaurant.RestaurantReservations; los restaurantes y horarios se comparten con el módulo de cartas.

Las mesas consumen el catálogo real de restaurantes. Una reserva de mesa no es una reserva de alojamiento ni un cobro de consumo.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Elegir restaurante, fecha y hora | El calendario tacha los días pasados y los que no abre; el reloj enseña las horas de cada servicio con su cupo, y apagados los servicios que ese restaurante no da. Se puede elegir cualquier minuto. |
| 2 | Guardar una reserva de mesa | El botón queda apagado y el pie dice qué falta. Se validan día, hora, cupo, nombre, teléfono y correo, en la ventana y al guardar. |
| 3 | Asociar una estancia disponible | Se usa una estancia real ofrecida por el servicio para la fecha. |
| 4 | Cambiar estado | Se permiten las transiciones admitidas y se actualizan ocupación e indicadores. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Probar días cerrados, horarios fuera de turno y cupos completos. |
| UAT | Configurar primero restaurante y horarios; crear reservas propias y contrastar capacidad restante. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Restaurant/TableBookingTests.cs](../../tests/AuraStay.Tests/Restaurant/TableBookingTests.cs)
- [tests/AuraStay.Tests/Restaurant/RestaurantSqlTests.cs](../../tests/AuraStay.Tests/Restaurant/RestaurantSqlTests.cs)
- [tests/AuraStay.Tests/Restaurant/RestaurantReadOnlyRenderingTests.cs](../../tests/AuraStay.Tests/Restaurant/RestaurantReadOnlyRenderingTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Restaurant/TableBookings](../../src/AuraStay.Web/Features/Restaurant/TableBookings)
- [src/AuraStay.Web/Features/Restaurant/TableBookings/Services/TableBookingRules.cs](../../src/AuraStay.Web/Features/Restaurant/TableBookings/Services/TableBookingRules.cs)
- [src/AuraStay.Web/Features/Restaurant/TableBookings/Services/TableBookingService.cs](../../src/AuraStay.Web/Features/Restaurant/TableBookings/Services/TableBookingService.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/table-bookings.md)

[Volver al índice](README.md)
