# Simulador de precios

Simular una estancia con los catálogos y políticas guardados, mostrando noches, descuentos, extras, impuestos y anticipo.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/hospitality/pricing` | [src/AuraStay.Web/Features/Hospitality/Pricing/PricingEngine.razor](../../src/AuraStay.Web/Features/Hospitality/Pricing/PricingEngine.razor) |

`ViewPricing`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

PricingCatalog lee unidades, reglas, cupones, extras y políticas; BookingQuoteEngine realiza la cotización compartida con Reservas.

Simular no crea una reserva ni bloquea inventario. El guardado posterior valida de nuevo precios y disponibilidad.

Unidad permite elegir únicamente unidades del catálogo. «Selecciona una unidad…»
es una indicación no seleccionable; si no hay unidades, el selector está deshabilitado.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Elegir unidad, fechas y ocupación | Se calcula una estancia válida con desglose por noche. |
| 2 | Aplicar cupón o descuento de estancia larga | Se respeta la política y se muestran los importes calculados. |
| 3 | Agregar extras | Se actualizan subtotal, impuestos, total y anticipo según sus reglas. |
| 4 | Copiar resumen de cotización | Se comparte el resultado visible de la simulación. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Comparar el resultado con el alta de Reservas usando los mismos datos. |
| UAT | Configurar primero tarifas e impuestos del negocio y repetir la comparación con Reservas. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Pricing/PricingSimulatorTests.cs](../../tests/AuraStay.Tests/Pricing/PricingSimulatorTests.cs)
- [tests/AuraStay.Tests/Bookings/BookingQuoteTests.cs](../../tests/AuraStay.Tests/Bookings/BookingQuoteTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Hospitality/Pricing](../../src/AuraStay.Web/Features/Hospitality/Pricing)
- [src/AuraStay.Web/Features/Hospitality/Pricing/Services/PricingCatalog.cs](../../src/AuraStay.Web/Features/Hospitality/Pricing/Services/PricingCatalog.cs)
- [src/AuraStay.Web/Features/Hospitality/Pricing/Services/PricingSimulator.cs](../../src/AuraStay.Web/Features/Hospitality/Pricing/Services/PricingSimulator.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/pricing.md)

[Volver al índice](README.md)
