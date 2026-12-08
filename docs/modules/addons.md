# Extras y servicios premium de la reserva

Administrar extras que se contratan dentro de una reservación, con precio y modalidad de cobro.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/hospitality/addons` | [src/AuraStay.Web/Features/Hospitality/Addons/Addons.razor](../../src/AuraStay.Web/Features/Hospitality/Addons/Addons.razor) |

`ViewPricing`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

core.Addons; al contratar se conserva el snapshot en core.BookingAddons.

Este catálogo es distinto del catálogo de pedidos del portal. Cambiar su precio no modifica el snapshot de reservas guardadas.

Los avisos de acciones desaparecen automáticamente a los 7 segundos. Cada
mensaje nuevo reinicia el plazo y también se pueden cerrar manualmente.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Crear o editar un extra | Se validan nombre, precio y modalidad de cobro. |
| 2 | Cambiar disponibilidad | Los selectores de contratación reflejan el catálogo vigente. |
| 3 | Filtrar el catálogo | La búsqueda y la modalidad limitan los resultados. |
| 4 | Contratarlo al reservar | El cálculo respeta cantidad y modalidad y guarda el precio contratado. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Probar modalidades de cobro y cantidades con las reservas de ejemplo. |
| UAT | Crear extras de aceptación propios y verificar su desglose en una reserva nueva. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Addons/AddonModelTests.cs](../../tests/AuraStay.Tests/Addons/AddonModelTests.cs)
- [tests/AuraStay.Tests/Addons/AddonFilterTests.cs](../../tests/AuraStay.Tests/Addons/AddonFilterTests.cs)
- [tests/AuraStay.Tests/Bookings/BookingQuoteTests.cs](../../tests/AuraStay.Tests/Bookings/BookingQuoteTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Hospitality/Addons](../../src/AuraStay.Web/Features/Hospitality/Addons)
- [src/AuraStay.Web/Features/Hospitality/Addons/Services/AddonService.cs](../../src/AuraStay.Web/Features/Hospitality/Addons/Services/AddonService.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/addons.md)

[Volver al índice](README.md)
