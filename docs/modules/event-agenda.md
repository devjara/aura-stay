# Agenda de actividades

Organizar actividades de la propiedad, sus fechas, ubicación, capacidad y publicación mediante agenda semanal y formularios.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/events/agenda` | [src/AuraStay.Web/Features/Events/Agenda/Agenda.razor](../../src/AuraStay.Web/Features/Events/Agenda/Agenda.razor) |

`ViewEvents`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

events.ResortActivities; AgendaService expande las fechas de una actividad repetida y guarda las filas.

La agenda del panel no define por sí sola el destino de la placa pública /guest/agenda. Una actividad publicada no implica que todas las futuras pieles públicas estén implementadas.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Crear una actividad con horario y lugar | Se valida y queda disponible en la agenda de la propiedad. |
| 2 | Definir repetición | Se generan las fechas admitidas por la regla del formulario. |
| 3 | Duplicar o editar | Se conserva la información de la actividad y se validan los nuevos valores. |
| 4 | Publicar, despublicar o eliminar | El estado persiste y los filtros reflejan el cambio. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Usar actividades de ejemplo para comprobar semanas, filtros y repetición. |
| UAT | Crear una actividad propia del negocio y confirmar persistencia en otra sesión; no esperar la semilla de dev. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Events/AgendaTests.cs](../../tests/AuraStay.Tests/Events/AgendaTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Events/Agenda](../../src/AuraStay.Web/Features/Events/Agenda)
- [src/AuraStay.Web/Features/Events/Agenda/Services/AgendaService.cs](../../src/AuraStay.Web/Features/Events/Agenda/Services/AgendaService.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/event-agenda.md)

[Volver al índice](README.md)
