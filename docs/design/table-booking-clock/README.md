# Reservar mesa con calendario y reloj

Maqueta del 29 de diciembre de 2026 para «Nueva reserva de mesa», **aprobada** el mismo día y programada. Las cifras son de ejemplo. También está en [claude.ai](https://claude.ai/artifact/V1ATNrB15uNGMuZ3G7tcbc).

- `Main.dc.html`: la ventana actual con el calendario abierto y el reloj al lado. Se puede usar.
- `Celular.dc.html`: lo mismo en un celular, con un solo restaurante.

## Qué cambió frente a la primera

- El calendario es el nuestro (`AppDatePicker`, Flatpickr), abierto dentro de la ventana, no uno nuevo.
- Quedan tachados los días pasados y los que el restaurante no abre. Si al cambiar de restaurante el día elegido ya no sirve, se marca en rojo y se dice por qué.
- El reloj tiene carátula, números y manecillas. Las horas y los minutos van en un anillo dividido en doce, pegado a la carátula; el color de cada parte es el cupo y lo elegido es una perilla en ese anillo.
- El reloj muestra un servicio a la vez: las 07:00 y las 19:00 caen en el mismo punto.

## Minutos

- Primero se toca la hora y el reloj pasa solo a los minutos, de cinco en cinco. También se escriben, para uno exacto como 19:17.
- Una hora intermedia ocupa el cupo del horario en curso: 20:45 cuenta en el de las 20:30 (`SlotPlan.SlotOf`). Por eso el color puede cambiar a mitad de la vuelta.
- La última mesa entra una hora antes del cierre, la regla que ya tiene `SlotPlan`.
- `SaveAsync` acepta esas horas.
