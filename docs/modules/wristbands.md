# Pulseras de estancia

Poner pulseras NFC a cada persona de una estancia, saber quién lleva cuál y recibirlas al salir.

## Rutas y acceso

No tiene página propia. Aparece en:

| Dónde | Qué se hace |
|---|---|
| Registrar Check-in, en Reservas o Disponibilidad | Un paso «Pulseras» antes de registrar la llegada |
| Registrar Check-out | Marcar las que regresaron; las que no, quedan extraviadas |
| Detalle de una reserva confirmada o en casa | Sección Pulseras: poner, ver y devolver |
| Panel de inicio, vista Reservas | Conteo bajo cada puerta, pulseras libres y el indicador de llegada |
| Detalle de la unidad (`/inicio/unidad/{id}`) | Leer una pulsera desde la tarjeta Acceso |

Ver pide `ViewBookings`; poner y devolver piden edición en Reservas.

## Datos y reglas funcionales

`ops.WristbandAssignments` sobre el inventario de tags de Dispositivos (`ops.LuggageTags` con tipo pulsera).

- Si la propiedad no tiene pulseras en el inventario, ninguna pantalla las menciona.
- Una por persona, menores incluidos.
- Una pulsera no puede estar en dos estancias, ni en una estancia y un folio de equipaje a la vez.
- Solo reservas confirmadas o en casa.
- Las que no regresan al salir quedan como extraviadas en Dispositivos.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Registrar Check-in y acercar una pulsera al lector | La pulsera queda puesta al titular o a la persona elegida, y la puerta del panel pasa a «1/N». |
| 2 | Escribir el código impreso en vez de leer el chip | Se reconoce igual. |
| 3 | Leer una pulsera que ya lleva otra estancia | Se rechaza y dice qué reserva la tiene. |
| 4 | Registrar Check-out con una pulsera sin devolver | Se registra la salida y esa pulsera queda extraviada en Dispositivos. |
| 5 | Intentar liberar desde Dispositivos una pulsera puesta | Se rechaza y dice qué reserva la lleva. |

## Preparación y validación por ambiente

Dar de alta pulseras en Dispositivos (tipo pulsera, con su UID leído) y tener un lector USB en recepción. Sin lector, el código impreso sirve para probar.
