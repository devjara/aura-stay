# Atención al huésped, pedidos y portal · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/guest-care.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### GuestCare, CareOrderEditor, CareDeliveryConfirmation y CareOrders · presentación · 16 de diciembre de 2026

**Foco homologado (entrega 137):** `GuestCare.razor.css` limita el contorno local de foco visible a botones. Inputs, selects, switches y textarea heredan el foco nativo del panel, como Reservas; se elimina el contorno verde adicional de 3 px que se superponía al borde y la sombra compartidos. Referencia de diseño vigente en `aurastayprogress.md`, entrega 137.

Los cuatro KPI siguen la base pastel compartida de las vistas anteriores: superficie y borde `--tariff-card-*`, iconos contenidos, textos de 14 px y cifras completas. El indicador de mensajes pendientes conserva su señal de advertencia. Rejilla de cuatro/dos/una columna. Las columnas del tablero usan la misma superficie y conservan los estados mediante sus etiquetas.

`GuestCare.razor.css` limita la presentación de `HardwareDialog` a los descendientes del contenedor `care-dialogs`; no modifica el componente compartido ni otros módulos. Abarca registro, PINs, entrega, detalle, anulación, PIN recién emitido y ticket: cabecera pastel, lectura de 14 px, cuerpo desplazable y acciones visibles. La tabla de PINs se apila por estancia en móvil, con etiquetas de vigencia y acciones. El ticket conserva su sección térmica, anchos y tipografía propios.

`CareOrderEditor` organiza estancia/canal, catálogo y detalle/cobro en secciones; catálogo y selección se muestran en paralelo desde 992 px. Las cantidades, búsqueda, pestañas, programación y forma de cobro mantienen sus enlaces originales. `CareDeliveryConfirmation` destaca el importe y el pedido antes de la autorización. Los tres bloques `@code` modificados solo en su presentación son idénticos a HEAD; no se cambian servicios, permisos, cobros, PINs ni transiciones.

La comprobación de entrega, detalle, anulación, PIN emitido, ticket y tablero con pedidos se realiza en un host temporal fuera del repositorio. Usa el renderizado real de `GuestCare` y sus componentes con estados de ejemplo en memoria; omite la inicialización y las consultas. No confirma entregas, cancelaciones ni anulaciones, no emite ni copia PINs y no imprime tickets.

### [`Features/Services/GuestCare/CareChatThread.razor`](../../../src/AuraStay.Web/Features/Services/GuestCare/CareChatThread.razor)

En `<div class="care-messages" id="care-message-list" role="log" aria-label="Mensajes de la estancia" aria-live...`:

En la bandeja solo hay estancias en casa: la salida vencida ya no llega aquí.

### [`Features/Services/GuestCare/CareFinancialStatus.razor`](../../../src/AuraStay.Web/Features/Services/GuestCare/CareFinancialStatus.razor)

En `<span class="badge bg-@Color-transparent" title="@Hint">@Label</span>`:

Lo que diga esta etiqueta tiene que estar escrito en la base, no supuesto.

En `private bool Charged => Order.ChargeReference is not null;`:

`ChargeReference` y `PaymentId` los escribe la entrega, en la misma
transacción que mueve el folio. Son la prueba: sin ellos la etiqueta
habla de lo que va a pasar, nunca de lo que pasó.

En `private bool Reversed => Order.State == CareState.Reversed;`:

Una entrega anulada conserva su `ChargeReference` y su `PaymentId`: el
cargo y el cobro existieron. Por eso va primero, antes de que las ramas
de abajo la lean como cargada o cobrada.

### [`Features/Services/GuestCare/CareOrderEditor.razor`](../../../src/AuraStay.Web/Features/Services/GuestCare/CareOrderEditor.razor)

En `private InHouseStay[] InHouse => [.. Stays.Where(x => x.CheckedIn)];`:

Los pedidos dependen de que la estancia siga en casa, no del PIN: una
salida vencida sin check-out todavía puede pedir por teléfono.

En `private DateOnly? _date;`:

Entrega programada: día con el Flatpickr del tema, como el resto del
panel, y hora con el selector del navegador (ActivityModal hace igual).
El calendario solo deja elegir entre hoy y el día de salida.

En `private void Compose() => Draft.ScheduledAt = _date?.ToDateTime(_time);`:

La regla (después de ahora y antes del check-out) la decide el servicio.

### [`Features/Services/GuestCare/CarePins.razor`](../../../src/AuraStay.Web/Features/Services/GuestCare/CarePins.razor)

En `private RowAction[] Actions(InHouseStay stay, bool hasPin)`:

Revocar solo aparece si hay algo que cerrar, y es la única acción en rojo: deja la unidad sin acceso hasta que alguien genere otro PIN.

### [`Features/Services/GuestCare/Chat/ChatArchiveService.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Chat/ChatArchiveService.cs)

#### `ChatArchiveService`


Cada `Interval` busca conversaciones cuya reserva ya no está en casa y cuya salida, más `ChatStorage:ArchiveGraceHoursAfterCheckout` horas, ya pasó. Cada una se archiva en su propia transacción (`IChatMessageStore.ArchiveAsync`): si una falla, las demás siguen.

Una vuelta fallida solo deja pasar el apagado (`when (!stoppingToken.IsCancellationRequested)`); cualquier otra cancelación se registra y se reintenta. El porqué está en `ical-sync.md`, en `IcalAutoSyncService`.

Un ámbito por pasada y sin sesión, así que las consultas saltan los filtros globales y llevan la propiedad explícita.

#### `ChatArchiveService.RunOnceAsync()`

En `db.ChangeTracker.Clear();`:

Lo que quedó a medias no puede colarse en el guardado de la siguiente.

### [`Features/Services/GuestCare/Chat/ChatBroadcaster.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Chat/ChatBroadcaster.cs)

#### `ChatEventKind`


Sin esto, un pedido que acaba de nacer y un PIN revocado llegaban igual (`ChatAuthor.System`), y quien escucha no podía decidir si suena la campana o no.

#### `IChatBroadcaster`


El panel y el portal son circuitos de Blazor Server, que ya viajan por SignalR. Para avisar entre circuitos del mismo proceso basta este repartidor en memoria, y no hace falta un Hub aparte.

**Con varias instancias** (nube con escalado) un aviso tiene que cruzar procesos. Ahí se sustituye la implementación por una sobre Redis pub/sub o Azure SignalR, sin tocar el panel ni el portal (`guestcarechat.md`, sección 7).

#### `IChatBroadcaster.Subscribe()`


El filtro lo pone el servidor a partir de la sesión: la propiedad del personal, o la reserva y «sin notas internas» del portal.

#### `InMemoryChatBroadcaster.Patience`


Una pestaña recargada deja su circuito anterior desconectado pero vivo unos minutos, y todavía suscrito: su llamada a JavaScript espera hasta el plazo de Blazor, un minuto. Esperarla entera colgaba a la recepción que acababa de crear un pedido. Pasado este plazo, la pantalla lenta sigue en segundo plano y quien publica vuelve.

#### `InMemoryChatBroadcaster.PublishAsync()`

En `var all = Task.WhenAll(targets.Select(async s =>`:

Una pantalla que falla no puede impedir que las demás se enteren.

### [`Features/Services/GuestCare/Chat/ChatContentFilter.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Chat/ChatContentFilter.cs)

#### `ChatVerdict.IsJunk`


Tres de estos seguidos ponen la estancia en pausa (`ChatThrottle`). Un mensaje vacío o repetido no cuenta: puede ser un doble toque.

#### `ChatContentFilter`


**Heurísticas locales, sin servicios externos.** El chat corre en la red del hotel y tiene que funcionar sin internet. Por eso no hay un modelo de lenguaje, sino reglas baratas y explicables:

- Vacío, o solo espacios e invisibles.
- Sin una sola letra, cifra o emoji: «....», «???».
- Más de `MaxLinks` enlace: lo típico del spam.
- Repetitivo: «jajajajajaja», «hola hola hola hola».
- Tecleo al azar: «asdfgh», «sdkjfhskdjf», cinco consonantes seguidas.
- Repetido: el mismo texto que el huésped ya mandó hace poco.

Las tiradas de un mismo carácter se recortan a tres («Holaaaaaa» queda «Holaaa»), salvo las cifras, para que «1000000» no cambie de valor.

**Se equivoca a favor del huésped.** Una frase con una palabra rara pasa: para ser basura, lo raro tiene que ser la mayor parte del texto. Es preferible colar un mensaje tonto que rechazar una petición real.

Al personal solo se le aplican las dos primeras reglas: sus respuestas rápidas se repiten a propósito.

#### `ChatContentFilter.CollapseRuns()`

#### `ChatContentFilter.Fold()`


Minúsculas y sin tildes: «Canción» y «cancion» son la misma palabra.

### [`Features/Services/GuestCare/Chat/ChatRules.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Chat/ChatRules.cs)

#### `ChatRules`


Las decisiones de fondo están en `guestcarechat.md`.

#### `ChatRules.CleanBody()`


Los del huésped pasan además el filtro de basura completo (`ChatContentFilter`).

#### `ChatRules.CheckoutUtc()`


La hora pactada de la reserva o, si no hay, la de la casa. Se lee como hora local del servidor, igual que el resto de pantallas.

#### `ChatRules.StillInHouse()`


**Una sola regla para los dos lados.** Decide a la vez si el portal abre y si la conversación sale en la bandeja del panel. Si fueran dos reglas, recepción podría contestar a las 12:05 un mensaje de las 11:55 que el huésped ya no puede leer, porque su portal cerró a las 12:00.

Para dar más tiempo se amplía la hora de salida en la reserva. Es la misma regla que `InHouseStay.HasAccess`, del lado del servidor.

#### `ChatRules.ResponseMinutes()`


Las notas internas no cuentan como respuesta: el huésped no las ve.

#### `ChatRules.TranscriptLine`

### [`Features/Services/GuestCare/Chat/ChatThrottle.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Chat/ChatThrottle.cs)

#### `ChatThrottle`


Tres frenos, todos en memoria del proceso:

- **Turno por conversación.** Los envíos de una misma estancia pasan de uno en uno, así que «contar los del último minuto y luego guardar» no se puede saltar con una ráfaga en paralelo. Son 64 cerrojos repartidos por hash: la memoria no crece con el número de estancias.
- **Pausa por basura.** Tras `MaxStrikes` mensajes basura en `StrikeWindow`, la estancia queda `Cooldown` sin poder escribir.
- **Intentos de PIN por conexión.** `MaxPinAttemptsPerClient` cada `PinWindow`, sumando todas las unidades. Es lo que frena a quien prueba PINs en varias unidades a la vez, y lo que hace caro bloquear a propósito el portal de otros.

**Límites del diseño.** Con varias instancias, cada una lleva su cuenta: el turno y los contadores pasan a Redis con el backplane. Detrás de un proxy sin `ForwardedHeaders` todos los huéspedes llegan con la misma IP; por eso el límite por conexión es holgado. Los límites que tienen que sobrevivir a un reinicio (mensajes por minuto, bloqueo del PIN) viven en SQL, no aquí.

#### `ChatThrottle.TryPinAttempt()`


**Devuelve:** `false` si esa conexión ya gastó sus intentos.

Sin IP conocida no se limita: un cubo compartido castigaría a todos.

#### `ChatThrottle.Prune()`


Que una avalancha de claves distintas no haga crecer la memoria sin fin.

### [`Features/Services/GuestCare/Chat/GuestCareAlertService.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestCareAlertService.cs)

#### `GuestCareAlertService`


**Se escribe antes de avisar por el repartidor.** Así la campana, que relee de la base cuando recibe el aviso, ya encuentra la fila. Al revés habría carrera y el contador llegaría tarde.

**Un fallo aquí no puede tumbar el mensaje del huésped**, que ya está guardado: se registra en el log y el chat sigue. La campana se pondría al día en su siguiente lectura.

La propiedad la dice quien llama, porque el portal del huésped corre en un circuito anónimo y no tiene sesión de personal con la que filtrar.

#### `GuestCareAlertService.GuestMessageAsync()`


**Un aviso sin leer por conversación.** Diez mensajes seguidos del mismo huésped no llenan la campana de diez filas: mientras el personal no haya leído el primero, los demás no agregan nada que no diga ya. El sonido sí vuelve a sonar, porque eso lo decide la pantalla.

#### `GuestCareAlertService.ServiceRequestedAsync()`


Cada pedido avisa, aunque haya otro sin leer: son cosas distintas que atender, y el folio del pedido va en el aviso.

#### `GuestCareAlertService.PublishAsync()`

En `log.LogError(ex, "No se pudo registrar el aviso {Event} de la reserva {BookingId}.", eventKey, bookingId);`:

El mensaje del huésped ya está guardado. Perder su aviso al
personal es malo, pero perder el mensaje sería peor.

### [`Features/Services/GuestCare/Chat/GuestCareAlerts.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestCareAlerts.cs)

#### `GuestCareAlerts`


Reglas puras, sin base y sin pantalla, para que se puedan probar solas.

**Aquí no entra el texto del huésped.** El aviso dice la unidad y el folio, y el mensaje se lee en Atención al huésped. Copiarlo a `notify.Notifications` sacaría un dato personal de las reglas de retención del chat (`guestcarechat.md`, sección 2).

#### `GuestCareAlerts.Events`


Desde el 23 de diciembre de 2026 la campana se acota con `AlertScope`, por los permisos de cada persona. Estos dos eventos van con `bookings`.

Recepción tiene `bookings` y puede no tener `notifications`. Sin acotar, o no oía lo que el huésped pide —lo que vacía de sentido el aviso— o había que darle la campana entera, con los pagos y los errores de iCal de los demás módulos. Con esto oye lo suyo y solo lo suyo.

#### `GuestCareAlerts.Destination()`


La fila de `notify.Notifications` ya guarda la reserva en `RelatedEntityId` —la escribe `GuestCareAlertService` y la usa para no repetir avisos sin leer—, así que el destino se arma con ella en vez de dejar a recepción buscando a mano en la bandeja cuál de las conversaciones era.

`fallback` es el destino del catálogo, y es lo que sale cuando no hay reserva que abrir. Un aviso de prueba, por ejemplo, no la tiene.

**El aviso de un pedido abre el pedido** con `&orderId=…`, que la pantalla ya sabe leer. Desde que los pedidos viven en `ops.ServiceOrders` su id no cambia al reiniciar; quien llama lo resuelve por el folio. Sin él, el aviso abre solo la pestaña.

#### `GuestCareAlerts.EventKeyFor()`


**Devuelve:** `null` cuando no hay nada que notificar al personal.

Solo lo que nace del huésped. Un mensaje del personal, una nota interna, un pedido que recepción mueve y un PIN revocado no suenan: el personal ya sabe lo que acaba de hacer.

### [`Features/Services/GuestCare/Chat/GuestCareChatService.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestCareChatService.cs)

#### `StaffChatSnapshot`


**Parámetro `Conversations`:** Las que siguen en casa. Son las únicas que se pintan.

**Parámetro `Departed`:** Las que ya salieron: sin conversación y sin PIN, solo para poner nombre a un pedido pendiente y poder cerrarlo. Nunca se pintan en la bandeja.

#### `GuestCareChatService`


**Las estancias son las reservas que siguen en casa** en la propiedad de la sesión: en `checked_in` y con la hora de salida aún por llegar (`ChatRules.StillInHouse`). Quien ya salió no sale en la bandeja ni se le puede escribir. El id de una `InHouseStay` es el de la reserva.

**El PIN se ve una sola vez**, al generarlo: en la base solo queda su hash. `InHouseStay.Pin` llega vacío.

**Escribir y generar PIN piden `bookings:edit`.** La política de la página solo deja entrar a ver.

#### `GuestCareChatService.GetSnapshotAsync()`

En `var rows = await db.Bookings`:

Se traen también las que ya salieron hoy, no para pintarlas, sino
para poder cerrar lo que dejaron pendiente. Acotado al día: una
reserva sin check-out desde la semana pasada no es trabajo abierto.

En `var messages = states.ContainsKey(s.Id)`:

Solo se leen los mensajes de las que tienen conversación.

En `var paths = inHouse.Where(s => s.Slug is not null).ToDictionary(s => s.Id, s => $"/guest/{s.Slug}");`:

El portal de cada estancia es el mismo enlace que llevan las placas
QR/NFC de la unidad. Quien ya salió no tiene enlace que probar.

En `var midnight = today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime();`:

El promedio de respuesta es del día, así que cuenta también lo que se
contestó a quien ya se fue: fue trabajo hecho hoy.

#### `GuestCareChatService.SendAsync()`

En `if (await store.AppendAsync(message, ct))`:

Primero se guarda y después se avisa: si el aviso falla, el mensaje
ya está y la otra pantalla lo verá al releer.

#### `GuestCareChatService.RegeneratePinAsync()`


Invalida el anterior y expulsa del portal a quien hubiera entrado con él, porque cambia `E.GuestPortalAccess.IssuedAtUtc`.

En `await RequireEditAsync();`:

Exige que siga en casa: un PIN para una salida vencida nacería caducado.

En `await broadcaster.PublishAsync(new ChatEvent(PropertyId, bookingId, Guid.Empty, ChatAuthor.System, false, C...`:

El aviso hace que el portal abierto relea, descubra que su token
ya no vale y vuelva a pedir el PIN al momento.

#### `GuestCareChatService.RevokePinAsync()`


**Para cuando un PIN se perdió o se compartió** y no se quiere dar otro. Regenerar entrega uno nuevo que funciona; esto no deja ninguno, y hasta que recepción genere otro el portal de esa unidad no abre.

**No exige que la estancia siga en casa**, al contrario del resto: revocar el acceso de quien ya salió es justo lo que hay que poder hacer.

Se borra la fila entera y no solo el hash: `ResumeAsync` cruza la reserva con `E.GuestPortalAccess`, así que sin fila no hay sesión que resumir y el portal abierto vuelve a pedir PIN al momento.

**Devuelve:** `true` si había un acceso que cerrar.

En `var removed = await db.GuestPortalAccess.Where(a => a.BookingId == bookingId).ExecuteDeleteAsync(ct);`:

El filtro global ya limita a la propiedad de la sesión.

#### `GuestCareChatService.RequireEditAsync()`

#### `GuestCareChatService.RequireInHouseAsync()`


La misma regla que esconde la conversación de la bandeja, para que no se pueda escribir por otra vía a quien ya no puede leerlo.

En `var stay = await db.Bookings`:

El filtro global ya limita a la propiedad de la sesión.

#### `GuestCareChatService.MarkUnread()`


Los últimos `unread` mensajes del huésped salen como no leídos.

### [`Features/Services/GuestCare/Chat/GuestErrorBoundary.razor`](../../../src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestErrorBoundary.razor) · 16 de diciembre de 2026

El límite de errores del portal, el equivalente de `SectionErrorBoundary` del panel. `GuestLayout` lo pone alrededor de `@Body`, así que cubre el portal del huésped y la carta pública. Si una página falla, el huésped ve «Algo no cargó bien» y un botón «Reintentar» en lugar del error genérico de la aplicación.

- **El texto habla al huésped:** no menciona secciones ni administradores, le dice que su estancia y sus pedidos no se ven afectados, y que si sigue igual llame a recepción.
- **Usa `LoadError`** desde el 26 de diciembre de 2026, sobre el fondo `#f1f5f4` y la tarjeta `#fffefa` del portal. No lleva código. No hay botón «Llamar a recepción» porque AuraStay no guarda un teléfono de la propiedad: la extensión 0 solo sirve desde la unidad.
- **En la carta pública reintenta con un enlace:** es una página sin interactividad y un botón no haría nada.
- **«Volver a conectar»** (`GuestLayout`) apunta a la dirección actual. Con `href=""` y `<base href="/">` llevaba al inicio del panel. El detalle de la excepción solo se enseña en `Development`.
- **`GuestLayout.OnParametersSet` llama a `Recover()`:** al cambiar de página, el aviso de la anterior se retira.
- **El error queda en el log** con `LogError`.

### [`Features/Services/GuestCare/Chat/GuestPortal.razor.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestPortal.razor.cs)

**Diseño del 30 de diciembre de 2026** (`docs/design/guest-portal/`). Tres vistas, `PortalTab`: Inicio, Pedir y Recepción. Se entra por Inicio, y ahí se vuelve al enviar un pedido, para ver su estado.

- **Entrada:** la cabaña ilustrada de la unidad. Si el negocio subió su propia foto (`LoginCover = custom`), va la foto. Las tres portadas de AuraStay ya no salen aquí.
- **Color:** `--guest-accent` es el del negocio, oscurecido con `ReadableShade` para que el blanco se lea. Los tonos claros salen de él con `color-mix`.
- **Tonos de categoría:** el portal los fija en claro. Los globales cambian con el tema oscuro del panel, y el portal no tiene tema oscuro.
- **Fondo del chat:** el mismo dibujo que la conversación de recepción (`hospitality-chat-pattern.svg`).
- **`has-keyboard`** (`guest-portal.js`): con el teclado abierto se esconden la barra de abajo y los mensajes rápidos para dejar sitio.
- **El teclado del teléfono:** iOS y Android no achican la página, solo la parte visible, y la desplazan para enseñar el campo. El portal va fijo y sigue esa parte visible con `--guest-height`, `--guest-top` y `--guest-bottom`, que escribe `guest-portal.js`. Antes solo se achicaba y quedaba fuera de la vista. Van en `<html>` porque Blazor reescribe el `style` del portal. Con la página ampliada con los dedos no se toca nada.
- **Copiar la clave del Wi-Fi:** sin HTTPS el navegador no da portapapeles; se usa la copia clásica. La clave también se puede seleccionar.

#### `GuestPortal._unread`

Al entrar por Inicio, la conversación ya no está a la vista. `GetThreadAsync` solo la marca leída con Recepción abierta; en las otras vistas compara con `GuestReadAtUtc` y enciende el punto. Así el aviso sobrevive a recargar la página.

#### `GuestPortal._dbGate` · 15 de diciembre de 2026

**El bug.** El portal tiene tres fuentes que tocan la base en el mismo circuito:

- el temporizador de 15 s;
- los avisos del chat que manda recepción;
- lo que hace el huésped: entrar, enviar, pedir o salir.

Todas usan el mismo `AppDbContext` con ámbito del circuito. Si una recarga seguía en curso cuando el huésped pulsaba «Enviar», EF lanzaba `InvalidOperationException` («A second operation was started on this context»). El portal atrapa `InvalidOperationException` como sesión caducada, así que **sacaba al huésped** con «Tu sesión expiró», o le enseñaba el mensaje técnico de EF.

**El arreglo.** Un `SemaphoreSlim(1, 1)` da un solo turno a la vez para todo trabajo con la base:

- Las acciones del huésped esperan su turno y lo sueltan en el `finally`.
- La recarga tiene dos formas:
  - `ReloadAsync` pide el turno;
  - `ReloadCoreAsync` no lo pide y es para quien ya lo tiene (enviar, pedir, `OpenAsync`).

  Un semáforo no es reentrante: llamar a `ReloadAsync` desde dentro de una acción la dejaría esperándose a sí misma.
- El temporizador **no espera**: si el turno está ocupado (`WaitAsync(0)`), se salta esa vuelta. La siguiente llega en 15 s y la acción en curso ya recarga al terminar.
- Los avisos de recepción sí esperan, para no perder un mensaje.

#### `GuestPortal._pendingId, _orderCommand`


Se conserva tras un fallo: el backend reconoce el mismo mensaje en el reintento.

#### `GuestPortal.Phones`


Los teléfonos útiles y los mensajes rápidos los pone cada negocio en Apariencia. Sin teléfonos no hay botón ni directorio. El Wi-Fi se pinta solo dentro de la vista con sesión, después del PIN.

### [`Features/Services/GuestCare/Chat/PortalHome.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Chat/PortalHome.cs)

Lo que dice Inicio, sin base ni pantalla, para poder probarlo.

- **`PortalStay`:** el día de salida dice «Sales hoy» y las noches que fueron. Con más de 10 noches la barra es continua. Una estancia de día no enseña noches.
- **`PortalOrders.ForHome`:** los pedidos en curso y el último terminado hoy. Solo los del portal, como la conversación. Un pedido anulado después de entregarse no sale: es un ajuste de cobro.
- **`PortalCategoryIcon`:** las categorías no guardan icono, así que se deduce del principio de las palabras del nombre. Si no reconoce ninguna, una mano con un corazón.
- **Tarjetas:** Wi-Fi, categorías, restaurantes y teléfonos salen solo si el negocio los tiene.

### `PortalInvoiceService.cs` y `GuestPortal.Invoice.cs` · 31 de diciembre de 2026

«Necesito factura». La tarjeta solo sale si el negocio ya puede facturar. Se lee al entrar y al enviar, no en la recarga de cada 15 segundos: nadie más cambia esos datos durante la estancia. Si la lectura falla, el portal sigue sin la tarjeta. Las reglas están en [Facturación](invoicing.md), «Enlace de datos del cliente».

### `PortalTableService.cs`, `PortalTables.cs` y `GuestTableForm.razor` · 30 de diciembre de 2026

El huésped reserva, cambia o cancela su mesa desde Inicio. La mesa queda **confirmada al momento**, ligada a su estancia. Decisiones del usuario: 8 personas como máximo, solo días de la estancia y solo horas con lugar.

- **Mismo cupo que el restaurante.** Las horas salen de `TableBookingRules.Slots` y `SlotPlan`. Se ofrecen cada media hora; la media hora comparte los lugares de su horario. «Quedan N» sale con 5 lugares o menos.
- **Días:** de hoy al día de salida, incluido. El portal se cierra a la hora de salida, así que una mesa posterior ya no se puede cambiar desde ahí.
- **Todo se vuelve a comprobar al guardar**, con el turno de `DbLocks.Seats`, el mismo que toma el restaurante. Antes se toma `DbLocks.StayTables`: dos teléfonos de la misma cabaña no reservan dos veces.
- **Dos mesas de la misma estancia** necesitan 2 horas de diferencia, en cualquier restaurante. Permite comida y cena, y evita apartar varios sitios para la misma cena.
- **El id lo pone el portal.** Repetir el envío tras un corte no reserva otra vez ni avisa otra vez.
- **Cambiar o cancelar** solo mientras esté pendiente o confirmada y no haya llegado su hora. Se hace con `ExecuteUpdate` y el estado en el `Where`: si el equipo la sienta en ese instante, gana el equipo.
- **Las mesas que anotó el equipo** para esa estancia también salen. Si son más de 8 personas se pueden cancelar, pero no cambiar.
- **Avisos:** la nueva usa `restaurant.reservation_created`; cambiar o cancelar, `restaurant.reservation_changed`. La pantalla de Servicio se refresca con `LiveFeed.Tables`. Queda en la auditoría con el rol «Huésped».
- **Sin horarios** (`PortalTableRules.TakesTables`), el restaurante enseña solo la carta.

### [`Features/Services/GuestCare/Chat/GuestPortalService.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Chat/GuestPortalService.cs)

**`ResolveAsync` ordena antes de `Take(2)`** (16 de diciembre de 2026). El `Take(2)` sirve para detectar un enlace ambiguo, dos unidades con la misma dirección, y el orden no cambia el resultado. Solo quita el aviso `10102` de EF.

**`PortalUnit.CabinImage`** sale de `CabinArt` con las unidades activas de la propiedad, las mismas que usa el panel: huésped y recepción ven la misma cabaña.

#### `PortalSession`


`Token` es lo único que guarda el navegador. Las ids salen del token descifrado en el servidor, nunca de lo que mande el cliente.

#### `GuestPortalService`


**Sin sesión de personal.** Todas las consultas usan `IgnoreQueryFilters` y se acotan por la unidad del enlace y la reserva que resolvió el PIN.

**El PIN.** Cuatro dígitos con hash. Tras `ChatRules.MaxPinAttempts` fallos seguidos, esa estancia queda bloqueada `ChatRules.PinLockout`. Los mensajes de error no dicen si falló el PIN o la estancia: no se le regala información a quien prueba.

**El token** lleva la reserva y la marca de emisión del PIN, cifrados con Data Protection. Cada uso se vuelve a comprobar contra la base: si la reserva salió de casa o el PIN se regeneró, deja de servir.

#### `GuestPortalService.ResolveAsync()`


El slug de una unidad es único dentro de su propiedad. Con más de una propiedad hace falta el slug de la propiedad delante.

#### `GuestPortalService.SignInAsync()`

Si en la unidad quedó una estancia vencida sin salida registrada, se ignora: se toma la más reciente que tenga el portal abierto.

En `if (!throttle.TryPinAttempt(client))`:

Primero el freno por conexión: cuenta también los PIN mal formados.

En `var now = Now;`:

Cada intento se reserva en SQL, de forma atómica, ANTES de verificar.
Leer, sumar y guardar dejaba que muchas pestañas en paralelo leyeran
todas «0 fallos» y el bloqueo no llegara nunca: fuerza bruta abierta
sobre 10 000 PINs.

En `await row.Where(a => a.LockedUntilUtc != null && a.LockedUntilUtc <= now)`:

Bloqueo vencido: se limpia y se empieza de cero.

En `await LockAsync(row, now, stay.Id, ct);`:

El intento ya quedó contado; si era el último, se bloquea ya.

En `await row.ExecuteUpdateAsync(s => s.SetProperty(a => a.FailedAttempts, 0), ct);`:

Acertó: el intento reservado no cuenta como fallo.

#### `GuestPortalService.ResumeAsync()`


No vale si la reserva salió de casa, si el PIN se regeneró o si el token no es nuestro.

#### `GuestPortalService.SendAsync()`


Orden de los frenos, del más barato al más caro:

1. la sesión sigue valiendo;
2. la estancia no está en pausa por basura;
3. turno de la conversación: un envío a la vez, así contar y guardar no se puede saltar en paralelo;
4. un reintento del mismo id ya guardado es un éxito, no un duplicado;
5. límite por minuto y por hora, contado en SQL;
6. filtro de contenido, comparando con lo último que mandó.

En `await alerts.GuestMessageAsync(current.PropertyId, current.BookingId, ct);`:

El aviso al personal se escribe antes de repartir, para que
la campana encuentre la fila cuando relea.

#### `GuestPortalService.Subscribe()`


El filtro sale de la sesión validada en el servidor.

#### `GuestPortalService.LockAsync()`


Pone el bloqueo si ya se gastaron los intentos y aún no estaba puesto.

### [`Features/Services/GuestCare/Chat/IChatMessageStore.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Chat/IChatMessageStore.cs)

#### `IChatMessageStore`


Hoy hay una sola implementación, `SqlChatMessageStore`. La interfaz deja la puerta abierta a otro motor sin tocar el panel ni el portal: MongoDB entra solo si la prueba de carga lo justifica (`guestcarechat.md`, sección 4).

**Todo método recibe la propiedad** y la aplica él mismo. El portal del huésped no tiene sesión de personal, así que no puede apoyarse en los filtros globales. La propiedad la decide siempre el servidor: la sesión del personal o la reserva que resolvió el PIN.

#### `IChatMessageStore.AppendAsync()`


**Devuelve:** `false` si ya había un mensaje con ese id: un reintento no duplica.

#### `IChatMessageStore.ArchiveAsync()`


**Devuelve:** `false` si no había conversación o ya estaba archivada.

### [`Features/Services/GuestCare/Chat/SqlChatMessageStore.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Chat/SqlChatMessageStore.cs)

#### `SqlChatMessageStore`


Todas las consultas usan `IgnoreQueryFilters` y filtran por la propiedad que reciben: ver `IChatMessageStore`.

**Un contexto por operación** (15 de diciembre de 2026): recibe `IDbContextFactory<AppDbContext>` y cada método público abre el suyo. `AppendAsync` pasa el contexto a su ayudante, que lo reutiliza en el reintento por choque de concurrencia. Ver «Una operación, un contexto» en [`common/persistence.md`](../common/persistence.md). Lo mismo vale para `GuestCareChatService`, `GuestPortalService` y `GuestCareAlertService`.

#### `SqlChatMessageStore.AppendAsync()`

En `if (message.Author == ChatAuthor.Staff) conversation.StaffReadAtUtc = message.SentAtUtc;`:

Quien escribe ya leyó todo lo anterior.

En `if (await db.GuestMessages.IgnoreQueryFilters().AnyAsync(m => m.Id == message.Id, ct))`:

Dos reintentos del mismo mensaje que llegan a la vez: el segundo
choca con la PK. Ya está guardado, que es lo que importa.

En `if (await db.GuestConversations.IgnoreQueryFilters().AnyAsync(c => c.BookingId == message.BookingId, ct))`:

Dos mensajes que abren la misma conversación a la vez: el índice
único deja pasar uno; el otro se reintenta ya con ella creada.

#### `SqlChatMessageStore.ArchiveAsync()`

En `db.GuestConversations.Remove(conversation);`:

La conversación se lleva sus mensajes por cascada. Histórico y
borrado van en el mismo SaveChanges: o pasan los dos o ninguno.

### [`Features/Services/GuestCare/GuestCare.razor`](../../../src/AuraStay.Web/Features/Services/GuestCare/GuestCare.razor)

#### `GuestCare._dbGate` · 15 de diciembre de 2026

Es el mismo bug que en el portal, del lado de recepción. El temporizador de 30 s y los avisos del chat recargaban sin respetar una acción en curso: miraban `_busy` solo al empezar. Si una recarga ya estaba corriendo cuando alguien enviaba un mensaje o avanzaba un pedido, las dos operaciones chocaban en el mismo contexto de EF.

Ahora va igual que en el portal:

- `RunAsync` tiene el turno durante la acción y la recarga final.
- `SelectAsync` pide el turno; `SelectCoreAsync` es para quien ya lo tiene, como `CreateOrderAsync`, que corre dentro de `RunAsync`.
- El temporizador se salta la vuelta si el turno está ocupado.
- Los avisos del chat esperan su turno.

En `private IReadOnlyList<InHouseStay> Stays => _snapshot.Conversations.Select(x => x.Stay).ToArray();`:

`Stays` son las que se pueden atender: las que siguen en casa. Las que ya
salieron solo entran en `StayFor`, para ponerle nombre a un pedido que
quedó pendiente, y en lo que el almacén necesita para cerrarlo.

En `private IReadOnlyList<InHouseStay> ServableStays => [.. _chat.Conversations.Select(x => x.Stay), .. _chat.D...`:

Sale de `_chat`, no de `_snapshot`: se usa para rearmar `_snapshot` y
leerlo aquí daría el del refresco anterior.

En `var grants = Principal.Current is { } user ? await Grants.ForAsync(user) : UserGrants.None;`:

Chat, PINs y pedidos salen de SQL. El catálogo de servicios es lo
único que todavía viene de la carta y del mock de extras.

En `_subscription = Chat.Subscribe(OnChatEventAsync);`:

Un mensaje del portal llega por aquí al instante. El refresco de 30 s
queda de respaldo, por si se pierde un aviso.

En `_orders = await PortalOrders.GetStaffAsync(ServableStays);`:

Se piden los de quien ya salió también: un servicio pedido antes de
la hora se entrega o se cancela, no desaparece con la conversación.

En `if (_selectedId is { } open && _snapshot.Conversations.All(c => c.Stay.Id != open)) _selectedId = null;`:

La estancia abierta pudo salir mientras la pantalla seguía puesta.
Se suelta la selección en vez de dejar un hilo que ya no está.

En `private CareSnapshot Build(StaffChatSnapshot chat, IReadOnlyList<CareOrderRow> orders)`:

Mensajes y pedidos salen los dos de SQL, y se intercalan por hora: un
pedido en el hilo se lee como lo que es, algo que el huésped pidió a esa
hora. Antes la mitad venía de un mock, y había dos listas de pedidos que
no sabían la una de la otra.

En `var today = DateTimeOffset.Now.Date;`:

Los cargos del día son los pedidos entregados que de verdad
escribieron en el folio: los que tienen referencia de cargo.

En `private Task SendAsync(CareSendRequest request) => RunAsync(async () => { if (_selectedId is not { } id) re...`:

El id del mensaje se genera aquí, antes de enviar: si el envío se
reintenta, el servidor reconoce el mismo id y no lo duplica.

En `private Task CreateOrderAsync(CareOrderDraft draft) => RunAsync(async () => { var order = await PortalOrder...`:

El id del envío se genera aquí, igual que en los mensajes: si el guardado
se reintenta, el servidor reconoce el mismo id y no registra dos pedidos.

En `private Task ConfirmDeliveryAsync(CareCollection? collection) => RunAsync(async () =>`:

El texto sale de lo que devolvió la operación, no de lo que la pantalla
supone: si el cargo se escribió, viene su folio.

En `private Task RegeneratePinAsync(InHouseStay stay) => RunAsync(async () =>`:

El PIN solo se conoce al generarlo. Se guarda en memoria de esta
pantalla para poder copiarlo; al recargar ya no está, a propósito.

En `private Task RevokePinAsync(InHouseStay stay) => RunAsync(async () =>`:

Revocar cierra el portal sin dar otro PIN. También se olvida el que
quedaba en memoria para copiar: ya no abre nada y copiarlo engañaría.

En `private Task ShowPortal(InHouseStay stay) => RunAsync(async () =>`:

«Probar portal» abre el portal de verdad, el mismo que la placa de la
unidad, en otra pestaña.

### [`Features/Services/GuestCare/Models/GuestCareViews.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Models/GuestCareViews.cs)

#### `CareState`


`Reversed`: se entregó, se cargó y después se anuló con reembolso. No es una cancelación —el servicio sí se dio— y no debe pintarse como tal.

#### `InHouseStay.HasAccess()`


Caduca con el check-out o al llegar la hora de salida, lo que ocurra antes: quien se fue sin pasar por recepción no conserva el acceso. Para dar más tiempo se amplía la hora de salida de la reserva.

#### `InHouseStay.IsOverdue()`


**Sale de la bandeja del panel igual que si hubiera hecho el check-out**, porque su portal ya cerró: dejarla visible permitiría contestar a un huésped que ya no puede leer la respuesta. Lo que quede pendiente —un pedido sin entregar— sí se puede cerrar. Para seguir atendiéndola se amplía la hora de salida en la reserva.

#### `CareCollection`


Solo las tres formas que se cobran en recepción. Stripe y Mercado Pago no entran: esos llegan por webhook y no los teclea nadie.

Entregar **sin** esto es válido y es lo que hace la pantalla hoy: el importe queda cargado al folio y se liquida con el resto de la estancia. Lo que no se hace nunca es dar un cobro por hecho sin que alguien diga cómo entró el dinero.

#### `CareDelivery`


**Parámetro `Charged`:** Lo que se sumó al folio. Cero en las cortesías.

**Parámetro `ChargeReference`:** El folio del cargo, o `null` si no hubo.

**Parámetro `PaymentId`:** El cobro de `core.Payments`, si se pagó al entregar.

La pantalla puede decir «cargado al folio» o «cobrado al entregar» porque esto lo devuelve la misma operación que lo escribió, no porque lo suponga.

#### `CareLabels.State()`


«Anulada» y no «Cancelada»: el servicio se dio y el dinero se devolvió.

### [`Features/Services/GuestCare/Services/GuestCareCatalog.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Services/GuestCareCatalog.cs)

#### `GuestCareCatalog`


Dos fuentes, cada una con su dueño. Los alimentos son los platillos disponibles de los restaurantes activos (`dish:{id}`). El resto es el catálogo propio de servicios (`service:{id}`, desde el 4 de diciembre de 2026): spa, asistencia y mantenimiento, que gerencia administra en su pantalla.

Antes los servicios se proyectaban de los extras de reserva y de cinco asistencias escritas en el código. Esas claves viejas (`addon:…` y `assist:…`) siguen en las líneas de los pedidos ya guardados, que guardan copia de clave, nombre y precio. Nadie las vuelve a leer del catálogo.

#### `PropertyMenuCatalog`


La lee el portal del huésped, donde no hay usuario del personal y el filtro global por propiedad no tiene sesión de la que sacarla. Por eso la propiedad es explícita y las consultas ignoran el filtro: **solo lectura**, y solo lo que el huésped puede pedir.

### [`Features/Services/GuestCare/Services/GuestOrderService.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Services/GuestOrderService.cs)

#### `GuestOrderService`


Resuelve **quién** pide y **qué propiedad** es —de la sesión del personal o del token del portal— y deja el resto a `GuestOrderStore`. Ni el panel ni el portal mandan la propiedad: se lee aquí.

**El catálogo es la carta del restaurante más el catálogo propio de servicios** (`GuestCareCatalog`), los dos de la base desde el 4 de diciembre de 2026. Cambiarlo no toca los pedidos ya guardados: sus líneas guardan copia del nombre y del precio.

#### `GuestOrderService.GetCatalogAsync()`


**Parámetro `propertyId`:** La del portal, que no tiene sesión del personal. Sin ella, la de la sesión.

#### `GuestOrderService.GetPortalAsync()`

#### `GuestOrderService.GetStaffAsync()`

#### `GuestOrderService.CreateStaffAsync()`


Va al mismo sitio que el del portal. Antes el panel guardaba los suyos en un mock aparte, así que la pantalla tenía dos listas que no sabían la una de la otra y cada botón preguntaba primero de dónde venía el pedido.

#### `GuestOrderService.AdvanceAsync()`


**Parámetro `collection`:** Cómo se recibió el dinero, si se cobró al entregar. Sin esto el importe queda cargado al folio y se liquida en recepción.

#### `GuestOrderService.ReverseAsync()`


Pide `Pagos y cortes · crítico`, no el permiso de atender pedidos: es devolver dinero. No exige que la estancia siga en casa —una queja puede llegar después del check-out—.

#### `GuestOrderService.PropertyId`

#### `GuestOrderService.RequireStaffAsync()`


Acepta también las que ya salieron: un desayuno pedido a las 11:50 con salida a las 12:00 hay que poder entregarlo o cancelarlo, aunque su conversación ya no esté en la bandeja.

### [`Features/Services/GuestCare/Services/GuestOrderStore.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Services/GuestOrderStore.cs)

#### `GuestOrderStore`

**Un contexto por operación** (15 de diciembre de 2026): `CreateAsync`, `AdvanceAsync`, `CancelAsync`, `ReverseAsync`, `GetAsync` y `FindAsync` abren su contexto y se lo pasan a `Query`, `ByCommandAsync`, `NextCodeAsync` y `SaveAsync`. El cargo al folio y la transacción del cobro van sobre ese mismo contexto, así que siguen siendo una sola unidad.


**Sustituye a `GuestOrderMemoryStore`.** Mientras los pedidos vivieron en memoria no podían cargarse a la estancia: un cargo que desaparece al reiniciar el proceso no es un cargo, y el panel tenía que decir «folio de prueba» en cada pantalla. Ahora la entrega escribe el importe en la reserva.

**Una transacción por entrega.** El estado del pedido, el cargo en `core.Bookings` y el cobro en `core.Payments` se guardan juntos o no se guardan: un `SaveChanges` y no tres llamadas en fila. Si se partiera, el primer fallo intermedio dejaría un pedido entregado sin cargo —o un cargo sin pedido—, y eso no se arregla leyendo: hay que ir a la base a mano.

**Lo que no se decide aquí.** Las reglas están en `ServiceOrderRules`, que no toca la base y por eso se puede probar. Aquí queda lo que solo sabe la base: la propiedad, el folio siguiente, los índices que hacen la idempotencia y el `RowVersion` que impide cobrar dos veces el mismo pedido.

**El portal no tiene sesión de personal**, así que todas las consultas van con `EntityFrameworkQueryableExtensions.IgnoreQueryFilters{T}` y la propiedad explícita, igual que el chat. La propiedad la resuelve quien llama: del `ITenantContext` si es el panel, del token del portal si es el huésped. Nunca de un id que mande el navegador.

#### `GuestOrderStore.CreateAsync()`


**Parámetro `channel`:** De dónde viene. Del portal el huésped no elige forma de pago; por teléfono recepción sí.

**Parámetro `command`:** El identificador del envío, generado por quien pide antes de mandar. Un reintento con el mismo valor devuelve el pedido que ya existe, sin avisar ni repartir otra vez.

**Parámetro `onPlaced`:** Lo que hay que dejar escrito antes de que las pantallas se enteren: hoy, el aviso al centro de notificaciones.

En `if (await ByCommandAsync(propertyId, stay.Id, command, ct) is { } repeated) return repeated;`:

Se mira antes por cortesía con el caso normal -el reintento del
huésped que vuelve a pulsar-, pero lo que de verdad sostiene la
idempotencia es el índice único: dos envíos a la vez llegan los dos
aquí con la tabla vacía.

En `if (onPlaced is not null) await onPlaced(placed);`:

El aviso al personal se escribe antes de repartir el del
chat, para que la campana ya encuentre la fila cuando relea.

En `if (await ByCommandAsync(propertyId, stay.Id, command, ct) is { } winner) return winner;`:

Si lo que choca es el comando, el pedido ya existe: ganó el
otro envío y es el bueno. Si lo que choca es el folio, dos
recepciones lo tomaron a la vez y se reintenta con el
siguiente.

#### `GuestOrderStore.AdvanceAsync()`


**Parámetro `collection`:** Cómo se recibió el dinero, si se cobró al entregar. `null` deja el importe cargado al folio, que es lo que se liquida en recepción con el resto de la estancia.

Todo en un `SaveChanges`: estado, cargo y cobro. El `RowVersion` del pedido y el de la reserva son los testigos; si otro se adelantó, esto falla y no cobra dos veces.

En `if (booking.Status == BookingStatus.Cancelled)`:

Una reserva cancelada no tiene folio al que cargar. El pedido se
cancela, no se entrega.

En `ProviderEventId = null,`:

Sin webhook no hay evento del proveedor, y el índice
único está filtrado por `IS NOT NULL` para que estas
filas no compitan entre sí.

En `PaymentType = PaymentType.Balance,`:

El consumo de un servicio se cobra contra el saldo, no es
un anticipo ni la liquidación de la estancia.

En `CashShiftId = await Hospitality.Payments.Services.CashShiftStamp.ForAsync(`:

Lo cobrado al entregar entra en la caja abierta.

En `booking.PaidAmount = Math.Round(booking.PaidAmount + charge, 2);`:

Se suma en vez de recalcular desde las filas: el cobro que
acaba de nacer todavía no está en la base, y recalcular aquí
daría el saldo de antes. `PaymentService` recalcula al
siguiente movimiento y coincide, porque la fila ya existe.

#### `GuestOrderStore.CancelAsync()`


No pide que la estancia siga en casa: lo que quedó a medias de quien ya salió hay que poder cerrarlo. Lo entregado no se cancela desde aquí, porque deshacer una entrega es devolver dinero.

#### `GuestOrderStore.ReverseAsync()`


**Todo en un `SaveChanges`**, igual que la entrega: el estado del pedido, la resta en `Bookings.ServicesAmount` y `TotalAmount`, y el reembolso en `core.Payments` con la resta en `PaidAmount`. Partirlo dejaría un folio que dice que se devolvió algo que sigue cargado, o al revés.

**El reembolso sale por donde entró el dinero**, como en Pagos, y se sella con la caja abierta: es efectivo que sale hoy.

Si el cobro ya tiene reembolsos hechos desde Pagos, no se toca: el importe a devolver ya no es el del pedido y decidirlo es de quien hizo aquellos reembolsos. La autorización crítica la pone quien llama.

#### `GuestOrderStore.Query()`

### [`Features/Services/GuestCare/Services/ServiceOrderMapping.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Services/ServiceOrderMapping.cs)

#### `ServiceOrderMapping`


Son dos juegos de enums con los mismos miembros, y es a propósito. Los `Care*` son el contrato con el frontend —los lee el panel y el portal— y los `ServiceOrder*` son lo que se escribe en la base, con su mapa canónico de cadenas. Si fueran los mismos, renombrar un miembro de la pantalla sería una migración de datos.

Las horas salen de la base en UTC sin `Kind`: EF devuelve `Unspecified` y un `DateTimeOffset` construido con eso aplicaría la zona del servidor. Se marcan a mano, como en el chat.

### [`Features/Services/GuestCare/Services/ServiceOrderRules.cs`](../../../src/AuraStay.Web/Features/Services/GuestCare/Services/ServiceOrderRules.cs)

#### `ServiceOrderRules`


**Reglas puras, sin base y sin pantalla.** El almacén (`GuestOrderStore`) lee, aplica esto y escribe; aquí no hay consultas. Es lo que permite probar las decisiones del dinero sin un SQL Server levantado, que es exactamente lo que el proyecto de pruebas no tiene.

Lo que **no** está aquí, porque no se puede: que un reintento no cree dos pedidos y que dos recepciones no cobren el mismo dos veces. Eso lo sostienen el índice único de `CommandId` y el `RowVersion` de la fila, no una comprobación en C# —que pierde la carrera justo cuando importa—.

#### `ServiceOrderRules.Lines()`


El precio sale del catálogo del servidor y no del formulario: si viniera del navegador, cualquiera podría pedirse un desayuno a cero.

#### `ServiceOrderRules.Scheduled()`


Tiene que caer después de ahora y antes de la salida: programar algo para cuando el huésped ya no esté es prometer lo que no se puede cumplir.

#### `ServiceOrderRules.RequirePlaceable()`


Pasada la hora de salida ya no se piden servicios: el portal está cerrado y la conversación salió de la bandeja. Lo que ya estaba pedido sí se cierra; eso lo decide `Advance`.

#### `ServiceOrderRules.Billing()`


Sin importe no hay forma de pago: una petición de toallas no se «cobra al entregar». Y desde el portal el huésped no elige pagar en efectivo: lo que pide con precio va al folio, y en recepción se liquida con el resto de la estancia.

#### `ServiceOrderRules.Advance()`


`expected` es el estado que la pantalla tenía cuando se pulsó: si ya no es el de la fila, otro lo movió y el botón hablaba de algo que ya cambió.

**La entrega con importe pide confirmación**, porque es lo que carga el folio, y no se llega a ella antes de la hora programada: entregar un desayuno de las 9:00 a las 7:30 es no haberlo entregado.

En `if (!stay.CheckedIn)`:

Quien hizo el check-out ya no recibe nada: lo que quedara a medias se
cancela, que es la única salida honesta.

#### `ServiceOrderRules.FolioCharge()`


Cero en las cortesías y en lo que se cobra aparte. **Lo que se paga al entregar también suma al folio**: el cargo entra y el cobro entra detrás, así que el saldo no se mueve y en el folio queda escrito qué se consumió. Si solo se escribiera el cobro, el folio diría que el huésped pagó algo que nunca se le cargó.

#### `ServiceOrderRules.NextCode()`


Cuenta desde el mayor que ya existe y no desde cuántos hay: un pedido borrado a mano no debe hacer que el siguiente repita folio. El índice único es el que manda; si dos recepciones coinciden, la segunda reintenta.

## Pruebas

### [`tests/Services/ChatAbuseTests.cs`](../../../tests/AuraStay.Tests/Services/ChatAbuseTests.cs)

#### `ChatAbuseTests.A_real_request_passes()`

#### `ChatAbuseTests.Junk_is_rejected()`

#### `ChatAbuseTests.A_repeated_message_is_rejected_as_duplicate()`

#### `ChatAbuseTests.Throttle()`

### [`tests/Services/GuestCareAlertsTests.cs`](../../../tests/AuraStay.Tests/Services/GuestCareAlertsTests.cs)

#### `GuestCareAlertsTests`


La regla de fondo: suena lo que nace del huésped. Lo que hace el personal no se le anuncia al personal.

#### `GuestCareAlertsTests.A_chat_alert_opens_the_thread_of_its_stay()`


La reserva ya estaba guardada en `RelatedEntityId` desde el primer día; lo que faltaba era proyectarla. Sin esto el aviso dejaba a recepción en la bandeja, buscando a mano cuál de las conversaciones era la que acababa de sonar.

#### `GuestCareAlertsTests.A_service_alert_opens_its_exact_order()`


Posible desde que los pedidos viven en la base y su id no cambia al reiniciar. Un mensaje no lleva pedido aunque se le pase uno.

#### `GuestCareAlertsTests.An_alert_without_a_stay_keeps_the_destination_of_its_event()`


Los avisos de prueba del botón «Probar» no tienen registro detrás, y los de los demás módulos no se tocan: un pago no se abre en el chat.

#### `GuestCareAlertsTests.The_reception_bell_is_scoped_to_the_two_chat_events()`


Quien tiene `bookings: ver` y no `notifications: ver` oye lo que el huésped pide, pero no ve los pagos ni los errores de iCal. Si algún día se añade un tercer evento al chat, esta prueba obliga a decidir si entra también en esa campana.

### [`tests/Services/GuestCareChatTests.cs`](../../../tests/AuraStay.Tests/Services/GuestCareChatTests.cs)

#### `GuestCareChatTests.A_blank_message_is_rejected()`

#### `GuestCareChatTests.A_new_pin_has_four_digits_without_leading_zero()`

#### `GuestCareChatTests.Response_time_pairs_each_guest_message_with_the_first_staff_reply()`

#### `GuestCareChatTests.A_stay_still_in_house_is_never_archived()`

#### `GuestCareChatTests.Event()`

#### `GuestCareChatTests.The_mock_on_real_stays_adds_orders_but_no_sample_chat()`

#### `GuestCareChatTests.The_same_rule_opens_the_portal_and_shows_the_thread()`


Si fueran dos, recepción podría contestar a las 12:05 un mensaje de las 11:55 que el huésped ya no puede leer, porque su portal cerró a las 12.

#### `GuestCareChatTests.An_overdue_stay_counts_as_departed_on_both_sides()`

En `var inHouse = overdue with { CheckoutAt = now.AddHours(2) };`:

Y el que sí sigue en casa, al contrario en las tres.

### [`tests/Services/GuestPortalPinSqlTests.cs`](../../../tests/AuraStay.Tests/Services/GuestPortalPinSqlTests.cs)

El PIN del portal contra SQL Server, con el código real de los dos lados
(`GuestCareChatService` emite el PIN y `GuestPortalService` lo comprueba):
regenerar deja fuera el anterior y expulsa la sesión abierta, el portal se
cierra a la hora de salida aunque no haya check-out, el check-out borra la
fila de `ops.GuestPortalAccess` y cinco fallos bloquean incluso el PIN
correcto durante `ChatRules.PinLockout`.

Cada prueba crea **una sola estancia sin saldo** en una unidad que no tenga
otra en casa, porque el portal entra por la unidad y encontraría la estancia
de otra prueba. Al terminar borra el acceso y la cierra. El reloj es un
`FakeTimeProvider`: entre dos PIN avanza un minuto, porque la sesión se ata a
la fecha de emisión. `GuestCareAlertService` va como `null`: iniciar sesión no
lo usa.

### [`tests/Services/GuestOrderStoreSqlTests.cs`](../../../tests/AuraStay.Tests/Services/GuestOrderStoreSqlTests.cs)

#### `GuestOrderStoreSqlTests`


`ServiceOrderRulesTests` cubre qué se puede pedir y qué se puede mover. Aquí se prueba lo que sostiene la base: que la entrega escribe estado, cargo y cobro juntos o nada; que un reintento no crea dos pedidos aunque los dos envíos lleguen a la vez; y que dos recepciones no cobran dos veces el mismo pedido.

Las carreras se escriben con `BeforeSaveInterceptor`: la otra recepción termina su trabajo en el hueco entre leer y guardar. Así la prueba falla siempre que falte la defensa, no solo los días de mala suerte.

#### `GuestOrderStoreSqlTests.Delivering_a_room_order_charges_the_folio()`


`ServicesAmount` y `TotalAmount` suben lo mismo, porque el saldo que cobra recepción es `TotalAmount - PaidAmount`; y no hay cobro, porque lo cargado se liquida con la estancia.

#### `GuestOrderStoreSqlTests.Collecting_on_delivery_records_the_payment_and_links_it()`


El vínculo `ServiceOrders.PaymentId` es lo que deja a Pagos etiquetar el movimiento; adivinarlo por la referencia tecleada falla justo en el efectivo, que no trae referencia.

#### `GuestOrderStoreSqlTests.A_delivery_that_loses_the_booking_race_writes_nothing()`


Es la prueba de la transacción única. El pedido, el cargo y el cobro van en un solo `SaveChanges`; aquí otro proceso toca la reserva justo antes, su `RowVersion` ya no cuadra y la base rechaza el lote entero.

Si la entrega se partiera en tres guardados, esta prueba encontraría un pedido entregado sin cargo, o un cobro sin pedido: lo que solo se arregla entrando a la base a mano.

#### `GuestOrderStoreSqlTests.Two_receptions_delivering_the_same_order_charge_it_once()`


La segunda termina su entrega en el hueco entre que la primera leyó el pedido y lo guarda. El `RowVersion` del pedido hace fallar a la primera, que se entera con un mensaje que se puede leer, y el folio lleva el importe una sola vez.

#### `GuestOrderStoreSqlTests.Reversing_a_room_delivery_removes_the_charge()`


El pedido queda `Reversed` y no cancelado: el servicio se dio. Y conserva su `ChargeReference`, porque el cargo existió.

#### `GuestOrderStoreSqlTests.Only_a_charged_delivery_can_be_reversed()`


Un pedido en proceso se cancela, no se anula; una cortesía no tiene nada que devolver. Ninguno de los dos deja rastro al intentarlo.

#### `GuestOrderStoreSqlTests.Repeating_a_command_returns_the_same_order_and_notifies_once()`


Es el caso normal: el huésped pulsa, la red tarda y vuelve a pulsar con el mismo `CommandId`. La campana no debe sonar dos veces.

#### `GuestOrderStoreSqlTests.Two_identical_commands_at_once_leave_one_order()`


Los dos pasan la comprobación en C# con la tabla vacía; por eso la idempotencia vive en el índice `(PropertyId, BookingId, CommandId)` y no en el `if`. El perdedor no avisa: el aviso ya lo dio el otro.

#### `GuestOrderStoreSqlTests.Two_different_orders_at_once_get_different_codes()`


Los dos leen el mismo folio siguiente. El índice único `(PropertyId, Code)` rechaza al segundo, que reintenta con el siguiente número en vez de fallar ante recepción.

#### `GuestOrderStoreSqlTests.Store()`

### [`tests/Services/ServiceOrderRulesTests.cs`](../../../tests/AuraStay.Tests/Services/ServiceOrderRulesTests.cs)

#### `ServiceOrderRulesTests`


Sustituye a `GuestPortalOrdersTests`, que probaba el almacén en memoria. Los pedidos viven ahora en `ops.ServiceOrders`, y el proyecto de pruebas no levanta base: lo que se prueba aquí son las reglas puras (`ServiceOrderRules`), que es donde están las decisiones.

**Lo que estas pruebas no cubren, y hay que saberlo:** que un reintento no cree dos pedidos y que dos recepciones no cobren el mismo dos veces. Eso lo sostienen el índice único de `CommandId`, el del folio y el `RowVersion` de la fila; se comprobó contra SQL a mano y queda anotado en la bitácora. Mientras no haya una base en las pruebas, no hay forma de automatizarlo.

#### `ServiceOrderRulesTests.An_order_copies_the_name_and_the_price_from_the_server_catalog()`


Si viniera del navegador, cualquiera se pediría un desayuno a cero. Y el nombre se copia porque el pedido de ayer siguió costando lo que costó aunque la carta cambie hoy.

#### `ServiceOrderRulesTests.An_order_must_belong_to_the_stay_that_sends_it()`


La estancia la resuelve el servidor desde el PIN o desde la sesión; que el borrador diga otra es un intento de pedir a nombre de un vecino.

#### `ServiceOrderRulesTests.Scheduling_must_be_in_the_future_and_before_the_checkout()`


Programar una entrega para cuando el huésped ya no esté es prometer lo que no se puede cumplir.

En `draft.Scheduled = false;`:

Sin programar no hay hora, aunque el campo traiga valor.

#### `ServiceOrderRulesTests.A_free_request_has_no_billing_and_the_portal_cannot_choose_to_pay_on_delivery()`


Una petición de toallas no se «cobra al entregar». Y lo que el huésped pide desde su móvil va al folio: cobrar en el pasillo lo decide recepción, no la pantalla del huésped.

En `Assert.Equal(ServiceOrderBilling.OnDelivery, ServiceOrderRules.Billing(240m, CareBilling.OnDelivery, Servic...`:

Por teléfono recepción sí elige, y la cortesía es suya.

#### `ServiceOrderRulesTests.A_delivery_charges_the_folio_unless_it_is_a_courtesy()`


Lo que se cobra al entregar también se carga: el cargo entra y el cobro entra detrás, así que el saldo no se mueve y el folio dice qué se consumió. Si solo se escribiera el cobro, el folio diría que el huésped pagó algo que nunca se le cargó.

#### `ServiceOrderRulesTests.Advancing_requires_the_state_the_screen_showed()`

En `foreach (var closed in new[] { CareState.Delivered, CareState.Cancelled })`:

Lo terminal no se mueve: entregado y cancelado se quedan.

#### `ServiceOrderRulesTests.A_scheduled_order_is_not_delivered_before_its_hour()`


Entregar un desayuno de las 9:00 a las 7:30 es no haberlo entregado.

#### `ServiceOrderRulesTests.A_departed_stay_takes_no_new_orders_but_its_pending_one_still_closes()`


Es el desayuno pedido a las 11:50 con salida a las 12:00: la conversación se va de la bandeja, el pedido no. Si también se fuera, la cocina lo estaría preparando sin que nadie pueda marcarlo entregado.

#### `ServiceOrderRulesTests.The_next_code_counts_from_the_highest_one()`


Un pedido borrado a mano no debe hacer que el siguiente repita folio: en la base hay un índice único, y repetirlo sería un error en pantalla.

En `Assert.Equal("SRV-0005", ServiceOrderRules.NextCode(["SRV-0004", "SRV-raro"]));`:

Un folio que no se puede leer no arrastra la cuenta al vacío.

#### `PortalHomeTests` y `GuestPortalHomeViewTests`

Las fechas, pedidos e iconos de Inicio, y que no queden tarjetas vacías.

#### `GuestPortalPinSqlTests.A_reception_message_stays_unread_until_the_chat_is_opened()`

Lee dos veces desde Inicio a propósito: la recarga de cada 15 segundos no debe apagar el aviso.

## Responsables · 29 de diciembre de 2026

- El responsable vive en cada línea (`ServiceOrderLines.AssignedToUserId`), pero se asigna por área: `CareOrderRow.Responsibles` agrupa las líneas.
- `CareAssignment.AlertsFor` arma un aviso por persona, evento `guestcare.order_assigned`. El de Housekeeping se salta las líneas que ya tienen responsable, para no avisar dos veces.
- El pedido registrado por el equipo siempre es `Phone`; `Portal` lo escribe solo el portal.

Pruebas en `tests/Services/CareAssignmentTests.cs` y `GuestOrderStoreSqlTests.cs`.
