# Cupones promocionales

Administrar códigos promocionales y sus límites de aplicación para cotizaciones y reservas.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/hospitality/promo-codes` | [src/AuraStay.Web/Features/Hospitality/Coupons/Coupons.razor](../../src/AuraStay.Web/Features/Hospitality/Coupons/Coupons.razor) |

`ViewPricing`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

core.PromoCodes; CouponService resuelve vigencia, condiciones y usos con las reservas asociadas.

No basta que el texto del código exista: el servicio determina si es canjeable. El descuento contratado se conserva en el folio.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Crear o modificar un cupón | Se normaliza el código y se validan sus condiciones. |
| 2 | Aplicar un código a la estancia | La cotización comprueba vigencia y restricciones antes del descuento. |
| 3 | Pausar o limitar usos | Un cupón no elegible deja de ofrecer un descuento válido. |
| 4 | Consultar sus reservas | Se muestran los usos asociados y sus indicadores. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Usar códigos válidos, vencidos y con límites para contrastar el resultado. |
| UAT | Crear un código exclusivo de aceptación y revisar su uso en una reserva propia. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Bookings/BookingMockServiceTests.cs](../../tests/AuraStay.Tests/Bookings/BookingMockServiceTests.cs)
- [tests/AuraStay.Tests/Bookings/BookingQuoteTests.cs](../../tests/AuraStay.Tests/Bookings/BookingQuoteTests.cs)
- [tests/AuraStay.Tests/Bookings/BookingMappingTests.cs](../../tests/AuraStay.Tests/Bookings/BookingMappingTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Hospitality/Coupons](../../src/AuraStay.Web/Features/Hospitality/Coupons)
- [src/AuraStay.Web/Features/Hospitality/Coupons/Services/CouponService.cs](../../src/AuraStay.Web/Features/Hospitality/Coupons/Services/CouponService.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/coupons.md)

[Volver al índice](README.md)
