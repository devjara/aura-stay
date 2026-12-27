# Oportunidades: notas técnicas

Funcional: [opportunities](../../modules/opportunities.md). Maqueta: [events-opportunities](../../design/events-opportunities/README.md).

## `Services/OpportunityRules.cs`

Cálculo puro, sin base de datos. El orden importa: primero ferias, luego mercado y al final noches vacías. Las noches que toma una idea ya no entran en la siguiente.

- Los porcentajes van sobre la tarifa base; la comparación, sobre el precio que de verdad se cobra. Así una regla del dueño que ya sube o baja no se acumula.
- Lo aprobado quita toda idea sobre esas noches. Lo descartado solo quita las del mismo sentido, rebajar o subir.
- `StepFor`: pasos de 50, 10 o 1 según el tamaño del precio, para que sirva en otras monedas.

## `Services/OpportunityService.cs`

- `SetDecisionAsync` vuelve a calcular bajo `DbLocks.Nights`. Si la idea ya no sale igual, no aprueba.
- Antes de guardar comprueba que la regla nueva gana. `CreatedOn` solo guarda el día: otra regla de prioridad 10 creada hoy podría empatar.
- `PriceDecision.RateRuleId` no lleva llave foránea. La regla se borra desde su pantalla, y además habría dos caminos de borrado en cascada desde `Units`. Una decisión aprobada cuya regla no existe o está apagada deja de contar.
- Lo ganado usa el precio aprobado, no el importe de la reserva: no descuenta cupones ni estancia larga.

## Pendiente

- Leer los precios de la zona sin teclearlos y avisar por n8n (`nights.empty`, `market.prices`, `local.events`).

## Pruebas

`OpportunityRulesTests` (cálculo y festivos) y `OpportunitySqlTests` (aprobar a la vez, deshacer, límites). Esta última lee la sesión antes de abrir hilos: `PrincipalAccessor` no está hecho para que varios la resuelvan a la vez, y en un circuito no pasa.
