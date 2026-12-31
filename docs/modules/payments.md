# Pagos, reembolsos y caja

Registrar movimientos del folio, reembolsar con motivo y operar turnos, salidas de efectivo, arqueos X y cierres Z con comprobantes.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/operation/payments` | [src/AuraStay.Web/Features/Hospitality/Payments/Payments.razor](../../src/AuraStay.Web/Features/Hospitality/Payments/Payments.razor) |
| `/hospitality/payments` (compatibilidad) | Misma página |
| `/operacion/pagos` | [src/AuraStay.Web/Features/Hospitality/Payments/Payments.razor](../../src/AuraStay.Web/Features/Hospitality/Payments/Payments.razor) |

`ViewPayments`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

core.Payments con core.Bookings, restaurant.TableChecks y events.PrivateEventInquiries; ops.CashShifts, ops.CashOutflows, ops.CashCuts, ops.CashCutDenominations y ops.CashCutOutflows.

Las acciones críticas se autorizan en servidor. Un corte guardado es un snapshot. El comprobante incorpora marca y ancho 58/80 mm; no es CFDI. Falta validación física de impresora.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Registrar un pago a una reserva | El movimiento y el saldo quedan consistentes con método, importe y folio. |
| 2 | Reembolsar o consultar un cargo de servicio | Se conserva el vínculo y motivo; se exige el nivel de permiso correspondiente. |
| 3 | Abrir turno y registrar salida de efectivo | La caja calcula el efectivo esperado con movimientos persistidos. |
| 6 | Devolver el cobro de una mesa | Pide motivo y dos PIN; sale de la caja abierta y el historial de Servicio enseña lo devuelto. La propina no se devuelve. |
| 5 | Filtrar por «Restaurante · externos» | Salen los cobros a quien no se hospeda, con su cuenta, su restaurante y lo que consumió. |
| 4 | Guardar corte X o Z e imprimir | El corte conserva sus cifras y conteo; X mantiene abierto el turno, Z lo cierra. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Usar reservas de prueba y operaciones simultáneas para comprobar saldo y rechazo de duplicados. |
| UAT | Preparar caja y banco de aceptación; conciliar manualmente el efectivo esperado y contado sin mezclar movimientos de dev. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Payments/PaymentMovementTests.cs](../../tests/AuraStay.Tests/Payments/PaymentMovementTests.cs)
- [tests/AuraStay.Tests/Payments/PaymentFilterTests.cs](../../tests/AuraStay.Tests/Payments/PaymentFilterTests.cs)
- [tests/AuraStay.Tests/Payments/CashCutRulesTests.cs](../../tests/AuraStay.Tests/Payments/CashCutRulesTests.cs)
- [tests/AuraStay.Tests/Payments/CashShiftStoreSqlTests.cs](../../tests/AuraStay.Tests/Payments/CashShiftStoreSqlTests.cs)
- [tests/AuraStay.Tests/Services/GuestOrderStoreSqlTests.cs](../../tests/AuraStay.Tests/Services/GuestOrderStoreSqlTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

Las facturas tienen su propia sección: [Facturación](invoicing.md).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Hospitality/Payments](../../src/AuraStay.Web/Features/Hospitality/Payments)
- [src/AuraStay.Web/Features/Hospitality/Payments/Services/CashCutRules.cs](../../src/AuraStay.Web/Features/Hospitality/Payments/Services/CashCutRules.cs)
- [src/AuraStay.Web/Features/Hospitality/Payments/Services/CashShiftService.cs](../../src/AuraStay.Web/Features/Hospitality/Payments/Services/CashShiftService.cs)
- [src/AuraStay.Web/Features/Hospitality/Payments/Services/CashShiftStore.cs](../../src/AuraStay.Web/Features/Hospitality/Payments/Services/CashShiftStore.cs)
- [src/AuraStay.Web/Features/Hospitality/Payments/Services/PaymentService.cs](../../src/AuraStay.Web/Features/Hospitality/Payments/Services/PaymentService.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/payments.md)

[Volver al índice](README.md)
