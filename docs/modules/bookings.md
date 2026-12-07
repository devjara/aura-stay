# Reservaciones y padrón activo

Crear y operar reservas, huéspedes y acompañantes; conservar la cotización aceptada, gestionar estados, cargos de servicios y exportar el padrón activo.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/hospitality/bookings` | [src/AuraStay.Web/Features/Hospitality/Bookings/Bookings.razor](../../src/AuraStay.Web/Features/Hospitality/Bookings/Bookings.razor) |
| `/hospitality/reservas` | [src/AuraStay.Web/Features/Hospitality/Bookings/Bookings.razor](../../src/AuraStay.Web/Features/Hospitality/Bookings/Bookings.razor) |

`ViewBookings`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

core.Bookings, core.Guests, core.BookingGuests, core.BookingNightlyRates, core.BookingAddons y core.BookingStatusHistory; pagos y servicios alimentan el folio.

Las noches y precios quedan como snapshot al guardar. El PIN del portal no acredita identidad. Offline se retiró y no forma parte de esta entrega.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Cotizar y guardar una reserva | Se verifican disponibilidad y precios; si cambiaron las tarifas se ofrece recotizar antes de confirmar. |
| 2 | Registrar acompañantes | El padrón mantiene los datos capturados y valida la importación de hojas admitidas. |
| 3 | Cambiar estado o pactar horarios | Se aplican transiciones válidas y se distinguen horarios pactados de la política de la casa. |
| 4 | Consultar cargos o exportar padrón CSV | Los cargos se ligan al pedido y el CSV contiene reservas activas; no es un modo offline. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Usar reservas solapadas y periodos con reglas de tarifa distintas para comprobar rechazo y recotización. |
| UAT | Preparar unidad, políticas, cupón y extras propios de UAT; confirmar recarga y folio con otra sesión. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Bookings/BookingCreateSqlTests.cs](../../tests/AuraStay.Tests/Bookings/BookingCreateSqlTests.cs)
- [tests/AuraStay.Tests/Bookings/BookingMappingTests.cs](../../tests/AuraStay.Tests/Bookings/BookingMappingTests.cs)
- [tests/AuraStay.Tests/Bookings/BookingQuoteTests.cs](../../tests/AuraStay.Tests/Bookings/BookingQuoteTests.cs)
- [tests/AuraStay.Tests/Bookings/BookingMockServiceTests.cs](../../tests/AuraStay.Tests/Bookings/BookingMockServiceTests.cs)
- [tests/AuraStay.Tests/Bookings/CompanionSheetTests.cs](../../tests/AuraStay.Tests/Bookings/CompanionSheetTests.cs)
- [tests/AuraStay.Tests/Bookings/ActiveBookingsExportTests.cs](../../tests/AuraStay.Tests/Bookings/ActiveBookingsExportTests.cs)
- [tests/AuraStay.Tests/Bookings/StayTimeTests.cs](../../tests/AuraStay.Tests/Bookings/StayTimeTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Hospitality/Bookings](../../src/AuraStay.Web/Features/Hospitality/Bookings)
- [src/AuraStay.Web/Features/Hospitality/Bookings/Services/ActiveBookingsExport.cs](../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/ActiveBookingsExport.cs)
- [src/AuraStay.Web/Features/Hospitality/Bookings/Services/BookingLifecycle.cs](../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/BookingLifecycle.cs)
- [src/AuraStay.Web/Features/Hospitality/Bookings/Services/BookingMapping.cs](../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/BookingMapping.cs)
- [src/AuraStay.Web/Features/Hospitality/Bookings/Services/BookingPricing.cs](../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/BookingPricing.cs)
- [src/AuraStay.Web/Features/Hospitality/Bookings/Services/BookingQuoteEngine.cs](../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/BookingQuoteEngine.cs)
- [src/AuraStay.Web/Features/Hospitality/Bookings/Services/BookingService.cs](../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/BookingService.cs)
- [src/AuraStay.Web/Features/Hospitality/Bookings/Services/CompanionSheet.cs](../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/CompanionSheet.cs)
- [src/AuraStay.Web/Features/Hospitality/Bookings/Services/IBookingStore.cs](../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/IBookingStore.cs)
- [src/AuraStay.Web/Features/Hospitality/Bookings/Services/QuoteOutdatedException.cs](../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/QuoteOutdatedException.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/bookings.md)

[Volver al índice](README.md)
