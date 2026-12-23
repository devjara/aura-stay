# Guardaequipaje · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/luggage-storage.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Features/Luggage/Storage/HandoverModal.razor`](../../../src/AuraStay.Web/Features/Luggage/Storage/HandoverModal.razor)

En `@if (_overlay.IsMounted && Ticket is { } ticket)`:

Entrega verificada pieza por pieza.

Esta es la pantalla por la que existe el módulo. El error que evita no es
perder una maleta: es entregar cinco de seis y que nadie se dé cuenta hasta
que el huésped está en el aeropuerto.

Por eso el aviso de lo que falta dice los tags y las descripciones, y no un
número: «faltan 2» obliga a ir a buscar cuáles, y en ese momento el
recepcionista tiene las manos ocupadas.

En `<button type="button" class="btn btn-sm btn-light"`:

El marcado a mano es el respaldo de cuando el tag
está mojado, doblado o simplemente no lee. Sin él,
un lector sucio bloquea la entrega entera.

En `<div class="d-flex align-items-baseline justify-content-between mb-1">`:

Progreso

En `<div class="scan-zone @(ticket.IsComplete ? "scan-zone-done" : NfcListening ? "scan-zone-live" : "") p-3 mb...`:

Zona de lectura

En `@if (!ticket.IsComplete)`:

Lo que falta

En `<h6 class="fw-semibold fs-13 mb-2">Piezas del folio</h6>`:

Checklist

En `@if (!ticket.IsComplete)`:

Excepción

En `private async Task VerifyAsync(string tag)`:

Que un tag ajeno no haga nada en silencio sería el peor comportamiento: quien escanea mira la maleta, no la pantalla, y daría la pieza por verificada.

### [`Features/Luggage/Storage/HardwareBar.razor`](../../../src/AuraStay.Web/Features/Luggage/Storage/HardwareBar.razor)

En `<div class="card custom-card mb-3">`:

Estado de los periféricos del mostrador y consola de lectura.

Va arriba del todo y no escondida en un ajuste porque es lo primero que
mira quien abre el turno: un lector pausado no avisa de nada, y la primera
señal de que estaba pausado suele ser una maleta que no se encontró.

Los simuladores son parte de la pantalla, no un andamio: el lector físico
todavía no está conectado, y sin ellos no hay forma de enseñar ni de probar
el flujo completo.

En `<div class="col-xl-2 col-lg-3 col-md-6">`:

Lector NFC

En `<div class="col-xl-2 col-lg-3 col-md-6">`:

Impresora

En `<div class="col-xl-3 col-lg-6 col-md-12">`:

Pool de tags

En `<div class="col-xl-5 col-lg-12">`:

Consola de lectura

En `private async Task OnConsoleKey(KeyboardEventArgs e)`:

Por eso la consola escucha Enter y no cada tecla: un ACR122U en modo HID teclea el código entero de golpe, y filtrar al teclear dispararía una búsqueda por cada carácter de un código que todavía no está completo.

### [`Features/Luggage/Storage/LuggageFilterBar.razor`](../../../src/AuraStay.Web/Features/Luggage/Storage/LuggageFilterBar.razor)

En `<div class="card custom-card mb-3">`:

Barra de filtros en una sola línea, como el resto del panel.

No guarda estado propio: lee el filtro del padre y emite uno nuevo. El
dueño del filtro es la página, que es la única que habla con el servicio.

En `private Task Clear() => FilterChanged.InvokeAsync(new LuggageFilter());`:

«Limpiar» vuelve al estado de arranque, que es «En resguardo» y no
«Todos»: es la bandeja con la que se empieza el turno, no el histórico.

### [`Features/Luggage/Storage/LuggageKpiRow.razor`](../../../src/AuraStay.Web/Features/Luggage/Storage/LuggageKpiRow.razor)

En `<div class="row g-3 mb-3">`:

Tira de 4 mini-KPIs, mismo molde que Reservaciones, Cupones y Reservas de
mesa.

Cuentan la bodega entera y no lo que el filtro deja ver: un recuento de
bultos que bajara al teclear en el buscador sería el recuento de la tabla,
no el de lo que hay guardado.

En `new("Tags NFC/QR en uso",`:

El subtexto cuenta los libres y no los usados: cuando el
mostrador se queda sin tags no hay forma de recibir una maleta,
y ese es el número que avisa antes de que pase.

En `new("Alertas / Frágiles",`:

Ámbar solo cuando hay algo que mirar. En gris todo el día, el
color deja de significar nada el día que sí importa.

En `private string AlertCaption()`:

Un frágil se trata con cuidado y un olvidado hay que ir a buscarlo: juntarlos en un número sin decir cuál es cuál obliga a abrir la tabla para saber qué hacer.

### [`Features/Luggage/Storage/LuggageModal.razor`](../../../src/AuraStay.Web/Features/Luggage/Storage/LuggageModal.razor)

En `@if (_overlay.IsMounted)`:

Alta de un resguardo, con captura continua de piezas.

El orden de la pantalla es el orden del mostrador: primero de quién es,
después dónde se guarda, y al final las piezas una a una. La lista de
piezas está abajo y crece hacia abajo porque es lo que se mira mientras se
pasan las maletas por el lector.

El contador va en grande y no en letra pequeña a propósito: el error que
esta pantalla evita es recibir seis maletas y registrar cinco, y eso solo
se ve si el número está donde la vista ya está puesta.

En `private void Reset()`:

Al abrir y no al cerrar: si se limpiara al cerrar, el modal se vaciaría a la vista mientras se va, que es justo el fotograma que se ve.

En `_stayCode = "";`:

Al volver a vincular se limpia lo tecleado a mano: dejarlo mezclado
con lo que rellena la reserva produce un folio a nombre de quien no
es, y eso no se nota hasta que alguien viene por su maleta.

En `if (e.Key is "Enter" or "NumpadEnter")`:

El lector en modo HID teclea el código y remata con Enter, así que
Enter aquí es «pieza leída» y no «guardar el formulario».

En `_tag = "";`:

Se limpia lo de la pieza y se deja el tipo puesto: lo normal es
recibir cuatro maletas seguidas, no cuatro cosas distintas.

En `Code: "",`:

El folio lo pone el servicio, que es quien conoce el último.

### [`Features/Luggage/Storage/LuggageStorage.razor`](../../../src/AuraStay.Web/Features/Luggage/Storage/LuggageStorage.razor)

En `<PageTitle>Guardaequipaje NFC/QR · AuraStay</PageTitle>`:

Guardaequipaje NFC/QR.

La página es lo único que habla con el servicio: los componentes reciben
datos y emiten intenciones. Es el reparto del resto del panel, y es lo que
permite que la tira de bodegas y la tabla digan lo mismo sin repetir
lógica.

El reloj se lee una vez por recarga y se reparte. Si cada fila mirara el
reloj por su cuenta, dos filas de la misma tabla podrían decir «hace 2h
15m» y «hace 2h 16m» del mismo folio.

En `@if (_showStorageNotice)`:

El aviso decía que esto vivía en memoria y que los cambios se perdían al
recargar. Ya no es cierto, y un aviso caducado es peor que ninguno: hace
dudar de datos que sí están guardados. Ahora dice lo contrario, que es lo
que quien la enseñe necesita saber antes de dar de alta un resguardo.

En `<div class="d-md-flex d-block align-items-center justify-content-between my-4 page-header-breadcrumb">`:

Cabecera

En `_stays =`:

Las estancias del desplegable son de mentira igual que el resto:
sin tabla de equipaje no hay FK que respetar, y traerlas del mock de
Reservaciones ataría esta pantalla a otra que todavía se mueve.

En `private async Task ReloadAsync()`:

Junto y no por partes, al revés que en Reservas de mesa. Allí los indicadores hablaban del día y el buscador no los tocaba; aquí **cada escaneo mueve los cuatro a la vez**: verificar una pieza baja los bultos en resguardo, puede cerrar el folio, libera tags y vacía un hueco del rack. Refrescarlos por separado dejaría medio segundo en el que el pool y la fila que acaba de cambiar se contradicen.

En `private async Task BuildSamplesAsync()`:

Uno en resguardo y uno libre, como pide el flujo de demostración: el primero abre su folio para entregarlo y el segundo ofrece empezar uno nuevo. Se recalculan en cada recarga porque un tag que ya se liberó dejaría el menú ofreciendo un atajo que no lleva a ninguna parte.

En `if (active is null && _tagPool.FirstOrDefault(s => !s.IsFree) is { } taken)`:

Si el filtro activo esconde todos los folios abiertos, se busca uno
por el pool. Un solo tag y no todos los tomados: antes esto iba en
un `Select` sobre el pool, que contra la base serían tantas
consultas como tags ocupados para quedarse con la primera.

En `private Task OnRackSelected(Guid? rackId) =>`:

Pasa por el mismo `_filter` que el desplegable de la barra, no por un estado aparte: dos sitios para decir «solo el Rack A» acabarían discrepando, y la tabla enseñaría lo que dice uno mientras la tarjeta se queda resaltada por el otro.

En `private async Task OnConsoleRead(string tag)`:

Es el atajo que convierte el lector en navegación: con la maleta en la mano se acerca el tag y la pantalla abre sola lo que toca, sin buscar el folio a mano. Un tag en resguardo abre su entrega; uno libre ofrece dar de alta; uno que no existe lo dice en vez de no hacer nada.

En `if (saved is null)`:

Si lo guardado no entra en el filtro activo, se dice. Dar de alta un
folio con el filtro en «Entregados» y no verlo aparecer se lee como
que el alta falló, y el siguiente paso es volver a crearlo.

En `private async Task<StoragePiece?> VerifyPieceAsync(string tag)`:

Devuelve la pieza para que el modal distinga «no es de este folio» de «ya estaba verificada», que son dos avisos distintos para quien tiene la maleta en la mano.

En `private async Task RefreshHandoverAsync(Guid ticketId)`:

El modal recibe el folio por parámetro, y los `record` son inmutables: sin volver a leerlo del servicio, el checklist seguiría pintando la copia de antes del escaneo.  Antes la recarga del resto de la pantalla se lanzaba suelta con un `_ = InvokeAsync(…)`, que con el mock daba igual porque todo era inmediato. Contra la base no: dejaría la lista y el pool repintándose mientras el siguiente escaneo ya está escribiendo, y un fallo de esa tarea no tendría quién lo recogiera. Ahora se espera.

En `StateHasChanged();`:

Hace falta, y cuesta encontrar por qué: el modal llama a verificar
por un `Func`, no por un `EventCallback`, así que Blazor repinta el
hijo y NO este componente. Sin esto, la pieza se guarda en la base
y el checklist se queda en 0/2 —y el siguiente escaneo vuelve a
elegir la misma pieza y avisa de que «ya estaba verificada»—.

En `private string Receipt(StorageTicket ticket)`:

Lleva los tags uno a uno a propósito: es lo que el huésped enseña si manda a un tercero a recoger, y un «6 piezas» sin desglose no sirve para comprobar nada en el mostrador.

### [`Features/Luggage/Storage/LuggageTable.razor`](../../../src/AuraStay.Web/Features/Luggage/Storage/LuggageTable.razor)

En `<div class="card custom-card">`:

La lista de folios.

Pagina igual que Reservaciones y Reservas de mesa, con el mismo
<TablePager>: en temporada alta el mostrador acumula decenas de folios y
una tabla sin cortar obliga a bajar con la rueda buscando el que importa.

En `<td>`:

Folio y cuánto lleva

En `<td>`:

Huésped y estancia

En `<td>`:

Piezas y tags

En `<td>`:

Bodega

En `<td>`:

Estado

En `<td class="text-end">`:

Acciones

En `private static string AllTags(StorageTicket ticket) =>`:

Los chips se cortan en cuatro para que la celda no crezca, pero el folio de seis piezas existe justo para no perder ninguna: el resto tiene que estar a un puntero de distancia.

### [`Features/Luggage/Storage/Models/StorageTicket.cs`](../../../src/AuraStay.Web/Features/Luggage/Storage/Models/StorageTicket.cs)

#### `TicketStatus`


`LuggagePieceKind` y `StorageMoment` se declaraban aquí. Ya no: se
persisten, así que viven en Common/Domain/Enums.cs y son los mismos que
escriben las columnas `ops.LuggagePieces.Kind` y `ops.LuggageTickets.Moment`.
Mantener una copia propia en el slice daba dos enums con los mismos
miembros y ninguna garantía de que siguieran coincidiendo: el día que
alguien añadiera un tipo de bulto a uno de los dos, el mapeo fallaría al
guardar y no al compilar. Mismo criterio que `TableStatus` en Reservas de
mesa.

Los de abajo sí se quedan: `TicketStatus` se deriva y no se guarda, y
`TicketScope` y `TicketKindFilter` son de la barra de filtros.

#### `PieceKindText.Counted()`


Corto a propósito, y distinto de `Label`: «4 Bolsa / Mochila» no se lee, y el desglose va dentro de una celda estrecha.

#### `TicketStatusText`


Etiqueta, color e icono en el mismo sitio, como el resto del panel: que el color y el texto discrepen es el tipo de fallo que nadie ve en revisión.

#### `StoragePiece`


Es la unidad de todo esta pantalla. El folio no se entrega: se entregan sus piezas, una a una, y por eso la verificación vive aquí y no arriba.

#### `StorageTicket.Status`


Guardarlo aparte sería tener dos verdades: un folio con las seis piezas verificadas y el campo todavía en «En resguardo» es exactamente el error que esta pantalla existe para evitar.

#### `StorageTicket.ElapsedLabel()`


Recibe la hora en vez de leer el reloj: así se puede probar, y así toda la pantalla cuenta desde el mismo instante en lugar de que cada fila mire el reloj por su cuenta y se contradigan por un minuto.

#### `StorageTicket.IsOverdue()`


Un folio olvidado no avisa solo: el huésped ya se fue y nadie va a preguntar por él. Es la mitad del indicador de alertas.

#### `LuggageFilter.HasAny`


«En resguardo» no cuenta como filtro: es la bandeja con la que se abre la pantalla, y enseñar el botón de limpiar nada más entrar invita a pulsarlo.

### [`Features/Luggage/Storage/RackStrip.razor`](../../../src/AuraStay.Web/Features/Luggage/Storage/RackStrip.razor)

En `<div class="card custom-card mb-3">`:

Las tres bodegas, clicables para filtrar la tabla.

Es el mismo gesto que las tarjetas de aforo de Reservas de mesa: lo que se
ve resaltado arriba es lo que se está viendo abajo, y volver a pulsar
quita el filtro. Un segundo sitio para decir «solo el Rack A» acabaría
discrepando con el desplegable de la barra, así que esto emite al mismo
filtro y no guarda estado propio.

### [`tests/Support/Fixtures/LuggageMockService.cs`](../../../tests/AuraStay.Tests/Support/Fixtures/LuggageMockService.cs)

Datos de prueba. Desde el 9 de diciembre de 2026 vive en el proyecto de pruebas y la aplicación no lo usa: la «semilla» que se menciona abajo es la de la base temporal de las pruebas.

#### `LuggageMockService`


**Aquí no hay tabla todavía, y es distinto de las otras maquetas.** Se comprobó en `staydatabase.md` antes de escribir una línea, que es la regla del proyecto: el modelo tiene los esquemas `auth`, `core`, `cms`, `events` y `restaurant`, y **ninguno** guarda equipaje. No existe `ops.LuggageTickets` ni nada parecido. Las mesas de restaurante sí tenían su tabla vacía esperando; esto no, así que lo que falta para conectarlo es una **migración** y no una semilla.

Lo que haría falta: una tabla de folios, otra de piezas con su tag y su marca de verificación, otra del pool de tags físicos y otra de bodegas. Las piezas aparte y no en una columna JSON, porque la verificación es pieza por pieza y es lo que esta pantalla consulta y escribe todo el rato.

**El reloj se inyecta como una propiedad.** Las horas de ingreso se siembran relativas a `Now` y no fijas, para que la demo no amanezca con todos los folios de ayer y el indicador de olvidados en rojo.

#### `LuggageMockService.TakenTags`


Se deriva de los folios en cada consulta en vez de guardarse: un tag marcado «en uso» cuyo folio ya se entregó es un tag perdido del inventario, y con cuarenta tags físicos eso se nota en una semana.

#### `LuggageMockService.NfcListening`


Vive en el servicio y no en la página porque sobrevive a la navegación: quien pausa el lector para mover una caja no espera encontrárselo escuchando al volver de Objetos perdidos.

#### `LuggageMockService.RacksAsync()`

#### `LuggageMockService.QueryAsync()`

En `var ordered = rows`:

Lo más reciente arriba, salvo los olvidados, que suben: un folio de
hace dos días es justo el que nadie va a buscar por su cuenta.

#### `LuggageMockService.MatchesSearch()`


El tag entra en la búsqueda a propósito: en el mostrador lo que se tiene en la mano es la maleta, no el nombre de quien la dejó.

#### `LuggageMockService.NextFreeTag()`


**Parámetro `alsoTaken`:** Tags que el modal abierto ya puso en su lista pero que todavía no se han guardado. Sin esto, dos taps seguidos devolverían el mismo tag.

#### `LuggageMockService.ToggleNfc()`

#### `LuggageMockService.CreateAsync()`


**Devuelve:** El error que impide guardarlo, o nada si entró.

Valida aquí y no solo en el modal porque el pool es compartido: entre que el modal se abrió y se guarda, otro mostrador pudo haberse llevado el tag.

#### `LuggageMockService.VerifyPiece()`


**Devuelve:** La pieza que se acaba de verificar, o nada si el tag no es de este folio.

#### `LuggageMockService.DeliverAsync()`


**Parámetro `reason`:** Obligatorio solo si falta alguna pieza: es la excepción autorizada, y sin motivo escrito no hay a quién preguntarle mañana.

#### `LuggageMockService.Seed()`


Cubre a propósito los cuatro casos que esta pantalla tiene que saber pintar: el folio grande de seis piezas con frágil, uno a medio entregar, uno ya cerrado y uno olvidado de ayer.

En `yield return new StorageTicket(`:

El folio destacado: seis piezas, cuatro maletas y dos bolsas.

En `yield return new StorageTicket(`:

A medio entregar: dos de cuatro verificadas.

En `yield return new StorageTicket(`:

Frágil en el cuarto VIP, sin reserva vinculada.

En `yield return new StorageTicket(`:

Olvidado: lleva más de un día y nadie ha venido.

En `yield return new StorageTicket(`:

Ya entregado hoy: sus tags volvieron al pool.

### [`Features/Luggage/Storage/Services/LuggageService.cs`](../../../src/AuraStay.Web/Features/Luggage/Storage/Services/LuggageService.cs)

#### `LuggageService`


**El aislamiento no está aquí.** Las cuatro tablas de `ops` llevan filtro global en `AppDbContext` —las piezas navegando a su folio, que es la tercera excepción a la regla de no navegar—, así que ninguna lectura de este archivo nombra `PropertyId`. Al escribir sí hace falta, y sale de `ITenantContext`.

**El estado del tag y el del folio siguen derivándose**, igual que en el mock: el pool sale de las piezas de los folios sin entregar, y el estado del folio de cuántas piezas lleva verificadas. No hay columna que pueda contradecirlos. Lo que cambia respecto al mock es solo de dónde salen las filas.

**La base guarda UTC y la pantalla habla en hora local.** Las columnas se llaman `…Utc` y los modelos de vista no, así que la conversión ocurre en los dos sentidos dentro de este archivo y en ningún otro sitio. Dejarla a medias es lo que hace que un folio recién creado aparezca con seis horas de antigüedad.

#### `LuggageService.DefaultTagPoolSize`


Se cuenta de `ops.LuggageTags` en cada consulta; esto es solo el recurso para cuando la tabla está vacía, que es el caso de una base sin sembrar.

#### `LuggageService._racks`


En caché porque `RackName` se llama **desde el marcado** —cinco veces, una por cada sitio que enseña la bodega de un folio— y ahí no se puede esperar a una consulta. Son tres filas que no cambian durante un turno.

#### `LuggageService._takenTags`


Misma razón que las bodegas: `NextFreeTag` decide si el botón de «Nuevo resguardo» está habilitado, y eso se evalúa al pintar. Se refresca en cada lectura y después de cada escritura, y la pantalla recarga las cuatro cosas juntas tras cualquier cambio, así que cuando el marcado lo consulta ya está al día.

#### `LuggageService.NfcListening`


**No se persiste, y es deliberado.** Es el estado de un aparato conectado a este mostrador, no un dato del hotel: guardarlo en la base haría que pausar el lector en recepción lo pausara también en el bar. Vive en el servicio, que es `Scoped`, así que sobrevive a la navegación dentro del circuito y no más.

#### `LuggageService.ToggleNfc()`

#### `LuggageService.RacksAsync()`

#### `LuggageService.QueryAsync()`


**El alcance y el tipo se filtran en memoria y la búsqueda en SQL.** No es inconsistencia: «en resguardo», «verificando» y «frágil» son propiedades *derivadas* de `StorageTicket` —salen de contar piezas verificadas—, y traducirlas a SQL significaría escribir las mismas reglas dos veces. El día que discreparan, la tabla y el contador de la cabecera dirían cosas distintas de la misma fila. La búsqueda sí baja a SQL porque mira texto de columnas, incluido el tag de cualquier pieza, y eso sí se indexa.  Un mostrador tiene decenas de folios abiertos, no millones; el histórico entregado es lo que crece, y para eso está el índice filtrado por `DeliveredAtUtc IS NULL`.

En `if (filter.Scope is TicketScope.InStorage or TicketScope.Verifying)`:

Entregados solo cuando se piden: es el único alcance que mira el
histórico, y sin esto la consulta lo arrastraría siempre.

En `if (filter.Search is { Length: > 0 } term)`:

El tag entra en la búsqueda a propósito: en el mostrador lo que se
tiene en la mano es la maleta, no el nombre de quien la dejó.

En `return`:

Lo más reciente arriba, salvo los olvidados, que suben: un folio de
hace dos días es justo el que nadie va a buscar por su cuenta.

#### `LuggageService.LoadAsync()`


**En dos pasos, y hace falta que lo sean.** La proyección a `Row` es lo que SQL sabe hacer; la conversión a hora local no, porque `ToLocalTime` no tiene traducción. Construir el `StorageTicket` directamente en la consulta dejaría las horas en UTC y la pantalla enseñaría cada folio con seis horas de antigüedad de más.

`BookingCode` y `UnitName` salen de la reserva por navegación, no de columnas propias del folio: son de la estancia, y copiarlas daría un folio que sigue nombrando una unidad de la que al huésped ya movieron.

#### `LuggageService.OpenAsync()`


Es la base de los indicadores, del aforo y del pool, y los tres hablan de **todo el mostrador**: con el filtro en «Rack A», sacarlos de la consulta de la tabla haría que los tags del Bell Desk parecieran libres y que el aforo de las otras dos bodegas saliera a cero.

#### `LuggageService.RefreshPoolAsync()`


Aparte de `QueryAsync` porque esa consulta lleva los filtros de la pantalla, y el pool habla de todo el mostrador: con el filtro en «Rack A», los tags del Bell Desk seguirían pareciendo libres.

#### `LuggageService.PoolSizeAsync()`


Si la tabla está vacía —base sin sembrar— devuelve los cuarenta de siempre en vez de cero: un pool de cero deja el botón de «Nuevo resguardo» apagado para siempre y la pantalla parece rota en vez de vacía.

#### `LuggageService.KpisAsync()`

En `var deliveredToday = await _db.LuggageTickets`:

Las entregas de hoy se cuentan en SQL y no trayendo el histórico:
es la única cifra de la cabecera que mira folios ya cerrados.

#### `LuggageService.TagPoolAsync()`


Los códigos salen de `ops.LuggageTags`, que es el inventario de etiquetas grabadas. Si la tabla está vacía —base sin sembrar— se generan los cuarenta de siempre, para que la pantalla no aparezca sin pool y parezca rota.

#### `LuggageService.InPool`


Desde que Dispositivos gestiona `ops.LuggageTags` la tabla también tiene pulseras y tags dañados o extraviados. Una pulsera no se cuelga de una maleta, y un tag roto no se puede entregar.

#### `LuggageService.NextFreeTag()`


**Parámetro `alsoTaken`:** Tags que el modal abierto ya puso en su lista pero que todavía no se han guardado. Sin esto, dos taps seguidos devolverían el mismo tag.

#### `LuggageService.CreateAsync()`


**Devuelve:** El error que impide guardarlo, o nada si entró.

Valida aquí y no solo en el modal porque el pool es compartido: entre que el modal se abrió y se guarda, otro mostrador pudo haberse llevado el tag. Y se vuelve a mirar al capturar el fallo de la base, porque el índice único de `(LuggageTicketId, Tag)` es el que decide de verdad.

En `DeliveredAtUtc = null,`:

Un folio nace en bodega. No se toma del borrador aunque el
registro lo lleve: dejar que la pantalla escribiera la entrega
al dar de alta permitiría inventar un folio ya cerrado.

En `if (Clean(draft.WristbandId) is { } band && await StayWearingAsync(band, ct) is { } worn)`:

El campo «Pulsera NFC» del folio es la pulsera que el huésped lleva puesta. Si una estancia la tiene asignada en `ops.WristbandAssignments`, el folio se vincula a esa reserva aunque el modal no la haya elegido. Si el modal eligió otra reserva, el folio no se guarda: una misma pulsera no puede identificar a dos estancias.

#### `LuggageService.StayWearingAsync()`

Busca la pulsera en memoria entre las del inventario de la propiedad, igual que `WristbandService.AssignAsync()`, porque la lectura puede venir con o sin dos puntos y en minúsculas. Prueba: `Luggage_links_a_worn_wristband_to_its_stay_and_refuses_another_booking`, en `tests/Wristbands/WristbandServiceSqlTests.cs`.

En `if (Clean(draft.BookingCode) is { } code)`:

La reserva se resuelve por su código, que es lo que el modal
ofrece. Si ya no existe, el folio entra sin vínculo en vez de
fallar: las maletas están en la bodega igual.

#### `LuggageService.VerifyPieceAsync()`


**Devuelve:** La pieza que se acaba de verificar, o nada si el tag no es de este folio.

#### `LuggageService.DeliverAsync()`


**Parámetro `reason`:** Obligatorio solo si falta alguna pieza: es la excepción autorizada, y sin motivo escrito no hay a quién preguntarle mañana.

#### `LuggageService.NextCodeAsync()`


Sobre **todos** los folios y no solo los abiertos: reutilizar el código de uno ya entregado rompería el único de `(PropertyId, Code)` y, peor, haría que el comprobante impreso de hace un mes apuntara a un folio distinto.

### [`Features/Luggage/Storage/TagPoolModal.razor`](../../../src/AuraStay.Web/Features/Luggage/Storage/TagPoolModal.razor)

En `@if (_overlay.IsMounted)`:

El pool de tags físicos del mostrador.

Cuarenta tags grabados que se reutilizan: lo que importa no es la lista
sino cuántos quedan, porque sin tag libre no se puede recibir una maleta y
eso se descubre con el huésped delante.

Cada tag tomado dice por qué folio. Un tag que figura en uso y cuyo folio
ya se entregó es un tag perdido del inventario, y con cuarenta eso se nota
en una semana.

### [`Features/Luggage/Storage/TicketModal.razor`](../../../src/AuraStay.Web/Features/Luggage/Storage/TicketModal.razor)

En `@if (_overlay.IsMounted && Ticket is { } ticket)`:

Vista previa del comprobante térmico.

El ancho es el real del papel, en milímetros, y no un recuadro «parecido»:
una vista previa que en pantalla cabe y en el rollo de 58 mm no, no sirve
para decidir qué imprimir. Por eso el conmutador 58 | 80 cambia el ancho de
verdad y el contenido se reacomoda solo.

El QR lleva el folio y lo genera el servidor (BrandQrCode), con el logo del
negocio en el centro y a una tinta, para la térmica. Un lector QR en el
mostrador escribe el folio como un teclado.

### [`Features/Luggage/Storage/_Imports.razor`](../../../src/AuraStay.Web/Features/Luggage/Storage/_Imports.razor)

En `@using LuggagePieceKind = AuraStay.Web.Common.Domain.LuggagePieceKind`:

LuggagePieceKind y StorageMoment son del dominio —se persisten— y se
importan sueltos, no el namespace entero: Common.Domain trae BookingStatus
y BookingSource con nombres que tambien existen en otros slices, y las dos
importaciones juntas dejarian varios nombres ambiguos. Misma precaucion que
en Reservas de mesa.

## Pruebas

### [`tests/Luggage/LuggageStorageTests.cs`](../../../tests/AuraStay.Tests/Luggage/LuggageStorageTests.cs)

#### `LuggageStorageTests`


Lo que se prueba aquí es lo que la pantalla no enseña hasta que ya es tarde: que un tag no se preste dos veces, que un folio a medias no se pueda cerrar sin motivo escrito y que los tags vuelvan al pool. Mirar la pantalla confirma que se ve bien; esto confirma que cuenta bien.

#### `LuggageStorageTests.A_ticket_with_nothing_scanned_is_in_storage()`

#### `LuggageStorageTests.One_scanned_piece_moves_the_ticket_to_verifying()`


Es el estado que avisa de que alguien está retirando: dejarlo en «En resguardo» hasta la última pieza esconde justo el momento en el que se puede olvidar un bulto.

#### `LuggageStorageTests.The_verifying_label_carries_the_count()`


«Verificando» a secas obliga a abrir el folio para saber si falta una pieza o cinco.

#### `LuggageStorageTests.Scanning_every_piece_does_not_close_the_ticket_by_itself()`


**Este importa.** Leer la última pieza y cerrar el folio son dos actos distintos: entre uno y otro el recepcionista todavía puede descubrir que una maleta no es de quien dice. Cerrarlo solo quitaría esa última oportunidad.

#### `LuggageStorageTests.Missing_pieces_name_their_tag_and_description()`


«Faltan 2» obliga a ir a mirar cuáles, y en ese momento quien entrega tiene las manos ocupadas.

#### `LuggageStorageTests.The_breakdown_groups_pieces_by_kind()`

#### `LuggageStorageTests.A_ticket_older_than_a_day_counts_as_forgotten()`


El huésped ya se fue: nadie va a venir a preguntar por él, así que lo tiene que decir la pantalla.

#### `LuggageStorageTests.A_delivered_ticket_is_never_forgotten()`


Sin esto, el indicador de alertas subiría con cada folio cerrado de la semana pasada y dejaría de significar nada.

#### `LuggageStorageTests.The_next_free_tag_skips_the_ones_in_use()`

En `var free = store.NextFreeTag();`:

La semilla toma del TAG-01 al TAG-14, menos los del folio entregado.

#### `LuggageStorageTests.Two_taps_in_a_row_do_not_hand_out_the_same_tag()`


**Este es el que importa del pool.** El modal aparta tags que todavía no se han guardado: sin contarlos, pulsar «Simular tap» seis veces crearía seis piezas con el mismo código y el folio saldría con una sola etiqueta repetida.

#### `LuggageStorageTests.The_same_tag_twice_in_one_ticket_is_rejected()`


Es distinto del anterior: ahí el tag lo tenía otro folio, aquí el propio. Pasaría si alguien acerca dos veces la misma maleta.

#### `LuggageStorageTests.Delivering_returns_the_tags_to_the_pool()`


**Este es el que sostiene el inventario.** Con cuarenta tags físicos, uno que no se libera es uno que desaparece: en una semana el mostrador no puede recibir equipaje y nadie sabe por qué.

#### `LuggageStorageTests.An_incomplete_ticket_will_not_close_without_a_reason()`

#### `LuggageStorageTests.With_a_reason_the_partial_handover_is_recorded()`


Guardar el motivo es la mitad del valor: mañana nadie se acuerda de por qué faltaban dos bultos, y lo que queda es un folio raro sin explicación.

#### `LuggageStorageTests.A_complete_handover_records_no_exception()`


Si lo guardara, la tabla marcaría «entrega parcial autorizada» en un folio que salió entero, y el indicador de entregas verificadas lo dejaría fuera sin razón.

#### `LuggageStorageTests.A_tag_from_another_ticket_verifies_nothing()`


Quien escanea mira la maleta, no la pantalla. Que un tag de otro folio marcara una pieza como entregada es el peor fallo posible aquí.

#### `LuggageStorageTests.Tags_are_read_regardless_of_case()`


El lector en modo HID teclea lo que trae grabado el tag, y no todos los lotes se grabaron igual.

#### `LuggageStorageTests.Undoing_a_scan_puts_the_piece_back_as_pending()`


Es el respaldo de haber leído la maleta equivocada. Sin él, el único camino sería cerrar el folio mal.

#### `LuggageStorageTests.Pieces_in_storage_exclude_the_ones_already_handed_over()`


Una pieza verificada está en el mostrador, en manos del huésped, no en la bodega. Contarla infla el número justo mientras se entrega.

#### `LuggageStorageTests.A_partial_handover_is_not_a_verified_delivery()`


El indicador dice «verificadas» y promete que salieron enteras. Sumar ahí las excepciones lo convertiría en un simple contador de folios cerrados.

#### `LuggageStorageTests.The_search_finds_a_ticket_by_its_tag()`


En el mostrador lo que se tiene en la mano es la maleta: el tag es el dato con el que se llega, y el nombre el que se quiere averiguar.

#### `LuggageStorageTests.The_default_scope_hides_what_is_already_delivered()`


Es la bandeja con la que se abre el turno: lo que sigue en bodega. El histórico se pide a propósito.

#### `LuggageStorageTests.Forgotten_tickets_sort_to_the_top()`


Es el único que nadie va a venir a reclamar, así que es el que tiene que estar a la vista sin bajar con la rueda.

#### `LuggageStorageTests.The_opening_state_does_not_count_as_a_filter()`


Enseñar el botón de limpiar nada más entrar invita a pulsarlo, y lo que hace es nada.

#### `LuggageStorageTests.Rack_occupancy_counts_pieces_and_not_tickets()`


Un folio de seis maletas ocupa seis espacios del rack. Contar folios diría que una bodega de veinte huecos aguanta veinte familias.

#### `LuggageStorageTests.An_empty_rack_reports_zero_and_does_not_divide_by_zero()`


Un porcentaje de cero con la barra verde es lo correcto; el caso que se cuela es dividir entre cero cuando una bodega no tiene capacidad.

#### `LuggageStorageTests.A_new_ticket_takes_the_next_code()`

#### `LuggageStorageTests.A_walk_in_ticket_has_no_stay()`


Mucha gente deja equipaje sin estar hospedada. La pantalla lo marca como externo en vez de enseñar una reserva en blanco.

## Nuevo resguardo: actualización visual del 17 de diciembre de 2026

`LuggageModal.razor` dispone huésped, captura de tags y lista de piezas en la columna principal; ubicación, momento y pulsera se agrupan en el lateral. `LuggageModal.razor.css` limita el ancho a 1100 px, adapta la disposición a móvil y mantiene cabecera y pie visibles mientras se desplaza el cuerpo. Utiliza las variables de color y botones compartidas, con etiquetas y ayudas de 14 px y secciones accesibles por su título.

La captura conserva lector activo/pausado, entrada manual con Enter, simulación de tap y controles de tipo, descripción y frágil. La lista admite salto de línea en pantallas pequeñas y anuncia el total. El estado vacío explica ambas formas de agregar y los errores de captura usan `role="alert"`.

El bloque `@code` permanece idéntico al anterior: no cambia el cálculo del siguiente tag, el vínculo con estancia, el borrador, las validaciones, callbacks ni los servicios. Las reservas y tags se validan igual que antes; esta entrega es visual.

Validación: 46/46 `LuggageStorageTests`; revisión Chromium en cinco anchos (320 a 1440 px) y ambos temas, con pie visible y sin desbordamiento. Recorrido en memoria de altas vinculadas/externas, precarga, lector pausado, Enter, frágil, duplicados, eliminación, reinicio, nombre obligatorio y pool agotado. Lista de cinco piezas comprobada en 320 px. Sin escrituras SQL ni hardware real. Evidencia temporal `aurastay-luggage-modal-qa` y vista local en el puerto 5188.
