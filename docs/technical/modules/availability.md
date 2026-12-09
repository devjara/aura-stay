# Disponibilidad y calendario · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/availability.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Features/Hospitality/Availability/Availability.razor`](../../../src/AuraStay.Web/Features/Hospitality/Availability/Availability.razor)

En `<PageTitle>Disponibilidad · AuraStay</PageTitle>`:

Vista de Disponibilidad (Features/Hospitality/Availability).

Calendario maestro tipo tape chart: qué está libre, qué entra y sale hoy,
y dónde quedan huecos por vender.

Igual que en Reservaciones, esta página es el único punto que habla con
los stores; los componentes hijos son presentacionales y avisan hacia
arriba con EventCallback.

El panel de detalle y el modal de nueva reserva se reutilizan tal cual del
slice de Reservaciones: es la misma reserva, así que debe abrirse igual
desde los dos sitios. Lo propio de aquí es solo el bloqueo manual.

En `<TapeChart @key="_chartKey"`:

La key fuerza un componente nuevo al cambiar la ventana: el ancho de
columna y el número de celdas cambian, y con ellos lo que el JS tiene
enganchado. Es más honesto remontar que parchear el estado del DOM.

En `<BookingDetailPanel Booking="_selected"`:

── Reutilizados del slice de Reservaciones ──

En `<QuickBlockModal IsOpen="_showQuickBlock"`:

── Propio de esta vista ──

En `<div class="page-header-breadcrumb mb-3">`:

Start::page-header

En `@if (_banner is { } banner)`:

End::page-header

En `private bool WhatsAppEnabled { get; set; } = true;`:

Sale de `PropertyService`: el ajuste vive en `core.Properties`.

En `private bool _canEdit;`:

Solo para no ofrecer lo que va a fallar: el servidor lo vuelve a comprobar.

En `WhatsAppEnabled = (await Property.GetAsync())?.WhatsAppEnabled ?? true;`:

Sin propiedad en la sesión se deja encendido, que es como venía
hardcodeado: esconder el botón por no poder leer el ajuste sería
quitarle a recepción una herramienta por un fallo de sesión.

En `if (_loading || !AvailabilityDateWindow.Around(Store.Today).Contains(filter)) return;`:

Puede llegar un segundo evento antes de que el navegador reciba el
estado inerte. No se solapan lecturas sobre el contexto del circuito.

En `private async Task OpenDetailAsync(Guid bookingId)`:

── Overlays. Son excluyentes: dos backdrops apilados dejan a recepción
   sin saber cuál está respondiendo. ──

En `if (_selected is null)`:

Abrir el detalle de algo que ya no está sería peor que no abrir nada.

En `private Task<IReadOnlyList<string>> ProbeConflictsAsync(string unitName, DateOnly from, DateOnly to) =>`:

── Celda vacía del calendario ──

En `private async Task<IReadOnlyList<string>> CreateBlockAsync(QuickBlockModal.BlockRequest request)`:

── Comandos ──

En `private async Task<IReadOnlyList<string>> CreateBlockAsync(QuickBlockModal.BlockRequest request)`:

Llama a `StateHasChanged` a mano. Blazor lo hace solo tras un `EventCallback`, pero esto entra como `Func<,>` —hace falta para poder devolver los conflictos, y un EventCallback no devuelve nada—, así que el renderer no se entera de que la página cambió: el modal se quedaba abierto y la cinta sin redibujar aunque el bloqueo ya estuviera creado.

En `var result = await Store.CreateBlocksAsync(`:

Mismo alta en lote que usa la pantalla de Bloqueos manuales: la
regla de todo-o-nada vive en el servicio, no en cada página.

En `await ReloadAsync();`:

Una cancelación libera la unidad: el calendario tiene que reflejarlo.

En `await ReloadAsync();`:

El punto de saldo pendiente de la barra puede haberse apagado.

En `private async Task<NewBookingModal.CreateOutcome> CreateBookingAsync(`:

El alta nace de pinchar una celda libre del calendario, asi que es una reserva concreta y lo siguiente que se mira es esa celda ya ocupada. En Reservaciones se encadenan altas y por eso alli se queda abierto.

En `Booking created;`:

Ahora sí se guarda en SQL, por el mismo BookingService que
Reservaciones: con sus comprobaciones de disponibilidad, tarifas y
descuento. Sus negativas vuelven al modal, que sigue abierto.

En `if (created.CheckIn > _filter.LastDay || created.CheckOut < _filter.Anchor)`:

Si cae fuera de la ventana visible, se mueve la ventana hasta ella:
crear algo y no verlo aparecer deja dudando de si se guardó.

En `return NewBookingModal.CreateOutcome.Succeeded(`:

El modal ya se cerro, asi que este mensaje no llega a verse: la
cinta de la pagina es la que lo cuenta. Se devuelve igual porque el
contrato lo pide y mentir con un fallo seria peor.

### [`Features/Hospitality/Availability/AvailabilityCalendar.razor`](../../../src/AuraStay.Web/Features/Hospitality/Availability/AvailabilityCalendar.razor)

En `private Tasks[] CalendarTasks => Segments.Select((s, i) => new Tasks`:

El paquete usa ids int y fin inclusivo; el dominio conserva Guid y salida exclusiva.

### [`Features/Hospitality/Availability/AvailabilityLegend.razor`](../../../src/AuraStay.Web/Features/Hospitality/Availability/AvailabilityLegend.razor)

En `<div class="tape-legend">`:

Tira de leyenda + resumen, en una sola línea.

Deliberadamente no son cuatro tarjetas de KPI: el alto vertical es lo que
más escasea en esta pantalla y el calendario se lo merece todo. Los tres
datos del periodo caben a la derecha de la leyenda sin robar una fila.

### [`Features/Hospitality/Availability/AvailabilityToolbar.razor`](../../../src/AuraStay.Web/Features/Hospitality/Availability/AvailabilityToolbar.razor)

En `<div class="card custom-card mb-3 availability-timeline-toolbar">`:

Barra de control temporal.

Izquierda: dónde estoy. Centro: moverme. Derecha: filtrar y actuar.
Todo en una fila para no gastar alto vertical, que es lo que necesita
el calendario.

En `<div class="d-flex align-items-center gap-2">`:

── Dónde estoy ──

En `<div class="d-flex flex-wrap align-items-center gap-2">`:

── Navegación ──

En `<div class="d-flex flex-wrap align-items-center gap-2">`:

── Filtrar y actuar ──

### [`Features/Hospitality/Availability/Models/AvailabilityModels.cs`](../../../src/AuraStay.Web/Features/Hospitality/Availability/Models/AvailabilityModels.cs)

#### `BlockKind.ExternalIcal`


Se pintan y cuentan como ocupación, pero **no se crean, editan ni liberan a mano**: las escribe la sincronización y la siguiente pasada desharía cualquier cambio. Por eso no aparecen entre los motivos que se ofrecen al bloquear (`BlockKindRules.Selectable`).

#### `BlockPhase`


No se guarda en el bloqueo: se deduce de sus fechas con `ManualBlock.Phase`. Guardarlo obligaría a recorrer la tabla cada medianoche para pasar los "Próximo" a "En curso", y un bloqueo guardado con la fase equivocada mentiría hasta que alguien lo tocara.

#### `ManualBlock`


`To` es exclusivo, igual que el check-out de una reserva: un bloqueo del 10 al 12 ocupa las noches del 10 y del 11, y el 12 la unidad ya se puede vender. Mantener el mismo convenio en los dos evita tener que recordar cuál es cuál al dibujarlos en la misma fila.

#### `ManualBlock.ExportToIcal`


Casi siempre sí: una unidad en obra tampoco se puede vender por Booking o Airbnb. Pero hay bloqueos que son solo contables —cortesías, inventario, una unidad que se guarda para recepción— y publicarlos en las OTAs regalaría disponibilidad que sí existe. Por eso es una decisión por bloqueo y no un ajuste global.

#### `ManualBlock.Phase()`


Con `To` exclusivo, un bloqueo que libera hoy ya está terminado: la unidad se puede vender esta noche. De ahí que el corte sea `To <= today` y no `To < today`.

#### `ManualBlock.NightsWithin()`


Es lo que necesita el KPI de noches fuera de venta del mes: un bloqueo del 28 de octubre al 3 de noviembre aporta 2 noches a noviembre, no 6. Contarlo entero en los dos meses sería inflar la cifra que gerencia usa para medir inventario perdido.

#### `AvailabilityHold`


En producción esto lo sostiene `sp_getapplock` en SQL Server; aquí es un registro en memoria con su hora de caducidad. Recepción necesita verlo en el calendario para no vender por teléfono lo que la web está cobrando.

#### `AvailabilityDisplay.BadgeClass()`


Solo la tabla usa estos colores. En el tape chart todos los bloqueos comparten el gris rayado a propósito: ahí lo que el ojo tiene que distinguir es "esto no es una reserva", no de qué tipo de bloqueo se trata. Seis colores más en la cinta la volverían ilegible.

#### `BlockBatchResult`


Las dos listas no se llenan nunca a la vez. Devolver los conflictos como datos y no como excepción es lo que permite al modal pintarlos dentro del formulario sin perder lo que el usuario ya escribió.

### [`Features/Hospitality/Availability/Models/TapeChart.cs`](../../../src/AuraStay.Web/Features/Hospitality/Availability/Models/TapeChart.cs)

#### `TapeSegment`


La geometría se calcula aquí, en `Place`, y no en el marcado: es la única parte de la vista con aritmética de verdad y conviene poder probarla sin navegador.

**Medias celdas.** Una barra empieza a mitad del día de entrada y acaba a mitad del día de salida. Así la reserva que sale el 14 ocupa la mitad izquierda de esa columna y la que entra el 14 la mitad derecha: se tocan sin encimarse, que es como se lee un tape chart de hotel.

#### `TapeSegment.Place()`

En `var rawStart = (from.DayNumber - windowStart.DayNumber) + 0.5;`:

Media celda a cada lado: el convenio de los tape charts.

En `if (width <= 0)`:

Un tramo de cero noches (from == to) no tiene nada que dibujar.

### [`Features/Hospitality/Availability/QuickBlockModal.razor`](../../../src/AuraStay.Web/Features/Hospitality/Availability/QuickBlockModal.razor)

En `@if (_overlay.IsMounted)`:

Bloqueo manual: saca una o varias unidades de venta sin crear una reserva.

Es el mismo componente que se abre desde el calendario (+ Bloqueo rápido,
o arrastrando sobre una fila) y desde la pantalla de Bloqueos manuales, en
alta y en edición. Un segundo modal "igual pero para la lista" acabaría
divergiendo: dos validaciones distintas de la misma regla, y la fecha en
la que alguien descubre que una de las dos se quedó atrás es la fecha en
la que se vende una unidad en obra.

Mismo patrón de overlay que NewBookingModal (clases de Bootstrap movidas
desde C# y OverlayAnimator secuenciando las fases), para que todas las
ventanas de la app se abran igual.

No cotiza ni cobra: un bloqueo no tiene folio. Lo único que valida contra
los datos es que el rango esté libre, y eso lo contesta el servicio.

En `@for (var i = 0; i < Units.Count; i++)`:

El id sale del índice y no del nombre de la unidad:
un nombre con espacios o acentos haría ids frágiles,
y un hash podría repetirse y emparejar una etiqueta
con la casilla de otra unidad.

En `<button type="submit" class="btn btn-sm btn-primary"`:

Deshabilitado mientras haya conflictos, como pide el diseño.
No basta con pintar el aviso: el botón activo invita a
reintentar lo mismo, y el servicio lo rechazaría igual.
Cualquier cambio en fechas o unidades los limpia.

En `[Parameter]`:

En edición la unidad queda fija y el alcance múltiple desaparece: un bloqueo es de una unidad, y "editar varios a la vez" sería otra operación con otras reglas.

En `public sealed record BlockRequest(`:

`UnitNames` es una lista incluso con una sola unidad: así la página tiene un único camino y no dos ramas que mantener. En edición trae exactamente una, la del bloqueo.

En `MinDate = new DateTimeOffset((from < Today ? from : Today).ToDateTime(TimeOnly.MinValue)),`:

Un bloqueo de mantenimiento puede empezar ayer (ya se empezó la
obra), así que el mínimo cede ante el preset y ante el bloqueo
que se está editando.

En `if (multiple)`:

Lo ya elegido se conserva en los dos sentidos: quien marca tres
cabañas y toca "Una unidad" por error no debería perderlas.

En `_conflicts = [];`:

Los conflictos se calcularon con otra selección: ya no dicen nada.

En `_conflicts = [];`:

Un conflicto calculado con las fechas anteriores ya no dice nada.

En `StateHasChanged();`:

OnChange de Flatpickr es un Action, no un EventCallback: hay que
pedir el re-render a mano.

En `public IReadOnlyList<string> EffectiveUnits => MultipleUnits`:

Un solo sitio donde se resuelve, para que el botón de enviar y la petición nunca cuenten distinto.

En `if (Nights > 90)`:

90 noches es ya una baja de inventario, no un bloqueo operativo:
a partir de ahí lo normal es retirar la unidad del catálogo.

### [`tests/Support/Fixtures/AvailabilityMockService.cs`](../../../tests/AuraStay.Tests/Support/Fixtures/AvailabilityMockService.cs)

Datos de prueba. Desde el 9 de diciembre de 2026 vive en el proyecto de pruebas y la aplicación no lo usa: la «semilla» que se menciona abajo es la de la base temporal de las pruebas.

#### `AvailabilityMockService`


Las reservas **no** se duplican aquí: se piden a `BookingMockService`, que es su dueño. Si cada vista tuviera su copia, un check-in hecho desde el panel de detalle no se vería en el calendario y nadie sabría cuál de las dos miente.  Scoped, igual que el store de reservas, para que la demo de un usuario no se filtre a otra sesión.

#### `AvailabilityMockService.AvailabilityMockService()`

En `_blocks = BuildBlocks(bookings.Units, bookings.Snapshot, bookings.Today);`:

El orden importa: las retenciones tienen que esquivar también los
bloqueos, así que se siembran después y recibiéndolos.

#### `AvailabilityMockService.BuildChartAsync()`

En `var inWindow = await _bookings.QueryAsync(`:

Se piden al dueño de las reservas, con su propio filtro de rango.

En `var live = inWindow.Where(b => b.Status is not BookingStatus.Cancelled).ToList();`:

Una cancelada no ocupa la unidad: en el calendario no existe.

#### `AvailabilityMockService.Blocks`


Este servicio es el **dueño** de los bloqueos: el calendario los pinta y la pantalla de Bloqueos manuales los lista, pero los dos leen de aquí. Con una copia en cada vista, liberar un bloqueo desde la lista no se vería en la cinta y nadie sabría cuál de las dos miente, que es el mismo motivo por el que las reservas se le piden a `BookingMockService` en vez de duplicarlas.

#### `AvailabilityMockService.FindConflictsAsync()`


Es la misma pregunta que contestará `AvailabilityService` contra SQL con `sp_getapplock`; aquí se resuelve en memoria pero con el mismo criterio de solape, que es lo que importa que sea correcto.

**Parámetro `ignoreBlockId`:** Bloqueo que no cuenta como conflicto. Lo necesita la edición: un bloqueo siempre choca consigo mismo, y sin excluirlo no se podría alargar un día una obra ya registrada.

En `foreach (var booking in all.Where(b =>`:

Solape de intervalos semiabiertos: [a,b) choca con [c,d) si a<d y c<b.
Con esta forma, un check-in el mismo día que el check-out de otro no
es conflicto, que es justo lo que permite la mitad de celda.

#### `AvailabilityMockService.CreateBlockAsync()`

#### `AvailabilityMockService.CreateBlocksAsync()`


Es **todo o nada**: si alguna unidad choca, no se crea ninguna. Una fumigación de cuatro cabañas en la que entran tres y falla una deja el trabajo a medias sin que nadie se dé cuenta, y la cuarta se seguiría vendiendo. Por eso se comprueban todas antes de escribir ninguna.  Vive aquí, con los datos, y no en la pantalla de Bloqueos manuales: el calendario crea bloqueos también, y la regla de todo-o-nada tiene que ser la misma vista desde donde se cree.

En `conflicts.AddRange(reasons.Select(r => $"{unitName} · {r}"));`:

El nombre de la unidad delante: con varias seleccionadas,
"AUR-2026-0087 del 27 al 29" no dice en cuál está el problema.

#### `AvailabilityMockService.UpdateBlockAsync()`


La unidad no se puede cambiar. Mover un bloqueo de unidad es, en la práctica, liberar una y bloquear otra: dos decisiones operativas distintas, y quien lo haga debería ver los conflictos de la unidad destino antes de soltar la de origen.

#### `AvailabilityMockService.ReleaseBlockAsync()`


Las dos cosas son "liberar", y cuál toca depende de la fase:

- Si todavía no ha empezado, se borra: nunca quitó nada de venta y dejar un bloqueo de cero noches sería basura en la tabla.
- Si está en curso, se **acorta** poniendo `To` en hoy. Las noches ya transcurridas pasaron de verdad fuera de venta y el KPI del mes tiene que seguir contándolas; borrarlas falsearía el inventario perdido. Con `To` exclusivo, `To = hoy` deja la unidad vendible esta misma noche, que es lo que pide recepción cuando la obra acaba antes de lo previsto.
- Si ya terminó, se borra: no hay nada que liberar y lo que se está pidiendo es quitar el registro.

#### `AvailabilityMockService.BuildBlocks()`


Hacen falta casos concretos — uno activo hoy para el punto rojo de mantenimiento, otro que cruce el borde izquierdo de la ventana para probar el recorte — así que no se sortean. Pero tampoco pueden ir en fechas fijas: el seed de reservas ocupa las unidades a su aire, y un bloqueo encima de una reserva pintaría dos barras superpuestas, que es justo lo que el calendario tiene que hacer imposible. Por eso cada uno se coloca buscando un hueco de verdad.


Coloca un bloqueo en la primera unidad y fecha libres, buscando a partir del desplazamiento pedido. Si no hay sitio, no inventa nada.


Igual que Place pero deslizando hacia atrás, para sembrar historial. Si slidease hacia delante acabaría pisando el presente y el bloqueo dejaría de estar finalizado, que es justo lo que se quiere probar.

En `if (to > today)`:

Tiene que haber terminado de verdad: To exclusivo, así que
To == today ya cuenta como liberado.


Coloca un bloqueo que cubra hoy sí o sí. No puede usar Place: al deslizar hacia delante dejaría de cubrirlo, y entonces el punto rojo de mantenimiento no se vería en la demo. Prueba rangos cada vez más cortos, todos conteniendo hoy.

En `PlaceCoveringToday(`:

Activo hoy: enciende el punto rojo de mantenimiento.

En `Place(-4, 5, BlockKind.Maintenance, "Fuga en el baño principal.", 9, "Marco Ibarra");`:

Empieza antes de la ventana por defecto: prueba el recorte izquierdo.

En `Place(4, 2, BlockKind.Internal, "Cortesía de prensa.", 2, "Lucía Herrera", exportToIcal: false);`:

Interno y sin exportar: una cortesía no debe quitar disponibilidad
en Booking ni Airbnb, así que es el caso de "Solo interno".

En `Place(21, 3, BlockKind.PrivateEvent, "Boda Rivas-Luna, terraza y suite.", 11, "Daniel Ortega");`:

Varias noches y fuera de venta en todos los canales: una boda toma
la unidad entera.

En `PlaceInPast(-6, 3, BlockKind.Maintenance, "Cambio de minisplit.", 14, "Marco Ibarra");`:

Historial, para que el filtro "Finalizados" tenga algo que enseñar.

#### `AvailabilityMockService.BuildHolds()`


Caducan de verdad, así que se siembran relativas al reloj: al cargar la vista siempre quedan minutos, y si la pestaña se queda abierta se van soltando solas, que es lo que pasaría en producción.

En `Place(2, 2, 4, "J. Rivas");`:

Esta queda en ámbar: menos de 5 minutos enciende el punto de aviso.

### [`Features/Hospitality/Availability/Services/AvailabilityService.cs`](../../../src/AuraStay.Web/Features/Hospitality/Availability/Services/AvailabilityService.cs)

#### `AvailabilityService`


Sustituye a `AvailabilityMockService` en las pantallas, que queda solo para la semilla y sus pruebas. Las reservas se piden a `IBookingStore` (SQL), los bloqueos y retenciones a `ManualBlockStore`: ninguna vista guarda su propia copia.

**Permisos en el servidor**: ver pide `Reservas · ver`; crear, editar o liberar un bloqueo pide `Reservas · editar`, porque quita o devuelve inventario a la venta.

`Units`, `Blocks` y `FindBlock` leen lo último cargado (`LoadAsync`, `BuildChartAsync` o `RefreshBlocksAsync`), para que las vistas los usen sin await.

#### `AvailabilityService.BuildChartAsync()`

En `var live = inWindow.Where(b => b.Status is not BookingStatus.Cancelled).ToList();`:

Una cancelada no ocupa la unidad: en el calendario no existe.

En `_blocks = await store.BlocksAsync(PropertyId, ct: ct);`:

Los bloqueos se releen enteros: «Libres hoy» y el punto de
mantenimiento miran hoy aunque la ventana sea otra.

#### `AvailabilityService.CreateBlocksAsync()`


**Parámetro `createdBy`:** Se ignora: firma el usuario de la sesión.

#### `AvailabilityService.NoEditMessage`

### [`Features/Hospitality/Availability/Services/ManualBlockStore.cs`](../../../src/AuraStay.Web/Features/Hospitality/Availability/Services/ManualBlockStore.cs)

#### `ManualBlockStore`


Recibe la propiedad de forma explícita, para probarlo contra la base sin sesión. Los permisos los pone `AvailabilityService`.

**Lo que sostiene aquí**, igual que hacía el mock:

- El alta en lote es todo o nada: si una unidad choca, no se crea ninguna.
- Choca con reservas vivas, con otros bloqueos y con retenciones web sin caducar, con el mismo solape semiabierto que el alta de reservas.
- Comprobar y escribir van en una transacción serializable: dos pestañas que bloquean la misma cabaña a la vez no pueden entrar las dos.
- Los bloqueos de la sincronización iCal no se tocan a mano.

Cada cambio deja línea en `auth.AuditEntries`, módulo `bookings`. Un contexto propio por operación, de la fábrica.

#### `ManualBlockStore.Occupying`


Los estados que ocupan inventario, los mismos que mira el alta de reservas.

#### `ManualBlockStore.BlocksAsync()`

#### `ManualBlockStore.HoldsAsync()`

En `return [.. rows.Select(x => new AvailabilityHold`:

La cinta cuenta minutos con la hora local, como el resto de la pantalla.

#### `ManualBlockStore.CreateManyAsync()`

#### `ManualBlockStore.ReleaseAsync()`


**Devuelve:** `false` si ya no existe.

#### `ManualBlockStore.ConflictsAsync()`

En `var bookings = await (`:

Solape semiabierto: [a,b) choca con [c,d) si a<d y c<b. Quien se va
el 12 no estorba a quien entra el 12.

### [`Features/Hospitality/Availability/Services/TapeChartBuilder.cs`](../../../src/AuraStay.Web/Features/Hospitality/Availability/Services/TapeChartBuilder.cs)

#### `TapeChartBuilder`


Pura y estática: la usan el servicio contra SQL (`AvailabilityService`) y el de la semilla (`AvailabilityMockService`), para que la cinta se pinte igual venga de donde venga. Una cancelada no ocupa la unidad y no debe llegar aquí.

#### `TapeChartBuilder.BuildRow()`

En `var bookedNights = 0;`:

Noches vendidas de la ventana: las de reserva, no las bloqueadas.

#### `TapeChartBuilder.BuildColumns()`

En `var occupied = units.Count(u =>`:

Una unidad cuenta como ocupada esa noche por cualquier motivo:
vendida, bloqueada o retenida. Lo que recepción puede ofrecer es
lo que queda, y da igual por qué no está.

#### `TapeChartBuilder.BuildSummary()`

En `var occupiedNights = columns.Sum(c => c.Occupied);`:

Ocupación del periodo = noches ocupadas / noches disponibles.

En `var freeToday = units.Count(u =>`:

"Libres hoy" siempre mira hoy, aunque se esté viendo otra ventana:
es el dato que recepción necesita para contestar el teléfono.

### [`Features/Hospitality/Availability/TapeChart.razor`](../../../src/AuraStay.Web/Features/Hospitality/Availability/TapeChart.razor)

En `<div class="card custom-card overflow-hidden availability-timeline">`:

Calendario maestro (tape chart).

Geometría: la rejilla es un track de ancho fijo por día
(--tape-day-w) para que 30 días scrolleen en vez de aplastarse, y la
primera columna va sticky. Las barras se colocan en absoluto sobre la
fila con aritmética en días, que es lo que ya calculó TapeSegment.Place.

El arrastre lo lleva js/tape-chart.js: con un handler por celda, cada
movimiento del ratón sería una ida y vuelta por el circuito. Aquí solo
llega el rango ya resuelto, una vez, al soltar.

En `<span class="tape-day__occ @day.OccupancyClass">@day.OccupancyLabel</span>`:

Micro-dato de ocupación: deja ver qué días se están llenando.

En `@if (_pending is { } pending && pending.UnitName == row.Unit.Name)`:

Popover de la celda vacía: se ancla a la selección.

En `<div class="tape-unit">`:

Columna fija: la unidad

En `<div class="tape-track">`:

Pista: celdas de fondo + barras

En `}`:

El circuito se cerró mientras montábamos. Nada que deshacer.

En `var to = Data.Days[hi].Date.AddDays(1);`:

El último día marcado es una noche, así que el check-out es el siguiente.

En `_ => Task.CompletedTask`:

Una retención no se puede abrir: no hay reserva todavía, y tocarla
por detrás del cliente que está pagando sería justo lo que no hay
que hacer. El tooltip ya dice lo que se sabe.

### [`Features/Hospitality/Availability/_Imports.razor`](../../../src/AuraStay.Web/Features/Hospitality/Availability/_Imports.razor)

En `@using AuraStay.Web.Features.Hospitality.Bookings`:

El calendario reutiliza el panel de detalle y el modal de nueva reserva
tal cual, así que necesita también los tipos del slice de Reservaciones.

## Pruebas

### [`tests/Availability/AvailabilityMockServiceTests.cs`](../../../tests/AuraStay.Tests/Availability/AvailabilityMockServiceTests.cs)

#### `AvailabilityMockServiceTests.Within_a_row_no_bar_overlaps_another()`

En `var (store, _) = Build();`:

Es la garantía que sostiene toda la vista: una unidad no puede estar
vendida dos veces, y si lo estuviera el calendario lo taparía
pintando una barra encima de la otra.

#### `AvailabilityMockServiceTests.The_category_filter_leaves_only_its_family()`

En `Assert.All(data.Days, d => Assert.Equal(data.Rows.Count, d.Total));`:

El total de la columna baja con el filtro: si no, el porcentaje
de ocupación estaría mintiendo sobre un inventario que no se ve.

#### `AvailabilityMockServiceTests.The_seed_leaves_one_maintenance_active_today()`

En `var (store, _) = Build();`:

Es lo que enciende el punto rojo junto al nombre de la unidad. Sin
un caso en los datos de prueba, ese detalle no se vería nunca.

#### `AvailabilityMockServiceTests.Checking_in_the_day_another_checks_out_is_no_conflict()`

En `var (store, bookings) = Build();`:

Mismo criterio que las medias celdas: [a,b) y [b,c) no se solapan.

#### `AvailabilityMockServiceTests.A_created_block_shows_on_the_tape_and_vanishes_when_released()`

En `var from = store.Today.AddDays(200);`:

Un hueco lejano: con el seed a 75 días vista, el día 200 está libre.

#### `AvailabilityMockServiceTests.An_invalid_range_creates_no_block()`

En `[InlineData(0)]`:

mismo día: cero noches

En `[InlineData(-2)]`:

al revés

#### `AvailabilityMockServiceTests.Free_today_counts_only_what_can_be_sold_today()`

En `Assert.InRange(data.Summary.FreeToday, 0, store.Units.Count - sold);`:

Libres + vendidas no tiene que sumar el total (hay bloqueos y
retenciones), pero libres nunca puede pasar de lo que queda.

#### `AvailabilityMockServiceTests.Booking_bars_point_at_a_booking_that_exists()`

En `var (store, bookings) = Build();`:

El clic en una barra abre el detalle buscando por SourceId: si el id
no resolviera, el panel se abriría vacío.

#### `AvailabilityMockServiceTests.The_window_moves_one_window_at_a_time()`

En `Assert.Equal(new DateOnly(2026, 11, 30), filter.LastDay);`:

El último día visible y el fin exclusivo no son lo mismo, y
confundirlos deja fuera una columna.

### [`tests/Availability/TapeChartGeometryTests.cs`](../../../tests/AuraStay.Tests/Availability/TapeChartGeometryTests.cs)

#### `TapeChartGeometryTests.A_stay_starts_and_ends_at_half_a_cell()`

En `var geo = Place(3, 6);`:

Entra el día 3 de la ventana, sale el 6: tres noches.

#### `TapeChartGeometryTests.Check_in_and_check_out_the_same_day_touch_without_overlapping()`

En `var saliente = Place(3, 6);`:

Este es el detalle de UX hotelera que justifica las medias celdas:
quien sale el día 6 ocupa la mitad izquierda de esa columna y quien
entra el 6 la mitad derecha.

#### `TapeChartGeometryTests.A_single_night_spans_one_full_column_astride()`

En `Assert.Equal(5.5, geo.Offset);`:

De la mitad del 5 a la mitad del 6: visualmente una celda de ancho,
pero montada entre dos columnas.

#### `TapeChartGeometryTests.What_never_touches_the_window_is_not_drawn()`

En `[InlineData(-30, -10)]`:

termina mucho antes

En `[InlineData(40, 50)]`:

empieza mucho después

#### `TapeChartGeometryTests.A_check_out_on_the_first_visible_day_peeks_half_a_cell()`

En `var geo = Place(-3, 0);`:

Sale el día 0: solo se ve la mitad izquierda de la primera columna.

#### `TapeChartGeometryTests.A_span_without_nights_is_not_drawn()`

En `Assert.Null(TapeSegment.Place(Window.AddDays(4), Window.AddDays(4), Window, Days));`:

from == to no es una estancia: no hay nada que ocupar.

#### `TapeChartGeometryTests.A_check_out_right_as_the_window_opens_leaves_no_trace()`

En `Assert.Null(TapeSegment.Place(Window.AddDays(-4), Window.AddDays(-1), Window, Days));`:

Check-out el día anterior al primero visible: la barra acabaría en
-0.5, fuera de cuadro.

#### `TapeChartGeometryTests.The_width_never_escapes_the_window()`

En `for (var from = -40; from < days + 40; from++)`:

Barrido: ningún tramo, por largo que sea, puede pintar fuera.
