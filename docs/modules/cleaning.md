# Limpieza

Saber qué unidades faltan por limpiar y marcarlas como listas.

## Rutas y acceso

No tiene página propia. Aparece en:

| Dónde | Qué se hace |
|---|---|
| Inicio, pestaña Limpieza (`/?vista=limpieza`) | Ver las unidades de hoy y marcarlas |
| Inicio, pestaña Reservas | Etiqueta «Por limpiar», «Limpiando» o «Lista», solo hoy |
| Registrar Check-in, en Reservas o Disponibilidad | Aviso si la unidad no está lista; se puede continuar |

El permiso es **Limpieza de unidades**, en Usuarios y roles. Ver permite consultar; editar, marcar. Recepción y Housekeeping nacen con edición. Un perfil que solo tiene Limpieza abre Inicio directamente en su pestaña. El módulo se puede marcar como «No se usa».

## Datos y reglas funcionales

`ops.UnitCleanings`, una fila por limpieza.

- Registrar el Check-out deja la unidad «Por limpiar».
- «Empezar» es opcional: se puede marcar lista directamente.
- «Volver a limpiar» devuelve una unidad lista a pendiente.
- «Deshacer» revierte el último cambio propio, si nadie tocó la unidad después.
- Se guarda quién empezó y quién terminó. No se asignan unidades a personas.
- La pestaña enseña cuántas personas llegan, a qué hora y las peticiones de la reserva. Ni nombre, ni folio, ni saldo.
- Al quedar lista se avisa (`ops.unit_ready`) un minuto después, para que Deshacer llegue a tiempo.

## Casos de uso

Describen el comportamiento y sirven como lista de aceptación; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Registrar un Check-out | La unidad pasa a «Por limpiar» en las dos pestañas. |
| 2 | Empezar y marcar lista | Reservas dice «Lista para reservar» y Recepción recibe el aviso. |
| 3 | Marcar lista por error y deshacer | Vuelve al paso anterior y no sale ningún aviso. |
| 4 | Registrar una llegada en una unidad pendiente | Un aviso pregunta si se continúa. |
| 5 | Dos personas marcan la misma unidad | La segunda lee que alguien se adelantó. |
