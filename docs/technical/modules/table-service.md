# Servicio de mesa, cuentas y propinas · notas técnicas

Fase 4 de la propuesta de vistas por perfil ([`dashboard-views-proposal.md`](dashboard-views-proposal.md)). La maqueta aprobada el 11 de diciembre de 2026 son los tableros Servicio, Cuentas y Propinas de [`docs/design/dashboard-views/`](../../design/dashboard-views/README.md). Las tablas están en [`staydatabase.md`](../../../staydatabase.md), sección 5.

## Código

### [`Common/Persistence/Entities/RestaurantServiceEntities.cs`](../../../src/AuraStay.Web/Common/Persistence/Entities/RestaurantServiceEntities.cs)

#### `TableOrderLine`

Tiene el estado `Pending` («Por mandar») antes de `InKitchen`, que la propuesta no tenía: en la maqueta el mesero anota varios platillos y los manda juntos. `SentAtUtc` guarda cuándo salieron a cocina, para «Tiempos del servicio».

#### `TableCheck`

Lleva `Code` (`CHK-0412`), que la propuesta no tenía: la maqueta lo enseña en el recibo y en Propinas, y es lo que se escribe en `ChargeReference` al cargar al folio.

### [`Common/Persistence/Configurations/RestaurantServiceConfigurations.cs`](../../../src/AuraStay.Web/Common/Persistence/Configurations/RestaurantServiceConfigurations.cs)

#### `TableCheckConfiguration`

`CK_TableChecks_RoomTip` y `CK_TableChecks_CashTip` dejan la propina de terminal solo a las cuentas que se pagan con terminal. Al folio va solo el consumo; si un hospedado deja propina, es en efectivo.

### [`Common/Persistence/Configurations/CoreConfigurations.cs`](../../../src/AuraStay.Web/Common/Persistence/Configurations/CoreConfigurations.cs)

#### `PaymentConfiguration`

`CK_Payments_Owner` exige exactamente uno de `BookingId` y `TableCheckId`. Con los dos, `PaymentService.SyncPaidAmountAsync()` sumaría al pago de la estancia lo que se cobró en el restaurante. Un hospedado que paga la mesa con tarjeta deja un cobro de la cuenta, no de su reserva.

### Lecturas de `core.Payments` que cambiaron

- **`PaymentService`:** el libro de Pagos une los cobros con su reserva, así que los cobros de mesa no aparecen ahí. El reembolso solo recalcula `PaidAmount` si el cobro tiene reserva.
- **`DashboardService.CollectionsAsync()` y `ReportingService.PaymentRowsAsync()`:** dejan fuera `PaymentType.Tip`. La propina no es ingreso del negocio.
- **`CashShiftStore`:** no cambia. Toma todo lo sellado con el turno, así que los cobros de mesa y sus propinas entran al corte, que es lo decidido.

## Servicios

Todos están en [`Features/Restaurant/TableService/Services/`](../../../src/AuraStay.Web/Features/Restaurant/TableService/Services/). Los stores reciben la propiedad y el usuario; `TableServiceDesk` pone la sesión y los permisos del módulo Restaurante:

- ver la mesa pide **Ver**;
- comandar y cobrar piden **Editar**;
- repartir propinas pide **Crítico**, que es del encargado.

### `TableOrderStore`

#### `ReadAsync()`

Es `internal` y la comparten la comanda y las cuentas, para que las dos pantallas calculen igual los choques, los totales y las sillas. Los choques no se guardan: corregir las etiquetas de un platillo en la carta corrige los avisos.

#### `AddLineAsync()`

- Copia el nombre y el precio del platillo: si la carta cambia, la comanda ya pedida no.
- Si la silla ya está en una cuenta abierta, el platillo nuevo cae en ella. Así lo que pide alguien de «Lo pendiente» no se queda fuera.
- No bloquea un platillo que choca con una alergia: avisa. El mesero confirma con el comensal.

#### `ServeKitchenAsync()` y `ServeAsync()`

«Servir todo» deja en cocina lo que choca con una alergia. Eso se sirve uno por uno, con `confirmClash`.

### `TableCheckStore`

#### `SplitAsync()`

Rehace las cuentas abiertas en una transacción y no toca las cobradas. El folio `CHK-0000` se calcula y se reintenta si otra mesa lo toma a la vez, igual que el folio de turno de caja.

#### `PayAsync()`

**Requisitos:** que todo lo de la cuenta esté servido y que haya caja abierta, salvo un cargo al folio sin propina.

**Al folio:** suma el consumo a `ServicesAmount` y `TotalAmount` de la reserva, que tiene que estar en casa, y escribe el código de la cuenta en `ChargeReference`. No deja cobro: lo paga la estancia en su salida.

**Con terminal o en efectivo:** deja un cobro `Full` de la cuenta, sin reserva.

**La propina:** va siempre como un cobro aparte, `Tip`. Todo lo que cobra la mesa se sella con el turno abierto, como en recepción.

### `TipPayoutStore`

#### `PayoutAsync()`

- **Lo que se puede repartir:** lo que queda del día, la suma de las propinas de las cuentas cerradas ese día (hora local) menos lo ya repartido.
- **El efectivo:** sale por `CashShiftStore.RegisterOutflowAsync()` con el mismo comando. Si la caja no tiene el efectivo, el reparto no se registra.
- **El mismo comando dos veces:** devuelve el reparto que ya existe.
- **El nombre de cada persona:** se copia de `Users` al repartir.

### `TableCheckRules` y `DietClash`

Son reglas puras. Así reaccionan las alergias ante los platillos:

- **Mariscos y frutos secos:** chocan si el platillo los lleva.
- **Celiaco, lactosa, vegetariano y vegano:** chocan si el platillo no dice que es apto.
- **Un platillo que ya no está en la carta:** no avisa nada, porque no se sabe qué lleva.

## Pantallas

Todas están en [`Features/Restaurant/TableService/`](../../../src/AuraStay.Web/Features/Restaurant/TableService/). Cuentas conserva los estilos compartidos de [`wwwroot/table-service.css`](../../../src/AuraStay.Web/wwwroot/table-service.css), con prefijo `ts-`. Desde los rediseños del 11 de diciembre, Servicio y Propinas usan CSS aislado con variables del tema y botones nativos; Servicio mantiene `::deep` para el selector de alergias. No se cambió la hoja compartida. Los desvíos respecto a la maqueta están en [`docs/design/dashboard-views/README.md`](../../design/dashboard-views/README.md).

### `Service.razor` · `/restaurant/service`

- **`?restaurante=`** elige el restaurante. **`?mesa=`** abre una mesa y su turno.
- **El turno inicial:** el último que empezó o está por empezar en 30 minutos.
- **Botones según el permiso:** sin permiso de edición se ve la comanda, pero no hay botones.
- **Referencia vigente indicada por el usuario:** `exec-cb47b85e-b7cc-4e07-886d-c9f65d1ccaab.png`. Directorio de reservas a la izquierda, todas las sillas en tarjetas en el centro y carta a la derecha. Sustituye la propuesta 2 anterior de silla enfocada y otras sillas plegadas. Se conservan los nombres reales y los rótulos «Silla N»; no se inventan meseros ni mesas físicas.
- **Contexto:** directorio con búsqueda sin acentos, filtros de estado y paginación de ocho reservas. En anchos menores de 1050 px de contenido se usa el selector compacto de reserva. Cambiar restaurante o seleccionar una mesa limpia silla/selector de alergias/confirmación. Cambiar a un turno que no contiene la mesa elimina la ficha anterior y su parámetro de mesa, para no comandar una reserva fuera del contexto visible.
- **Operaciones:** los callbacks de `ServiceWorkspace` llegan a los mismos métodos de `TableServiceDesk`. La página mantiene `GuardAsync`, permisos, errores y el segundo toque de `ServeAsync`. No se modificaron stores, modelos, `DietClash` ni reglas de cobro.
- **Sin reserva:** formulario desplegable con nombre opcional y personas; cancelar no escribe datos. La mesa pendiente se presenta con ilustración, explicación y «Sentar» para quien puede editar; la carta sigue consultable, con pedidos deshabilitados hasta sentarla.

### `ServiceWorkspace.razor`

Componente presentacional sin servicios inyectados. Recibe la mesa, carta, permiso de edición, estado ocupado, silla seleccionada, selector de alergias y línea en confirmación; emite callbacks para las operaciones existentes.

- Todas las sillas muestran sus líneas activas, cantidades, notas, precios y estados. La selección de cabecera marca a cuál se agrega desde la carta. Las canceladas no aparecen ni suman el total. El conjunto tiene altura acotada y desplazamiento para grupos grandes. Quitar y servir viven en el menú nativo de puntos de cada platillo, conservando la confirmación individual por alergia. No hay botones de notas ficticios: se muestran las notas existentes de cada platillo.
- La carta busca por nombre sin distinguir mayúsculas ni acentos. Su selector «Para Silla N» cambia la misma selección que los botones de la comanda. Buscar no altera la silla ni el pedido; cambiar de reserva limpia búsqueda y vista móvil. «Agotado hoy» permanece visible y su botón no admite pedidos.
- Las alergias efectivas combinan las de toda la mesa y las propias de la silla mediante `DietClash.ForSeat`. La carta distingue los platillos que chocan. Un choque en otra silla se avisa también sobre las tarjetas, y los platillos en conflicto se excluyen de «Servir lo de cocina» según la regla existente. El segundo toque de confirmación sigue siendo individual.
- Por encima de 680 px del contenedor, comanda y carta conviven en dos columnas, más el directorio en escritorio amplio; las tres superficies se alinean en altura. Por debajo se alternan con «Comanda» y «Carta · Silla N». El total y las acciones de la mesa permanecen dentro de la columna de comanda, sin superponerse a las sillas. El menú también se puede consultar en móvil antes de sentar la mesa.
- Se reutilizan `table-round.webp`, `table-square.webp` y `table-long.webp` del dashboard; son decorativas y no asignan una mesa o sillas físicas. Las cantidades reales se escriben como texto.
- Acciones con `.btn` y medidas nativas del tema; CSS local para distribución, colores accesibles y foco visible. `FlagPicker.StandardButtons` activa esta presentación solo para Servicio y deja intactos sus consumidores anteriores.

### `Checks.razor` · `/restaurant/checks/{mesa}`

- **La forma de pagar:** al abrir, se deduce de las etiquetas de las cuentas que ya existen.
- **La propina:** se elige en porcentaje (10, 15, 20 %) y se redondea a centavos.
- **Al folio:** solo aparece cuando la mesa es de un hospedado.

### `Tips.razor` · `/restaurant/tips`

- Rediseño aprobado el 11 de diciembre de 2026: propuesta 3, saldo y origen a la izquierda y reparto al equipo a la derecha, con cuentas e historial debajo. Cabecera, fecha, alertas y conexión con el servicio siguen en esta página; `Tips.razor.css` sustituye su dependencia de `table-service.css`. Servicio y Cuentas no se cambian.
- Selector operativo vigente: `AppDatePicker` compartido con `Min = Max = Desk.Today`, `Disabled = _busy` y callback de fecha tipado. Solo admite hoy; el callback de la página también descarta fechas distintas. «Ver día del servicio» llama a `OpenAsync`. Mes y año quedan limitados al periodo de hoy y los demás días se atenúan. La restricción pertenece a Propinas, sin limitar los demás calendarios del producto. Repartos registrados conserva su margen exterior inferior de 3rem y el espaciado interior aprobado.
- Corrección posterior de `.tips-history`: `margin-bottom: 3rem` proporciona el espacio exterior inferior que faltaba respecto a la tarjeta contenedora. Se mantiene también en móvil; no se sustituye por padding interior.
- **La propuesta de reparto:** sale de `TableCheckRules.Suggest()`. Al abrir, se marca a quien cobró cuentas ese día.
- **El comando:** se genera una vez por reparto. Si se pulsa dos veces, no se reparte dos veces.

### `TipsWorkspace.razor`

- Componente de presentación sin servicios: recibe el día, equipo, selección, método, importes y permisos; emite eventos para método, persona, monto manual y registro. `Tips` conserva la lógica previa y las llamadas a `TableServiceDesk`.
- Los métodos calculados muestran importes de consulta; «A mano» usa monto decimal editable, sin saltos obligatorios de 50. Admite propuesta parcial y bloquea el registro con total cero, exceso o solicitud en curso. Fecha, método, selección e importes se deshabilitan mientras se registra.
- Solo Crítico recibe controles de reparto. La consulta conserva saldo, cuentas y repartos existentes. Día sin propinas y día totalmente repartido tienen mensajes propios; los datos de ejemplo de la maqueta nunca se introducen en la propiedad.
- CSS aislado con variables del tema, botones `.btn` nativos y foco de 3 px. Hasta 620 px del contenedor se apila el reparto y la tabla se sustituye visualmente por fichas con todos sus datos y totales. Listas extensas de equipo, cuentas e historial tienen altura acotada y desplazamiento.
- Ajuste de los estados vacíos solicitado después de la entrega: reparto sin saldo con guía y acceso a Servicio, cuentas sin propina con botón que abre el calendario compartido mediante `ChangeDay`, e historial con explicación de la trazabilidad de entregas. Cada bloque usa iconos Tabler y un tono propio. Entrada breve, movimiento decorativo de cuatro segundos y respuesta a cursor/foco; `prefers-reduced-motion` elimina animaciones, transición y desplazamiento decorativo. El estado «Todo repartido» se distingue de un día sin propinas. No se presenta un cargador permanente ni datos ficticios.
- Nueve casos de `TipsWorkspaceTests` verifican consulta sin controles, importes cero/válidos/excesivos, campos exclusivos del método manual, día vacío y bloqueo durante registro. Con `RestaurantReadOnlyRenderingTests`, `TableCheckRulesTests` y `ServiceWorkspaceTests`: 35/35 aprobadas. Chromium prueba fecha y Servicio con datos reales; selección, métodos, exceso, parcial e historial en memoria, sin ejecutar un reparto SQL. Evidencia y comparación con la referencia en `design-qa.md`.

### Detalle de mesa del panel

- **`Dashboard.razor`:** lee la comanda con `TableServiceDesk` y se la pasa a `DashboardTableDetail` como `Order`. El componente no inyecta servicios, así que sus pruebas lo pintan sin base de datos.
- **Si la comanda no se lee:** queda en el log, y la tarjeta enseña «Todavía no pide».

## Pruebas

### `Checks` · presentación del 16 de diciembre de 2026

CSS aislado sobre la estructura aprobada de `Cuentas.dc.html`: superficies del tema, texto de lectura de 14 px, totales de 26 px, cuatro modos en escritorio/dos en tableta/uno en móvil estrecho y cuentas en dos/una columna. Los grupos A/B/C tienen color contenido, conservando siempre la letra escrita y el estado seleccionado. Navegación, elección de método/propina y cobro usan botones nativos del panel. El recibo usa la superficie de éxito y un icono; no se cambian cálculos, autorizaciones, porcentajes ni condiciones para cobrar. Los controles se bloquean durante la operación existente `_busy`.

El bloque `@code` de `Checks` se conserva. La revisión de escenarios con cuentas y grupos se realiza con un host temporal en memoria; no se guardan consumos ni cobros en la propiedad local.

### [`tests/Restaurant/ServiceWorkspaceTests.cs`](../../../tests/AuraStay.Tests/Restaurant/ServiceWorkspaceTests.cs)

Siete casos de render e interacción en memoria comprueban permisos de consulta/edición, mesa pendiente sin pedidos habilitados, canceladas excluidas, alergias de sillas plegadas visibles, confirmación individual, platillo agotado, búsqueda sin acentos y limpieza al cambiar de reserva. No llaman a SQL.

El rediseño se verificó junto con `RestaurantReadOnlyRenderingTests`, `TableCheckRulesTests` y `Dashboard.RestaurantViewTests`: **39/39 aprobadas**. Chromium revisó la vista real sin escribir y un host temporal con el escenario ilustrativo de la propuesta para agregar, quitar, enviar y servir, además de teclado, oscuro, consulta y anchos de 320 a 1568 px. Los datos del host son exclusivamente de memoria; no se sembraron pedidos en la propiedad local. Informe y evidencia en `design-qa.md` de la raíz.

### [`tests/Restaurant/TableServiceSqlTests.cs`](../../../tests/AuraStay.Tests/Restaurant/TableServiceSqlTests.cs)

Prueba los stores contra la base. Cada prueba crea su restaurante y su carta; si cobra, abre su caja con 500 de fondo y la borra al terminar.

- **Sin caja abierta:** si otra prueba de la colección dejó una caja abierta, esta prueba no puede comprobarlo y termina sin afirmar nada.
- **El reparto:** usa la fecha local de hoy, porque las cuentas se cierran con el reloj real.

### [`tests/Restaurant/TableCheckRulesTests.cs`](../../../tests/AuraStay.Tests/Restaurant/TableCheckRulesTests.cs)

Prueba las cuatro formas de pagar, la propina según el pago, los folios, el reparto y los choques de alergia.

### [`tests/Restaurant/TableOrderSchemaSqlTests.cs`](../../../tests/AuraStay.Tests/Restaurant/TableOrderSchemaSqlTests.cs)

Lo que la base sostiene sola: varias cuentas por mesa, un cobro sin reserva con su propina aparte, el dueño único de un cobro, las propinas imposibles, la silla 0, más de veinte platillos y el reparto que no se repite con el mismo comando. Cada prueba crea su restaurante, su mesa y, si hace falta, un turno de caja cerrado, y lo borra al terminar.
