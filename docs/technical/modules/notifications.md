# Notificaciones y campana · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/notifications.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### `EventRuleMatrix` y `NotificationCenter.TestRuleAsync` · 16 de diciembre de 2026

La columna Correo indica «A quien ve [módulo]» mediante `StaffEmailRules.ModuleName(StaffEmailRules.ModuleOf(rule.Key))`. El pie explica que Probar dirige el correo solo a quien realiza la prueba. Se retiran los textos obsoletos «sin emisor» del pie y del resultado de la prueba: el resultado invita a consultar el registro, porque una cuenta sin dirección puede producir una fila fallida. No se alteran el reparto, las suscripciones ni el envío.

### [`Features/Notifications/Center/Models/NotificationViews.cs`](../../../src/AuraStay.Web/Features/Notifications/Center/Models/NotificationViews.cs)

#### `AlertCard.RelatedId`


Es `Notification.RelatedEntityId`, que ya se guardaba y no se proyectaba. No se enseña —para eso está `Code`, el folio—; sirve para que `Destination` abra el registro exacto.

#### `AlertCard.IsOverbooking`


El título permite distinguir ambos avisos con el contrato actual.

#### `NotificationDisplay.Payload()` y `NotificationDisplay.ForProperty()`

El cuerpo de cada webhook lleva en `propertyId` la propiedad que lo envía. Hasta el 9 de diciembre de 2026 llevaba siempre el id de la propiedad de los datos de prueba (Aura Cabañas), así que un receptor como n8n con varias propiedades no podía distinguirlas. Los ejemplos del catálogo se generan con `Guid.Empty`. Al enviarlos como prueba, `ForProperty` les pone la propiedad real y la hora actual. La prueba `A_webhook_payload_carries_the_sending_property` lo vigila.

### [`Features/Notifications/Center/NotificationCenter.razor`](../../../src/AuraStay.Web/Features/Notifications/Center/NotificationCenter.razor)

En `private IReadOnlyList<AlertCard> _alerts = [];`:

Lee y escribe en notify.* y envía los webhooks de verdad.

En `private async Task RunAsync(Func<Task> action, string success) { try { await action(); await RefreshAsync()...`:

Se recarga también tras un fallo: un reintento fallido escribe igual un
intento más, y sin recargar el historial seguiría enseñando el anterior.

En `private void ShowDestination(AlertCard alert) => Nav.NavigateTo(alert.Destination);`:

Ya hay a dónde ir: las rutas del catálogo son pantallas que existen.

### [`Features/Notifications/Center/DeliveryHistory.razor`](../../../src/AuraStay.Web/Features/Notifications/Center/DeliveryHistory.razor) · 28 de diciembre de 2026

El historial de envíos a webhooks usa la misma tabla que `EmailHistoryPanel`:
buscador, resultado, 15 filas por página y `TablePager`. Los estilos `.history-*`
viven en `aurastay.css`, porque los comparten dos componentes; cada tabla solo
fija el ancho de sus columnas (`is-emails`, `is-deliveries`).

La página se corta en memoria: `GetDeliveriesAsync` ya trae como mucho 200 filas.

### [`Features/Notifications/Center/WebhookEditor.razor`](../../../src/AuraStay.Web/Features/Notifications/Center/WebhookEditor.razor) · 28 de diciembre de 2026

#### `WebhookEditor.ProbeAsync()` y `WebhookEditor.CountAsync()`

Mientras se espera al endpoint se muestra «Conectando con el endpoint…» con los
segundos, y el botón queda apagado para no enviar dos pruebas. El límite que se
anuncia es `WebhookSender.Timeout`, no un número escrito a mano. La espera es la
real: no se añade retraso para que el aviso se vea más tiempo.

Durante la prueba y el guardado se bloquea todo el formulario, también Cancelar,
la equis y Escape (`NotificationDialog.Locked`). No puede quedarse bloqueado: el
envío tiene límite. El resultado se borra si cambia la dirección o el secreto.

Los botones se bloquean uno a uno y no con `<fieldset disabled>`: el tema pinta
de verde los botones claros dentro de un `fieldset` apagado.

#### `WebhookEditor.SaveProblem` y `WebhookEditor.ProbeProblem`

Las mismas reglas del servidor (`NotificationRules`) encienden los botones, así
que la pantalla y el servicio no pueden discrepar. Probar no exige eventos;
guardar, sí. Lo primero que falta se dice junto a los botones.

Los segundos llevan `aria-hidden`: un lector de pantalla los anunciaría uno a uno.

### [`Features/Notifications/Center/Services/NotificationCatalog.cs`](../../../src/AuraStay.Web/Features/Notifications/Center/Services/NotificationCatalog.cs)

#### `EventDefinition`


**Parámetro `SampleCode`:** Folio de ejemplo para la prueba y la vista previa del JSON.

**Parámetro `Priority`:** Con qué prioridad entra al panel. Es del evento, no de cada alerta.

#### `NotificationCatalog`


**Es código y no una tabla**, porque cada evento existe solo si hay un punto del programa que lo dispara. Una fila nueva en la base no haría que nadie lo emitiera. Lo que sí es de cada propiedad —qué canales tiene encendidos— vive en `notify.EventRules`.

Los canales de aquí son los **valores por defecto**: los que ve una propiedad que todavía no ha tocado esa regla. Lo usan el servicio y la semilla, para que no haya tres listas que acaben discrepando.

La prioridad sale del evento y no se guarda por alerta: un error de iCal siempre pide acción y una unidad lista nunca la pide.

### `AlertScope`, `StaffAlerts` y los avisos de Housekeeping · 23 de diciembre de 2026

- **La campana sale para quien tenga al menos un evento que ver.** Antes hacía falta permiso de Notificaciones o de Reservas. El evento se asigna a un permiso con `StaffEmailRules.ModuleOf`, el mismo reparto que el correo.
- **`ops.housekeeping_requested`** (permiso de Unidades) sale cuando un pedido lleva algo cuya área es Limpieza o Housekeeping, lo haga el huésped o recepción. Lleva unidad, cantidades y hora; ni la reserva, ni el nombre, ni las notas del huésped. Quien ve Reservas no lo recibe: ya tiene el de Atención al huésped.
- **`restaurant.reservation_changed`** (permiso de Restaurante, 30 de diciembre de 2026) sale cuando un huésped cambia o cancela su mesa desde el portal. `change` vale `changed` o `cancelled`. Por defecto va solo a la campana: ni correo ni webhook.
- **`ops.supply_low`** (permiso de Insumos) sale solo cuando la existencia cruza el mínimo o llega a cero, en movimientos, edición y conteos.
- **`ops.lost_item_found`** ya estaba en el catálogo y nada lo disparaba. Ahora sale al registrar un objeto. Sus canales por defecto incluyen correo y webhook: se apagan en Notificaciones.
- **`StaffAlerts`** no repite un aviso igual mientras nadie lo haya leído, y un fallo se registra sin tumbar la operación.
- Llegan en la siguiente lectura de la campana, cada 60 s; el pedido, al momento.

#### `NotificationCatalog.Events`

En `Define("guestcare.message_received", "Mensaje nuevo del huésped", "Atención al huésped", "Atención al huésp...`:

El texto del huésped nunca viaja en estos dos eventos: el aviso dice
la unidad y el folio, y el hilo se lee en la pantalla. Copiarlo aquí
lo sacaría de las reglas de retención del chat (`guestcarechat.md`,
sección 2).

El webhook llega apagado a propósito: estos dos eventos se emiten
dentro de la petición del huésped, así que encenderlo hace que su
mensaje espere al POST (hasta WebhookSender.Timeout, 5 s).

### [`tests/Support/Fixtures/NotificationSeed.cs`](../../../tests/AuraStay.Tests/Support/Fixtures/NotificationSeed.cs)

Datos de la base temporal de las pruebas: los escribe `DatabaseSeeder` y la aplicación no los usa.

Los dos avisos del chat del huésped nombran la unidad y el folio, y mandan al hilo: lo que escribió el huésped no se copia aquí.

### [`Features/Notifications/Center/Services/NotificationCenterService.cs`](../../../src/AuraStay.Web/Features/Notifications/Center/Services/NotificationCenterService.cs)

#### `NotificationCenterService`

**La emisión abre su propio contexto** (15 de diciembre de 2026). `PublishAsync` y `GetRulesAsync(propertyId)` los llaman el chat del huésped, iCal y otros módulos, a veces mientras la pantalla tiene otra consulta en curso: por eso piden un contexto a la fábrica. `DeliverAsync` recibe el contexto que trajo el endpoint, porque apunta la entrega y toca `LastTriggeredAtUtc` en esa misma entidad. Las pantallas de configuración siguen con el contexto del circuito hasta que se migre el módulo.


Nada está simulado salvo lo que se dice:

- **Panel:** filas `in_app` de `notify.Notifications`.
- **Webhooks:** POST firmado de verdad, vía `WebhookSender`, y el resultado real queda en `notify.WebhookDeliveries`.
- **Correo:** desde el 15 de diciembre de 2026, **según el tema y por perfil** (decisión del usuario). Se manda por la bandeja de Resend (`StaffAlertMailer`, ver abajo). Antes se encolaba una sola fila `pending` para «rol: staff», que no tenía dirección y nunca salía.

Ningún evento de los demás módulos se dispara todavía desde aquí: lo único que emite eventos hoy es el botón «Probar». Conectar cada módulo con `PublishAsync` es el paso siguiente.

#### `NotificationCenterService.GetAlertsAsync()`

#### `NotificationCenterService.GetRulesAsync()`


Lo usa quien emite un evento sin sesión de personal: el portal del huésped no la tiene, así que la propiedad la pone quien llama y la consulta salta los filtros globales.

En `Panel = row?.PanelEnabled ?? e.Panel,`:

Sin fila, los canales por defecto del catálogo.

#### `NotificationCenterService.GetBellAsync()`


Es lo que pide la campana de la barra superior, que se relee a menudo: trae solo las filas que caben en el menú y cuenta las demás en la base, en vez de traerlas todas para contarlas aquí.

`events` acota la campana a los eventos de las pantallas que la persona puede abrir (`AlertScope.EventsFor`). `null` es la campana completa, la de quien ve el centro de notificaciones.

**Contexto propio y no el del circuito.** La campana vive en el layout y relee cuando le toca a ella, no cuando la pantalla termina: con el contexto compartido las dos consultas se cruzaban y EF cortaba la segunda. Ver `BellContextAsync`.

En `InApp`: el filtro se añade en C# y no dentro de la expresión: así la consulta
sin acotar no arrastra una comparación con null que traducir.

**Leído por persona** (23 de diciembre de 2026). Cada lectura es una fila de `notify.NotificationReads`. `Notifications.ReadAtUtc` queda como la primera vez que alguien lo leyó: con ella se decide si repetir un aviso. Lo anterior a la cuenta de la persona cuenta como leído, para que nadie estrene la campana con cientos de avisos viejos.

#### `NotificationCenterService.SetReadAsync()`


Con contexto propio, porque también lo llama la campana del layout mientras la pantalla de debajo está consultando lo suyo.

#### `NotificationCenterService.MarkAllReadAsync()`


`events` acota igual que en `GetBellAsync`: quien solo ve los avisos del chat no puede marcar leído lo que no ve.

Carga los pendientes y añade una fila de lectura por cada uno. Si otra pestaña de la misma persona se adelantó, el choque de clave se da por hecho.

#### `NotificationCenterService.BellContextAsync()`


`AppDbContext` es *scoped*, y en Blazor Server eso es uno por circuito: el mismo para la pantalla y para la campana del layout. Como la campana relee sola —al abrir, cada 60 s y cuando el huésped escribe—, caía en medio de una consulta de la pantalla y EF cortaba con *«A second operation was started on this context instance»*. La campana capturaba el error y se quedaba con el contador viejo.

La fábrica es *scoped*, así que lo que crea sigue viendo el `ITenantContext` del circuito y los filtros por propiedad siguen en pie. **Un ámbito nuevo no serviría:** sin el `PrincipalAccessor` del circuito la propiedad sale `null` y los filtros devuelven cero filas sin un solo error.

#### `NotificationCenterService.SetRuleChannelAsync()`

En `row = new E.EventRule`:

La primera vez que se toca, la fila nace con los valores por
defecto y luego se aplica el cambio: así no se apagan de golpe
los otros dos canales.

#### `NotificationCenterService.TestRuleAsync()`


**Devuelve:** A cuántos webhooks se envió.

#### `NotificationCenterService.PublishAsync()`


Es la puerta por la que entran los demás módulos. La propiedad se dice a mano porque quien emite puede no tener sesión de personal: el primero en usarla es el chat del huésped, que nace en un circuito anónimo.

**Un evento apagado no es un error.** Si la propiedad no quiere ese aviso, no se escribe nada y devuelve cero.

**Devuelve:** A cuántos webhooks se envió.

### [`Features/Notifications/Center/Services/StaffAlertMailer.cs`](../../../src/AuraStay.Web/Features/Notifications/Center/Services/StaffAlertMailer.cs) · correo según el tema y por perfil · 15 de diciembre de 2026

El correo de un aviso le llega a **quien, por su perfil, ve el módulo del tema**. Así no hay una lista de direcciones que mantener a mano: quien entra al equipo con un perfil recibe lo que ese perfil ve, y quien lo pierde deja de recibirlo.

**Un contexto por consulta** (15 de diciembre de 2026): lee los destinatarios con un contexto de la fábrica y lo cierra antes de redactar y encolar.

- **Tema → módulo** (`StaffEmailRules.ModuleOf`):
  - reservas y Atención al huésped → Reservas (es el permiso que pide la pantalla de Atención);
  - pagos → Pagos;
  - iCal → Sincronización iCal;
  - eventos → Eventos;
  - mesas → Restaurante;
  - unidad lista → Unidades;
  - equipaje → Equipaje;
  - objetos perdidos y sus resguardos → Objetos perdidos.

  Una prueba vigila que ningún evento del catálogo caiga en el módulo de reserva.
- **Quién:** las personas activas de la propiedad con correo, cuyo perfil (con sus excepciones) **ve** ese módulo (`AccessGrantCache.ForUserAsync`). El administrador lo ve todo y lo recibe todo. No entran el usuario del sistema ni el superadministrador. Una dirección repetida recibe un solo correo.
- **Qué queda escrito:** una fila `email` de `notify.Notifications` por persona, con su dirección en `Recipient` y estado `sent`. Quiere decir «entregado a la bandeja», no «llegó». La entrega real se sigue en `notify.EmailMessages` (`Kind = staff.alert`, mismo `RelatedEntityId`).
- **Si nadie lo ve:** queda una sola fila `failed` con `Recipient = perfil: <módulo>` y el motivo, para que la pantalla lo pueda decir.
- **El botón «Probar»** de Notificaciones manda el correo solo a quien prueba (`TesterAsync`), no a todo el equipo.
- **Plantilla:** `EmailTemplates.StaffAlert`, con la marca de la propiedad. El enlace «Abrir en el panel» sale de `Email:PublicBaseUrl`; sin esa dirección, el correo sale sin botón. Al pie dice por qué le llega: «Te llega porque tu perfil ve Pagos».
- **Encender o apagar** sigue siendo por evento, en Notificaciones. No hay preferencia por persona.

Hoy disparan avisos de verdad iCal (error de sincronización) y Atención al huésped. Los demás eventos del catálogo usarán este mismo reparto en cuanto su módulo llame a `PublishAsync`.

#### `NotificationCenterService.SetEndpointActiveAsync()`

#### `NotificationCenterService.SaveEndpointAsync()`

En `row.LastHttpStatus = null;`:

Otro destino: lo que respondió el anterior ya no dice nada.

En `foreach (var gone in row.Subscriptions.Where(s => !clean.Events.Contains(s.EventType)).ToList())`:

Diferencia y no «vaciar y volver a llenar»: la clave es (endpoint,
evento), y borrar y añadir la misma clave en un solo guardado choca
con la identidad que EF ya tiene rastreada.

#### `NotificationCenterService.SaveEndpointAsync()` e `IsActive`

Desde el 28 de diciembre de 2026 guarda también el interruptor «Webhook activo».
Antes se ignoraba y todo webhook nuevo nacía encendido.

#### `NotificationCenterService.ProbeDraftAsync()`


Envía un `ping` firmado con el secreto del formulario y **no lo registra**: el endpoint aún no existe, y su historial no puede empezar antes que él.

#### `NotificationCenterService.TestConnectionsAsync()`


**Devuelve:** Cuántos respondieron bien.

#### `NotificationCenterService.RetryAsync()`


Se reescribe la misma fila y no se crea otra: el historial enseña un envío con varios intentos, que es lo que pasó. Si vuelve a fallar, queda fallida con un intento más.

#### `NotificationCenterService.PropertyId`

#### `NotificationCenterService.ReadSecret()`


Vacío y no una excepción: la pantalla tiene que poder abrir el endpoint para generarle uno nuevo. Un envío con secreto vacío lleva una firma que n8n rechazará, que es lo correcto.

#### `NotificationCenterService.OrderLinksAsync()`


El aviso guarda el folio `SRV-…` en `ReferenceCode` desde que nació, y el folio es único por propiedad: no hace falta otra columna. Una consulta para toda la lista, no una por aviso. Un pedido que ya no exista se queda sin enlace y el aviso abre la pestaña, como antes.

#### `NotificationCenterService.ToAlert()`

En `Destination = GuestCareAlerts.Destination(row.EventType, e?.Destination ?? "/", row.RelatedEntityId,`:

El aviso del chat abre el hilo de esa estancia; los demás, por
ahora, su pantalla. Ver `GuestCareAlerts.Destination`.

En `Priority = isTest ? AlertPriority.Informational : e?.Priority ?? AlertPriority.Operational,`:

Una prueba nunca pide acción, aunque el evento real sí la pida.

### [`Features/Notifications/Center/Services/NotificationRules.cs`](../../../src/AuraStay.Web/Features/Notifications/Center/Services/NotificationRules.cs)

#### `NotificationRules`


Mismo motivo que `LostPropertyRules`: puras y en un solo sitio, se prueban sin base.

#### `NotificationRules.NormalizeEndpoint()`


**Devuelve:** Una copia saneada; el borrador del formulario no se toca.

#### `NotificationRules.NameProblem()`, `UrlProblem()` y `SecretProblem()`

Listas de lo permitido, no de lo prohibido.

- **Nombre:** letras, números y puntuación corriente, hasta 120.
- **Dirección:** HTTPS, con dominio completo, sin IP, usuario, fragmento ni caracteres fuera de ASCII, hasta 500, que es lo que guarda la columna. Un dominio con letras de otro alfabeto puede imitar a otro: se escribe en su forma `xn--`.
- **Secreto:** solo la forma que produce `GenerateSecret()`. Los guardados antes con otra forma siguen firmando; al editar ese webhook hay que generar uno nuevo.

El secreto son 32 bytes de `RandomNumberGenerator` (256 bits). Con él se firma
en HMAC-SHA256: la firma prueba el origen, no cifra el mensaje, que viaja cifrado
por HTTPS. En la base se guarda cifrado con Data Protection, cuyas claves
protege Windows (DPAPI).

#### `NotificationRules.CleanUrl()`

Quita al escribir lo que no se admite, menos la arroba y la almohadilla. Quitar la
arroba convertiría `https://user@sitio` en otro dominio que parecería bueno: se
deja para que `UrlProblem()` la rechace.

#### `NotificationRules.ValidateEndpoint()`


Que el destino no sea una dirección interna **no se comprueba aquí** sino al conectar (`WebhookSender`): un nombre que hoy resuelve a una IP pública puede resolver mañana a `127.0.0.1`, y solo el momento de abrir el socket dice la verdad.

#### `NotificationRules.Sign()`


Se firma el cuerpo tal como sale, byte a byte. Si el receptor re-serializa el JSON antes de comprobarla, la firma no cuadrará aunque el contenido sea el mismo.

### [`Features/Notifications/Center/Services/WebhookSender.cs`](../../../src/AuraStay.Web/Features/Notifications/Center/Services/WebhookSender.cs)

#### `WebhookSender`


**Nunca lanza.** Un webhook caído es un resultado, no una excepción: devuelve `HttpStatus = 0` con el motivo, y quien llama lo guarda en el historial para poder reintentarlo.

**Solo conecta con direcciones públicas.** Quien da de alta el endpoint escribe la URL, y sin esta barrera podría apuntar el servidor contra `localhost`, la red interna del hotel o los metadatos de la nube (`169.254.169.254`). La comprobación se hace en `ConnectPublicOnlyAsync`, **al abrir el socket** y con la IP ya resuelta: comprobar el nombre antes de enviar dejaría la puerta abierta a un DNS que cambia de respuesta entre la comprobación y la conexión. Por lo mismo, las redirecciones están desactivadas.

#### `WebhookSender.SendAsync()`

En `var reason = ex switch`:

HttpClient envuelve lo que lanza el ConnectCallback en una
HttpRequestException: el bloqueo llega como excepción interna.

#### `WebhookSender.ConnectPublicOnlyAsync()`


Se enchufa como `ConnectCallback` del `SocketsHttpHandler`.

#### `WebhookSender.IsPublic()`


Rechaza loopback, redes privadas (10/8, 172.16/12, 192.168/16), CGNAT (100.64/10), enlace local (169.254/16, donde viven los metadatos de la nube), multidifusión y sus equivalentes IPv6. Un n8n en la red local del hotel queda fuera a propósito: se publica con su dominio HTTPS.

En `|| (first & 0xFE) == 0xFC);`:

fc00::/7, direcciones locales únicas

### [`Features/Notifications/Email/Services/PropertyEmailService.cs`](../../../src/AuraStay.Web/Features/Notifications/Email/Services/PropertyEmailService.cs)

Desde el 14 de diciembre de 2026. Solo backend: la pantalla para elegir el
remitente y conectar el dominio propio está pendiente de maqueta. El cómo se
envía está en [`Common/Email`](../common/email.md).

#### `PropertyEmailService`

**Permisos:** como `NotificationCenterService`, no los comprueba por dentro;
los pondrá la página con `ModuleAccess.Notifications`. Conectar o quitar un
dominio debería pedir el nivel crítico.

Todas sus consultas llevan la propiedad explícita además del filtro global.
Un SuperAdmin no tiene filtro, y sin el `PropertyId` en la consulta leería la
fila de otra propiedad.

#### `PropertyEmailService.ConnectDomainAsync()`

Un dominio por propiedad, y un dominio no lo pueden usar dos propiedades
(índice único filtrado en `CustomDomain`). Para cambiarlo hay que quitar el
actual: así no queda un dominio huérfano en Resend.

#### `PropertyEmailService.CheckDomainAsync()`

Pide a Resend que vuelva a mirar el DNS (`/verify`) y luego lee el estado. Es
el botón «Comprobar» de la futura pantalla. El DNS puede tardar horas en
propagarse, así que `pending` durante un rato es lo normal.

#### `PropertyEmailService.RemoveDomainAsync()`

Si Resend falla al borrar, se quita igual de nuestro lado y queda un aviso en
el log: lo importante es que la propiedad vuelva a firmar con el de AuraStay.

#### `PropertyEmailService.MapStatus()`

Resend tiene `not_started`, `pending`, `verified`, `failed` y
`temporary_failure`. Todo lo que no es `verified` ni `failed` cuenta como
pendiente.

### Al instante · 29 de diciembre de 2026

Cada aviso que sale por `StaffAlerts` pone al día la campana de las sesiones abiertas con `LiveFeed`. Antes esperaba hasta un minuto. Los que publica la automatización siguen llegando con la revisión de cada minuto.

### Avisos dirigidos · 29 de diciembre de 2026

`PublishAsync` acepta `targetUserId`. El aviso del panel guarda `TargetUserId` y el correo va solo a esa persona. Quien ve el centro de Notificaciones completo sigue viéndolos todos. Si la persona está de baja o su perfil no ve el tema, el aviso vuelve a ser de todos, para que nadie se quede sin saberlo.

### Solicitud de evento · 29 de diciembre de 2026

Sexto correo, `guest.event`, apagado de inicio. Sale una vez por solicitud nueva, en el idioma del alojamiento. No dice precio ni promete la fecha: aclara que todavía no está apartada. Su escena es `event.png`.

### Correos al huésped · 26 de diciembre de 2026

Carpeta `Features/Notifications/GuestEmails`. Pestaña «Correos al huésped» de Configuración › Avisos. Cinco correos en español, inglés, francés y alemán: reserva confirmada, pago recibido, llegada, cancelación y agradecimiento. El diseño vigente es «Postal»; ver `GuestEmailTemplate`.

#### `GuestEmailSender` y `GuestEmailWorker`

Un trabajo revisa la base cada minuto y encola lo que toca. **No hay llamadas desde Reservas ni desde Pagos**, por dos razones: un fallo del correo no puede romper una reserva o un cobro, y da igual por dónde se confirmó la reserva (alta, detalle o iCal).

- **Sin duplicados:** cada correo lleva `DedupKey` (`guest.confirmed:<reserva>`, `guest.payment:<pago>`…), única en la base.
- **Nada hacia atrás:** cada regla guarda `EnabledSinceUtc`. Las reglas se crean en la primera pasada con esa hora, y al volver a encender un correo se renueva. Lo anterior no se avisa.
- **Excepción, la llegada:** se decide por la fecha de entrada. En la primera pasada tras el despliegue sí la reciben las reservas ya confirmadas que entran en los próximos días.
- **Nada con fecha futura:** un cambio o un cobro fechado después de ahora no avisa. Los datos de ejemplo de DEV los traen, y en la primera prueba salieron 14 confirmaciones y 8 pagos de más. **Antes de activar Resend en DEV hay que quitar esas reservas de ejemplo**, porque avisarán cuando llegue su fecha.
- **Si la aplicación estuvo detenida**, avisa de lo ocurrido en los últimos dos días (`CatchUp`).
- **Llegada y agradecimiento** salen solo entre las 9:00 y las 20:00, hora local del servidor. Los otros tres responden a algo que acaba de pasar y salen a cualquier hora.
- **Quien reservó con menos antelación** que los días elegidos no recibe el de llegada: la confirmación, que acaba de recibir, ya trae los mismos datos.
- **Una reserva confirmada dos veces** no recibe una segunda confirmación, porque la clave es por reserva.
- **Sin correo válido** del huésped no se envía nada y no se registra error.

#### `GuestEmailSender.RegisteredAt()`

La fecha de un cobro la elige quien lo captura y puede ser de otro día. La hora real de registro se lee del id, que es versión 7. Si el id no lo es, vale la fecha del cobro.

#### `GuestEmailTemplate`

- Las líneas que invitan a responder solo salen si el alojamiento tiene dirección de respuesta, y el botón de WhatsApp, si tiene número.
- El paso del Wi-Fi solo sale si hay red. Ni el PIN ni la clave del Wi-Fi viajan por correo.
- Los importes solo van en el correo de pago, porque en los demás podrían quedar viejos.
- **Diseño «Postal»** (28 de diciembre de 2026), elegido por el usuario entre [tres propuestas](https://claude.ai/artifact/HzUM6qfg91c2YgwnfV198J). Sustituye al del 26 de diciembre. Cada correo tiene su escena y sus colores en `SceneOf()`: cielo, tinta y acento. El cielo es el color con el que empieza la imagen, para que el título y el dibujo se vean como una pieza.
- **El color de Apariencia ya no pinta estos correos.** El logo sí se usa, sobre una placa blanca para que se lea en cualquier fondo. Los correos al equipo siguen usando el color.
- **La portada propia** de Apariencia reemplaza la escena en confirmación, llegada y agradecimiento. El pago y la cancelación llevan siempre su escena.
- **Las escenas** son PNG de 1120 px de ancho y menos de 100 KB, en `wwwroot/assets/images/email/`. No son SVG porque Gmail y Outlook no los enseñan. Las sirve la propia instalación: `GuestEmailStore.PropertyAsync` pasa `ScenesPath` por el mismo resolutor de enlaces que el logo.
- **`Image()` acepta `http` solo si la dirección es la propia máquina.** Así se ven en el buzón de pruebas. Fuera de desarrollo se sigue exigiendo `https`.
- **Con las imágenes bloqueadas** quedan el color, el título y todos los datos. En Outlook para Windows, las esquinas salen rectas.
- **Las fechas son una tabla de tres filas** (etiqueta, número y detalle) para que «3 noches» quede a la altura de los números, haya o no horas debajo. El pie va centrado, como el botón.
- Hasta 480 px la tarjeta ocupa todo el ancho; hasta 340 px bajan los márgenes y las cifras.

#### `GuestEmailSettingsService`

El mensaje propio se guarda en `notify.NotificationTemplates`, que ya existía sin uso: `Channel = email`, `EventType` = el correo, una fila por idioma. Vaciarlo borra la fila. Un mensaje no se traduce solo: en los idiomas donde falta, el correo sale sin él, y la pantalla lo avisa.

La prueba va únicamente a quien la pide y usa datos de muestra, no los de un huésped.

#### `EmailHistoryPanel` y `EmailHistoryService`

Carpeta `Features/Notifications/History`, pestaña «Historial de correos». Lee `notify.EmailMessages`: huéspedes y equipo, por página y desde la base.

- **«Sin enviar»:** sin clave de Resend, `LogEmailTransport` marca el correo como `sent` para no reintentarlo. El historial reconoce su id (`LogEmailTransport.IdPrefix`) y no lo da por enviado.
- **No enseña el cuerpo:** los correos al equipo traen enlaces para fijar contraseñas.
- **No enseña el error del proveedor:** viene en inglés. Se explica con un texto propio y el original queda en `LastError`.
- **Los números de los filtros** respetan la búsqueda, el público y el periodo, pero no el resultado elegido.
- No ofrece reenvíos.

#### `GuestEmailsPanel`

La vista previa es el mismo HTML que se envía, dentro de un `iframe` con `sandbox`. El panel sigue montado al cambiar de pestaña para no perder lo que se está escribiendo.

La disposición del panel viene de [guest-emails-proposal.html](../../design/email/guest-emails-proposal.html). Se conserva la distribución de las tres áreas y sus puntos de adaptación. El marco de computadora ajusta su alto al correo completo; el teléfono mantiene una pantalla de altura fija con desplazamiento interno y permite llegar al pie. Ambos muestran asunto y alojamiento. El editor mantiene los idiomas, permisos, guardado, descarte y prueba existentes, y añade contador del mensaje. El módulo JavaScript libera sus observadores al destruir el panel. En móvil pequeño se conserva una única previsualización adaptable. La interfaz hereda las fuentes y los colores de tema del panel; el correo mantiene su paleta clara dentro de los marcos.

#### Pruebas

`GuestEmailTemplateTests` (textos y condiciones) y `GuestEmailSqlTests` (cuándo sale cada uno, con el reloj en 2031 para no mezclarse con las reservas sembradas).

## Pedido asignado · 29 de diciembre de 2026

`guestcare.order_assigned` va dirigido a una persona. `AlertScope.EventsFor` lo incluye en todo perfil con algún permiso y la campana solo enseña los propios. Si esa persona no puede abrir Atención al huésped, el botón dice «Enterado» y no lleva a una pantalla cerrada (`AlertScope.CanOpen`).
