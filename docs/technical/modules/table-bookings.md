# Reservas de mesa · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/table-bookings.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Features/Restaurant/TableBookings/Models/TableBooking.cs`](../../../src/AuraStay.Web/Features/Restaurant/TableBookings/Models/TableBooking.cs)

#### `TableBooking`


**Se llama `TableBooking` y no `RestaurantReservation`.** La entidad EF ya tiene ese nombre, y esta solución arrastra el problema de dos tipos `Unit` con verdades distintas. Tampoco `Reservation` a secas: en este panel «reserva» sin apellido es la de alojamiento, y confundir las dos es justo el error que la columna «Huésped / Estancia» existe para evitar.

**`StayCode` y `StayUnitName` viajan desnormalizados.** Son de la reserva de alojamiento, no de la mesa, pero la fila los pinta y no tiene cómo ir a buscarlos. Es lo mismo que hace `Booking.HouseTimes` con el horario de la propiedad, y por la misma razón: una pantalla que tuviera que resolverlo donde se pinta acabaría enseñando un guion cuando el servicio tardara.

#### `TableBooking.IsActive`


Una cancelación y un no-show **liberan la mesa**. Si contaran, el aforo diría «lleno» con medio comedor vacío, que es el fallo que deja a la hostess rechazando gente sin motivo.

#### `TableBooking.QuickTarget`


Pendiente se confirma y confirmada se sienta; lo demás ya terminó. Vive aquí y no en el componente porque la tabla y la agenda pintan el mismo botón, y dos switches separados acabarían discrepando.

#### `SlotCapacity`


**Parámetro `Booked`:** Comensales ya reservados, sin contar bajas.

**Parámetro `Max`:** El `MaxCapacityPerSlot` del restaurante.

#### `SlotCapacity.Remaining`


Se recorta en cero a propósito. El cupo puede quedar sobrepasado por una edición o por un cambio de aforo a la baja, y «quedan -6 lugares» no es una frase que ayude a nadie: para eso está `IsFull`.

#### `SlotCapacity.BarClass`


`bg-secondary` no aparece: en este tema es naranja y se leería como una advertencia. Es el mismo aviso que dejó la sesión de las seis vistas.

#### `SlotCapacity.BorderClass`


Vive aquí y no en el componente por lo mismo que `BadgeClass` y `BarClass`: tres escaleras de «lleno / casi lleno / disponible» repartidas acabarían discrepando, y un filo verde sobre una pastilla roja no se lee, se duda.

#### `SlotCapacity.TextClass`


Hace falta aparte de `BadgeClass` porque aquella trae su fondo: reutilizarla para un texto plano obligaba a taparlo con `bg-transparent` encima, y el que gane depende del orden en que el tema cargue las clases.

#### `SlotCapacity.RemainingLabel`


En primer plano va lo que queda y no el «32 / 48»: a quien llega sin reserva se le responde con un hueco, y restar de cabeza delante del huésped es como se acepta un grupo que no cabe.

#### `SlotCapacity.DetailLabel`


Va entero en el `title` porque la barra sola no dice de qué hora es: en una mini-gráfica de ocho barras de tres píxeles, señalar la tercera y contar no es forma de saber si la cena cabe.

#### `SlotPhase`


Es lo que separa «a las 20:30 no ha llegado nadie todavía» de «a las 20:30 no apareció nadie». La misma fila, el mismo cupo y dos lecturas opuestas para quien está en la puerta, así que el estado se nombra en vez de dejarlo a la vista de cada componente.

#### `SlotTiming`


Separado del componente para poder probarlo: el límite entre «ahora» y «ya pasó» es un cálculo con bordes, y los bordes de una hora son justo donde la agenda de la puerta se equivoca.

#### `SlotTiming.SeatingWindow`


Una hora, el mismo paso con el que `SlotPlan` reparte las sentadas: si fuera menos, entre las 20:45 y las 21:00 no habría ningún turno marcado como actual y la agenda se quedaría sin «ahora».

#### `SlotTiming.PhaseOf()`


`null` y no `SlotPhase.Upcoming` para una fecha que no es hoy. Marcar como «próximo» el desayuno del martes que viene es cierto y a la vez inútil, y teñir de pasado la agenda de ayer entera solo estorba cuando lo que se va a hacer es corregirla.

En `var elapsed = clock.ToTimeSpan() - slot.ToTimeSpan();`:

Resta de TimeSpan y no `slot.Add(SeatingWindow)`: TimeOnly da la
vuelta a medianoche, así que a las 23:45 un horario de las 23:30
se comparaba contra las 00:30 y salía «ya pasó» estando en plena
sentada. Un bar que cierra a la una lo habría enseñado cada noche.

#### `VenueOccupancy`


**Parámetro `Busiest`:** El turno más cargado, que es el que marca el color.

**Parámetro `Slots`:** Los horarios del día, para la mini-gráfica. Vacío si no abre.

**Parámetro `NextOpening`:** Cuándo vuelve a abrir, si está cerrado hoy y abre en la semana.

#### `VenueOccupancy.IsClosed`


Distinto de «abre y está vacío»: un bloque al 0 % se lee como que no ha llegado nadie, cuando lo que pasa es que es su día de cierre.

#### `VenueOccupancy.IsEmpty`


Tercer caso, distinto de los dos anteriores: con el comedor abierto y vacío la barra al 0 % es cierta, pero sin decirlo se lee igual que un día de cierre. La tira lo escribe con todas las letras.

#### `VenueOccupancy.PeakLabel`


Se dice «pico» y no se deja la hora suelta porque un restaurante con «20:30» debajo del nombre parece abrir a esa hora. Lo que marca es el turno más cargado, que es lo que decide si todavía cabe un grupo.

#### `VenueOccupancy.BookedSlots`


Solo los que tienen gente. Una barra de altura cero no es un dato: es una muesca que se cuenta como horario lleno de nada y ensucia la lectura de los que sí importan. Lo que falta por llenar ya lo dice el anillo.

#### `VenueOccupancy.NextOpeningLabel`


Para la tarjeta de un restaurante cerrado. Sin esto, «No opera este día» deja a quien busca mesa sin el paso siguiente, y el paso siguiente está en los turnos del propio restaurante.

#### `TableKpis`


Hablan del día entero y **no de lo que el filtro deja ver**, como en el resto del panel: un aforo que cambiara al teclear en el buscador sería un recuento de la tabla, no del comedor.

#### `SlotPlan`


**Se generan, no se guardan.** La base tiene el turno con su hora de apertura y cierre, no una lista de horarios de sentada; inventar una tabla para eso cuando el reparto es regular sería guardar lo que se puede calcular. El día que un restaurante quiera horarios irregulares —20:00 y 22:30 y nada en medio—, esto se cambia por una columna.

#### `SlotPlan.LastSeatingBeforeClose`


Una hora. Es lo que impide ofrecer una sentada a las 22:45 en una cocina que cierra a las 23:00.

#### `SlotPlan.For()`


Solo de los turnos que abren ese día de la semana: un martes no se puede reservar en un turno que solo opera de miércoles a domingo.

#### `SlotPlan.PeriodAt()`


Devuelve `null` si ningún turno la cubre, que es lo que pasa con una reserva vieja cuyo horario cambió después. La fila la enseña igual: la mesa existió aunque el turno ya no.

#### `StayOption`


Es un extracto de la reserva de alojamiento, no la reserva: la pantalla solo necesita identificarla y autorrellenar el contacto. Traer el `Booking` entero ataría esta vista a un tipo de Reservaciones que ya es el núcleo compartido de media solución, que es la deuda anotada en la bitácora.

#### `TableStatusText`


Etiqueta, color e icono en el mismo sitio, como `GuestKindText` y `DietTagText`: repartirlos por los componentes garantiza que un día la tabla y la agenda pinten distinto el mismo estado.

#### `TableStatusText.BadgeClass()`

En `TableStatus.Cancelled => "bg-dark-transparent text-muted",`:

Cancelada en gris apagado y no-show en rojo: la primera es una
decisión del huésped y la segunda es una mesa que se perdió.

#### `DietaryChips`


**Son texto libre, no un enumerado.** `DietaryNotes` es un `nvarchar(1000)` y tiene que seguir siéndolo: lo que cocina necesita saber no cabe en una lista cerrada —«alergia al marisco salvo langostino» es una frase, no una casilla—. Los chips solo ahorran teclear lo que más se repite.

No se confunden con `DietTag`, que sí es un enumerado: aquel etiqueta un platillo de la carta y lo filtra; esto avisa a cocina sobre una persona.

#### `DietaryChips.Toggle()`


Trabaja sobre el texto y no sobre una lista aparte porque el textarea es la verdad: el coordinador puede escribir a mano y los chips tienen que reflejar lo que hay escrito, no una selección paralela que se desincronice.

### [`Features/Restaurant/TableBookings/Models/TableFilters.cs`](../../../src/AuraStay.Web/Features/Restaurant/TableBookings/Models/TableFilters.cs)

#### `TableStatusFilter`


**`Active` es el primero y el de por defecto a propósito.** La hostess abre esta pantalla para saber quién viene, no para repasar a quién se le canceló: empezar en «Todas» mezcla las bajas con el servicio de esta noche y obliga a filtrar antes de poder leer nada.

#### `TableBookingFilter`


Inmutable y emitido hacia arriba, como en el resto del panel: la barra no guarda estado propio, lo manda entero y la página decide.

**`Date` no es opcional.** Esta vista es la agenda de un día concreto: sin fecha no hay aforo que calcular ni turno que llenar. Las otras pantallas filtran por rango porque enseñan histórico; esta enseña un servicio.

#### `TableBookingFilter.HasFilters`


La fecha no cuenta: siempre hay una, así que si contara el botón de limpiar estaría encendido desde que se abre la pantalla.

### [`Features/Restaurant/TableBookings/OccupancyStrip.razor`](../../../src/AuraStay.Web/Features/Restaurant/TableBookings/OccupancyStrip.razor)

En `<div class="card custom-card mb-3">`:

Aforo por restaurante: un radar que se lee en un segundo.

Cuatro tarjetas, una por restaurante, con tres lecturas a distintas
distancias. De lejos, el filo de color y el anillo dicen si cabe gente. De
cerca, los dos números dicen cuánta hay. Y abajo, las barritas dicen *a qué
hora* se concentra, que es lo que decide dónde sentar al que acaba de
entrar.

El porcentaje es el del turno pico y no el promedio del día: un comedor al
50 % de media puede tener la cena llena, y es la cena lo que hay que saber
antes de aceptar un grupo.

Todo es SVG y CSS a pelo. Una librería de gráficas para cuatro anillos de
56 píxeles pesa más que la pantalla entera.

En `<div class="d-flex align-items-center flex-wrap gap-3">`:

La leyenda va aquí y no en un tooltip: los tres colores cargan todo
el significado de la tira, y un color que hay que preguntar qué
significa no sirve para leer de un vistazo.

En `<button type="button"`:

La tarjeta entera es el botón. Un <button> y no un div
con @@onclick: así entra con el tabulador y el lector de
pantalla la anuncia como lo que es.

En `<text> dentro: Razor se reserva esa etiqueta`:

Anillo de ocupación. El arco empieza arriba
—de ahí el giro de 90°— porque un donut que
arranca a las tres en punto se lee como si
faltara un trozo.

En `<div class="occupancy-ring flex-shrink-0">`:

El número va en HTML encima del SVG y no en un
<text> dentro: Razor se reserva esa etiqueta
para lo suyo y no compila. Sale ganando, porque
así hereda la tipografía del tema en vez de
llevar su propio tamaño en el SVG.

En `<div class="venue-card-closed text-center mt-3">`:

Sin barras vacías: una fila de muescas a cero se
lee como un servicio flojo, no como un día de
cierre.

En `<span class="venue-bar @(isPeak ? ArcClass(venue) : "venue-bar-quiet")"`:

La altura nunca baja de un mínimo
visible: una mesa de dos en un comedor
de noventa da un 2 %, y medio píxel de
barra se lee como que no hay nadie.

En `<div class="d-flex align-items-start justify-content-between gap-2">`:

Cabecera: identidad a la izquierda, anillo a la derecha

En `<div class="d-flex align-items-center flex-wrap gap-3 mt-3">`:

Las dos cifras del día

En `<div class="venue-bars mt-2">`:

Mini-gráfica: a qué hora se concentra el servicio

En `private const int MinBarHeight = 14;`:

Una mesa de dos en un comedor de noventa es un 2 %. Sin suelo, esa barra mide medio píxel y el horario parece vacío cuando no lo está.

En `[Parameter]`:

La tira no toca el filtro: lo pide. Es el reparto del resto de la pantalla, y es lo que permite que el desplegable de la barra y estas tarjetas no acaben con dos ideas distintas de qué está filtrado.

En `private static readonly string CircumferenceAttribute =`:

Con cultura invariante: en castellano el separador decimal es la coma, y un `stroke-dasharray="150,8"` es una lista de dos números para el SVG, no uno con decimales. El anillo saldría a trazos.

En `private static int BarHeight(SlotCapacity slot, VenueOccupancy venue)`:

Contra el pico y no contra el aforo. Escalando por el porcentaje de aforo, un comedor de noventa plazas con un servicio al 23 % daba cuatro muescas de cuatro píxeles: todas iguales, ninguna legible, y la gráfica no contaba nada que el anillo no dijera ya.

Esta gráfica responde a **a qué hora** se concentra el servicio, no a cuánto queda libre. De lo segundo se encarga el anillo, y de lo lleno que está el pico, su color.

En `private Task Toggle(Guid venueId) =>`:

Alternar y no solo seleccionar: si la tarjeta únicamente pusiera el filtro, quitarlo obligaría a bajar al desplegable, y lo que se acaba de pulsar debería deshacerse donde se pulsó.

En `private static string ArcClass(VenueOccupancy venue) =>`:

Una clase propia y no la `bg-*` de Bootstrap: en un `<circle>` el color lo pone `stroke` y `background-color` no pinta nada. La clase define las dos cosas, así que el anillo y la barra del pico no pueden salir de colores distintos. Sale de `SlotCapacity.BarClass` para no abrir una cuarta escalera de «lleno / casi lleno / disponible».

En `private static string VenueCardClass(VenueOccupancy venue, bool isSelected)`:

El filo de color dice el aforo y el borde completo dice si está seleccionada: dos señales separadas porque son dos preguntas distintas, y juntarlas en un solo color pierde una de las dos.

### [`Features/Restaurant/TableBookings/Services/TableBookingRules.cs`](../../../src/AuraStay.Web/Features/Restaurant/TableBookings/Services/TableBookingRules.cs)

#### `TableBookingRules`


Son las de `TableBookingMockService`, sacadas a funciones puras: el servicio SQL las aplica sobre las filas del día y las pruebas las usan sin base.

#### `FirstReservableDate`, `ValidateDate` y `Fits`

Las nuevas reservas parten del día operativo `TableBookingService.Today`.
Una corrección histórica conserva como mínimo su fecha original, para no
impedir editar o cancelar registros anteriores. El calendario y el guardado
del servidor comparten `FirstReservableDate`/`ValidateDate`; el servidor usa
la fecha original de la fila persistida, no una fecha que aporte el cliente.
No se añade un límite máximo arbitrario ni una prohibición de corregir
horarios ya pasados del día.

`Fits` compara todos los comensales con el cupo restante, excepto en estados
que liberan cupo. Se usa al elegir y validar horarios en el formulario.

#### `TableBookingRules.Kpis()`

En `DietaryAlerts: active.Count(r => r.HasDietaryNotes));`:

Solo las activas: avisar a cocina de una alergia de alguien que
canceló es ruido.

#### `TableBookingRules.Occupancy()`

En `slots.OrderByDescending(s => s.Percent).ThenBy(s => s.Slot).FirstOrDefault(),`:

El turno más cargado manda el color de la tira.

### [`Features/Restaurant/TableBookings/Services/TableBookingService.cs`](../../../src/AuraStay.Web/Features/Restaurant/TableBookings/Services/TableBookingService.cs)

#### `TableBookingService`


Sustituye a `TableBookingMockService` con su misma API. Lee y escribe `restaurant.RestaurantReservations`; los restaurantes salen de `restaurant.Restaurants`, la misma tabla que edita la carta.

**El aislamiento va por el restaurante.** Las reservas de mesa no llevan `PropertyId` (sección 8.3 de `staydatabase.md`): toda lectura se une a `Restaurants`, que sí tiene filtro por propiedad, y nunca se consulta la tabla suelta.

**El cupo se comprueba dentro de una transacción serializable.** Dos hostess que reservan el último lugar del mismo turno a la vez no pueden pasar las dos: la segunda espera a la primera y ya ve el turno lleno.

Leer pide `Restaurante · ver`; escribir, `Restaurante · editar`.

#### `TableBookingService.VenuesAsync()`

#### `TableBookingService.SlotsAsync()`


**Parámetro `excluding`:** La reserva que se está editando: subir un grupo de 4 a 5 no se compara contra un cupo que ya incluye a esos 4.

#### `TableBookingService.SaveAsync()`

El límite inferior de fecha se valida con la fecha original de la fila,
dentro de la transacción existente y antes de escribir. Continúan las
comprobaciones de restaurante activo, horario real de ese día y cupo bajo
transacción serializable. El cambio no añade columnas ni migraciones.

En `if (booking.BookingId is { } stayId && !await db.Bookings.AnyAsync(b => b.Id == stayId))`:

La estancia vinculada tiene que ser de esta propiedad: el filtro
global de reservas lo garantiza al buscarla.

En `if (TableBookingRules.Occupies(booking.Status))`:

El cupo solo se comprueba si la reserva va a ocupar mesa: cancelar
una de un turno lleno tiene que poder guardarse.

**Avisa al equipo** (23 de diciembre de 2026). Una reserva nueva emite `restaurant.reservation_created` después de confirmar la transacción. Hasta entonces el evento estaba en el catálogo y nadie lo disparaba. Editarla no avisa, ni sentar a alguien sin reserva. El aviso dice si hay notas de dieta, pero no su contenido. Lo ve en la campana quien tiene permiso de Restaurante.

#### `TableBookingService.TransitionAsync()`


No comprueba cupo: sentar a quien ya estaba confirmado no añade comensales, y cancelar solo libera.

#### `TableBookingService.DayAsync()`

### [`Features/Restaurant/TableBookings/SlotAgenda.razor`](../../../src/AuraStay.Web/Features/Restaurant/TableBookings/SlotAgenda.razor)

En `@if (Groups.Count == 0)`:

Vista de hostess: por restaurante y, dentro, por horario, con el cupo en la
cabecera de cada bloque.

Es la pantalla que se mira de pie en la puerta, con un huésped delante, así
que está ordenada por las tres preguntas que se hacen en ese orden:

1. ¿En qué horario estamos? → la hora en grande y el distintivo «Ahora».
2. ¿Cabe uno más?           → «Quedan N lugares» y el filo de color.
3. ¿Quién viene y qué no puede comer? → las tarjetas, con la alergia
entera y sin truncar.

Lo que se responde de un vistazo no se abre: el filo de color, el número de
lugares y el aviso de dieta se ven sin pulsar nada, y las tres acciones del
turno son de un clic.

En `<div class="card-header justify-content-between flex-wrap gap-2">`:

Cabecera del restaurante: el resumen del día antes de bajar al
detalle. Quien abre esta pantalla para saber «cómo va el Brasa» se
queda aquí y no tiene que sumar bloques.

En `@if (group.Pending > 0)`:

Pendientes y alergias solo salen si hay: un «0 por
confirmar» permanente enseña a no mirar la cabecera, y
entonces el día que diga 3 tampoco se mira.

En `<div class="border-start border-3 @slot.Capacity.BorderClass @slot.RowClass"`:

El filo izquierdo lleva el color del cupo y el bloque actual
se enmarca en primario. Son dos señales distintas porque son
dos preguntas distintas: «¿cabe gente?» y «¿es ahora?». Un
solo color para las dos obligaría a elegir cuál se pierde.

En `<div class="px-3 @(slot.Bookings.Count == 0 ? "py-2" : "py-3")">`:

Un horario vacío respira menos: sigue estando a la vista
—saber que a las 22:00 no hay nadie es media razón para
abrir esta pantalla— pero no ocupa lo que uno lleno.

En `<span class="fw-semibold fs-16 lh-1 @slot.TimeClass">`:

La hora en grande: es la clave por la que se
recorre la agenda con el dedo.

En `<div class="text-end lh-sm">`:

Lo que queda, en texto y con su color: es lo
que se contesta al huésped sin reserva.

En `<button type="button" class="btn btn-sm btn-primary-light flex-shrink-0"`:

El botón lleva etiqueta y no solo el «+»:
quien opera la puerta no es quien construyó
la pantalla, y un icono suelto se pulsa por
ensayo. Crea ya con restaurante y hora
puestos: abrir el modal vacío desde aquí
obligaría a reescribir lo que la pantalla ya
sabe.

En `@if (slot.Tables > 0)`:

Segunda línea del horario: el desglose que la
cabecera del restaurante da sumado. Solo cuando hay
algo que desglosar.

En `<p class="text-muted fs-11 mb-0">`:

El vacío de un horario que ya pasó y el de uno
que no ha empezado no son el mismo hecho: en el
primero no vino nadie y en el segundo todavía
puede venir.

En `<div class="seating-card @StatusAccent(row.Status) p-2 h-100 @(row.IsActive ? "" : "opacity-50")">`:

Filo de color por estado: de lejos se
distingue la mesa sentada de la que
falta por confirmar sin leer la
pastilla. Solo el filo izquierdo y no
el marco entero, que competiría con
la alerta de alergia de dentro.

En `@if (row.GuestPhone is { Length: > 0 } phone)`:

El teléfono a la vista: cuando
una mesa no aparece, el paso
siguiente es llamarla, y
abrir el modal para copiar un
número es un clic de más con
la sala llena.

En `@if (row.HasDietaryNotes)`:

La alerta de dieta va entera y no
truncada: en la puerta se lee de un
vistazo y es lo que se le canta a
cocina al sentar la mesa.

En `<div class="d-flex align-items-center justify-content-between flex-wrap gap-3 mb-2">`:

Cabecera del horario

En `public sealed record SlotGroup(SlotCapacity Capacity, IReadOnlyList<TableBooking> Bookings)`:

Los recuentos solo miran las reservas vivas, igual que el cupo: una cancelación sigue en la lista para poder revisarla, pero contarla como mesa diría que el comedor está más lleno de lo que está. Es el mismo criterio de `TableBooking.IsActive`.

En `public string RowClass => Phase is SlotPhase.Current`:

El horario en curso se tiñe y el resto queda limpio. Lo que ya pasó **no se atenúa**: desde ahí se marcan los no-shows de la sentada anterior, y una fila medio borrada es una fila que no se toca.

En `private static string StatusAccent(TableStatus status) => status switch`:

Sigue el mismo color que `TableStatusText.BadgeClass` le da a la pastilla: dos escalas distintas para el mismo estado es cómo se acaba con una pastilla verde y un filo ámbar en la misma tarjeta. Las clases están en `aurastay.css` porque las utilidades de Bootstrap no saben teñir un solo lado.

### [`Features/Restaurant/TableBookings/TableBookingModal.razor`](../../../src/AuraStay.Web/Features/Restaurant/TableBookings/TableBookingModal.razor)

En `@if (_overlay.IsMounted)`:

Alta y edición de una reserva de mesa.

#### Presentación del 17 de diciembre de 2026

El modal adopta el estilo aprobado de los formularios de Agenda,
Solicitudes y Restaurantes: hasta 1100 px, cabecera y acciones visibles,
cuerpo desplazable y cuatro secciones. Restaurante/horario y contacto
quedan a la izquierda; mesa/estado/cupo y dietas/alergias a la derecha.
Se apila por debajo de 992 px y pasa a una columna en móvil. Etiquetas,
ayudas y alertas tienen 14 px con colores de las variables del tema.

Los horarios muestran hora y lugares restantes en dos líneas, con estado
seleccionado accesible explícito. Los llenos no seleccionados conservan
la desactivación y usan fondo neutro con borde punteado para mantener
legible «Sin lugares» en claro y oscuro. Los controles de sumar y restar
tienen 44 × 44 px y sus iconos centrados mediante las variables compartidas
de acciones. Las notas conservan los chips y la captura libre; los chips
también entregan `aria-pressed` como texto `true`/`false`.

La primera entrega conservaba el bloque `@code`. El ajuste posterior de
calendario y operación amplía sus validaciones; la referencia vigente es
el apartado siguiente. `TextField`, `TextAreaField`, los datos del borrador
y los umbrales de grupo se conservan.

#### Calendario y horarios operativos · ajuste posterior del 17 de diciembre

`AppDatePicker` sustituye la fecha nativa. Fecha y comensales aparecen
antes de elegir la hora, también en móvil. Se pasan valor, mínimo, estado
deshabilitado y callback tipado `DateOnly`. El mínimo de altas es hoy; una
alta desde un filtro pasado se ajusta a hoy. El año y la entrada manual
siguen protegidos por el calendario compartido. Los días deshabilitados
se atenúan con una regla global acotada a la presencia de `.tb-editor`,
porque Flatpickr monta el popup fuera del componente.

Los horarios se agrupan por `MealPeriod`, ordenados por hora. Cada grupo
indica cuántos horarios tienen cupo para el tamaño de la mesa; cada opción
muestra hora, lugares restantes y si cabe el grupo o cuántos lugares faltan.
Los horarios insuficientes no seleccionados se deshabilitan. Si una mesa
crece y su hora elegida ya no alcanza, se conserva la selección y el aviso
para que el operador la corrija; guardar queda bloqueado. Cancelada y
No-show conservan su capacidad de liberar cupo.

`RefreshContextAsync` bloquea el formulario y el guardado durante la
consulta, oculta horarios anteriores y ofrece reintentar ante un fallo.
La versión de consulta evita aplicar estado de una petición ya cerrada.
Se comprueban fecha, restaurante activo, horario existente, comensales,
cupo, nombre y estancia vigente antes de enviar el borrador. Tras un
rechazo del servidor se consulta de nuevo el cupo y se conserva el mensaje;
un fallo de guardado libera el estado ocupado mediante `finally`.

Presentacional: no habla con el servicio. El cupo de cada horario se lo
pasa la página en `Slots`, y cuando cambian el restaurante o la fecha avisa
con `OnContextChanged` para que se lo vuelva a pasar. Es lo que permite que
los chips digan «19:30 · 16 disp.» con el número de verdad sin que el
modal sepa de dónde sale.

En `<div class="tb-editor-slots" role="group" aria-labelledby="tb-slots-label">`:

Chips y no un desplegable: los lugares que
quedan se tienen que ver todos a la vez para
elegir, y en un `select` hay que abrirlo y
recorrerlo.

En `@if (OverCapacity)`:

Avisos en vivo. El rojo bloquea el guardado; el
ámbar solo informa, porque un grupo de catorce es
raro pero legítimo y no le toca a esta pantalla
prohibirlo.

En `<span class="tb-editor-footer-note">`:

La variable NO se puede llamar `slot`: Razor compila todo
el marcado en un solo método, así que choca con la del
`foreach` de los chips de arriba aunque estén en bloques
distintos.

En `private const int LargePartyThreshold = 12;`:

Doce. Es el tamaño en el que una mesa deja de ser una mesa y empieza a necesitar montaje; por debajo cabe en cualquier comedor del resort.

En `private bool OverCapacity =>`:

Solo cuenta si la reserva va a ocupar mesa: cancelar una reserva de un turno lleno tiene que poder guardarse, y si esto no mirara el estado el botón se quedaría apagado justo cuando hace falta.

En `private void KeepSlotValid()`:

Corre cuando la página devuelve los `Slots` nuevos. Sin esto, pasar de un restaurante que abre a las 13:00 a otro que solo cena dejaría elegida una hora que ya no se ofrece, y el error solo saldría al guardar.

En `_slot = (Slots.FirstOrDefault(FitsParty) ?? Slots[0]).Slot;`:

El primero con sitio para toda la mesa; si no alcanza ninguno, el primero, para
que el aviso rojo explique por qué no se puede guardar.

En `private void OnInHouseChanged(ChangeEventArgs e)`:

Quien se equivoca de interruptor no quiere perder el nombre y el teléfono que ya estaban puestos; lo que deja de ser verdad es el vínculo con el alojamiento.

### [`Features/Restaurant/TableBookings/TableBookingTable.razor`](../../../src/AuraStay.Web/Features/Restaurant/TableBookings/TableBookingTable.razor)

En `<div class="card custom-card">`:

Una fila por reserva, en el orden en que transcurre el servicio.

En `<tr @key="row.Id" class="@(row.IsActive ? "" : "opacity-50")">`:

Las bajas se atenúan en vez de esconderse: el
filtro ya decide si se ven, y una fila cancelada
con el mismo peso visual que una confirmada hace
que la hostess cuente mesas que no van a venir.

En `<span class="badge bg-dark-transparent text-muted fs-10">`:

El turno que cubría esta hora se
cambió después de reservar. La mesa
existe igual.

En `<span class="badge bg-warning-transparent text-warning text-truncate d-inline-block align-bottom"`:

Truncado con el texto entero en el
title: la columna no puede crecer y
una alergia cortada sin forma de
leerla completa es peor que útil.

En `@if (CanEdit)`:

Una mesa abierta suma cuatro acciones
—el siguiente paso, editar, no-show y
cancelar— y va al menú. Una cerrada solo
se edita.

En `private const int PageSize = 12;`:

Doce y no diez como en la agenda del resort: una fila de mesa es de una sola línea y el servicio de una cena cabe de una vez, que es lo que se imprime y se lleva a la puerta.

En `protected override void OnParametersSet()`:

`PageSlice{T}.Of` recorta la página al total, así que filtrar por turno estando en la página 3 deja en la última que existe y no en una tabla en blanco con el paginador diciendo que hay mesas. El número se guarda ya recortado para que el paginador y la tabla no se contradigan.

En `private string EmptyTitle => IsFiltered`:

«No hay reservas» con un filtro puesto es mentira y manda a la hostess a buscar el fallo en la base.

### [`Features/Restaurant/TableBookings/TableBookings.razor`](../../../src/AuraStay.Web/Features/Restaurant/TableBookings/TableBookings.razor)

En `<PageTitle>Reservas de mesa · AuraStay</PageTitle>`:

Reservas de mesa.

La página es lo único que habla con el servicio: los componentes reciben
datos y emiten intenciones. Es el reparto del resto del panel, y es lo que
permite que la tabla y la agenda pinten lo mismo sin repetir lógica.

En `<div class="btn-group btn-group-sm" role="group" aria-label="Modo de visualización">`:

Toggle compacto de vista, como el Tabla | Tablero de Solicitudes.

En `<div class="d-md-flex d-block align-items-center justify-content-between my-4 page-header-breadcrumb">`:

Cabecera

En `private TimeOnly? _now;`:

Marca el horario en curso en la agenda. Nulo fuera de hoy a propósito: no hay «ahora» en la cena del sábado que viene.

En `private bool _showModal;`:

Modal

En `private async Task ReloadAsync(bool includeDayTotals = true)`:

Junto y no por partes. Sentar una mesa cambia los cuatro a la vez, y refrescarlos por separado deja medio segundo en el que el indicador de «sentados» y la fila que acaba de cambiar se contradicen en pantalla.

Vuelve a pedir lo que haga falta.

**Parámetro `includeDayTotals`:** Recargar también los indicadores y el aforo. Falso cuando el filtro cambió pero la fecha no.

Los indicadores y el aforo hablan del día entero y **no de lo que el filtro deja ver**: teclear en el buscador no los cambia, así que volver a pedirlos es traer dos veces la misma respuesta. Con el buscador filtrando al teclear eso pasaba a ser cuatro consultas por cada pausa de escritura en vez de una.

Sentar o cancelar una mesa **sí** los cambia, y por eso el valor por defecto es recargarlo todo: quien quiera ahorrarse las dos consultas tiene que decirlo, y así un camino nuevo no se queda con el aforo viejo por olvido.

En `_now = _filter.Date == Store.Today`:

El reloj se lee aquí y no en el servicio: `Store.Today` es el día y
no cambia durante la sesión, pero el «En curso» de la agenda avanza
con el servicio. Congelarlo al abrir el panel dejaría la cena
marcada como en curso toda la noche, y la hostess abre esta pantalla
una vez y la deja puesta.

En `private async Task<IReadOnlyList<SlotAgenda.VenueGroup>> BuildGroupsAsync()`:

Parte de `_bookings`, que ya viene filtrado, pero los horarios los pide al servicio: un turno vacío **tiene que salir igual**, porque saber que a las 22:00 no hay nadie es media razón para abrir esta pantalla. Si los horarios salieran de las reservas, los huecos desaparecerían justo cuando importan.

El cupo que se enseña es el real del turno y no el de las filas visibles: con el filtro en «Pendientes», un turno lleno de confirmadas seguiría diciendo «lleno», que es la verdad del comedor.

En `var dayChanged = filter.Date != _filter.Date;`:

Se compara antes de sustituirlo: después, la fecha vieja ya no está
en ningún sitio y todo cambio parecería un cambio de día.

En `private Task OnVenueSelected(Guid? venueId) =>`:

Pasa por el mismo `_filter` que el desplegable de la barra, no por un estado aparte. Dos sitios para decir «solo el Brasa» acabarían discrepando, y la tabla enseñaría lo que dice uno mientras la tarjeta se queda resaltada por el otro.

En `private Task OnModalContextChanged((Guid VenueId, DateOnly Date) context)`:

La reserva que se está editando se excluye del recuento. Sin eso, subir un grupo de 4 a 5 se compararía contra un cupo que ya incluye a esos 4 y se rechazaría sola.

`LatestLoad` entrega cupo y estancias juntos solo si pertenecen a la última
consulta y el modal sigue abierto. Cerrar el formulario invalida la carga.
La pantalla pasa `Store.Today` al modal para compartir el día operativo.

En `private async Task<string?> SubmitAsync(TableBooking draft)`:

El `StateHasChanged` del final no sobra: el modal llama por un `Func<>` y no por un `EventCallback`, y un delegado suelto no repinta al padre. Sin él, `_showModal` se pone a `false` pero nadie vuelve a pintar y el modal se queda abierto sobre una lista ya actualizada. Le pasó a la carta y a Servicios premium.

En `if (!_filter.Matches(draft.Status) || draft.Date != _filter.Date)`:

Si lo guardado no entra en el filtro activo, se dice. Crear una
reserva con el filtro en «Sentadas» y no verla aparecer se lee
como que el alta falló, y el siguiente paso es volver a crearla.

### [`Features/Restaurant/TableBookings/TableFilterBar.razor`](../../../src/AuraStay.Web/Features/Restaurant/TableBookings/TableFilterBar.razor)

En `<div class="card custom-card mb-3">`:

Barra de filtros en una línea. No guarda estado: emite el filtro entero
hacia arriba y la página decide, como en el resto del panel.

En `<div class="col-xl-3 col-md-6">`:

Navegador de fecha: un día atrás, la fecha, un día adelante y el
atajo a hoy. Las flechas son lo que más se usa en el pase de
turno, por eso van pegadas al selector y no en un menú.

En `<Flatpickr class="form-control text-center"`:

El Flatpickr del tema, como en el resto del panel. El
<input type="date"> nativo cambia de aspecto en cada
navegador y en Chrome mete su propio icono de
calendario, que aquí quedaba pegado a las flechas.

Lleva @@key con el día: el control guarda su fecha por
dentro, así que sin esto las flechas y el botón «Hoy»
moverían la agenda pero dejarían la fecha vieja escrita
en la caja. Es lo mismo que hace la hoja del día.

En `protected override void OnParametersSet() =>`:

`DefaultDate` solo se lee al montar el control, por eso el `@@key` de la plantilla lo vuelve a montar: las dos cosas van juntas o la caja se queda en la fecha con la que nació.

En `private void OnDateChanged(List<DateTimeOffset> dates)`:

La lista llega vacía cuando se borra la caja, y aceptar eso dejaría la pantalla en el día cero sin que nadie lo pidiera.

`OnChange` de Flatpickr es un `Action` y no un `EventCallback`, así que hay que volver al contexto del circuito a mano para emitir y redibujar. Sin el `InvokeAsync` el filtro cambia y la pantalla no se entera.

### [`Features/Restaurant/TableBookings/TableKpiRow.razor`](../../../src/AuraStay.Web/Features/Restaurant/TableBookings/TableKpiRow.razor)

En `<div class="row g-3 mb-3">`:

Tira de 4 mini-KPIs, mismo molde que Reservaciones, Cupones, Extras y la
carta.

Hablan del día entero y no de lo que el filtro deja ver: un aforo que
cambiara al teclear en el buscador sería un recuento de la tabla, no del
comedor.

En `new("Reservas activas",`:

El subtexto en ámbar es el único de la tira que cambia de color:
las pendientes son las que hay que llamar antes del servicio, y
en gris se leen como un dato más.

En `new("Alertas de dietas / alergias",`:

Cocina y hostess leen este número antes del turno. Va en ámbar
cuando hay algo que avisar, no cuando no lo hay.

### [`Features/Restaurant/TableBookings/_Imports.razor`](../../../src/AuraStay.Web/Features/Restaurant/TableBookings/_Imports.razor)

En `@using AuraStay.Web.Features.Restaurant.Menus.Models`:

Los centros los sirve la carta: una sola lista de restaurantes.

En `@using MealPeriod = AuraStay.Web.Common.Domain.MealPeriod`:

MealPeriod y TableStatus son del dominio y se importan sueltos, no el
namespace entero: Common.Domain trae BookingStatus y BookingSource con
nombres que también existen en Bookings.Models, y las dos importaciones
juntas dejarían varios nombres ambiguos. Misma precaución que en la carta.

## Pruebas

### Calendario y disponibilidad validados · 17 de diciembre de 2026

112/112 entre `TableBookingModalTests`, `TableBookingTests`,
`AppDatePickerTests`, `LatestLoadTests` y `RestaurantReadOnlyRenderingTests`.
Las nuevas pruebas cubren altas y correcciones históricas, límite de cupo,
estados que liberan cupo, fecha inválida, falta de horario, consulta
pendiente/fallida, reintento, rechazo del servidor con nueva consulta y
vínculo de estancia no vigente. Son pruebas puras y de componentes;
no se ejecuta la suite SQL en este ajuste.

Chromium recorre diez combinaciones de tamaño/tema y verifica además el
calendario compartido: sin input de fecha nativo, popup dentro de 320 px,
visible sobre el modal, año de solo lectura, pasado deshabilitado y cambio
real de día. Comprueba cupo según comensales, agrupación por servicio,
consulta fallida y recuperación, junto al flujo de contacto, estancias,
notas y edición. Evidencia
`%TEMP%/aurastay-table-booking-modal-qa/validated-results.json` y capturas.

### Revisión del modal de mesa · 17 de diciembre de 2026

Compilación aislada correcta y 79/79 pruebas existentes entre
`TableBookingTests` y `RestaurantReadOnlyRenderingTests`. Chromium verifica
320/390/768/1024/1440 px en claro y oscuro sin desbordamientos y con las
acciones visibles. Host temporal con el componente real y callbacks en
memoria: horarios disponibles y llenos, selección y falta de cupo, estado
cancelado que permite liberar cupo, grupo de más de 12, límites del
contador, tamaño de sus botones, estancias con y sin resultados,
precarga/corrección/conservación del contacto, cambios de restaurante y
fecha, día cerrado, chips y notas libres, borrador, error, edición y
reinicio al crear. Sin consultas ni escrituras de prueba en SQL.

Vista local `http://localhost:5187`; evidencia
`%TEMP%/aurastay-table-booking-modal-qa/results.json` y capturas.

### [`tests/Restaurant/TableBookingTests.cs`](../../../tests/AuraStay.Tests/Restaurant/TableBookingTests.cs)

#### `TableBookingTests`


El alta, la edición y los cambios de estado no se prueban aquí: viven en `TableBookingMockService`, que es una lista en memoria y no tiene nada que descubrir. Lo que sí tiene lógica es todo lo que está debajo, y lo tiene por una razón concreta.

**Estas pruebas existen por un fallo real.** La semilla de la pantalla se escribió con cenas a las 19:00, 20:00 y 21:00 para un restaurante que abre de 18:30 a 23:00 y reparte las sentadas cada hora desde que abre: 18:30, 19:30, 20:30 y 21:30. Las siete reservas se descartaron en silencio —la guarda hizo lo correcto— y la agenda salió medio vacía sin un solo error. Un desfase de treinta minutos en `SlotPlan` no se ve mirando la pantalla: se ve aquí.

#### `TableBookingTests.Seatings_start_when_the_shift_opens_and_not_on_the_hour()`

#### `TableBookingTests.The_day_is_laid_out_in_chronological_order()`


Una agenda que empieza por la cena obliga a leerla dos veces, y es la pantalla que se mira de pie en la puerta.

#### `TableBookingTests.An_hour_outside_every_shift_belongs_to_no_period()`


Pasa con una reserva vieja cuyo horario se cambió después. La fila la enseña igual: la mesa existió aunque el turno ya no.

#### `TableBookingTests.Capacity_crosses_from_available_to_nearly_full_at_eighty_per_cent()`

En `[InlineData(38, 48, "Disponible")]`:

79 %

En `[InlineData(39, 48, "Casi lleno")]`:

81 %

#### `TableBookingTests.An_overbooked_slot_never_reports_negative_seats()`


Pasa al bajar el aforo de un restaurante que ya tenía reservas. Un número negativo en la puerta no ayuda a nadie.

#### `TableBookingTests.A_closed_venue_is_not_the_same_as_an_empty_one()`


Una barra al 0 % se lee como «abierto y sin nadie», que es justo lo contrario de estar cerrado.

#### `TableBookingTests.An_open_but_empty_venue_is_its_own_state()`


Cerrado, abierto y sin nadie, y abierto con mesas. El del medio es el que se perdía: con el comedor abierto y vacío la barra al 0 % es cierta, pero sin escribirlo se lee igual que un día de cierre, y el encargado da por cerrado un restaurante que está esperando gente.

#### `TableBookingTests.The_meter_names_its_hour_as_the_peak()`


Un «20:30» suelto debajo del nombre parece la hora a la que abre el restaurante. Lo que marca es el turno más cargado.

#### `TableBookingTests.The_mini_chart_only_draws_seatings_that_have_people()`


Una barra de altura cero no es un dato: es una muesca que se cuenta como horario y ensucia la lectura de los que sí importan. Lo que queda libre ya lo dice el anillo.

#### `TableBookingTests.The_mini_chart_runs_in_clock_order()`


Una gráfica de horarios desordenada no es una gráfica: el pico de la cena aparecería a la izquierda del desayuno y la forma del servicio diría lo contrario de lo que pasó.

#### `TableBookingTests.A_bar_tooltip_stands_on_its_own()`


Es lo único que el ratón enseña de ella. Una barra de tres píxeles no dice de qué hora es, y contar barras hasta la tercera no es forma de saber si la cena cabe.

#### `TableBookingTests.A_closed_card_promises_a_reopening_only_when_there_is_one()`


«No opera este día» a secas deja sin el paso siguiente a quien busca mesa. Pero un restaurante apagado para la temporada no tiene próxima apertura que prometer, y ahí una fecha inventada es peor que el silencio.

#### `TableBookingTests.A_closed_venue_has_no_peak_to_show()`


Cadena vacía y no una hora inventada: el bloque de un día de cierre pinta «No abre este día» y no llega a usarla, pero una hora falsa ahí dentro es la que aparece el día que alguien reordene la plantilla.

#### `TableBookingTests.The_agenda_headlines_the_seats_that_are_left()`


Es la frase que se le dice al huésped sin reserva, y «Quedan 1 lugares» delante de un cliente es la clase de detalle que hace dudar del resto del número.

#### `TableBookingTests.Every_capacity_cue_agrees_on_the_colour()`


Pastilla, barra, filo y texto salen de los mismos dos umbrales. Si una se calculara aparte, un día habría un filo verde con la pastilla en rojo y nadie sabría cuál creer.

#### `TableBookingTests.A_seating_is_current_for_exactly_its_own_hour()`


La ventana es cerrada por la izquierda y abierta por la derecha: a las 20:30 en punto empieza el de las 20:30, y a las 21:30 en punto ya le toca al siguiente. Con los dos bordes cerrados habría dos horarios marcados «en curso» a la vez.

#### `TableBookingTests.The_last_seating_of_the_night_does_not_wrap_around_midnight()`


`TimeOnly.Add` da la vuelta a medianoche, así que un horario de las 23:30 se comparaba contra las 00:30 y a las 23:45 salía «ya pasó» estando en plena sentada. Un bar que cierre a la una lo habría enseñado mal cada noche.

#### `TableBookingTests.A_date_that_is_not_today_has_no_current_seating()`


Sin reloj no se marca nada: teñir de pasada la agenda de ayer entera estorba justo cuando lo que se va a hacer es corregirla.

#### `TableBookingTests.The_one_click_button_follows_the_service()`

#### `TableBookingTests.Only_live_reservations_take_up_seats()`


Si contaran para el aforo, el comedor diría «lleno» con media sala vacía, y la hostess rechazaría gente sin motivo.

#### `TableBookingTests.No_status_colour_uses_the_theme_classes_that_hide_text()`


`bg-secondary` suena neutro y aquí es naranja; `bg-light-transparent` fija el texto a un blanco que solo se lee en `:hover` —la lista de invitados se quedó con el título invisible por eso—. Es más barato vigilarlo que volver a descubrirlo.

#### `TableBookingTests.A_dietary_chip_toggles_instead_of_piling_up()`

#### `TableBookingTests.Free_text_survives_pressing_a_chip()`


El textarea es la verdad: los chips solo ahorran teclear lo que más se repite, y «alergia al marisco salvo langostino» no cabe en ninguna lista cerrada.

#### `TableBookingTests.The_default_filter_shows_the_service_and_not_the_cancellations()`

#### `TableBookingTests.The_date_alone_is_not_a_filter()`


Siempre hay una, así que si contara el botón de limpiar estaría encendido desde que se abre la pantalla y no significaría nada.

#### `TableBookingTests.Clearing_the_filters_keeps_the_day()`


Quitar los filtros y acabar en otro día obligaría a volver a navegar hasta el servicio que se estaba mirando.

#### `TableBookingTests.A_table_without_a_stay_is_an_outside_visitor()`

#### `TableBookingTests.Only_real_notes_raise_the_kitchen_alert()`


El indicador de la cabecera cuenta estas notas. Si un espacio contara, cocina dejaría de fiarse del número, que es lo único que hace útil tenerlo.

#### `TableBookingTests.The_seating_summary_counts_live_tables_only()`


Una cancelación y un no-show siguen en la lista para poder revisarlos, pero contarlos como mesa diría que el comedor está más lleno de lo que está, que es el mismo error que ya libera el cupo en `TableBooking.IsActive`. Aquí había dos sitios donde equivocarse: el recuento de la cabecera y el del bloque.

#### `TableBookingTests.A_cancelled_table_raises_no_kitchen_alert()`


Es el aviso rojo del bloque. Un «1 alergia» que viene de una mesa que no va a venir manda a preguntar por una comanda que no existe.

#### `TableBookingTests.A_venue_header_adds_up_its_own_seatings()`


Dos recuentos del mismo día acabarían discrepando el día que cambie el criterio de qué mesa cuenta, y la cabecera es justo donde no se comprueba porque parece un rótulo.
