# Solicitudes de eventos e invitados · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/event-leads.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Features/Events/Leads/GuestAvatar.razor`](../../../src/AuraStay.Web/Features/Events/Leads/GuestAvatar.razor)

En `<span class="avatar @SizeClass avatar-rounded @GuestKindText.AvatarClass(Kind) @ExtraClass"`:

El avatar de una clase de invitado.

Existe como componente y no como un par de líneas repetidas porque lo
pintan tres sitios —la cuadrícula del resumen, cada fila de la lista y la
vista previa del formulario— y los tres tienen que enseñar exactamente lo
mismo. El icono, el color y la etiqueta salen de GuestKindText, que es el
único sitio donde están escritos.

En `[Parameter]`:

Por defecto, la etiqueta de la categoría. Las filas de la lista le pasan el nombre de la persona, que es más útil que repetir «Mujer» siete veces seguidas.

En `private string IconSizeClass => Size switch`:

El icono no hereda el tamaño del avatar: sin esto, un avatar `lg` sale
con el mismo icono pequeño centrado en un círculo grande.

### [`Features/Events/Leads/InquiryGuestsModal.razor`](../../../src/AuraStay.Web/Features/Events/Leads/InquiryGuestsModal.razor)

En `@if (_overlay.IsMounted && Row is { } row)`:

La lista de invitados de un evento privado.

Tres partes, de arriba abajo: el recuento por clase, el alta rápida y la
lista. Ese orden no es casual —es el de las preguntas que trae quien abre
esta ficha—: primero "cuántos y de qué tipo", que es lo que decide menús,
tronas y accesos; después "apuntar al que acaba de confirmar"; y al final
"quién está ya en la lista".

Presentacional como los demás: no habla con el servicio, devuelve el error
o null hacia arriba.

En `<div class="card custom-card shadow-none border mb-3">`:

── 1. El recuento ──
Dos clases, adulto y menor, también la que está a cero:
un bloque que cambia de tamaño mientras se captura es
más molesto que un cero.

Con solo dos, el recuento deja de ser una rejilla de
siete columnas diminutas y pasa a ser lo que de verdad
se viene a mirar: dos números grandes, y el de los
menores es el que decide menús y tronas.

En `<div class="border rounded p-3 mb-3">`:

── 2. Invitaciones por WhatsApp ──

Aquí había un reparto de enlaces `wa.me`: se le mandaba
uno al titular para que él lo reenviara a sus invitados.
Ese flujo se descartó. El acordado es el contrario: el
titular nos pasa su lista y el hotel envía la invitación
a cada invitado.

Todavía no hay por dónde enviarla —ni API de WhatsApp
Business ni teléfono por invitado—, así que el bloque lo
dice y no ofrece ningún botón. Un botón que no envía en
una pantalla de invitaciones se pulsa igual, y entonces
el coordinador cree que cien personas han sido avisadas.

Sin `bg-light-transparent`: esa clase del tema escribe
`color: $light !important`, que sobre su propio fondo
claro deja el título ilegible, y solo lo devuelve a su
color en `:hover`. El texto aparecía al pasar el ratón.
Es la misma trampa que `bg-secondary`, que suena neutro
y es naranja: el nombre de la clase no describe lo que
hace. El borde solo ya separa el bloque, y además se
comporta igual en modo oscuro.

En `<div class="card custom-card shadow-none border mb-3">`:

── 3. El alta rápida ──
En una sola fila y sin abrir otro modal: capturar una
lista de noventa nombres es la tarea, y cada clic de
más se paga noventa veces.

En `@if (Roster.Captured == 0)`:

── 4. La lista ──

Con su propio scroll y no el del modal: una boda de
noventa nombres estiraba la ficha hasta dejar el
recuento y el alta fuera de la pantalla, que son
justamente lo que hay que ver mientras se captura.
Así el bloque de arriba se queda quieto y solo corre
la lista.

El alto va en `vh` y no en píxeles para que la ficha
no se salga de una pantalla de portátil, y el límite
solo aparece cuando hay nombres: la lista vacía no
necesita reservar hueco.

En `@if (guest.HasNotes)`:

Una nota es casi siempre una alergia o
una silla de ruedas: tiene que verse en
la lista sin abrir nada.

En `private string CoverageHint => Roster switch`:

Que sobren no es un error y el texto no lo trata como tal: la estimación salió del primer correo y la lista es la realidad.

En `private static string KindHint(EventGuestKind kind) => kind switch`:

Con dos clases el resumen se explica casi solo, pero el número de menores existe por un motivo concreto —menús y tronas— y decirlo evita que alguien lo lea como un dato demográfico, que es justo lo que se quitó de esta pantalla.

En `private void OnNameChanged(ChangeEventArgs e) => _name = e.Value?.ToString() ?? "";`:

oninput mantiene los valores al día al guardar con Enter, sin esperar
a que el campo pierda el foco.

En `private async Task OnNameKeyDown(KeyboardEventArgs e)`:

El alta vive dentro de un modal y no en un `<form>`: un formulario anidado aquí dispararía el envío del modal padre. Así que el Enter se escucha a mano, y se escucha en los dos campos de texto porque nadie tabula de vuelta al nombre para enviar.

En `private void ResetForm()`:

**El tipo se conserva y el nombre se limpia.** Los invitados llegan en tandas —los seis primos, los cuatro sobrinos—, así que volver a «Adulto» después de cada alta obligaría a marcar «Menor» una vez por cada niño de la tanda. La nota sí se limpia: es de la persona, no de la tanda.

En `if (_error is null && _editingId == guest.Id)`:

Si se estaba editando justo al que se acaba de quitar, el
formulario se queda apuntando a una fila que ya no existe y el
siguiente guardado fallaría sin explicar por qué.

### [`Features/Events/Leads/InquiryModal.razor`](../../../src/AuraStay.Web/Features/Events/Leads/InquiryModal.razor)

En `@if (_overlay.IsMounted)`:

Alta y edición de una solicitud.

Mismo patrón de overlay que el resto de la app, y la fecha con el
Flatpickr del tema, como en Cupones, Pagos y Agenda.

#### Presentación del 17 de diciembre de 2026

El modal comparte la línea visual de Nueva actividad: ancho máximo de
1040 px, cabecera y acciones visibles, y cuerpo desplazable. El evento y
el contacto se agrupan a la izquierda; seguimiento y reserva de fecha a
la derecha. Por debajo de 992 px se apila la composición, y en móvil
también se apilan los pares de campos y las secciones de ajustes.

`InquiryModal.razor.css` usa las variables del tema, campos y botones
nativos del panel. Etiquetas, ayudas y alertas tienen 14 px; las marcas
de obligatorio u opcional son secundarias. Título, nombre y correo se
identifican como obligatorios de acuerdo con `LeadService.Validate`.

La ayuda del bloqueo distingue la fecha de boda de las habitaciones y
explica que solo se reserva al confirmar. El aviso de coincidencia
permanece al principio del cuerpo. El indicador de grupo sigue usando
`InquiryRow.GroupThreshold`, con el límite estricto de más de 20.
El bloque `@code`, los callbacks, el borrador y los valores iniciales se
conservan idénticos; el mismo formulario sirve para crear y editar.

En `@if (_clash is { } clash && _blocksDate)`:

Informativo, no bloqueante: avisa de que esa fecha ya
tiene boda mientras se escribe, para no descubrirlo al
darle a guardar. Quien impide guardar es el servicio,
y solo si se intenta confirmar.

En `_ = InvokeAsync(async () =>`:

OnChange es un Action, no un EventCallback: hay que volver al
contexto del circuito a mano.

En `private async Task OnTypeChanged(ChangeEventArgs e)`:

Es lo que una boda significa aquí, y dejarlo a mano haría que la regla de una por día dependiera de que alguien se acuerde del interruptor. Al pasar a otro tipo se desmarca, porque una cena privada no reserva el día en exclusiva.

En `private void OnTitleInput(ChangeEventArgs e) => _title = Text(e);`:

Como métodos y no como lambdas en el atributo: el texto vacío al que
caen se escribe "" en C#, y dentro de un atributo Razor delimitado por
comillas eso no hay forma de escribirlo sin pelearse con el escapado.

### [`Features/Events/Leads/LeadBoard.razor`](../../../src/AuraStay.Web/Features/Events/Leads/LeadBoard.razor)

En `<div class="table-responsive">`:

Modo tablero: el embudo en cuatro columnas.

Es la vista con la que se trabaja la bandeja, no con la que se repasa:
aquí se ve de un golpe dónde se atasca el trabajo —veinte en revisión y
ninguna confirmada— que es justo lo que una tabla ordenada por fecha
esconde.

Sin arrastrar y soltar: mover una tarjeta a «Confirmada» puede chocar con
la regla de una boda por día, y un arrastre que se deshace solo al soltar,
sin poder enseñar el motivo, se siente roto. Los botones dicen a dónde va
y pueden explicar por qué no.

En `<button type="button"`:

Un botón y no un div con onclick: se
llega con el tabulador y se abre con
Enter.

En `private static IReadOnlyList<InquiryStatus> MovesFrom(InquiryStatus status) => status switch`:

Dos botones como mucho: avanzar y descartar. Desde las columnas finales el único movimiento es volver a revisión, que es lo que se hace cuando un cliente reaparece.

En `private static string MoveColor(InquiryStatus from, InquiryStatus to) => RowAction.Color(`:

El mismo código de color que las acciones de las tablas: descartar es
rojo, reabrir es ámbar y avanzar es verde.

### [`Features/Events/Leads/LeadDetailModal.razor`](../../../src/AuraStay.Web/Features/Events/Leads/LeadDetailModal.razor)

En `@if (_overlay.IsMounted && Row is { } row)`:

Detalle de una solicitud: lo que se mira al contestarle al cliente.

Cambia estado y coordinador en el sitio, sin pasar por el formulario
completo, porque es lo que de verdad se hace a diario con un lead. El
resto de campos se leen aquí y se editan en el otro modal.

En `@if (Clash is { } clash && row.Status != InquiryStatus.Confirmed)`:

Aviso en vivo: se ve antes de intentar confirmar, no
después de que el guardado lo rechace.

En `<div class="col-12">`:

── El evento ──

En `<div class="col-12">`:

── Contacto ──
Era cuatro líneas seguidas sin aire —nombre, correo y
teléfono apilados a `fs-12`— y ninguna se podía usar:
el correo y el teléfono eran texto, así que escribirle
al cliente pasaba por seleccionar y copiar.

Ahora es la misma ficha que el panel de Reservaciones:
avatar, nombre, y cada vía de contacto en su propia
fila con su acción al final. Es lo que se mira
mientras se contesta, así que es lo que menos puede
estar amontonado.

En `@if (row.WhatsAppDigits is { Length: > 0 } digits)`:

Sin los dígitos completos el
enlace de wa.me no lleva a
ningún sitio, así que se
deshabilita en vez de ofrecer
uno roto. Lo decide el mismo
`PhoneForWhatsApp` que usan
Reservaciones y Propiedad.

En `<div class="col-12">`:

── Notas ──

En `@if (row.Status == InquiryStatus.Confirmed)`:

Solo con la fecha ya reservada: antes de confirmar
no hay nada que bloquear, y el botón prometería un
salto que no lleva a ninguna parte útil.

En `private static string MailtoLink(InquiryRow row)`:

El asunto lleva el título de la solicitud porque el cliente que pidió presupuesto para una boda y otro para una cena de empresa reciben el mismo correo si no se dice de qué va.

En `private static string WhatsAppLink(string digits, InquiryRow row)`:

Dice «sobre su solicitud» y no «su evento confirmado» a propósito: el lead puede estar en Nueva, y el resumen que se copia al portapapeles ya tiene cuidado de lo mismo.

### [`Features/Events/Leads/LeadFilterBar.razor`](../../../src/AuraStay.Web/Features/Events/Leads/LeadFilterBar.razor)

En `<div class="card custom-card mb-3">`:

Barra de filtros en una sola línea, como en el resto del panel.

Emite el filtro entero en cada cambio en vez de guardar estado propio: el
dueño del filtro es la página, que es la única que habla con el servicio.

En `private Task Clear() => FilterChanged.InvokeAsync(new LeadFilter());`:

«Limpiar» vuelve al estado de arranque, que es Abiertas y no Todas: es
la bandeja con la que se empieza el día, no la lista completa.

### [`Features/Events/Leads/LeadKpiRow.razor`](../../../src/AuraStay.Web/Features/Events/Leads/LeadKpiRow.razor)

En `<div class="row g-3 mb-3">`:

La tira de cuatro indicadores. Habla de la bandeja entera, no de lo que
el filtro deja ver: es el contexto contra el que se lee la tabla.

En `<span class="avatar avatar-md avatar-rounded @(Kpis.NeedsAttention ? "bg-warning-transparent" : "bg-light")">`:

Ámbar solo cuando hay algo sin atender: un indicador que
avisa siempre deja de avisar.

### [`Features/Events/Leads/LeadTable.razor`](../../../src/AuraStay.Web/Features/Events/Leads/LeadTable.razor)

En `<div class="card custom-card">`:

Modo tabla: la bandeja como lista, para repasar y contestar.

Presentacional: no habla con el servicio, solo avisa hacia arriba.

En `@if (row.BlocksWeddingDate)`:

Solo cuando reserva la fecha en
exclusiva: es lo que explica por qué
otra boda no cabe ese día.

En `<td class="text-end">`:

Cuatro acciones —detalle, avance, invitados y
editar—, así que van al menú de tres puntos
de `RowActions`, cada una con su icono y su
color. Sin avance posible quedan tres y salen
como botones.

En `private const int PageSize = 8;`:

Menos que en otras tablas a propósito: cada fila lleva tres líneas de contacto, así que diez ocupan lo que veinte en una lista normal.

En `private static InquiryStatus? NextStatus(InquiryStatus status) => status switch`:

Confirmada y Descartada son finales: desde ahí se cambia por el detalle, a propósito, para que no se deshaga una confirmación de un clic sin querer.

En `protected override void OnParametersSet()`:

`PageSlice{T}.Of` recorta la página al total, así que filtrar estando en la página 4 deja en la 1 en vez de en una página vacía. El número se guarda recortado para que el paginador y la tabla digan lo mismo.

### [`Features/Events/Leads/Leads.razor`](../../../src/AuraStay.Web/Features/Events/Leads/Leads.razor)

En `<div class="d-flex align-items-center justify-content-between flex-wrap gap-2 mb-3">`:

Bandeja de solicitudes de bodas y eventos privados.

La página es la única que habla con el servicio; los hijos solo pintan y
avisan. Así recalcular indicadores, tabla y tablero tras cualquier cambio
es una sola llamada.

En `[SupplyParameterFromQuery(Name = "newInquiry")]`:

El caso es una reserva de más de `InquiryRow.GroupThreshold` huéspedes, que deja de ser una reserva normal y pasa a tratarse como grupo. Hoy nada manda a nadie aquí todavía: esta pantalla implementa el lado que recibe, para que el modal de reservas solo tenga que enlazar cuando se le añada el aviso.

En `protected override void OnAfterRender(bool firstRender)`:

Después del primer render y no dentro de la inicialización: navegar mientras el componente se está montando descartaba el estado que la precarga acababa de poner, y el modal no llegaba a verse nunca.  Se limpia para que recargar, o volver con el botón de atrás, no reabra el alta con los mismos datos y acabe dando de alta dos veces la misma solicitud.

En `private async Task ReloadAsync()`:

Un solo sitio tras crear, editar, reasignar o cambiar de estado: así los indicadores, la tabla y el tablero no pueden quedar contándose cosas distintas.

En `if (_detail is { } open)`:

El detalle abierto tiene que seguir al dato, no quedarse con la
copia de antes del cambio.

En `private void CloseGuests() => _showGuests = false;`:

Es la misma trampa que el panel de detalle y el modal de bloqueos ya tenían documentada: el modal sigue pintándose durante la animación de salida, y poner `_guestsOf` a null aquí le cambiaría el título a mitad del cierre. El recuento tampoco se vacía por lo mismo.

En `private async Task<string?> ReloadRosterAsync(string? error)`:

Se relee entera en vez de tocar la copia en memoria: el recuento por clase, el porcentaje y el aviso de cuántos faltan se derivan de ella, y mantenerlos a mano sería tener dos versiones de lo mismo. Son unas decenas de filas por solicitud.

**Y se repinta a mano**, igual que `DetailStatusAsync`: `OnAdd` es un `Func` y no un `EventCallback`, así que Blazor repinta el modal —que es quien lanzó el evento— pero no esta página, que es la dueña de `_roster`. Sin esta línea el invitado entraba en la base y la lista seguía enseñando la de antes, que es exactamente lo que pasó la primera vez.

En `StateHasChanged();`:

A mano: OnStatus es un Func, no un EventCallback, así que Blazor
repinta el modal —que es quien lanzó el evento— pero no esta
página. Sin esto la tabla de detrás se queda con el estado viejo.

En `private void GoToManualBlocks(InquiryRow row)`:

Los parámetros viajan en la URL, pero esa pantalla todavía no los lee: sigue montada sobre su servicio mock y no se ha migrado. El salto lleva al sitio correcto; la precarga entrará cuando esa slice pase a SQL, sin tocar nada de aquí.

En `StateHasChanged();`:

A mano, por lo mismo que en DetailStatusAsync: OnSubmit es un Func.

### [`Features/Events/Leads/Models/EventGuest.cs`](../../../src/AuraStay.Web/Features/Events/Leads/Models/EventGuest.cs)

#### `EventGuest.Initials`


Es el respaldo del avatar: si el icono no carga, el hueco sigue diciendo de quién es.

#### `GuestKindText`


**Dos clases: adulto y menor.** Antes había siete, repartidas por sexo y por edad —mujer, hombre, abuela, abuelo, niña, niño y sin especificar—. Se retiraron porque el hotel no tiene por qué clasificar a los invitados de nadie por su sexo: mucha gente es susceptible a cómo se la etiqueta, y una lista de bodas es justo donde más incomoda. Preguntarlo no aportaba nada que la operación necesite.

**Y lo que la operación necesita es el menor.** Los menús infantiles, las tronas y los asientos salen de cuántos menores hay; el resto del desglose no decidía nada. Dos clases es todo lo que hace falta para eso, y la que importa de las dos se cuenta sola.

**Un solo sitio para las tres cosas.** El icono, el color y el texto de una categoría se usan en el resumen, en cada fila de la lista y en el selector del formulario. Repartirlos por los componentes garantizaba que un día el resumen y la lista pintaran distinto al mismo invitado, que es la forma de fallo que esta solución lleva encontrándose una y otra vez.

**Los iconos están comprobados contra el tema.** Un `ti-*` que no existe no da error ni warning: mide 0 px y deja un hueco en blanco. La bitácora lo anotó como regla después de que pasara.

#### `GuestKindText.All`


No por jerarquía, sino porque son la mayoría de cualquier lista y el número grande va primero. El dato que se busca —los menores— se lee igual de bien en el segundo hueco de dos.

#### `GuestKindText.Icon()`


**Dos siluetas distintas, no la misma en dos colores.** Una cara redonda de la familia `mood-*` para el menor y una figura de cuerpo entero para el adulto. Un intento anterior separaba categorías solo por el color y en pantalla se veían círculos iguales: un color no es una categoría para quien no distingue ese par de tonos.

#### `GuestKindText.AvatarClass()`


**`bg-secondary` no aparece aquí.** Suena neutro y en este tema es naranja; la bitácora lo tiene anotado.

#### `GuestRoster`


**Se deriva de la lista, no se guarda.** Un contador guardado aparte es justo el fallo que tuvo `CurrentUses` de los cupones: setenta y cuatro reservas apuntando a un contador en cero porque la semilla lo escribió a mano. Mientras se pueda contar, se cuenta.

#### `GuestRoster.Minors`


Menús infantiles y tronas se cuentan aquí. Es la única de las dos cuentas que cambia una decisión.

#### `GuestRoster.ByKind`


Devuelve las dos siempre, también la que está a cero: el resumen tiene que mantener su forma al añadir el primer invitado de una clase, y un bloque que cambia de tamaño mientras se escribe es más molesto que un cero.

#### `GuestRoster.Missing`


Puede ser negativo —han llegado más nombres de los estimados— y entonces no es un error: la estimación era del primer correo y la lista es la realidad. La ficha lo dice de las dos maneras.

### [`Features/Events/Leads/Models/LeadModels.cs`](../../../src/AuraStay.Web/Features/Events/Leads/Models/LeadModels.cs)

#### `InquiryRow.CoordinatorInitials`


Se llamaba `Initials` a secas, y el nombre era una trampa: en una fila cuyo protagonista es el cliente, «las iniciales» se leen como las suyas. Al montar el avatar del contacto en el modal de detalle se usó esta, y el avatar de «Fernanda Caballero» salió con una «R», la de Recepción. Compilaba, y las pruebas seguían en verde porque probaban justo lo que esta propiedad hace.  El arreglo no fue cambiar la llamada sino el nombre, para que la confusión no se pueda repetir: ahora cada una dice de quién es, y `ClientInitials` existe para el otro caso.

#### `InquiryRow.WhatsAppDigits`


**Un número que ya trae «+» se respeta tal cual, sin pasarlo por el sanitizador.** Aquí no sirve llamar a `InputSanitizer.PhoneForWhatsApp` a secas, como hacen Reservaciones y Propiedad, por una diferencia del modelo: `events.PrivateEventInquiries` guarda el teléfono como texto y **no tiene columna de país**, mientras que una reserva sí la lleva. Sin país, el sanitizador asume el de por defecto —México—, recorta a diez dígitos y pega un «52» delante.

Esto se vio en el navegador y no en una prueba: el «+39 348 221 7745» de una clienta italiana salía como `wa.me/523934822177`, que es un número mexicano verosímil y equivocado. **Es peor que un enlace roto**: uno roto no lleva a nadie, y este puede llevar a otra persona.

La regla no adivina: con «+» delante el número ya es internacional y sus dígitos son los buenos; sin «+», es nacional y ahí sí decide el sanitizador. El tope de 15 es el de E.164 y el mínimo de 8 evita que un número a medio teclear produzca un enlace.

Vive en el modelo y no en el modal **porque el fallo entró por estar escrito en un `.razor`**, donde no lo alcanzaba ninguna prueba.

#### `InquiryRow.WhatsAppDigitsOf()`


Comparte la regla entre la ficha y el envío de invitaciones, respetando los números internacionales que ya incluyen el prefijo.

#### `InquiryRow.CountdownLabel()`


Recibe el día en vez de leer el reloj, para que la tabla, el tablero y la tira de indicadores no puedan caer a distinto lado de la medianoche dentro de un mismo render.

#### `EventTypeText.BadgeClass()`


Las clases salen de la paleta del tema. «Rosa/dorado» para boda no existe como variante de Bootstrap aquí, así que la boda va en el cálido que sí hay (`warning`) en vez de inventar una clase suelta que luego nadie encuentre al cambiar el tema.

#### `StatusFilter`


«Abiertas» no es un estado de la base: es Nuevas más En revisión, que es lo que un coordinador mira al empezar el día. Por eso va aquí y no en `InquiryStatus`.

#### `LeadFilter.Status`


Una bandeja de leads que abre enseñando también las descartadas hace que lo urgente —lo que lleva horas sin respuesta— comparta sitio con lo que ya se cerró hace meses.

#### `LeadFilter.Matches()`


En memoria y no en SQL: una bandeja de leads son decenas de filas, y el tablero necesita de todas formas el conjunto completo para contar cada columna. Traducir esto a SQL obligaría además a escribir dos veces qué es «abiertas».

#### `LeadFilter.InHorizon()`


Los tramos futuros no enseñan lo que ya pasó: «Próximos 30 días» significa de hoy en adelante, no treinta días a cada lado. «Este año» sí es el año natural entero, porque sirve para repasar lo que se hizo.

#### `LeadKpis.From()`

En `var blocked = all`:

Cuenta días, no solicitudes: el índice único de la base reserva la
fecha, y dos bodas el mismo día no pueden existir.

#### `WeddingClash`


Lleva el título para poder decir cuál es: «ya hay una boda» obliga a buscarla a mano; «ya está la Boda Sofía & Marc» se resuelve solo.

### [`Features/Events/Leads/Services/LeadService.cs`](../../../src/AuraStay.Web/Features/Events/Leads/Services/LeadService.cs)

#### `LeadService`


**El aislamiento no está aquí.** `events.PrivateEventInquiries` lleva filtro global por propiedad en `AppDbContext`, así que ninguna lectura nombra `PropertyId`. Al escribir sí hace falta, y sale de `ITenantContext`.

**Una boda confirmada por día la impone la base, no esta clase.** La tabla tiene un índice único filtrado (`UX_PrivateEventInquiries_OneWeddingPerDay`, sobre `PropertyId + DesiredDate` cuando `BlocksWeddingDate = 1` y el estado es `confirmed`). La comprobación previa de este servicio existe para poder dar un mensaje con el nombre de la otra boda; la que de verdad impide el choque es la de SQL, y por eso el guardado también atrapa la violación del índice: entre la comprobación y el `SaveChanges` cabe otro coordinador confirmando la misma fecha.

**Solo leads.** Aquí se recibe, se sigue y se confirma o se descarta una solicitud. Ni banquetes, ni cotizador de platillos, ni facturación.

#### `LeadService.AllAsync()`


Sin paginar: el tablero necesita el conjunto entero para contar cada columna, y la tira de indicadores para contar sobre el total.

#### `LeadService.CoordinatorsAsync()`


Salen de `auth.Users` porque `AssignedToUserId` es una clave foránea contra esa tabla: una lista de nombres escrita aparte no se podría guardar. Solo los activos; las cuentas dadas de baja no reciben trabajo nuevo.

#### `LeadService.WeddingClashAsync()`


`excludeId` deja fuera la solicitud que se está editando: una boda ya confirmada no choca consigo misma al guardar un cambio de teléfono.

#### `LeadService.SaveAsync()`

#### `LeadService.SetStatusAsync()`


Es el camino del tablero y del selector del detalle, no del formulario completo, así que vuelve a comprobar la exclusividad por su cuenta: mover una tarjeta a «Confirmada» puede chocar igual que guardarla.

#### `LeadService.GuestsAsync()`


Devuelve también `EstimatedGuests` porque el recuento no tiene sentido sin él: «12 invitados» no dice nada, «12 de 90» dice todo lo que el coordinador necesita saber al abrir la ficha.

**El aislamiento tampoco está aquí**, aunque la tabla no tenga `PropertyId`: `events.InquiryGuests` lleva filtro global navegando a su solicitud, que es la segunda excepción a la regla de no navegar en un filtro. Está explicada en `AppDbContext`.

#### `LeadService.AddGuestAsync()`


**No se compara con `EstimatedGuests`.** Capturar el invitado 91 de una boda estimada en 90 no es un error: la estimación salió del primer correo y la lista es la realidad. La ficha lo dice —«3 más de lo estimado»— y no lo impide, porque quien lleva el evento sabe mejor que la tabla cuánta gente va.

**Tampoco se comprueba que el nombre sea único.** En una boda hay dos «María García», y rechazar el segundo obligaría a inventarle un apellido falso para poder apuntarlo.

En `var nextOrder = await _db.InquiryGuests`:

El siguiente hueco de orden, para que la lista conserve el orden de
captura aunque se haya borrado alguno por el medio.

#### `LeadService.RemoveGuestAsync()`


Borrado físico y sin confirmación en dos pasos, al revés que un cupón o un extra: una fila aquí no la referencia nada y volver a teclear un nombre cuesta tres segundos. Pedir confirmación para cada uno convertiría en un suplicio corregir una lista de noventa.

#### `LeadService.CommitAsync()`


Sin esto, dos coordinadores confirmando la misma fecha a la vez verían una pantalla de error con la traza de SQL: la comprobación previa pasa en los dos, y es el `SaveChanges` del segundo el que revienta.

En `var winner = await WeddingClashAsync(date, ct: ct);`:

Se relee para nombrar la boda que ganó la carrera.

#### `LeadService.Validate()`

En `var at = draft.ClientEmail.Trim().IndexOf('@');`:

Comprobación a ras de suelo: que tenga arroba y algo a cada lado.
Validar correos a fondo con una expresión regular rechaza
direcciones válidas y deja pasar otras que no lo son; quien dice si
existe es el mensaje que se le mande.

En `if (draft.EstimatedGuests < 1)`:

La base tiene CK_PrivateEventInquiries_Guests con lo mismo; aquí se
comprueba para poder decirlo en español en vez de reventar.

#### `LeadService.Summary()`


Se arma aquí y no en el componente porque es texto de negocio, y sale en el idioma y con el tono con el que esta casa contesta. Sin importes ni promesas: la solicitud todavía no es una cotización.

#### `LeadService.PropertyIdAsync()`


Un SuperAdmin no tiene propiedad activa, así que se toma la primera en vez de inventar una.

## Pruebas

### [`tests/Events/EventGuestTests.cs`](../../../tests/AuraStay.Tests/Events/EventGuestTests.cs)

#### `EventGuestTests`


El alta, la edición y el borrado no se prueban aquí: viven en `LeadService` contra SQL Server y piden una base, no un objeto en memoria. Lo que sí vive en memoria es todo lo que la ficha **enseña**, y eso es lo que está aquí.

Hay un motivo concreto para que estas pruebas existan: el recuento por clase se deriva de la lista en vez de guardarse, y la última vez que este proyecto guardó un contador aparte —`CurrentUses` de los cupones— acabó con setenta y cuatro reservas apuntando a un cero. Estas pruebas son las que dejan derivarlo tranquilo.

Las clases eran siete y ahora son dos, adulto y menor. Las pruebas que vigilaban que las seis con sexo detrás tuvieran icono y color propios se fueron con ellas; lo que queda vigilado es lo mismo de siempre, que ninguna clase se quede sin icono, sin color o sin etiqueta.

#### `EventGuestTests.The_breakdown_always_lists_every_kind_including_the_empty_ones()`

#### `EventGuestTests.The_progress_label_names_both_numbers()`

#### `EventGuestTests.Every_kind_has_an_icon_a_colour_and_both_labels()`

#### `EventGuestTests.The_two_kinds_differ_in_both_icon_and_colour()`


Esto sale de un fallo que solo se vio mirando la pantalla: dos clases compartían `ti-user` y se separaban únicamente por el color, así que el resumen enseñaba dos círculos idénticos. Un color no es una categoría para quien no distingue ese par de tonos, y con solo dos cuentas en pantalla el parecido se nota más, no menos.

### Revisión visual del modal · 17 de diciembre de 2026

Compilación aislada y 47/47 pruebas existentes de `LeadTests`. Chromium
comprueba diez combinaciones de 320/390/768/1024/1440 px y claro/oscuro,
sin desbordamientos ni pie fuera del área visible. Host temporal con el
componente real y callbacks en memoria: alta, precarga al editar,
reinicio, cancelación, envío del borrador, aviso de error, calendario,
coordinador, estados, umbral de grupo 20/21 y aviso de boda al cambiar
tipo y bloqueo. No consulta ni escribe en la base del hotel.

Vista local: `http://localhost:5185`. Evidencia:
`%TEMP%/aurastay-inquiry-modal-qa/results.json` y capturas.

### [`tests/Events/LeadTests.cs`](../../../tests/AuraStay.Tests/Events/LeadTests.cs)

#### `LeadTests`


La regla de una boda confirmada por día no se prueba aquí porque no vive en este código: la impone un índice único filtrado de SQL Server (`UX_PrivateEventInquiries_OneWeddingPerDay`), y probarla de verdad pide una base, no un objeto en memoria.

#### `LeadTests.Open_covers_new_and_in_review_only()`


Es el valor con el que arranca la pantalla, así que si se colara una confirmada o una descartada la bandeja mentiría nada más abrirla.

#### `LeadTests.Horizon_covers_the_days_it_names()`

En `[InlineData(LeadHorizon.Next30Days, -1, false)]`:

lo pasado no es «próximo»

#### `LeadTests.This_year_includes_what_already_happened_this_year()`

En `Assert.True(filter.Matches(Row(-60), Today));`:

28 nov 2026 menos 60 días sigue cayendo en 2026.

En `Assert.False(filter.Matches(Row(400), Today));`:

El año siguiente, no.

#### `LeadTests.Search_looks_at_title_client_email_and_phone()`

En `Assert.True(filter("sofía"));`:

título

En `Assert.True(filter("Rivera"));`:

cliente

En `Assert.True(filter("ejemplo.com"));`:

correo

En `Assert.True(filter("114 2208"));`:

teléfono

#### `LeadTests.Blocked_dates_count_days_and_not_rows()`


El indicador dice «fechas», no «bodas». Como la base no deja dos bodas confirmadas el mismo día, contar filas daría el mismo número casi siempre, y escondería el error el día que no lo diera.

En `Row(10, status: InquiryStatus.InReview, blocks: true),`:

no confirmada

En `Row(30, status: InquiryStatus.Confirmed, blocks: false)`:

no reserva el día

#### `LeadTests.Upcoming_confirmed_ignores_what_already_passed()`

En `Row(-5, status: InquiryStatus.Confirmed, guests: 999),`:

ya pasó

En `Row(0, status: InquiryStatus.Confirmed, guests: 12),`:

hoy sí cuenta

#### `LeadTests.Group_starts_above_the_threshold()`

En `[InlineData(20, false)]`:

justo en el umbral todavía no es grupo

#### `LeadTests.Coordinator_initials_take_the_first_and_last_name()`

En `[InlineData("Ana María Ruiz", "AR")]`:

primera y última, no la de en medio

#### `LeadTests.A_phone_with_a_plus_keeps_its_own_dial_code()`


**Esta es la prueba del fallo que destapó la pasada de navegador.** El teléfono de una solicitud se guarda como texto y sin columna de país, así que pasarlo por el sanitizador a secas le aplicaba México: el «+39 348 221 7745» de una clienta italiana salía como `wa.me/523934822177` —recortado a diez dígitos y con un «52» delante—, un número mexicano verosímil y de otra persona.  Ni el compilador ni las pruebas lo veían porque el cálculo estaba escrito dentro del `.razor`, donde no llegaba ninguna. Por eso vive ahora en el modelo.

En `[InlineData("+39 348 221 7745", "393482217745")]`:

Italia

En `[InlineData("+1 305 555 0123", "13055550123")]`:

Estados Unidos

En `[InlineData("+52 55 2240 7781", "525522407781")]`:

México, ya internacional

#### `LeadTests.An_unusable_phone_produces_no_link()`

En `[InlineData(null)]`:

no dejó teléfono

En `[InlineData("+39 348")]`:

a medio teclear

En `[InlineData("12345")]`:

demasiado corto para nada

#### `LeadTests.Client_and_coordinator_initials_are_not_confused()`


Esta prueba existe por un fallo concreto: el avatar del contacto en el modal de detalle usaba `Initials` —que era la del coordinador— y «Fernanda Caballero» salía con la «R» de Recepción. Compilaba y las pruebas seguían verdes, porque la que había probaba exactamente lo que la propiedad hacía; lo que faltaba era una que las separase.

#### `LeadTests.The_clash_message_names_the_wedding_that_took_the_date()`

#### `LeadTests.The_summary_greets_by_first_name_and_states_the_booking()`
