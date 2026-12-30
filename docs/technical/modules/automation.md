# Automatización con n8n · notas técnicas

AuraStay decide y n8n entrega. Hacia fuera salen los eventos; hacia dentro, n8n solo consulta.

## `Features/Automation/BookingEventPublisher.cs`

- **Lee lo ya guardado en lugar de avisar desde cada pantalla.** Una reserva o un cobro se escriben desde varios servicios (reservas, pagos, pedidos del huésped). Enganchar cada uno dejaría huecos, y un n8n lento haría esperar a recepción.
- **Qué emite:** `booking.created` (solo si nace pendiente), `booking.confirmed`, `booking.cancelled`, `payment.received` y `payment.refunded`. Una reserva que nace confirmada emite solo `booking.confirmed`.
- **Solo cobros de una reserva.** Las cuentas y propinas del restaurante no emiten.
- **La primera pasada no emite nada:** apunta la hora en la fila `start`. Instalar esto no avisa de reservas viejas.
- **Recupera hasta 2 días** si la aplicación estuvo detenida.
- **Se apunta antes de emitir.** Dos pasadas a la vez no repiten. Si la emisión falla por la base, el apunte se borra y se intenta en la siguiente; en ese caso raro la campana puede mostrar el aviso dos veces.
- **`payment.received` usa la hora de registro** (`GuestEmailSender.RegisteredAt`), porque la fecha del cobro la elige quien lo captura.
- **El cuerpo lleva el nombre del huésped, no su correo ni su teléfono.**

El correo al equipo viene apagado para estos eventos: ocurren muchas veces al día y casi siempre los provoca el propio equipo.

## `Features/Automation/EventEmitter.cs`

Apunta y emite. Lo comparten los eventos de reservas y los del día: `OnceAsync` hace el trabajo una vez por evento y origen, y borra el apunte si falla.

## `Features/Automation/DailyEventPublisher.cs`

| Evento | Qué lleva | Cuándo no sale |
|---|---|---|
| `daily.summary` | Lo mismo que `/today`: llegadas, salidas, saldos y unidades libres | Sin unidades activas |
| `local.events` | Fechas fuertes con unidades libres: ferias anotadas y festivos, con unidad, fechas, precio de hoy, precio propuesto y máximo | Sin unidades libres en esas fechas o sin precio máximo |
| `nights.empty` | Noches vacías de Oportunidades: alojamiento, unidad, fechas, precio de hoy, precio propuesto, mínimo y motivo | Sin nada que ofrecer |

- **Una vez al día, desde las 8:00 hora local.** Si la aplicación estuvo detenida salen al arrancar, hasta las 14:00. Más tarde ya no: se espera al día siguiente.
- **`local.events` sale una vez por semana,** la primera mañana desde el lunes. Una feria anotada el miércoles sale el lunes siguiente. Los precios son los de Oportunidades: n8n no los calcula.
- **Quien se suscribe después de la hora** recibe el primero al día siguiente: el de hoy ya quedó apuntado.
- **`SourceOf`** saca el identificador de la propiedad y la fecha. Así dos pasadas del mismo día chocan en la clave de `PublishedEvents`, sin tabla nueva.
- **Las ofertas salen de `OpportunityRules`,** las mismas de la pantalla. Una unidad sin precio mínimo no se ofrece. Es una propuesta: el evento no cambia ningún precio.
- **Solo webhook por defecto.** Panel y correo se encienden en Notificaciones.
- **Corre sin sesión.** `OpportunityService.InputAsync` y `EventQuote.RulesAsync` saltan los filtros globales y filtran por `propertyId` y por unidad no borrada.
- **El resumen lleva el nombre del huésped,** no su correo ni su teléfono.

## `Features/Automation/ReminderPublisher.cs`

Avisos con plazo. Corre dentro de la pasada de la mañana, con el mismo horario.

| Evento | Cuándo sale | Se repite |
|---|---|---|
| `events.private`, etapa `waiting` | Una solicitud en Nuevas lleva 24 horas o más, y menos de 7 días | No |
| `events.private`, etapa `upcoming` | Faltan de 1 a 7 días para un evento confirmado | Solo si cambia la fecha |
| `ops.storage_expiring` | A un objeto perdido sin entregar le quedan de 0 a 3 días de resguardo | Solo si cambia el vencimiento |

- **Los plazos no pasan de 7 días a propósito.** Los apuntes de `PublishedEvents` se borran a los 7 días (`BookingEventPublisher.Keep`): con un plazo mayor, el mismo aviso saldría dos veces.
- **`waiting`** lleva las unidades libres con su capacidad y su precio medio por noche. Una solicitud sin noches de hospedaje mira la noche de la fecha.
- **`upcoming`** lleva lo que falta por cobrar, con impuestos, y los pendientes sin marcar.
- **Sin correo ni teléfono del cliente.**

## Unidad lista

`ops.unit_ready` sale cuando Limpieza marca una unidad como lista, un minuto después (`ReadyDelay`), para que Deshacer llegue a tiempo. Una vez por limpieza, y no sale si la unidad volvió a quedar pendiente. Lleva `unit`, `unitCode` (el nombre corto de la dirección, porque las unidades no tienen código) y `status`. No dice quién limpió. Ver [`cleaning.md`](cleaning.md).

## Flujos en n8n

- **«Avisos» es la única entrada.** Comprueba la firma, quita repetidos y reparte: `daily.summary` va a «Tu negocio en un mensaje», `nights.empty` a «Noches vacías», y lo demás se redacta ahí mismo.
- **Falta el reparto** de `events.private` a «Eventos privados y fiestas» y de `local.events` a «Eventos y ferias». Este último calcula precios por su cuenta: hay que cambiarlo para que redacte `offers`.
- **Los subflujos reciben solo el cuerpo** (`event`, `propertyId`, `data`).
- **n8n no calcula precios:** redacta los de `offers`.
- Para recibir de verdad hay que publicar los tres, no solo «Avisos».

## `WebhookRetrier`

Reintenta a los 1, 5, 30, 120 y 480 minutos, hasta 6 intentos en un día. El cuerpo es el mismo y por eso la firma también: n8n descarta repetidos con la firma ya comprobada. `X-AuraStay-Delivery` no va firmado y no sirve para eso. Está fuera de `NotificationCenterService` porque corre sin persona delante, y en ese servicio todo lo que escribe exige permiso. También reintenta una prueba hecha desde la pantalla, si falló.

## `Features/Automation/AutomationEndpoints.cs`

| Ruta | Qué devuelve |
|---|---|
| `GET /api/automation/{propiedad}/today` | Llegadas, salidas, saldos pendientes y unidades libres esta noche |
| `GET /api/automation/{propiedad}/free-nights?days=14` | Huecos por unidad, hasta 90 días |

- **Clave** en la cabecera `X-AuraStay-Key`, contra `Automation:ApiKey`. Con menos de 32 caracteres, la ruta responde 404. Vale para toda la instalación, que es un cliente.
- **Los saldos** son de quien llega hoy, sale hoy o está hospedado; no de reservas futuras.
- **Las noches libres no traen precio.** El precio propuesto viaja en el evento `nights.empty`.

## Pruebas

`Notifications/AutomationTests.cs`: contra SQL Server, con un n8n simulado y con peticiones HTTP a la conexión. El reloj está en 2032 para que las reservas sembradas no participen.

## Eventos privados

`events.private_inquiry_created` y `events.confirmed` salen de la misma pasada que las reservas. Se apuntan por evento y solicitud: volver a confirmar en menos de 7 días no avisa otra vez. Llevan el nombre del cliente, no su correo ni su teléfono.

Si la solicitud tiene responsable, estos avisos y los de `events.private` van solo a esa persona. `events.assigned` sale al asignar o cambiar de responsable; no sale si en la misma pasada se anuncia la solicitud.

Llevan `coordinator` con el nombre y el correo **del responsable**, que es del equipo, para que n8n sepa a quién escribir. El correo del cliente sigue sin viajar. `events.private` en etapa `upcoming` lleva `guestsListed`, las personas ya anotadas.

Un webhook que ya existía no recibe `events.assigned` hasta marcarlo en su lista de eventos.

## Equipaje

`ops.luggage_updated` sale de la misma pasada que las reservas: una vez al recibir (`stored`) y otra al entregar (`delivered`, o `partial` si faltaron piezas). Lleva el nombre del huésped, no su teléfono.
