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

`CK_Payments_Owner` exige exactamente uno de `BookingId` y `TableCheckId`. Con los dos, `PaymentService.CollectedAsync()` sumaría al pago de la estancia lo que se cobró en el restaurante. Un hospedado que paga la mesa con tarjeta deja un cobro de la cuenta, no de su reserva.

### Lecturas de `core.Payments` que cambiaron

- **`PaymentService`:** desde el 29 de diciembre de 2026 el libro de Pagos enseña también los cobros de mesa, separados en externos y hospedados. El reembolso solo recalcula `PaidAmount` si el cobro tiene reserva.
- **`DashboardService.CollectionsAsync()` y `ReportingService.PaymentRowsAsync()`:** dejan fuera `PaymentType.Tip`. La propina no es ingreso del negocio.
- **`CashShiftStore`:** no cambia. Toma todo lo sellado con el turno, así que los cobros de mesa y sus propinas entran al corte, que es lo decidido.

## Servicios

Todos están en [`Features/Restaurant/TableService/Services/`](../../../src/AuraStay.Web/Features/Restaurant/TableService/Services/). Los stores reciben la propiedad y el usuario; `TableServiceDesk` pone la sesión y los permisos del módulo Restaurante:

- ver la mesa pide **Ver**;
- comandar y cobrar piden **Editar**;
- repartir propinas pide **Crítico**, que es del encargado.

### `TableOrderStore`

#### `RoomAsync()`, `WalkInAsync()`, `WaitAsync()` y `LeaveAsync()`

Los lugares son los del restaurante por horario (`MaxCapacityPerSlot`) menos las mesas pendientes y confirmadas del horario en curso (`SlotPlan.SlotOf`) y **toda mesa sentada hoy**, llegara a la hora que llegara, hasta que se libere. `WalkInAsync` lo vuelve a contar con el turno `DbLocks.Seats` tomado: hasta el 29 de diciembre de 2026 sentaba sin mirar el cupo.

**Fuera de horario no se sienta a nadie** (desde el 29 de diciembre de 2026), hospedado o no: ni sin reserva, ni desde la espera, ni una reserva, y tampoco desde Reservas de mesa (`TableBookingService.TransitionAsync`). `SeatingRoom.ClosedReason` dice si no tiene horario hoy, si todavía no abre o si ya cerró. Una reserva que llega tarde sí se sienta mientras el restaurante no cierre; sin reserva, solo hasta el último horario.

**Lista de espera:** estado `waiting` en `RestaurantReservations`, sin migración porque la columna es texto sin restricción.

- `WaitAsync` apunta a quien no se puede sentar: no hay lugar, todavía no abre o hay alguien esperando antes. Pide nombre. Si hoy ya no se reciben mesas o el grupo no cabe en el restaurante, no se apunta.
- Quien llega no se salta la lista (`Refuse`). De la lista se puede sentar a cualquiera que quepa (`RefuseWaiting`): un grupo chico cabe donde el primero no.
- Al sentarse, su hora pasa a ser la de ese momento, para que cuente en el horario en curso.
- `LeaveAsync` lo deja como cancelado.
- Mientras espera no ocupa cupo ni aparece como mesa en Servicio, Reservas de mesa ni el panel.
- La lista es del día: al siguiente empieza vacía.

La mesa sentada en una hora anterior sigue restando lugares hasta que se paga o se cancela. Hasta el 29 de diciembre de 2026 dejaba de contar al cambiar de horario y se podía sentar a más gente de la que cabe.

#### `ReadAsync()`

Es `internal` y la comparten la comanda y las cuentas, para que las dos pantallas calculen igual los choques, los totales y las sillas. Los choques no se guardan: corregir las etiquetas de un platillo en la carta corrige los avisos.

#### `TablesAsync()`

Además de lo pendiente y lo que está en cocina, cuenta lo servido, los choques de alergia sin servir y la hora de envío del platillo más antiguo en cocina, y trae el nombre de la cabaña si la mesa es de un hospedado. Los choques se calculan igual que en `ReadAsync`, con `DietClash`, sobre las alergias de las mesas y las etiquetas de los platillos vivos: son dos consultas más por carga, juntando todas las mesas del día. Con eso se arma el pulso del turno sin ir a la base otra vez.

#### `AddLineAsync()`

- Copia el nombre y el precio del platillo: si la carta cambia, la comanda ya pedida no.
- Si la silla ya está en una cuenta abierta, el platillo nuevo cae en ella. Así lo que pide alguien de «Lo pendiente» no se queda fuera.
- El mismo platillo para la misma silla suma en su renglón («3 × Aguachile») si sigue por mandar y coinciden precio, nota, cuenta y quien lo pide. Suma en la base, con la condición de que siga por mandar: si alguien lo mandó en ese momento, nace un renglón nuevo. `RemoveLineAsync` quita de uno en uno.
- Los contadores de platillos suman cantidades, no renglones.
- No bloquea un platillo que choca con una alergia: avisa. El mesero confirma con el comensal.

#### `ServeKitchenAsync()` y `ServeAsync()`

«Servir todo» deja en cocina lo que choca con una alergia. Eso se sirve uno por uno, con `confirmClash`.

### `TableJoinStore` · 30 de diciembre de 2026

**Qué es una mesa física.** AuraStay cuenta personas, no mesas con número. `RestaurantReservations.TableSizes` guarda cuántas personas van en cada mesa que se junta para un grupo («4,4,4»). Vacío quiere decir que nadie lo dijo: `TableLayout.Of` propone una mesa por cada cuatro personas. Se guardan los tamaños y no solo cuántas son porque unas mesas que ya tenían gente pueden quedar disparejas («2,4,4»). Si después cambia el número de personas y los tamaños ya no suman, se reparte de nuevo en las mismas mesas.

#### `JoinAsync()`

La primera mesa de la lista recibe a las demás, en una sola transacción:

- Toma el turno (`DbLocks.Table`) de todas, siempre en el mismo orden, para que dos meseros que juntan las mismas mesas al revés no se bloqueen.
- Las sillas se numeran de corrido. Cada platillo y cada alergia sigue con su silla. Una alergia de «toda la mesa» pasa a cada silla de esa mesa y no a las de las otras.
- La mesa que se junta queda como `released`, con `JoinedIntoId` y `JoinedFirstSeat`. Es un estado que ya existía, así que una versión anterior de la aplicación también la lee y no la cuenta como ocupada. Conserva su nombre, sus personas y su estancia: de ahí sale quién estaba en qué sillas. No aparece en Servicio, Reservas de mesa ni el panel, para no contar dos veces a las mismas personas.
- Las cuentas cobradas pasan con sus platillos. «Silla 2» cambia al número nuevo. Las abiertas se rehacen: una por grupo (`SplitMode.Tables`, lo que se propone) o una sola.
- No se junta una mesa pagada, sin sentar, de otro restaurante o de otro día, ni si pasan de 40 personas o de 10 mesas.
- Abrir una mesa que ya se juntó lleva a la que tiene su comanda (`TableOrderStore.GetAsync`). Así siguen sirviendo los avisos y enlaces anteriores.
- No hay un botón para separarlas: al cobrar, «Por mesa» divide la cuenta.

#### `ArrangeAsync()`

Cambia en cuántas mesas se dibuja y se sienta un grupo. No toca la comanda. No aplica a mesas que se juntaron ya con gente, porque la cuenta de cada una depende de sus sillas.

#### A qué folio va una cuenta

`TableView.FolioOf` busca la estancia de quienes están sentados en las sillas de la cuenta, no la de la mesa que recibió. Si hay una sola estancia, se puede cargar a ella, aunque también haya externos. Si hay dos o más, no se adivina: no se ofrece el folio y la pantalla propone repartir por mesa. `PayAsync` lo vuelve a comprobar.

### `TableCheckStore`

#### `SplitAsync()`

Rehace las cuentas abiertas en una transacción y no toca las cobradas. El folio `CHK-0000` se calcula y se reintenta si otra mesa lo toma a la vez, igual que el folio de turno de caja.

#### `PayAsync()`

**Al cobrar lo último, la mesa se libera** (29 dic 2026): pasa a `released` en la misma transacción. Devuelve sus lugares y ya no admite platillos, alergias ni volver a sentarse; quien quiera algo más se sienta como mesa nueva. Las mesas pagadas antes de que existiera el estado siguen como `seated`, pero `TableView.IsReleased` y `IsReleasedAsync` las tratan igual. Si una silla paga y las demás no han pedido nada, no queda nada por cobrar y también se libera.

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
- **Validaciones del 22 de diciembre de 2026:** solo se reparte el día de hoy (hora local); cada persona del reparto tiene que ser usuario **activo de la misma propiedad** (antes bastaba con que existiera en cualquier propiedad); y `TableCheckRules.Payout` rechaza a quien recibe cero, además de duplicados, fracciones de centavo y un total mayor que lo que queda.
- **`TableServiceDesk.CashOnHandAsync()`:** el efectivo de la caja abierta de quien reparte, o `null` si no tiene. Pide nivel crítico. La pantalla solo lo usa para avisar antes de pulsar y nunca muestra la cifra, porque la caja puede ser a ciegas.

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
- **Referencia vigente (22 dic 2026):** la opción A, «Comanda al centro», de la maqueta https://claude.ai/artifact/SBDAyYW7JQG7CqbvqXvbWS, con dos piezas de la B: «Ocultar lo que choca con sus alergias» en la carta y «+ Alergia» en la silla. Sustituye a la referencia `exec-cb47b85e…png` de todas las sillas en tarjetas. Se conservan los nombres reales y los rótulos «Silla N»; no se inventan meseros ni números de mesa.
- **Pulso del turno:** cuatro `KpiCard` del componente compartido (tarjetas v3) en `KpiGrid`, calculadas con `ShiftPulse.From` a partir de las mesas visibles del turno, sin consulta nueva: platillos por mandar y en qué mesa (o en cuántas), platillos en cocina con la mesa que más espera, choques de alergia sin servir con el nombre de la primera mesa, y mesas sentadas con sus comensales. Primero va lo que pide actuar. En cero son neutras; con algo, ver «Colores de la pantalla». La de alergia, con choques, lleva el aviso «Revisar» del componente. El periodo dice «Turno HH:mm» o «Hoy». `::deep .kpi-grid` quita su margen porque la página ya separa con `gap`.
- **Desvíos respecto a la maqueta:** sin el filtro «No llegaron», porque `TablesAsync` deja fuera las mesas que no llegaron y el botón siempre diría cero (el filtro viejo ya tenía ese problema). El encabezado de la mesa no dice «sentada a las…»: la reserva no guarda esa hora. En vez de «Mesa 7» se usa el nombre del huésped, porque no hay mesas físicas.
- **Contexto:** lista «Mesas del turno» con búsqueda sin acentos por huésped o cabaña, filtros Todas / Sentadas / Por llegar y paginación de ocho mesas. Cada fila dice hora, estado, personas, origen («Externa» u «Hospedada · cabaña») y lo pendiente en fichas: choques de alergia, por mandar, en cocina o «Todo servido». En anchos menores de 1050 px de contenido se usa el selector compacto de reserva. Cambiar restaurante o seleccionar una mesa limpia silla/selector de alergias/confirmación. Cambiar a un turno que no contiene la mesa elimina la ficha anterior y su parámetro de mesa, para no comandar una reserva fuera del contexto visible.
- **Operaciones:** los callbacks de `ServiceWorkspace` llegan a los mismos métodos de `TableServiceDesk`. La página mantiene `GuardAsync`, permisos, errores y el segundo toque de `ServeAsync`. `TableServiceDesk.UtcNow` da la hora para medir la espera en cocina.
- **Sin reserva:** formulario desplegable con nombre opcional y personas; cancelar no escribe datos. La mesa pendiente se presenta con explicación y «Sentar» para quien puede editar; la carta sigue consultable, con pedidos deshabilitados hasta sentarla.
- **Lista de espera (`WaitingList`):** sale bajo el encabezado solo si alguien espera, con personas, minutos y los botones «Sentar» y «Se fue». Si no cabe, dice por qué.
- **Lugares al sentar sin reserva (`WalkInPanel`, 29 dic 2026):** cuando no se puede sentar, el botón pasa a «Mandar a espera». Si hoy ya no se recibe a nadie, en lugar del formulario sale el aviso `SeatingRoom.Notice` con dibujo (`venue-closed.svg`): qué pasa, a qué hora atendió y cuándo vuelve a abrir. Si no hay ningún horario, lleva a ponerlo. Con cupo, al abrir el panel se consulta `RoomAsync` y se ven sentados, reservados por llegar y libres del horario en curso. Si el grupo no cabe, lo dice y «Sentar» queda apagado; si el servidor lo rechaza, los lugares se vuelven a consultar.

### `ServiceTableDirectory.razor`

Desde el 30 de diciembre de 2026 cada mesa lleva un dibujo pequeño (`TableGlyph`) con el color de cada silla. Sale de `TableSummary.Seats`, calculado con las mismas consultas que ya hacía la lista.

La lista de mesas del turno. Las fichas salen de `TableSummary`: `Clashes`, `Pending`, `InKitchen` y `AllServed`. Ya no usa las ilustraciones `table-*.webp`. El filtro «Por llegar» junta Por confirmar y Confirmada.

### `ServiceWorkspace.razor`

Componente presentacional sin servicios inyectados. Recibe la mesa, carta, permiso de edición, estado ocupado, silla que pide, selector de alergias, línea en confirmación y `UtcNow`; emite callbacks para las operaciones existentes.

- **Encabezado:** restaurante y turno, nombre, personas y origen; a la derecha el estado y «Alergias de la mesa». Las alergias de toda la mesa salen en una fila debajo solo si hay alguna o si el selector está abierto.
- **Dibujo de la mesa (`TableDrawing`, 30 dic 2026):** sustituye a las pestañas de sillas. Una silla por persona, vista desde arriba, con el color de lo que más urge (`SeatLook`): choque de alergia, por mandar, lista, en cocina, servida o sin pedir. El «!» marca una alergia aunque no haya choque. Cada silla es un botón con `aria-pressed` y dice en palabras cómo va. Elegirla también la vuelve la silla que pide en la carta; tocarla otra vez, o «Ver toda la mesa», vuelve a la mesa entera. Diseño en [`docs/design/illustrated-tables`](../../design/illustrated-tables/README.md).
- **Mesas juntas:** se dibujan pegadas, con su letra, y pasan a otro renglón si no caben. Arriba se elige «Toda la mesa» o una de ellas; al elegir una se pide para su primera silla. En pantallas angostas las sillas no llevan texto y sale la leyenda de colores.
- **Tamaño del dibujo:** depende de la altura de la pantalla (`--seat-w`), para dejar la comanda a la vista. Con más de seis sillas por lado se compacta y usa la leyenda. El total queda fijo abajo.
- **Fila de la silla (de la opción B):** con una silla elegida se ven sus alergias y el botón «+ Alergia», que abre el mismo `FlagPicker`. Si otra silla tiene un platillo que choca, se avisa «Revisa también las otras sillas», porque la pestaña lo esconde.
- **Comanda por estado:** tres grupos, «Por mandar a cocina», «En cocina» y «Servido», cada uno con su vacío explicado. Cada platillo lleva su silla (S1, S2…), nota, precio y su acción a la vista: quitar (un botón con icono) si no se ha mandado, «Servido» si está en cocina, con el segundo toque «Ya confirmé, servir» cuando choca. Lo que está en cocina dice «Mandado hace N min». El aviso de choque nombra la alergia y la silla. Lo último que se pidió va arriba.
- **Colores de la pantalla (29 dic 2026):** «El color avisa», opción B de [`docs/design/service-colors`](../../design/service-colors/README.md). El fondo de la página es el del layout, igual en todo el sistema, y **no se toca**; el color fuerte aparece solo donde alguien tiene que actuar y se apaga en cero:
  - Ámbar (`--service-act`): por mandar a cocina.
  - Naranja (`--service-late`): en cocina. En la lista solo lo lleva la mesa que más espera (`ShiftPulse.LongestWait`); no hay un límite de minutos porque nadie lo ha definido.
  - Rojo (`--service-stop`): choque de alergia.
  - Bordes de 1 px en gris azulado (`--service-line`); lo elegido, en verde suave (`--service-pick`). Nada de bordes gruesos ni oscuros.
  - Se definen en `Service.razor.css` y los heredan los paneles.
  - Los pasteles por zona que hubo antes el mismo día se descartaron: «no transmiten nada».
- **Comanda en tres columnas:** «Mandar a cocina» y «Servir lo de cocina» están en su columna y no en el pie. Mandan toda la mesa aunque se mire una silla, y entonces el botón lo dice. Con menos de 480 px las columnas se apilan.
- **Sin desplazar la página:** la comanda y la Carta miden lo que queda de pantalla (`100dvh - 21.5rem`, con un mínimo de 43.5rem desde el 30 de diciembre de 2026, para que quepan el dibujo de la mesa y las tres columnas). Si una columna no cabe, se desplaza solo su lista; el botón de la columna y el total siguen a la vista. Las tarjetas de arriba van en un renglón para dejarle sitio.
- **Carta:** la ficha «Pidiendo: Silla N» reemplaza al selector «Para Silla N». Búsqueda sin acentos, filtros de dieta (Toda la carta, Sin mariscos, Sin gluten, Vegetariano) y, si la silla tiene alergias, la casilla «Ocultar lo que choca con sus alergias» (de la opción B), encendida de entrada. El contador dice cuántos platillos ocultó. Apagarla muestra los que chocan con su aviso. Cambiar de mesa limpia búsqueda, filtro, casilla, pestaña y vista móvil.
- **Anchos:** por encima de 760 px del contenedor, comanda y carta (21.25 rem) conviven; por debajo se alternan con «Comanda» y «Carta · Silla N». Debajo de 480 px las pestañas van en un renglón con desplazamiento horizontal y la acción del platillo baja de renglón. El pulso usa la rejilla de `KpiGrid`, igual que las demás pantallas.
- **Estados:** los filtros son rectángulos de esquinas de 8 px y 36 px de alto, no píldoras, con el número en su propia ficha. Los buscadores usan el foco nativo de `form-control`; el contorno de 3 px es solo para botones y enlaces. Un botón de contorno enfocado conserva su contorno; con el ratón encima, al pulsarlo o con `aria-expanded="true"` se rellena de verde con texto blanco. Antes se quedaba verde con el texto oscuro, porque la regla del color llevaba `!important`.
- Fichas pastel con `color-mix` sobre `--custom-white`, texto en el tono del tema, para que el oscuro funcione sin reglas aparte. `FlagPicker.StandardButtons` se conserva.

### `JoinTablesPanel.razor` y `WalkInPanel.razor` · juntar mesas

- **Llega un grupo grande:** en «Sentar sin reserva», con más de cuatro personas se proponen las mesas, se pueden cambiar y se ve el dibujo. Si alguna mesa pasa de seis, sugiere agregar otra. Los tamaños se guardan también si el grupo pasa a la lista de espera.
- **Ya están sentados:** «Juntar mesas» en la mesa abierta. El panel ocupa el lugar de la comanda, no es una página nueva. La mesa abierta es la que recibe a las demás. De entrada cada una conserva su cuenta.
- **Más mesas:** la otra pestaña del panel, para una reserva o un grupo que ya está sentado.

### `Checks.razor` · `/restaurant/checks/{mesa}`

- **«Por mesa» (30 dic 2026):** solo aparece si se juntaron mesas que ya estaban sentadas. Cada cuenta se llama «Mesa B · Ana Torres» y se carga al folio de su propia estancia.

- **La forma de pagar:** al abrir, se deduce de las etiquetas de las cuentas que ya existen.
- **La propina:** se elige en porcentaje (10, 15, 20 %) y se redondea a centavos.
- **Al folio:** solo aparece cuando la mesa es de un hospedado.

### `Tips.razor` · `/restaurant/tips`

- Rediseño del 22 de diciembre de 2026: opción A de la maqueta [Propinas · propuesta](https://claude.ai/artifact/GyDd4awzzFFDhEFg8oXeKF), «Reparto en una vista». Sustituye la propuesta 3 del 11 de diciembre (bloque grande de saldo a la izquierda y tres estados vacíos con ilustración).
- La cabecera lleva el título, la fecha y «Ir a Servicio» en color. Desde el 30 de diciembre de 2026 hay dos pestañas, «Hoy» e «Historial». «Hoy» ya no tiene selector de fecha porque solo se reparte el día en curso; al volver a ella después de medianoche, carga el día nuevo.
- **La propuesta de reparto:** sale de `TableCheckRules.Suggest()`, que reparte en proporción a las cuentas cobradas. Al abrir, se marca a quien cobró cuentas ese día.
- **El comando:** se genera una vez por reparto. Si se pulsa dos veces, no se reparte dos veces.

### `TipsHistory.razor` y `TipsSheet.razor`

- **Periodo:** 7, 30 o 90 días, o fechas propias con `AppDatePicker`. El límite es de `TipRange.MaxDays` (90) días contando hoy; lo valida también `TipPayoutStore.RangeAsync()`, no solo el calendario.
- **Contenido:** cuatro tarjetas de resumen, las cuentas con propina y los repartos, del más reciente al más antiguo y con páginas de diez.
- **Excel:** `TipWorkbook` arma tres hojas, Resumen, Cuentas y Repartos, con todo el periodo y no solo la página a la vista.
- **PDF:** usa la impresión del navegador (`auraStayPrint`), como Reportes. Ahí se elige «Guardar como PDF». `TipsSheet` se pinta solo mientras se imprime y también lleva todo el periodo.
- **Permiso:** consultar y exportar pide el de ver Restaurante; repartir sigue pidiendo Crítico.
- Pruebas en `TipsHistoryTests` y el rango en `TableServiceSqlTests`.

### `TipsWorkspace.razor`

- Componente de presentación sin servicios. Recibe el día, el equipo, la selección, el método, los importes y los permisos, y emite eventos para el método, la persona, el monto manual y el registro.
- **Pulso:** cuatro `KpiCard` del componente compartido (`Common/Ui/Kpis`, tarjetas v3) dentro de `KpiGrid`: Por repartir (principal), Terminal (información), Efectivo (naranja) y Repartido (bien); en cero, neutras. `::deep .kpi-grid` baja su margen para que el espacio con lo de abajo sea el de las demás pantallas. El área de trabajo deja 1.5 rem al final para que la tabla no quede pegada al borde de la tarjeta de la página.
- **Día sin cuentas con propina ni repartos:** un solo aviso con «Ir a Servicio». No se muestran el reparto, las cuentas ni el historial vacíos.
- **Repartir al equipo:** encabezado con una línea que explica el método y un control segmentado (Por cuentas, Partes iguales y Manual; las etiquetas cortas viven aquí y `T.Method` sigue para el historial). Cada persona va en un renglón: casilla, avatar, cuentas cobradas y propina que dejaron, barra de su parte contra el saldo por repartir y monto (campo numérico en Manual). En el pie: personas, total propuesto, una ficha «Sin saldo pendiente» / «Quedan $X sin repartir» / «Pasa por $X» (`data-state` even / short / over) y «Registrar reparto · $X».
- **Validaciones en pantalla:** en Manual, `TableCheckRules.ManualTip` lee cada monto. En blanco vale cero; un texto que no es número, un negativo, más de dos decimales o un monto mayor que el saldo dejan el campo en rojo (`is-invalid`, `aria-invalid` y aviso debajo) y el campo muestra lo que se escribió. Con montos marcados, sin caja abierta (con enlace «Abrir mi caja» a Pagos) o sin efectivo suficiente, un aviso rojo bajo el pie apaga el botón. Quien está elegido sin monto se anuncia: no entra en el reparto. El pie cuenta solo a quien recibe algo.
- **Confirmación:** «Registrar reparto» abre una franja «¿Registrar el reparto de $X?» con «Volver» y «Sí, registrar»; solo esta última registra. Se cierra sola si cambia el total, si deja de poderse registrar o mientras se registra. `Tips.RegisterAsync` también se niega con montos marcados.
- **Consulta y día repartido:** un perfil sin permiso de reparto ve la nota «Consulta de propinas»; un día con todo repartido, «Todo repartido». En ambos casos la línea del encabezado da lo repartido frente a lo que dejaron las cuentas.
- **Repartos registrados:** columna derecha con una tarjeta por reparto (hora, método, personas y salida de caja). Sin repartos, una línea punteada.
- **Lo que dejó cada cuenta:** tabla a todo el ancho debajo, con totales; los guiones de las celdas vacías van en gris.
- **Anchos (container queries de `tips`):** la barra de reparto se oculta; a 620 px la tabla cambia por fichas; a 520 px el control segmentado ocupa el ancho y el monto baja bajo el nombre.
- El foco de 3 px es solo para botones y enlaces; los campos usan el de `form-control`. Los botones de contorno de la cabecera no se quedan verdes con el texto oscuro después del clic.
- Pruebas en `TipsWorkspaceTests`: consulta sin controles, importes cero, válidos y excesivos, campos solo en Manual, día vacío con un solo aviso, bloqueo durante el registro, y la barra con la ficha del saldo contra lo que queda por repartir.

### Detalle de mesa del panel

- **`Dashboard.razor`:** lee la comanda con `TableServiceDesk` y se la pasa a `DashboardTableDetail` como `Order`. El componente no inyecta servicios, así que sus pruebas lo pintan sin base de datos.
- **Si la comanda no se lee:** queda en el log, y la tarjeta enseña «Todavía no pide».

## Pruebas

### `ServiceHistory` y `TableHistoryStore` · 29 de diciembre de 2026

Servicio tiene dos pestañas: «En servicio» e «Historial» (`?vista=historial`). No es una pantalla nueva.

- **Lo pagado sale de «En servicio».** `Service.LoadTablesAsync` quita las mesas liberadas, y los turnos salen de las que quedan: un horario sin nadie por atender desaparece solo. Si no queda ninguna, se dice y se ofrece el historial. Un enlace a una mesa ya pagada abre el historial.
- **Historial:** mesas con todo pagado, por día de servicio, con cliente, origen, forma de pago, quién cobró, propina y lo devuelto. Filtra por externos u hospedados, periodo y búsqueda por nombre, teléfono o cuenta.
- **Quién viene** (`Arrival`): al sentar sin reserva se elige externo u hospedado. Al externo se le pide nombre, y teléfono si lo da, porque la mesa es su único registro. El hospedado se elige entre las estancias en casa y la mesa queda ligada a su reserva, con las personas de la estancia ya puestas (adultos y menores), que se pueden cambiar si no vienen todos. Si esa estancia ya tiene mesa reservada hoy en el restaurante, se avisa y se ofrece sentar esa (`InHouseGuest.Reserved`), para no apartar lugares dos veces. La mesa queda ligada porque antes toda mesa sin reserva quedaba como externa y no se podía cargar al folio.
- **`RenameAsync`** corrige nombre y teléfono de un externo, también en mesas ya pagadas. Los de un hospedado salen de su reserva.

### `Checks` · presentación del 29 de diciembre de 2026

Sustituye a la del 16 de diciembre. Maqueta aprobada: https://claude.ai/artifact/D3Ni11KtL2TJBEyPXE7eZn

- Ocupa todo el ancho en tres partes: quién paga, qué consumió y el cobro. Arriba, cuánto falta y cuánto va pagado.
- Las pestañas son `AppTabs` con icono y una línea de explicación (`TabOption.Hint`).
- **Las cuentas se arman solas** al elegir la forma de pagar o cambiar una silla. Por grupos empieza repartiendo las sillas entre A y B; en pago parcial, la primera paga ahora.
- Si después se pide algo en una silla que no estaba en ninguna cuenta, se avisa y se ofrece repartir de nuevo.
- La propina empieza en «Sin». Con terminal, llega por la terminal salvo que se cambie.
- La pantalla no está en el menú: `MenuPlan.OwnerPath` marca Servicio.

### `Checks` · presentación del 16 de diciembre de 2026 (sustituida)

CSS aislado sobre la estructura aprobada de `Cuentas.dc.html`: superficies del tema, texto de lectura de 14 px, totales de 26 px, cuatro modos en escritorio/dos en tableta/uno en móvil estrecho y cuentas en dos/una columna. Los grupos A/B/C tienen color contenido, conservando siempre la letra escrita y el estado seleccionado. Navegación, elección de método/propina y cobro usan botones nativos del panel. El recibo usa la superficie de éxito y un icono; no se cambian cálculos, autorizaciones, porcentajes ni condiciones para cobrar. Los controles se bloquean durante la operación existente `_busy`.

El bloque `@code` de `Checks` se conserva. La revisión de escenarios con cuentas y grupos se realiza con un host temporal en memoria; no se guardan consumos ni cobros en la propiedad local.

### Mesas ilustradas y mesas juntas · 30 de diciembre de 2026

- `TableLayoutTests`: el reparto de personas, los tamaños guardados, el color de cada silla, las cuentas por mesa y el folio, sin base.
- `TableDrawingTests`: una silla por persona, la vista previa sin botones y lo que propone el panel de entrada.
- `TableServiceSqlTests`: juntar tres mesas con una hospedada, juntar con parte ya pagada y volver a juntar, los rechazos, un grupo grande y dos meseros a la vez.

### [`tests/Restaurant/ServiceWorkspaceTests.cs`](../../../tests/AuraStay.Tests/Restaurant/ServiceWorkspaceTests.cs)

Diez casos de render e interacción en memoria (22 dic 2026): permisos de consulta/edición, mesa pendiente sin pedidos, canceladas excluidas, grupos por estado con la espera en cocina, pestaña de silla con el aviso de las otras sillas y «+ Alergia», confirmación individual, carta que oculta lo que choca hasta apagar la casilla, filtros de dieta, búsqueda sin acentos y limpieza al cambiar de mesa. Las comprobaciones de marcado usan expresiones regulares porque el CSS aislado agrega un atributo `b-…` a cada etiqueta. No llaman a SQL.

### [`tests/Restaurant/ServiceTableDirectoryTests.cs`](../../../tests/AuraStay.Tests/Restaurant/ServiceTableDirectoryTests.cs)

Filtros Sentadas / Por llegar, búsqueda sin acentos y por cabaña, las fichas de lo pendiente y el bloqueo mientras corre una operación.

### [`tests/Restaurant/ShiftPulseTests.cs`](../../../tests/AuraStay.Tests/Restaurant/ShiftPulseTests.cs)

Las cuatro cifras del pulso, el turno tranquilo dicho con palabras y varias mesas con choque.

La versión anterior del rediseño se verificó junto con `RestaurantReadOnlyRenderingTests`, `TableCheckRulesTests` y `Dashboard.RestaurantViewTests`: **39/39 aprobadas**. Chromium revisó la vista real sin escribir y un host temporal con el escenario ilustrativo de la propuesta para agregar, quitar, enviar y servir, además de teclado, oscuro, consulta y anchos de 320 a 1568 px. Los datos del host son exclusivamente de memoria; no se sembraron pedidos en la propiedad local. Informe y evidencia en `design-qa.md` de la raíz.

### [`tests/Restaurant/TableServiceSqlTests.cs`](../../../tests/AuraStay.Tests/Restaurant/TableServiceSqlTests.cs)

Prueba los stores contra la base. Cada prueba crea su restaurante y su carta; si cobra, abre su caja con 500 de fondo y la borra al terminar.

- **Sin caja abierta:** si otra prueba de la colección dejó una caja abierta, esta prueba no puede comprobarlo y termina sin afirmar nada.
- **El reparto:** usa la fecha local de hoy, porque las cuentas se cierran con el reloj real.
- **El resumen de mesas:** la prueba del pedido sin reserva lee `TablesAsync` después de mandar a cocina y después de servir, y comprueba lo pendiente, lo servido, el choque y la hora de envío.

### [`tests/Restaurant/TableCheckRulesTests.cs`](../../../tests/AuraStay.Tests/Restaurant/TableCheckRulesTests.cs)

Prueba las cuatro formas de pagar, la propina según el pago, los folios, el reparto y los choques de alergia.

### [`tests/Restaurant/TableOrderSchemaSqlTests.cs`](../../../tests/AuraStay.Tests/Restaurant/TableOrderSchemaSqlTests.cs)

Lo que la base sostiene sola: varias cuentas por mesa, un cobro sin reserva con su propina aparte, el dueño único de un cobro, las propinas imposibles, la silla 0, más de veinte platillos y el reparto que no se repite con el mismo comando. Cada prueba crea su restaurante, su mesa y, si hace falta, un turno de caja cerrado, y lo borra al terminar.

## Avisos entre cocina y sala · 29 de diciembre de 2026

### `TableAlerts`, `TableServiceDesk` y `LiveFeed`

- **Comanda nueva** (`restaurant.order_sent`): sale al mandar a cocina, solo con lo que se mandó en ese momento. Es para quien tiene el permiso de Cocina. Las alergias van primero, porque la campana corta el texto. Al webhook solo va que las hay, sin decir cuáles.
- **Listo para servir** (`restaurant.order_ready`): va a quien pidió cada platillo, un aviso por mesero. Quien lo marcó no se avisa a sí mismo.
- **«Listo» no es un estado nuevo.** El platillo sigue `in_kitchen` con `ReadyAtUtc`, así que cuentas, cobros e historial no cambian. Quien no use el permiso sigue sirviendo directo, como antes.
- **`TableView.Servable`:** si hay algo listo, «Servir» se lleva solo eso; si cocina no marca nada, se lleva todo. Lo que choca con una alergia sigue yendo uno por uno.
- **`TableView.Moved`:** los platillos que movió la operación. No se deducen por la hora: dos envíos podrían compartirla.
- **Se repiten a propósito** (`StaffAlert.Repeats`): dos comandas de la misma mesa son dos avisos, aunque nadie haya leído el primero.
- **Campana:** a quien ve el centro completo no le suenan las comandas si no tiene Cocina, ni lo listo de otra persona. En Notificaciones sí salen todos.
- **`LiveFeed`** avisa a las otras sesiones abiertas para que relean; no lleva datos. Vale para un solo proceso, como el chat. Servicio espera si hay algo en curso y tira lo leído si la mesa cambió mientras tanto.
- **Varios restaurantes:** el permiso no distingue restaurante. El aviso dice de cuál es.

## Propina con otro porcentaje · 29 de diciembre de 2026

### `Checks.razor`

«Otro» pide un porcentaje entre 1 y 100. Sin él no se puede cobrar, para que no se cierre una cuenta sin la propina que se quiso poner.
