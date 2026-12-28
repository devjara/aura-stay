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

## Precios de la zona automáticos

- **Proveedor:** SerpApi (`MarketPriceClient`), que lee Google Hoteles. Se usan el buscador de nombres y el calendario de precios: un calendario trae todas las noches en una sola consulta.
- **Gasto:** cada competidor cuesta 1 consulta cada 3 días, unas 80 al mes con 8. Buscar cuesta 2, o 3 si no hay nada; elegir, 1. El plan gratuito es de 250 al mes (consultado el 27 de diciembre de 2026).
- **Clave:** `MarketPrices__ApiKey`. En DEV, el secreto de GitHub `DEV_MARKET_PRICES_KEY`; en Docker, `MARKET_PRICES_KEY` en el archivo del cliente. Vacía, todo sigue a mano y `MarketPriceWorker` no arranca.
- La clave viaja en la dirección porque el proveedor lo pide así. Por eso el cliente HTTP lleva `RemoveAllLoggers()`: no debe llegar al log.
- Clave rechazada, cupo agotado o proveedor caído detienen la pasada y se reintenta en una hora. Un alojamiento sin precio conserva el último con su fecha y espera su turno.
- Un precio en otra moneda se ignora.
- **Búsqueda:** el buscador de nombres exige casi el nombre exacto y no entiende un pueblo. Por eso se suma la lista de Google Hoteles y, si no hay nada, la de rentas vacacionales.
- **Comprobado con el proveedor real** el 27 de diciembre de 2026: Sierra Mazamitla (Mazamitla) y Cabañas La Cascada (Zacatlán) traen precio en pesos; Cabañas el Mirador y Cabañas Yoliztli aparecen sin él. Falta comprobar la búsqueda por pueblo y las rentas vacacionales.

## Pendiente

- Avisar por n8n de los precios de la zona y de las ferias (`market.prices`, `local.events`). Las noches vacías ya salen: ver [automation](automation.md).

## Pruebas

`MarketPriceTests` (proveedor falso y lectura periódica), `OpportunityRulesTests` (cálculo y festivos) y `OpportunitySqlTests` (aprobar a la vez, deshacer, límites). Esta última lee la sesión antes de abrir hilos: `PrincipalAccessor` no está hecho para que varios la resuelvan a la vez, y en un circuito no pasa.
