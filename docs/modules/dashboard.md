# Panel de inicio

**Código:** `Features/Dashboard` · **Ruta:** `/` (también `/index` y `/home`) · **Estado:** backend listo (9 de diciembre de 2026); la pantalla la construye Codex.

## Propósito

Es lo primero que ve el equipo al entrar. Muestra cómo va el día en la propiedad y desde ahí se salta al módulo que corresponda. No edita nada.

## Qué muestra

Cada bloque sale solo si el usuario tiene permiso de **ver** su módulo y la propiedad lo contrató. Si no, el servicio lo devuelve vacío y la tarjeta no aparece.

| Bloque | Permiso | Contenido |
|---|---|---|
| Recepción hoy | Reservaciones · ver | Ocupación de esta noche, huéspedes en casa, unidades fuera de servicio, llegadas y salidas con su saldo |
| Próximos 7 días | Reservaciones · ver | Noches ocupadas, disponibles y llegadas por día |
| Ingresos del mes | Reportes · ver | Ingresos del mes en curso contra el mismo tramo del anterior, ocupación, ADR y RevPAR |
| Avisos | Notificaciones · ver | Los 5 avisos más recientes de la campana y cuántos quedan sin leer |
| Atención al huésped | Reservaciones · ver | Conversaciones con mensajes del huésped sin leer y pedidos en curso |
| Equipaje | Equipaje · ver | Folios abiertos, piezas en bodega, folios vencidos y objetos perdidos sin entregar |
| Insumos | Unidades · ver | Cuántos insumos están en mínimo o agotados, y los 5 más urgentes |
| Caja | Pagos · ver | Si hay turno abierto, quién lo abrió y el efectivo esperado |

## Reglas

- **Ocupación de esta noche:** cuenta las unidades con una reserva pendiente, confirmada o con check-in que cubre la noche. Una salida de hoy ya no ocupa la noche. Se divide entre las unidades **activas**; las de mantenimiento y las inactivas no cuentan.
- **Fuera de servicio:** las unidades en mantenimiento y las activas con un bloqueo manual vigente esta noche. Los bloqueos liberados no cuentan.
- **Llegada hecha:** la reserva ya tiene check-in (o check-out). **Salida hecha:** ya tiene check-out. Las pendientes salen primero, ordenadas por hora.
- **Hora:** la pactada en la reserva o, si no tiene, la de la casa (Propiedad → horarios).
- **Saldo:** total menos pagado, nunca negativo.
- **Semana:** disponibles son las unidades activas menos las bloqueadas esa noche; nunca menos que las ocupadas.
- Un bloque que falla no tumba el panel: se registra en el log y la tarjeta no sale.

## Pruebas

`tests/AuraStay.Tests/Dashboard/DashboardServiceSqlTests.cs`, contra SQL Server.
