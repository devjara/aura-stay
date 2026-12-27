# Solicitudes de eventos e invitados

Gestionar solicitudes de eventos privados, coordinadores, estados y padrón de invitados.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/events/leads` | [src/AuraStay.Web/Features/Events/Leads/Leads.razor](../../src/AuraStay.Web/Features/Events/Leads/Leads.razor) |

`ViewEvents`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

events.PrivateEventInquiries, InquiryGuests, InquiryUnits, InquiryTasks y EventTypeRules; los coordinadores proceden de usuarios de la propiedad.

- El total es la renta del lugar más el hospedaje de las unidades elegidas.
- Al confirmar, las unidades se apartan todas juntas. Si una ya está ocupada, no se confirma.
- Una solicitud nueva sin respuesta en 24 horas se marca como urgente.
- Las reglas (máximo de personas, música y depósito) son por tipo de evento. Avisan, no impiden.

El resumen para compartir no cotiza precios que no existan. Un teléfono no utilizable no debe producir un enlace.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Capturar una solicitud | Se validan contacto, fecha y asistentes antes de guardar. |
| 2 | Cambiar estado o coordinador | Se actualiza la solicitud dentro de la propiedad. |
| 3 | Consultar conflicto de boda | Se muestra el conflicto que devuelve el servicio, sin inventar disponibilidad. |
| 4 | Administrar invitados | Altas, cambios y bajas actualizan el padrón persistido. |
| 5 | Confirmar con unidades elegidas | Aparecen bloqueadas en Disponibilidad con el motivo Evento privado. |
| 6 | Registrar un anticipo en efectivo | Pide caja abierta y entra en su corte. |
| 7 | Quitar la confirmación | Las unidades vuelven a la venta. |
| 8 | Devolver un pago con dos PIN | Sale en la ficha con signo menos y el evento vuelve a deberlo. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Usar solicitudes con diferentes fechas y estados para comprobar filtros y conflictos. |
| UAT | Preparar coordinadores activos y solicitudes de aceptación; revisar que la propiedad no vea solicitudes ajenas. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Events/LeadTests.cs](../../tests/AuraStay.Tests/Events/LeadTests.cs)
- [tests/AuraStay.Tests/Events/EventGuestTests.cs](../../tests/AuraStay.Tests/Events/EventGuestTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Events/Leads](../../src/AuraStay.Web/Features/Events/Leads)
- [src/AuraStay.Web/Features/Events/Leads/Services/LeadService.cs](../../src/AuraStay.Web/Features/Events/Leads/Services/LeadService.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/event-leads.md)

[Volver al índice](README.md)
