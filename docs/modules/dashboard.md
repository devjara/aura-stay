# Panel de inicio

**Código:** `Features/Dashboard` · **Ruta:** `/` (también `/index` y `/home`) · **Estado:** pantalla y servicio conectados (9 de diciembre de 2026); sin datos de ejemplo.

**Diseño base de las vistas por perfil:** la maqueta de [`docs/design/dashboard-views/`](../design/dashboard-views/README.md), con las vistas Reservas y Restaurante y el detalle de mesa y de cabaña.

## Propósito

Es lo primero que ve el equipo al entrar. Muestra cómo va el día en la propiedad y desde ahí se salta al módulo que corresponda. No edita nada.

El dueño y el administrador ven todos los bloques: con eso tienen la operación del día, el dinero, la venta, las metas del equipo, el restaurante y los eventos. Recepción o bodega ven solo lo que su perfil permite.

## Qué muestra

Cada bloque sale solo si el usuario tiene permiso de **ver** su módulo y la propiedad lo contrató. Si no, el servicio lo devuelve vacío y la tarjeta no aparece.

| Bloque | Permiso | Contenido |
|---|---|---|
| Recepción hoy | Reservaciones · ver | Ocupación de esta noche, huéspedes en casa, unidades fuera de servicio, llegadas y salidas con su saldo |
| Próximos 7 días | Reservaciones · ver | Noches ocupadas, disponibles y llegadas por día |
| Venta del día | Reservaciones · ver | Reservas creadas hoy y su importe, por canal; cancelaciones de hoy; reservas pendientes que llegan esta semana; lo reservado para los próximos 30 días |
| Dinero de hoy | Pagos · ver | Lo cobrado hoy, neto de devoluciones y por canal, contra ayer; saldo por cobrar de las reservas activas; cobros pendientes y fallidos |
| Cartera por cobrar | Pagos · ver | El saldo pendiente de las reservas vigentes según cuándo llegan: vencido, hoy, en 1 a 7 días, en 8 a 30 días y más de 30; con el número de reservas de cada tramo |
| Caja | Pagos · ver | Si hay turno abierto, quién lo abrió y el efectivo esperado |
| Ingresos del mes | Reportes · ver | Ingresos del mes en curso contra el mismo tramo del anterior, ocupación, ADR y RevPAR |
| Metas del equipo | Reportes · ver | Metas del mes: cumplidas, en riesgo y fuera de meta, el avance promedio y cada persona, de la más atrasada a la que más avanza |
| Restaurante hoy | Restaurante · ver | Reservas de mesa y comensales del día, sentados, por confirmar y «no llegó»; las próximas mesas con sus alergias |
| Eventos y agenda | Eventos · ver | Actividades de hoy, solicitudes nuevas y en revisión, y eventos privados confirmados de los próximos 30 días |
| Avisos | Notificaciones · ver | Los 5 avisos más recientes de la campana y cuántos quedan sin leer |
| Atención al huésped | Reservaciones · ver | Conversaciones con mensajes del huésped sin leer y pedidos en curso |
| Equipaje | Equipaje · ver | Folios abiertos, piezas en bodega, folios vencidos |
| Objetos perdidos | Objetos perdidos · ver | Cuántos siguen sin entregar, primero los de alto valor |
| Insumos | Insumos · ver | Cuántos insumos están en mínimo o agotados, y los 5 más urgentes |

## Cómo se ve

De arriba abajo, como se lee un hotel:

1. **Banda principal:** ingresos del mes contra el mes anterior, ocupación del mes, ADR y RevPAR.
2. **Requiere atención:** solo lo pendiente, con fondo según la gravedad. Si no hay nada, «Todo en orden».
3. **Hoy en el hotel:**
   - llegadas, salidas, huéspedes en casa y ocupación de esta noche;
   - la tabla del día;
   - a un lado, la ocupación de los próximos 7 días y el restaurante.
4. **Metas del equipo:** cuatro cifras de avance, pestañas por estado y cada meta con su responsable, lo que lleva contra el objetivo y los días que faltan. Al lado, el avance por persona y por área.
5. **Negocio:** dinero de hoy, venta y eventos, cada una con su mini gráfica (los últimos 7 días, o las últimas 6 semanas en eventos).
6. **Estado de las áreas:** un contenedor por área con su salud y el detalle: qué insumo falta, dónde está y quién lo movió; los folios de equipaje con su rack; los objetos perdidos con quién los encontró; las mesas, los avisos y los pendientes de huéspedes.

## Reglas

- El panel se actualiza cada minuto y muestra la hora de la última lectura correcta. El botón **Actualizar** permite consultar antes. Al actualizar se conservan los datos anteriores; si falla, se avisa y se puede reintentar.
- Sin propiedad asignada o sin módulos disponibles aparece una explicación. Los bloques no disponibles no dejan tarjetas vacías.
- Una instalación nueva enseña sus vacíos reales («Hoy no llega nadie», «Este mes no hay metas asignadas»). No hay datos de ejemplo en ningún entorno.
- **Qué atender hoy** junta el trabajo de todas las áreas visibles: avisos prioritarios, llegadas y salidas pendientes con el siguiente huésped, reservas sin confirmar, saldo del día, reservas por confirmar de la semana, cobros fallidos, insumos, chats y pedidos, mesas por confirmar, solicitudes de evento sin atender y equipaje.
- **Control operativo** cuenta las áreas con avisos sin leer, insumos por reponer, equipaje vencido u objetos sin entregar, y conversaciones o pedidos pendientes. Una caja sin turno no cuenta por sí sola como pendiente.
- **Ocupación de esta noche:** cuenta las unidades con una reserva pendiente, confirmada o con check-in que cubre la noche. Una salida de hoy ya no ocupa la noche. Se divide entre las unidades **activas**; las de mantenimiento y las inactivas no cuentan.
- **Fuera de servicio:** las unidades en mantenimiento y las activas con un bloqueo manual vigente esta noche. Los bloqueos liberados no cuentan.
- **Llegada hecha:** la reserva ya tiene check-in (o check-out). **Salida hecha:** ya tiene check-out. Las pendientes salen primero, ordenadas por hora.
- **Hora:** la pactada en la reserva o, si no tiene, la de la casa (Propiedad → horarios).
- **Saldo:** total menos pagado, nunca negativo.
- **Semana:** disponibles son las unidades activas menos las bloqueadas esa noche; nunca menos que las ocupadas. Libres es disponibles menos ocupadas.
- **Cobrado hoy:** cobros aplicados menos devoluciones con fecha de cobro de hoy, el mismo criterio que la tira de Pagos. Un cobro fallido no suma.
- **Reservas nuevas:** las creadas hoy que no están canceladas. **Cancelaciones:** reservas que pasaron a cancelada hoy, según su bitácora de estados.
- **Restaurante:** las mesas canceladas y las «no llegó» no cuentan como reservas ni comensales; las sentadas ya no salen entre las próximas.
- **Metas:** el avance y el estado (cumplido desde 90 %, en riesgo desde 75 %) son los de Metas del personal; las de prioridad alta pesan doble.
- Un bloque que falla no tumba el panel: se registra en el log y la tarjeta no sale.

## Lo que todavía no puede mostrar

El tablero 08 de Penpot pedía también **personal en turno**, **reclamos** y **paquetes**. No hay tablas para esos datos: los turnos de caja no son la plantilla en turno, y no existen reclamos ni paquetes en `staydatabase.md`. Se añadirán cuando exista el módulo que los escriba; hasta entonces no se muestran.

## Pruebas

- `tests/AuraStay.Tests/Dashboard/DashboardServiceSqlTests.cs`, contra SQL Server.
- `tests/AuraStay.Tests/Dashboard/DashboardRenderingTests.cs`, render de la pantalla sin base.
