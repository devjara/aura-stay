# Sincronización iCal · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/ical-sync.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### IcalFeedModal · foco de campos · 16 de diciembre de 2026

La regla local de `:focus-visible` queda limitada a botones. Inputs, selects y switch heredan el foco nativo del panel, igual que Reservas. Se elimina el contorno verde adicional de 3 px, sin reemplazar el borde/sombra compartidos ni alterar la navegación por teclado. Referencia de diseño vigente en `aurastayprogress.md`, entrega 137.

### `IcalKpiRow` e `IcalFeedModal`: presentación · 16 de diciembre de 2026

**Actualización del 16 de diciembre (entregas 140 y 141).** Los cuatro indicadores usan ahora `KpiGrid` y `KpiCard` (`docs/technical/common/ui.md`), y ya no tienen CSS propio. Cada tarjeta lleva su desglose:

- **Conexiones:** una barra de cobertura de unidades.
- **Salud:** una barra con los calendarios bien y con error. La tarjeta pide atención si alguno falla.
- **Última sincronización:** las plataformas con más calendarios. La fila recibe `Feeds` de la página para esto.
- **Bloqueos externos:** las noches fuera de venta en los próximos 30 días, y cuántas unidades afectan.

El modal de conectar/editar se amplía hasta 1040 px. Presenta dos grupos: unidad/plataforma y enlace/estado de sincronización. En móvil se apilan; el cuerpo puede desplazarse y el pie conserva las acciones visibles. Cabecera y secciones con iconos del panel, ayudas y controles de 14 px, foco visible y botones nativos sin medidas locales. La URL ocupa una línea propia y Probar enlace queda separado para evitar comprimir el campo.

Se conservan íntegros los bloques `@code` de `IcalKpiRow`, `IcalFeedModal` e `IcalSync`. No cambian los contratos ni el proceso de probar/guardar; los bloqueos durante comprobación/guardado y sus mensajes permanecen. La barra de acciones de la página puede envolver sus botones en móvil. Las 13 pruebas existentes de iCal sin SQL cubren, entre otros casos, el bloqueo durante la comprobación y el guardado, reintentos y avisos de conflicto. La revisión visual no prueba enlaces reales ni guarda conexiones.

### [`Features/Hospitality/IcalSync/IcalExportTable.razor`](../../../src/AuraStay.Web/Features/Hospitality/IcalSync/IcalExportTable.razor)

En `<div class="card custom-card">`:

Pestaña 2 · Enlaces de exportación (AuraStay → OTAs).

Una fila por unidad, no por feed: el enlace que se publica es el mismo que
se pega en Booking, en Airbnb y en quien venga después, así que atarlo a
una plataforma obligaría a dar de alta una importación solo para poder
exportar.

En `<RowActions MenuLabel="@($"Acciones de {unit.UnitName}")" Actions="@([`:

Al copiar, el botón pasa a verde con una
palomita: es la única señal de que el
portapapeles ya tiene el enlace.

### [`Features/Hospitality/IcalSync/IcalFeedModal.razor`](../../../src/AuraStay.Web/Features/Hospitality/IcalSync/IcalFeedModal.razor)

En `@if (_overlay.IsMounted)`:

Alta y edición de un calendario importado.

Mismo patrón de overlay que el resto de la app: clases de Bootstrap
movidas desde C# y OverlayAnimator secuenciando las fases.

Lo que distingue a este formulario es «Probar enlace». Un feed mal pegado
no da la cara al guardar, sino en la primera sincronización automática,
que puede ser quince minutos después y sin nadie mirando. Probar antes
convierte ese fallo silencioso en una línea verde o roja aquí mismo.

En `<span class="text-muted fs-11 text-start" style="max-width: 20rem;">`:

Nota al pie y no un aviso: no hay que hacer nada con
ella, pero explica por qué una reserva del día 3 no
aparece el día 2 cuando la OTA está en otro huso.

En `_probe = null;`:

El resultado anterior hablaba de otra dirección; dejarlo en verde
mientras se teclea una nueva diría que esta ya se probó.

En `private async Task ProbeAsync()`:

Es una petición de red de verdad, la misma que hará la sincronización: si aquí dice «correcto», la primera vuelta traerá esos eventos.

### [`Features/Hospitality/IcalSync/IcalFeedTable.razor`](../../../src/AuraStay.Web/Features/Hospitality/IcalSync/IcalFeedTable.razor)

En `<div class="card custom-card">`:

Tabla de calendarios importados (OTA → AuraStay).

Presentacional: no habla con el servicio, solo avisa hacia arriba. El
spinner por fila lo decide la página, que es quien sabe cuál está
sincronizando.

En `<td style="max-width: 20rem;">`:

La dirección completa va en el title: una
.ics de OTA pasa de cien caracteres y
ensancharía la tabla hasta sacar las
acciones de la pantalla.

En `<div class="ical-overbooking-callout" role="note">`:

Sincronizó bien, pero la OTA trae noches que
aquí ya están reservadas.

En `<RowActions MenuLabel="@($"Acciones de {feed.UnitName}")" Actions="@([`:

Mientras sincroniza, el icono es el
spinner de Bootstrap y el botón queda
desactivado: dos clics serían dos
descargas del mismo calendario.

### [`Features/Hospitality/IcalSync/IcalFilterBar.razor`](../../../src/AuraStay.Web/Features/Hospitality/IcalSync/IcalFilterBar.razor)

En `<div class="card custom-card mb-3">`:

Barra de filtros en una sola línea, como en Reservaciones y Cupones.

Emite el filtro entero en cada cambio en vez de guardar estado propio: el
dueño del filtro es la página, que es la única que habla con el servicio.

### [`Features/Hospitality/IcalSync/IcalKpiRow.razor`](../../../src/AuraStay.Web/Features/Hospitality/IcalSync/IcalKpiRow.razor)

La tira de cuatro indicadores, con `KpiCard` como el resto del panel.

En la salud, el tono es el propio indicador: en verde no hay nada que mirar; en
rojo, con la pastilla «Revisar», hay que bajar al banner.

En `NowUtc`:

Lo fija la página en cada recarga en vez de leerlo aquí: así el texto solo cambia cuando cambian los datos, y no un minuto después por un render que no tenía nada que ver.

### [`Features/Hospitality/IcalSync/IcalPreviewModal.razor`](../../../src/AuraStay.Web/Features/Hospitality/IcalSync/IcalPreviewModal.razor)

En `@if (_overlay.IsMounted)`:

Dos modales pequeños que comparten dueño: la vista previa del .ics y la
confirmación de regenerar el token. Van juntos porque los dos cuelgan de
la misma fila de la tabla de exportación y ninguno tiene estado propio.

En `<pre class="bg-light border rounded p-3 mb-0 fs-11"`:

Monoespaciada y con scroll: es texto que se compara
carácter a carácter cuando algo no cuadra, y
reflowed dejaría de parecerse a lo que la OTA ve.

### [`Features/Hospitality/IcalSync/IcalSync.razor`](../../../src/AuraStay.Web/Features/Hospitality/IcalSync/IcalSync.razor)

En `@page "/operation/ical-sync"`:

Desde el 15 de diciembre de 2026, el menú y los avisos usan la ruta de
Operación. `/hospitality/ical-sync` se conserva como alias para enlaces anteriores.
Ambas rutas mantienen la política `ViewIcal` de esta misma página.

En `<PageTitle>Sincronización iCal · AuraStay</PageTitle>`:

Vista de Sincronización iCal (Features/Hospitality/IcalSync).

Dos sentidos que la gente confunde todo el tiempo, y por eso van en
pestañas separadas y no en una tabla con una columna «dirección»:
importar es traerse las fechas que la OTA ya vendió, y exportar es dejar
que la OTA vea las que vendimos nosotros. Quien solo configura la mitad
acaba con dos reservas la misma noche.

Va contra SQL y contra la red: «Sincronizar» descarga el .ics de la OTA y
deja sus fechas como bloqueos «Calendario de OTA» (IcalFeedSync), y el
enlace de exportación lo sirve /api/ical/{unidad}/{token}.ics. Además,
un trabajo en segundo plano sincroniza solo cada 15 minutos.

Igual que en las otras vistas, esta página es el único punto que habla
con el servicio y los hijos son presentacionales.

En `@if (_kpis.FailingFeeds > 0)`:

Solo cuando hay algo roto. Un banner permanente en verde se deja de leer
a la semana, y entonces tampoco se lee el día que sale en rojo.

En `<div class="page-header-breadcrumb mb-3">`:

Start::page-header

En `@if (_banner is { } banner)`:

End::page-header

En `private DateTime _nowUtc = DateTime.UtcNow;`:

Se fija en cada recarga y se pasa hacia abajo en vez de que cada componente lea el reloj: así la tira de indicadores y la tabla no pueden decir dos cosas distintas sobre la misma sincronización.

En `_kpis = await Store.KpisAsync();`:

Los indicadores los calcula el servicio y no esta página: hablan de
todas las conexiones, no de las que el filtro deja ver.

En `StateHasChanged();`:

Hace falta a mano: OnSubmit es un Func, no un EventCallback, así
que Blazor repinta el modal —que es quien lanzó el evento— pero no
esta página. Sin esto el feed se guarda de verdad y la tabla sigue
enseñando la lista de antes, con el modal abierto encima.

En `private async Task CopyAsync(ExportRow unit)`:

El token nace aquí y no al listar las unidades: generarlo al abrir la pestaña llenaría la tabla de enlaces públicos que nadie pidió, y cada uno es una dirección por la que se pueden consultar fechas sin entrar al panel.

### [`Features/Hospitality/IcalSync/Models/IcalModels.cs`](../../../src/AuraStay.Web/Features/Hospitality/IcalSync/Models/IcalModels.cs)

#### `FeedRow`


Trae ya resueltos el nombre y la categoría de la unidad: la tabla los enseña en cada fila y hacer que el componente navegue a la entidad obligaría a mantener vivo el seguimiento de EF hasta el render.

#### `FeedRow.Health`


«Pausado» gana a «error»: un feed apagado no se está sincronizando, así que su último error es historia y enseñarlo en rojo haría que la tira de salud contara como roto algo que nadie está intentando usar.

#### `IcalKpis.LastSyncLabel()`


Recibe el ahora en vez de leer el reloj: así la pantalla y las pruebas miran la misma hora, y dos indicadores pintados en el mismo render no pueden discrepar por los milisegundos que tardó el primero.

#### `IcalKpis.Relative()`

En `if (span < TimeSpan.Zero)`:

Un reloj adelantado en el servidor no debe producir «hace -3 min».

#### `IcalFilter.Matches()`


Se decide en memoria y no en SQL. Son pocas filas —como mucho una por unidad y plataforma— y `FeedRow.Health` es una propiedad derivada: traducirla a una consulta sería escribir dos veces la regla de «pausado gana a error», y el día que discreparan la tabla y el filtro dirían cosas distintas de la misma fila.

#### `PlatformText.BadgeClass()`


No son los colores de marca de cada OTA: la paleta del panel es verde y teal, y meter el rojo de Airbnb junto al azul de Booking competiría con las pastillas de estado, que son las que de verdad hay que mirar. Son tonos suaves del tema, solo para distinguir una fila de otra.

### [`Features/Hospitality/IcalSync/Services/IcalAlerts.cs`](../../../src/AuraStay.Web/Features/Hospitality/IcalSync/Services/IcalAlerts.cs)

#### `IcalAlerts`


**Avisa de cambios, no de estados.** Quien llama decide cuándo, y lo hace al pasar de correcto a error, al aparecer un choque nuevo o al volver a funcionar. Un feed caído toda la noche avisa una vez, no cada 15 minutos.

**Un aviso que falla no rompe la sincronización.** Los bloqueos ya están guardados cuando se avisa; si el centro de notificaciones falla, se deja en el log y la siguiente vuelta sigue igual.

La propiedad va explícita: el trabajo en segundo plano no tiene sesión, y `NotificationCenterService.PublishAsync(Guid, string, string, string, string?, Guid?, object, CancellationToken)` existe justo para eso.

### [`Features/Hospitality/IcalSync/Services/IcalAutoSyncService.cs`](../../../src/AuraStay.Web/Features/Hospitality/IcalSync/Services/IcalAutoSyncService.cs)

#### `IcalAutoSyncService`


Cada `Tick` mira qué feeds llevan más de `IcalSyncService.AutoSyncMinutes` minutos sin sincronizar y los pasa por `IcalFeedSync`. Uno que se sincronizó a mano hace cinco minutos espera su turno, y la OTA no recibe dos peticiones seguidas.

**Qué error deja pasar** (15 de diciembre de 2026): solo el apagado, con `when (!stoppingToken.IsCancellationRequested)`. Antes era `when (ex is not OperationCanceledException)`, que también dejaba pasar un tiempo agotado de `HttpClient` (`TaskCanceledException`). En .NET, una excepción que escapa de un `BackgroundService` detiene **toda la aplicación** (`BackgroundServiceExceptionBehavior.StopHost`). Hoy `IcalFeedSync` ya atrapa sus tiempos agotados, pero el guarda no debe depender de eso. Lo mismo en `EmailDispatcher` y `ChatArchiveService`.

Se apaga con `Ical:AutoSync = false`. En desarrollo viene apagado: la base de ejemplo apunta a calendarios inventados, y cada vuelta llenaría el log de errores de conexión contra servidores reales.

### [`Features/Hospitality/IcalSync/Services/IcalCalendar.cs`](../../../src/AuraStay.Web/Features/Hospitality/IcalSync/Services/IcalCalendar.cs)

#### `IcalCalendar`


**Escribir es nuestro.** El `.ics` que publicamos es corto y fijo: eventos de día completo con `VALUE=DATE`. Se arma a mano para controlar cada línea, con CRLF, `DTSTAMP` y líneas plegadas, que es lo que exigen los lectores estrictos de las OTAs.

**Leer es de Ical.Net.** Lo que llega de fuera trae husos horarios, líneas plegadas, duraciones y eventos cancelados. Eso no se reescribe a mano.

#### `IcalCalendar.Write()`

En `Line(sb, $"DTEND;VALUE=DATE:{r.End:yyyyMMdd}");`:

DTEND es exclusivo en iCalendar, igual que CheckOut y EndDate en
el modelo, así que pasa tal cual: sumarle un día bloquearía la
noche en que la unidad vuelve a estar libre.

#### `IcalCalendar.Line()`

En `used = 1;`:

La continuación empieza con un espacio, que también cuenta.

#### `IcalCalendar.Parse()`


Se descarta:

- lo cancelado (`STATUS:CANCELLED`) y lo transparente (`TRANSP:TRANSPARENT`);
- lo nuestro devuelto por la OTA (`OwnUidSuffix`);
- lo que ya terminó y lo que empieza más allá de `HorizonDays`.

Un evento con hora cuenta por fechas: de su día de inicio a su día de fin, como una llegada y una salida. Uno que acaba el mismo día que empieza ocupa esa noche.

#### `IcalCalendar.Busy()`

En `if (to <= from)`:

Un evento con hora que entra y sale el mismo día ocupa esa noche; uno
de día completo mal formado (fin antes del inicio) también.

En `if (uid.Length == 0)`:

Sin UID no hay cómo reconocerlo en la siguiente vuelta: se le da uno
estable por fechas, que es lo único que lo identifica.

#### `IcalCalendar.MarkMissingUids()`


Ical.Net le inventa un GUID al azar a cada evento sin UID. Con eso, cada vuelta vería un evento «nuevo» y borraría y volvería a crear el mismo bloqueo. Con la marca, `Busy` lo reconoce y le da un UID estable sacado de sus fechas. Las líneas plegadas empiezan con espacio, así que ninguna se confunde con un `UID`.

#### `IcalCalendar.DateOf()`


Una fecha sin hora, una hora flotante o una con huso ya son la fecha que quiso decir quien la escribió. Una en UTC se pasa a la hora del servidor, que es la misma que usa el resto de la aplicación para «hoy».

### [`Features/Hospitality/IcalSync/Services/IcalFeedSync.cs`](../../../src/AuraStay.Web/Features/Hospitality/IcalSync/Services/IcalFeedSync.cs)

#### `IcalFeedSync`


**Sin filtro de propiedad, a propósito.** La usa también el trabajo en segundo plano, que no tiene sesión: cada lectura dice el feed o la unidad por su id, e `IcalSyncService` comprueba antes que el feed sea de la propiedad de quien pulsa el botón.

**Cada feed reemplaza lo suyo.** Los bloqueos `D.BlockKind.ExternalIcal` llevan `IcalFeedId` y `ExternalUid`. En cada vuelta se borran los suyos que la OTA ya no declara y se crean los nuevos. Los que ya terminaron no se tocan: son historia y los lee el reporte de ocupación.

**Un error no libera fechas.** Si la descarga falla, los bloqueos de la última vuelta buena se quedan: dejarlas libres porque la OTA no contestó sería abrir la puerta a vender dos veces.

#### `IcalFeedSync.SyncAsync()`

En `var wasStatus = feed.LastSyncStatus;`:

Cómo estaba antes: los avisos son de cambios, no de estados.

En `feed.LastSyncError = outcome.Conflicts.Count == 0`:

Un aviso con estado correcto: la sincronización fue bien, pero
la OTA tiene vendidas noches que aquí también lo están.

#### `IcalFeedSync.AlertAsync()`


- **Pasó a error:** un aviso. Mientras siga fallando, ninguno más.
- **Choque nuevo con una reserva propia:** un aviso. El mismo choque en la siguiente vuelta no vuelve a avisar.
- **Volvió a funcionar, o funcionó por primera vez:** el aviso de completado, que la propiedad trae apagado salvo que lo encienda.

#### `IcalFeedSync.SyncManyAsync()`

En `foreach (var id in feedIds)`:

Uno detrás de otro y no en paralelo: son pocas peticiones y así
ninguna OTA recibe una ráfaga del mismo servidor.

#### `IcalFeedSync.DownloadAsync()`

En `return new([], ex switch`:

HttpClient envuelve lo que lanza el ConnectCallback en una
HttpRequestException: el bloqueo llega como excepción interna.

#### `IcalFeedSync.ReplaceBlocksAsync()`

En `foreach (var block in current)`:

Igual que antes: se queda. Movido o desaparecido: se borra, y si se
movió entra abajo como nuevo.

En `ExportToIcal = true,`:

Lo vendido en una OTA tiene que bloquear las demás: por eso
sale también en el .ics que exportamos.

#### `IcalFeedSync.ConflictsAsync()`


El bloqueo se escribe igual: la OTA ya vendió esas noches, y ocultarlo no deshace la venta. Lo que hace falta es que alguien lo vea.

#### `IcalFeedSync.ExportAsync()`

#### `IcalFeedSync.BusyRangesAsync()`


Sin tope. El recorte de antes (6 reservas y 2 bloqueos) dejaba fuera fechas ocupadas, y la OTA las habría vendido.

Sin datos del huésped: el enlace es público para quien lo tenga, así que el resumen dice «Reservado» y el UID no lleva el folio.

#### `IcalUrlRules.Validate()`


No se exige que acabe en `.ics`: el enlace de Booking.com es `…/v1/export?t=…`. Lo que dice si es un calendario es lo que devuelve, y eso lo comprueba la lectura. Que la dirección no lleve a la red interna lo comprueba el `ConnectCallback` al conectar.

### [`Features/Hospitality/IcalSync/Services/IcalSyncService.cs`](../../../src/AuraStay.Web/Features/Hospitality/IcalSync/Services/IcalSyncService.cs)

#### `IcalSyncService`


**El aislamiento no está aquí.** `core.IcalFeeds` y `core.Units` llevan filtro global por propiedad en `AppDbContext`, así que ninguna lectura de este archivo nombra `PropertyId`. Al escribir sí hace falta, y sale de `ITenantContext`.

**La red está en `IcalFeedSync`.** Este servicio decide qué feeds son de la propiedad (por el filtro) y le pasa sus ids; aquella descarga el `.ics` y deja los bloqueos `D.BlockKind.ExternalIcal`. Es la misma que usa el trabajo en segundo plano cada `AutoSyncMinutes` minutos.

#### `IcalSyncService.FeedsAsync()`

#### `IcalSyncService.UnitsAsync()`


Deja fuera las inactivas: conectar un calendario a una unidad que no se vende solo sirve para que la OTA publique algo que no existe.

#### `IcalSyncService.KpisAsync()`

En `var blocks = await db.ManualBlocks.AsNoTracking()`:

Cuenta los bloqueos que de verdad están en la base, y no lo que declararon los
feeds: un feed pausado conserva los suyos, y siguen bloqueando.

**Las noches de la ventana:**

- Se traen las fechas de los bloqueos externos vigentes y se recortan a los
  próximos `IcalKpis.LookaheadDays` (30) días con `IcalKpis.NightsWithin`.
- El fin es exclusivo, como en toda la base. Un bloqueo que termina hoy ya no
  cuenta.
- Las noches se suman en memoria porque son pocos registros. Así se evita
  traducir a SQL la resta de fechas.
- `ExternalNightsAhead` y `ExternalUnitsAhead` son propiedades `init`, y el
  constructor posicional sigue igual.

En `CoveredUnits: active.Select(f => f.UnitId).Distinct().Count(),`:

Una unidad cuenta como cubierta con un solo feed encendido: con
dos OTAs conectadas sigue siendo una unidad, no dos.

En `LastSyncUtc: feeds.Max(f => f.LastSyncedAtUtc),`:

La más reciente de todas: es «cuándo se miró por última vez», no
«cuándo se miró esta».

#### `IcalSyncService.SaveAsync()`


Devuelve el mensaje de error cuando la unidad ya tiene esa plataforma conectada, en vez de dejar que reviente el índice único `(UnitId, Platform)` con un error de SQL que no dice nada.

En `if (!string.Equals(feed.ImportUrl, url, StringComparison.Ordinal) || feed.UnitId != draft.UnitId)`:

Cambiar la dirección invalida lo que sabíamos del anterior: el
«error» o los «4 eventos» de antes hablaban de otro enlace.
Lo mismo con los bloqueos que trajo: eran de otro enlace o de
otra unidad, y la siguiente vuelta traerá los buenos.

En `ExportToken = NewToken()`:

La columna es obligatoria y única desde la migración
inicial, cuando el token de exportación vivía en el feed.
Hoy el enlace que se publica es el de la unidad, así que
esto solo cumple la restricción.

#### `IcalSyncService.DeleteAsync()`

En `await DetachBlocksAsync(feed.Id, ct);`:

Borrado físico: un feed no tiene historial que conservar, y dejarlo
marcado ocuparía su hueco en el índice único (UnitId, Platform), de
modo que reconectar esa misma OTA fallaría sin explicación.

#### `IcalSyncService.SyncAsync()`

En `if (!await _db.IcalFeeds.AnyAsync(f => f.Id == id, ct))`:

El filtro global dice si el feed es de esta propiedad: el de otra
no existe para quien pulsa el botón.

#### `IcalSyncService.SyncAllAsync()`


Los pausados se saltan: están apagados precisamente para que nadie los consulte, y «sincronizar todo» no debería encenderlos por la puerta de atrás.

#### `IcalSyncService.DetachBlocksAsync()`


Los que aún no terminaron se borran: nadie los volverá a declarar. Los pasados se quedan como historia de ocupación, ya sin feed.

#### `IcalSyncService.EnsureTokenAsync()`

#### `IcalSyncService.PreviewAsync()`


Sale del mismo armado que la ruta pública: la vista previa enseña lo que la OTA ve de verdad, no un texto de adorno.

En `return IcalCalendar.Write(unit.Name, ranges, DateTime.UtcNow).Replace("\r\n", "\n");`:

Sin CRLF en pantalla: el modal lo pinta en un <pre>.

#### `IcalSyncService.NewToken()`


El enlace de exportación es público: quien lo tenga ve las fechas ocupadas de esa unidad sin autenticarse. Por eso el token es lo único que lo protege y no puede salir de `Random`, que es predecible.

#### `IcalSyncService.PropertyIdAsync()`


Un SuperAdmin no tiene propiedad activa, así que se toma la de la unidad que se está conectando en vez de inventar una.

### [`Features/Hospitality/IcalSync/_Imports.razor`](../../../src/AuraStay.Web/Features/Hospitality/IcalSync/_Imports.razor)

En `@using D = AuraStay.Web.Common.Domain`:

Los enums de iCal viven en el dominio, no en la slice.

## Pruebas

### Noches bloqueadas en la ventana de 30 días · 16 de diciembre de 2026

- **`IcalKpisTests`** recorta un bloqueo a la ventana en seis casos: dentro,
  empezado antes, cortado al final, ya pasado, justo fuera y más largo que la
  ventana.
- **`IcalSyncSqlTests.External_nights_ahead_count_only_the_next_thirty_days`**
  mide la diferencia antes y después de insertar dos bloqueos externos, porque
  la base es compartida. Un bloqueo es de 3 noches; el otro suma 2 dentro de la
  ventana. La prueba borra sus bloqueos en el `finally`.

### [`tests/IcalSync/IcalFrontendTests.cs`](../../../tests/AuraStay.Tests/IcalSync/IcalFrontendTests.cs)

#### `IcalFrontendTests.TestModal`


Ejecuta los manejadores sobre el dispatcher y fuerza el render como lo haría un evento.

### [`tests/IcalSync/IcalSyncSqlTests.cs`](../../../tests/AuraStay.Tests/IcalSync/IcalSyncSqlTests.cs)

#### `IcalSyncSqlTests`


Cada prueba conecta su propio feed a una unidad distinta y usa fechas de dentro de un año y pico: lejos de la semilla, dentro del horizonte de importación.

#### `IcalSyncSqlTests.A_failing_feed_alerts_once_and_again_when_it_recovers()`

#### `IcalSyncSqlTests.RecordedAlerts`
