# Reservaciones y padrón activo · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/bookings.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### `Booking.LanguageCode` · 26 de diciembre de 2026

«Idioma de sus correos» en Nueva reserva. Se guarda en la reserva y no en el huésped. Vacío quiere decir «el del alojamiento» en el momento de enviar, no una copia. Las reservas de iCal quedan vacías. Se cambia desde el detalle (`BookingService.ChangeLanguageAsync`), salvo en reservas canceladas. Vale para los correos que aún no se han preparado; los que ya están en la bandeja salen como se redactaron.

### `NewBookingModal`: orden final y altura · 15 de diciembre de 2026

La altura se moderó posteriormente en dos ajustes: escritorio usa `height: calc(100% - 5.5rem)`, margen de 2.75 rem y `min-height: 0` para neutralizar el mínimo del centrado de Bootstrap. Son 64 px menos que la entrega inicial de este apartado; el último paso reduce otros 24 px. Móvil conserva su regla de margen de .5 rem. El orden, el ancho y las secciones abiertas no cambian.

Por solicitud del usuario, Acompañantes (03) vuelve debajo de Datos del huésped en la columna izquierda. La derecha queda Extras → Pago → Resumen de la reserva, con el resumen al final. En tablet/móvil se respeta Estancia → Huésped → Acompañantes → Extras → Pago → Resumen. Las cinco secciones desplegables siguen abiertas por defecto. El encabezado «Horarios de la estancia» muestra Entrada/Salida con etiquetas y formato de 12 horas: 3:00 p. m. y 12:00 p. m.; refleja también horarios pactados. El modal conserva ancho y aumenta su altura útil, con margen de 12 px arriba/abajo en escritorio y 8 px en móvil; cuerpo desplazable y pie visible.

Compilación con 0 errores y 0 advertencias. Chromium comprueba cinco secciones abiertas, orden de ambas columnas y secuencia móvil, formato inicial y cambio a 4:30 p. m., recálculo con extras, anticipo y acompañante. Doce combinaciones claro/oscuro a 320/390/768/1024/1280/1568 px sin desbordamientos ni errores de página; modal/pie dentro de pantalla. Capturas superior e inferior de escritorio inspeccionadas. Sin reservas guardadas ni repetición de pruebas de negocio para este ajuste visual. Evidencia: `%TEMP%/aurastay-staff-cash-qa/booking-order-results.json` y `booking-order-{top,bottom}-*.png`; comando `node %TEMP%/aurastay-staff-cash-qa.cjs booking-order`. Vista local en 5183; sin commit ni despliegue.

### `NewBookingModal`: secciones abiertas · 15 de diciembre de 2026

A petición del usuario, Horarios, Cupón, Notas, Extras y Acompañantes abren desplegados al iniciar Nueva reserva. Conservan la posibilidad de cerrarlos manualmente sin perder el borrador. Acompañantes sigue debajo de Pago en escritorio, respetando la distribución aprobada. Cupón y notas comparten fila en escritorio aun abiertos; se apilan en móvil. Se conserva la tipografía, los controles y el cálculo. Esta preferencia sustituye los opcionales inicialmente cerrados del apartado 113; las mediciones anteriores de cero scroll no representan el formulario con todo abierto.

Los cinco `details` llevan el atributo nativo `open`. Los cambios posteriores de otros campos conservan la elección manual de cerrar una sección; remontar el formulario vuelve al estado expandido. Se elimina la regla `:has` que apilaba cupón y notas al abrirlos.

Compilación con 0 errores y 0 advertencias. Chromium verifica los cinco desplegables abiertos, campos visibles, recálculo de extras, conservación de notas tras cerrar/abrir y activar anticipo, reapertura del modal con secciones abiertas y Acompañantes debajo de Pago. Doce tamaños/temas a 320/390/768/1024/1280/1568 px sin desbordamiento ni errores de página; sin reservas guardadas. No se repitieron pruebas de negocio para este ajuste de presentación. Capturas `%TEMP%/aurastay-staff-cash-qa/booking-open-*.png`; comando `node %TEMP%/aurastay-staff-cash-qa.cjs booking-open`. Vista en 5183; sin commit ni despliegue.

### `NewBookingModal`: espacio debajo de Pago · 15 de diciembre de 2026

La captura con Pago pendiente confirmó el hueco señalado por el usuario: 178.25 px de diferencia entre los finales de las columnas al abrir y 118.25 px con unidad seleccionada. Se movió Acompañantes de la columna izquierda a la derecha, directamente debajo de Pago, conservando su contenido y estado desplegable. Las diferencias quedan en 15.31 y 44.69 px, respectivamente, sin scroll en ambos casos a 1568×900. El cambio ocupa el espacio señalado y acorta la columna izquierda; no se agregaron campos ni se alteraron cálculos. En móvil se conserva el orden visual anterior.

Compilación con 0 errores y 0 advertencias. Chromium verifica la posición de Acompañantes debajo de Pago, captura sin unidad y con unidad, alta de un acompañante y conservación al activar anticipo. Doce combinaciones de claro/oscuro y 320/390/768/1024/1280/1568 px sin desbordamiento ni errores de página. Capturas inicial y de anticipo inspeccionadas; sin reservas guardadas. Al abrir secciones adicionales y el anticipo puede ser necesario desplazarse. No se repitieron pruebas de negocio para este cambio de ubicación.

### `NewBookingModal`: recorrido compacto · 15 de diciembre de 2026

El usuario aclaró que el problema era el exceso de scroll al crear una reserva. Se conservó el ancho máximo de 1280 px y se equilibraron las columnas: estancia/huésped/acompañantes a la izquierda; resumen/extras/pago a la derecha. Nombre/correo y teléfono/origen comparten filas. Horarios pactados, cupón, notas, acompañantes y extras usan desplegables nativos inicialmente cerrados. Los horarios de la casa siguen visibles en el encabezado; cupón y notas muestran su estado, los extras conservan el número seleccionado. Un cupón inválido muestra «Revisa el código» incluso cerrado. Texto de lectura de 14 px y tamaños de acciones conservados. No se agregó un asistente por pasos ni se alteró la lógica de cotización.

El breakpoint de una columna pasa a 991.98 px. `details`/`summary` conservan interacción nativa por teclado, foco visible y datos del borrador al cerrar. No se duplican campos ni manejadores; el resumen continúa visible y con anuncios de actualización. La captura de cupón permanece ligada a `HasInvalidCoupon`, `Recalculate` y la protección de envío existentes. Los controles desplegables no constituyen pasos ni bloquean la navegación por el formulario.

Compilación con 0 errores y 0 advertencias. Chromium compara la misma reserva con unidad seleccionada y anticipo abierto: a 1568×1004, scroll de 764 a **0 px**; a 1568×900, de 868 a **0 px**; a 1568×768, de 1000 a **128 px** (87.2 % menos). Contenido del formulario de 1571 a 699 px. Medición con opcionales cerrados; desplegarlos o mostrar errores puede requerir desplazamiento. En móvil permanece el scroll necesario de una sola columna. Se comprueban extras y recálculo, acompañantes, horario pactado, cupón inválido y recuperación, aviso con cupón cerrado, notas mediante teclado y conservación del estado. Doce combinaciones claro/oscuro a 320/390/768/1024/1280/1568 px sin desbordamiento ni errores de página. Capturas de escritorio y móvil oscuro inspeccionadas; sin reservas guardadas. Cambio de presentación: no se repitió la suite de negocio; las 45/45 pruebas del apartado 112 son una verificación anterior.

### `NewBookingModal`: selección y distribución · 15 de diciembre de 2026

Pago usa un contenedor con `container-type: inline-size`: desde 380 px interiores, opciones y campos de anticipo/método se distribuyen en dos columnas; debajo se apilan. La adaptación funciona tanto en la barra lateral de escritorio como en el bloque de ancho completo de tablet. Sin cambios de lógica ni validaciones.

Se corrigió el selector de unidad: al abrir sin preset, el navegador mostraba la primera opción aunque el borrador tenía `null`, dejando la cotización vacía. Ahora se inicializa con cadena vacía para mostrar «Selecciona una unidad» y la primera elección dispara el cálculo. Se conservan los presets de Disponibilidad y el motor de precios existente. El resumen indica qué falta y anuncia las actualizaciones; el botón también protege errores de lectura de tarifas.

Modal hasta 1280 px, con secciones independientes de estancia, huésped, acompañantes, extras y pago. Unidad/ocupación separadas de los horarios; etiquetas visibles y lectura de 14 px, total de 20 px. En escritorio el resumen y pago quedan a la derecha; debajo de 1100 px el resumen aparece inmediatamente después de la estancia. Cuerpo desplazable y acciones visibles, superficies uniformes y sin degradados.

Compilación con 0 errores y 0 advertencias; **45/45 pruebas** de cotización, cupones, pagos y horarios. Chromium verifica selección inicial vacía, primera unidad, rango incompleto/completo, tres noches con regla aplicable, cambio de unidad, extras, cupón inválido y recuperación, anticipo y apertura con preset. Doce combinaciones de claro/oscuro a 320/390/768/1024/1280/1568 px sin desbordamientos ni errores de página. Capturas de escritorio, móvil y final del formulario inspeccionadas. No se guardaron reservas.

### `BookingKpiRow.razor` y `BookingKpis.From` · 16 de diciembre de 2026

Las cuatro tarjetas usan `KpiGrid` y `KpiCard` (`docs/technical/common/ui.md`).
Ya no tienen CSS propio. Cada una lleva el desglose de la maqueta v3:

- **Check-ins hoy:** una barra con los que ya llegaron, y en el texto cuántos
  faltan.
- **Confirmadas:** una barra repartida en «por llegar», «en casa» y «por
  confirmar». La cifra grande sigue contando todas las activas, también las
  pendientes de confirmar, como antes. El reparto deja ver esa mezcla.
- **Pendientes de pago:** «sin anticipo» frente a «con pago parcial». La tarjeta
  pide atención solo si hay alguna sin anticipo.
- **Saldo por cobrar:** lo que deben los huéspedes en casa, lo que deben los que
  llegan en 7 días y lo de más adelante. Las tres filas suman la cifra grande.

**`BookingKpis.From(scope, today, checkInsToday, arrivedToday)`** es el único
cálculo de la tira. Lo usa `BookingService`.

- Los campos nuevos son propiedades `init`. El constructor posicional de cuatro
  cifras sigue igual, y no rompe a quien ya lo usaba.
- Los derivados (`ExpectedToday`, `ConfirmedAhead`, `PartiallyPaid`) se recortan
  a cero, y `ArrivedToday` nunca pasa de `CheckInsToday`. Así un dato raro no
  pinta una cifra negativa.
- `BalanceLater` es lo que resta del total. Por eso las tres filas siempre
  cuadran.

**`BookingService.CalculateKpisAsync`** cuenta las llegadas de hoy por estado
(confirmada o en casa) en una sola consulta con `GroupBy`. Antes era un
`CountAsync` y no distinguía entre llegados y pendientes. Lo demás se calcula
sobre la lista que la pantalla ya cargó, sin ir a la base.

### Fechas permitidas para nuevas reservas

`BookingDateRules` exige llegada desde hoy y salida posterior. `BookingService.CreateAsync`
valida antes de consultar disponibilidad o guardar.
`Today` se calcula al consultar para evitar conservar el día anterior en sesiones abiertas.

`TapeChart` recibe `Store.Today`, oculta «Crear reserva aquí» en rangos que empiezan
en el pasado y muestra el motivo. El callback y `Availability.OnCreateHereAsync`
repiten la comprobación; el calendario mensual también oculta y protege su acción.
La consulta histórica sigue disponible. Las acciones para iniciar un bloqueo desde
Disponibilidad también se ocultan y rechazan en fechas pasadas; solo queda el aviso
«No se pueden crear reservas en fechas pasadas». Esto aplica a la cinta y al calendario mensual.

`NewBookingModal` fija el mínimo del calendario en hoy, normaliza presets antiguos
y protege el botón y el envío con `HasInvalidStay`.

Pruebas: `PastBookingTests` cubre rangos pasados, llegada hoy, futuro, salida inválida,
renderizado de la cinta y protección del callback. `BookingCreateSqlTests` comprueba
que una llegada pasada no escribe una reserva. Se aprobaron 43 pruebas relacionadas
en memoria/renderizado y 9 con SQL temporal.

### Bloqueo del alta con cupón inválido

`NewBookingModal.HasInvalidCoupon` impide crear si se escribió un código y no
se resuelve como cupón aplicable. Se comprueba tanto en el botón como al inicio
de `SubmitAsync`, para no convertir silenciosamente un cupón inválido en una
reserva sin descuento. El campo usa `CodeField.UpdateOnInput` para actualizar
la validación al teclear. Si no se escribió cupón, no se añade este bloqueo.

Revisión de `AMOR27` del 7 de diciembre: en dev está activo, con 20 %, mínimo
de una noche, dos usos máximos y vigencia exclusiva del 14 de febrero de 2027.
No existe en UAT. `BookingService.GetCouponsAsync` y `ResolvePromoAsync`
evalúan actualmente la vigencia contra `Today`, no contra la entrada de la
reserva, por lo que hoy no lo ofrecen ni aplican. Se solicitó al usuario
definir si la vigencia corresponde a captura o entrada; todavía no se cambia
esa política ni los datos del cupón.

### El check-in no se da antes del día de llegada · 26 de diciembre de 2026

`BookingDateRules.ArrivalError` lo impide si la llegada es posterior a hoy, y el mensaje dice la fecha. `BookingService.TransitionAsync` lo exige antes del cobro. Llegar tarde sigue permitido. Las reservas que ya estaban en casa no se tocan. Para recibir a alguien un día antes hay que cambiar primero las fechas de su reserva.

`BookingLifecycle.BlockReason` junta los dos motivos, primero el día y después el cobro, y es lo que apaga el botón en `BookingTable` y `BookingDetailPanel`. El detalle enseña los dos avisos.

### Quien solo ve Reservas no tiene botones de cambio · 26 de diciembre de 2026

`BookingTable` y `BookingDetailPanel` reciben `CanEdit`, apagado si nadie lo pone. Sin él no salen «Nueva reserva», confirmar, check-in, check-out, cancelar ni registrar pago; quedan «Ver detalle», el padrón y las consultas. Es solo para no ofrecer lo que se va a negar: el permiso lo sigue exigiendo el servicio con `IEditGuard`. Disponibilidad pasa el mismo valor al panel.

### Requisitos de cobro para check-in y check-out

`BookingPaymentRules` exige saldo liquidado para entrada y para salida (la
misma tolerancia de `0.004m` que `Booking.IsFullyPaid`). Un anticipo no
habilita la entrada. Confirmar o cancelar la reserva conserva sus reglas
existentes.

Hasta el 8 de diciembre de 2026 la entrada exigía además un pago mayor que
cero. Con un cupón del 100 % o de importe fijo igual o mayor que la estancia,
el total es 0 y la reserva nunca habría podido entrar. Basta con que no quede
saldo; lo cubre el caso `(CheckedIn, 0, 0)` de `BookingPaymentRulesTests`.

`BookingDetailPanel` y `BookingTable` deshabilitan la transición bloqueada y
explican el motivo. El detalle mantiene disponible el registro de pago para
reservas confirmadas o en casa y remite a su sección Pagos.

`BookingService.TransitionAsync` vuelve a leer la fila, incluidos saldo, total
y versión, antes de validar el estado y el cobro. Usa los importes persistidos
`PaidAmount` y `TotalAmount`, incluidos cargos posteriores, para impedir que
un estado financiero conservado en el circuito permita una salida indebida.
El rechazo sucede antes de modificar estado, historial o acceso al portal.
No cambia el momento ni el mecanismo del cobro:
la transición no registra pagos automáticamente.

Validación del 7 de diciembre: 61 pruebas de reglas de cobro, render de acciones,
cancelación, reservas y disponibilidad, más las 8 de reservas en SQL.
El recorrido SQL comprueba rechazo sin pago y con anticipo, liquidación desde otra sesión,
cargo posterior a la liquidación y salida únicamente después de pagarlo.
Comprueba también que cada transición válida escribe una sola entrada de historial.

### Formato del importe al registrar pagos

`BookingDetailPanel` usa `CurrencyInput` en lugar de `InputNumber` para el
importe de recepción. Al salir del campo, `3500` se presenta como `$3,500.00`;
el modelo sigue recibiendo `3500m` y conserva sus validaciones de rango.
Los centavos se preservan y los formatos inválidos bloquean el envío mediante
la validación del formulario. No se modifican importes guardados ni servicios.

### Justificación y confirmación de cancelaciones

`BookingCancellationModal` es presentacional y recibe la reserva y una función
de confirmación. Exige un motivo no vacío (hasta 300 caracteres) y una casilla
de afirmación; conserva ambos si el guardado falla y bloquea envíos y cierres
durante la operación. `AppDialog` proporciona el diálogo modal nativo y devuelve
el foco al cerrarlo. Cerrar o volver no llama al servicio.

`Bookings.ApplyTransitionAsync` y `Availability.ApplyTransitionAsync` interceptan
el destino `Cancelled` para abrir ese diálogo. Las otras transiciones mantienen
su flujo. Cada página confirma con `TransitionAsync(..., reason: reason)` y
recarga los datos reales antes de anunciar el resultado.

`IBookingStore.TransitionAsync` recibe `reason` opcional antes del
`CancellationToken`, que va el último como pide la convención de .NET
(CA1068). Codex lo había añadido detrás del token para no tocar llamadas; se
reordenó el 8 de diciembre, cuando todas lo pasaban con nombre. `BookingCancellationRules.RequireReason`
recorta y valida la justificación para cancelaciones válidas. `BookingService` guarda el motivo en
`BookingStatusHistory.Reason`, junto al estado, usuario y fecha en el mismo
`SaveChangesAsync`. Se reutiliza la columna existente de 300 caracteres;
no requiere migración. La afirmación corresponde a la interacción del diálogo.

Validación del 7 de diciembre: 34 pruebas de `BookingCancellationTests`,
`BookingDetailPanelTests` y las de disponibilidad, más las 7 de
`BookingCreateSqlTests`, sobre una base SQL temporal eliminada al terminar.
La prueba SQL comprueba rechazo sin motivo y por exceso de longitud, conservación
del estado tras el rechazo y persistencia del motivo y usuario al cancelar.

### Reservas canceladas y avisos de acciones

`BookingDetailPanel.razor` deshabilita el registro de pagos y sustituye el
enlace de WhatsApp por un botón deshabilitado cuando la reserva está cancelada.
Al recibir la cancelación, descarta el formulario de pago abierto; sus handlers
tampoco abren ni envían el formulario en ese estado. Conserva el historial de pagos.

`Bookings.RegisterPaymentAsync` relee la reserva antes de solicitar el cobro y
rechaza una cancelación detectada desde la apertura del panel, actualizando el
detalle mostrado. Esta comprobación pertenece al flujo de pantalla.

Los avisos de la página se retiran a los siete segundos mediante `Debouncer`;
un aviso nuevo reinicia el plazo y el anterior no puede borrar al siguiente.
El cierre manual sigue disponible y salir de la página cancela el temporizador.
La confirmación de alta en `NewBookingModal` también dura siete segundos;
los errores y avisos de cotización del formulario conservan su tratamiento.

### Puntos en el calendario de Nueva reserva

`Bookings.razor` consulta las reservas al abrir el alta, independientemente de
los filtros de la tabla, y las actualiza después de crear. `NewBookingModal`
envía al navegador únicamente fechas y estado de las reservas pendientes,
confirmadas y en casa, filtradas por la unidad seleccionada cuando la hay.
No se transmiten nombres ni datos de contacto para decorar el calendario.

`NewBookingModal.razor.js` añade un punto por estado presente en cada noche:
amarillo para pendiente, verde para confirmada y azul para en casa. No marca
el día de salida ni reservas canceladas o finalizadas. El hook `onDayCreate`
mantiene los puntos al navegar entre meses y años; el título y la etiqueta
accesible del día explican los estados. Los puntos son informativos y no
cambian la selección del rango ni las validaciones de disponibilidad.

Desde el 8 de diciembre de 2026, `Bookings.LoadCalendarBookingsAsync` consulta
solo las estancias que salen de hoy en adelante: el calendario del alta no
deja elegir fechas pasadas. Antes leía todo el historial.

`NewBookingModal` guarda en `_calendarSynced` la lista, la unidad y
`_formGeneration` que ya pintó, y solo vuelve a llamar a `sync` cuando alguno
cambia. Antes lo hacía en cada render, y con el cupón validándose al teclear,
cada tecla reenviaba la ocupación entera por SignalR. `_formGeneration` cuenta
porque el `Flatpickr` lleva `@key="_formGeneration"`: al cambiar, el selector
es otro y hay que engancharle el hook de nuevo. `sync` devuelve `false` si el
selector aún no existe, y entonces no se marca nada como pintado.

### [`Features/Hospitality/Bookings/BookingDetailPanel.razor`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/BookingDetailPanel.razor)

En `@if (_rendered is { } booking)`:

Panel lateral de detalle.

Se abre y cierra manipulando las clases de Bootstrap desde C#, sin llamar al
JS de Bootstrap: su offcanvas mueve nodos y añade backdrops por su cuenta,
y eso pelea con el diffing de Blazor. Con clases el control es del renderer.

Quien secuencia la animación es OverlayAnimator: pinta primero el estado
cerrado y solo entonces añade .show, que es lo que hace que la transición
tenga de dónde partir. Por eso el panel se dibuja desde _rendered y no
desde el parámetro Booking: al cerrar hay que seguir mostrando el contenido
hasta que termine de salir.

En `<div class="mb-4">`:

── Barra de estado: solo transiciones que la máquina de estados permite ──

En `<h6 class="fw-semibold fs-12 text-muted text-uppercase mb-2">Huésped</h6>`:

── Ficha del huésped ──

En `@if (booking.IsGroup)`:

── Quién se aloja. Solo tiene sentido si viaja más de uno. ──

En `@(booking.MissingGuestNames == 1`:

Dato operativo: en el check-in hay que pedir estos nombres.

En `<button type="button" class="btn btn-sm btn-light w-100" disabled`:

Sin 10 dígitos el enlace wa.me no lleva a ningún sitio.

En `<h6 class="fw-semibold fs-12 text-muted text-uppercase mb-2">Estancia</h6>`:

── Estancia ──

En `<span class="d-block fs-11 @(booking.CheckInTime is null ? "text-muted" : "fw-medium text-primary")">`:

La hora siempre sale, se haya pactado o no: a
recepción le sirve la que vale, no si está
escrita. Lo pactado se distingue en negrita.

En `<h6 class="fw-semibold fs-12 text-muted text-uppercase mb-2">Desglose</h6>`:

── Desglose financiero ──

En `@if (booking.DiscountAmount > 0)`:

El descuento puede no venir de un cupón: la estancia
larga descuenta sola. Sin esto la línea decía
"Cupón  (−0%)" con un importe debajo.

En `<h6 class="fw-semibold fs-12 text-muted text-uppercase mb-2">Pagos</h6>`:

── Pagos ──

En `if (booking.Id != _lastBookingId)`:

Al cambiar de reserva se descarta cualquier formulario a medio llenar.

En `await HideAsync();`:

El padre cerró el panel por su cuenta (p. ej. al abrir el modal).

En `_paymentDraft = new PaymentDraft { Amount = Math.Round(Booking?.Balance ?? 0m, 2) };`:

Se precarga el saldo pendiente: en recepción lo normal es liquidar.

En `await HideAsync();`:

Primero la animación de salida; el padre solo pone Booking a null
cuando el panel ya está fuera de pantalla.

### [`Features/Hospitality/Bookings/BookingFilterBar.razor`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/BookingFilterBar.razor)

En `<div class="card custom-card mb-3">`:

Barra de filtros. No guarda estado propio: lee el filtro del padre y emite uno nuevo.

En `<div class="col-xl-3 col-lg-4 col-md-6">`:

Un solo control de rango: el tema ya trae Flatpickr y evita
el datepicker nativo, que cambia de aspecto en cada navegador.

En `<div class="col-xl-3 col-lg-4 col-md-6">`:

Buscador

En `<div class="col-xl-2 col-lg-3 col-md-6">`:

Rango de fechas

En `<div class="col-xl-2 col-lg-3 col-md-6">`:

Estado

En `<div class="col-xl-2 col-lg-3 col-md-6">`:

Origen

En `<div class="col-xl-2 col-lg-3 col-md-6">`:

Unidad

En `if (isCustom && !_wasCustom)`:

Las opciones se arman solo al entrar en "Personalizado". Flatpickr las
lee al inicializarse, así que rehacerlas en cada render no cambiaría
nada en pantalla y sí generaría diffs de parámetros inútiles.

En `private Task OnSearchChanged(string? search) =>`:

El campo ya entrega el texto saneado; aquí solo se propaga el filtro.

En `var next = Filter with { Preset = preset };`:

Al entrar en "Personalizado" se precargan unas fechas razonables
para que la tabla no quede vacía mientras el usuario elige.

En `_ = InvokeAsync(async () =>`:

OnChange es un Action, no un EventCallback: hay que volver al
contexto del circuito a mano para emitir y redibujar.

### [`Features/Hospitality/Bookings/BookingKpiRow.razor`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/BookingKpiRow.razor)

Tira de 4 indicadores con `KpiCard`. Es solo presentación: recibe el record ya
calculado, y el desglose sale de sus propiedades derivadas.

### [`Features/Hospitality/Bookings/BookingSourceBadge.razor`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/BookingSourceBadge.razor)

En `<span class="badge @Source.BadgeClass() fs-10 fw-medium">`:

Badge de origen del canal (Web, Booking, Airbnb, Manual).

### [`Features/Hospitality/Bookings/BookingStatusPill.razor`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/BookingStatusPill.razor)

En `<span class="badge @Status.PillClass() @CssClass">`:

Pill semántica de estado. Componente propio para que tabla y panel no dupliquen el markup.

### [`Features/Hospitality/Bookings/BookingTable.razor`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/BookingTable.razor)

En `<div class="card custom-card">`:

Tabla principal de reservaciones. Presentacional + paginación local.

En `private IEnumerable<RowAction?> ActionsFor(Booking booking) =>`:

El detalle y las transiciones que permite el estado: como mucho tres,
así que van como botones. Cancelar es rojo; el resto avanza la reserva.

En `var signature = HashCode.Combine(Bookings.Count, Bookings.Count > 0 ? Bookings[0].Id : Guid.Empty);`:

Si cambió el resultado del filtro, volvemos a la primera página:
quedarse en la 4 de un listado que ahora tiene 1 confunde al usuario.

### [`Features/Hospitality/Bookings/Bookings.razor`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/Bookings.razor)

En `<PageTitle>Reservaciones · AuraStay</PageTitle>`:

Vista de Reservaciones (Features/Hospitality/Bookings).

Esta página es el único punto que habla con el store; los componentes hijos
son presentacionales y se comunican hacia arriba con EventCallback. Por eso
pasar del mock a la base de datos solo cambió este archivo: se inyecta
IBookingStore y detrás está BookingService, que lee y escribe en SQL Server.

Lo que sí cambió de forma: los catálogos (unidades y extras) ya no son
propiedades del store, porque leerlos es una consulta. Se cargan una vez al
entrar y se guardan en campos.

En `<button type="button" class="btn btn-light btn-sm" disabled="@_exporting"`:

Lo que está en casa y lo que va a llegar, con teléfono y saldo:
para atender con una hoja de cálculo si el sistema se cae.

En `<div class="page-header-breadcrumb mb-3">`:

Start::page-header

En `private bool WhatsAppEnabled { get; set; } = true;`:

Era un `const true` a la espera del módulo CMS. Ya no espera a nada: la columna está en `core.Properties` desde la migración inicial y la pantalla de Propiedad la escribe.

En `private IReadOnlyList<Unit> _units = [];`:

Catálogos: se leen una vez al entrar. No cambian mientras la pantalla
está abierta, y volver a consultarlos en cada recarga de la tabla serían
dos consultas más por cada cambio de filtro.

En `[SupplyParameterFromQuery(Name = "nueva")]`:

Lo que manda el motor de precios al pulsar «Crear reserva con esta
cotizacion». Son parametros de consulta y no estado compartido: la
pantalla sigue funcionando igual si se llega a ella sin ninguno, y el
enlace se puede pegar en un chat.

En `_depositRate = await Store.GetDepositRateAsync();`:

Ajustes de la propiedad. Se leen una vez al entrar, como los
catálogos: los cambia la pantalla de Propiedad, y esa navegación
vuelve a pasar por aquí.

En `private void ApplyQueryPreset()`:

Solo se hace caso a la unidad si existe en el catalogo, y a las fechas si las dos se entienden y la salida es posterior. Un enlace viejo o manipulado abre el modal con los valores por defecto en vez de con una estancia imposible.

En `_loading = false;`:

Si la reserva abierta ya no entra en el filtro, se mantiene abierta:
cerrarla de golpe mientras recepción la está leyendo sería peor.

En `private IReadOnlyList<BookingServiceCharge> _serviceCharges = [];`:

El panel y el modal son excluyentes: dos overlays a la vez dejan dos
backdrops apilados y recepción no sabe cuál está respondiendo.

En `Toasts.Error("Esa reserva ya no existe.");`:

Desapareció entre que se pintó la tabla y se pulsó el botón.

En `if (_selected?.Id == updated.Id)`:

El panel abierto debe reflejar el nuevo estado, no el que tenía al abrirse.

En `if (updated.Status == args.Target)`:

El store devuelve la reserva SIN CAMBIOS cuando la máquina de estados
no permite la transición, o cuando otra sesión se adelantó. Anunciar
el estado nuevo en ese caso sería mentir sobre lo que está guardado.

En `private async Task<NewBookingModal.CreateOutcome> CreateBookingAsync(`:

El modal se queda abierto a propósito, bien o mal: en recepción se dan de alta varias reservas seguidas, y si falla hay que corregir lo escrito, no volver a escribirlo. Por eso el mensaje se devuelve en vez de salir como aviso breve: se lee junto a lo que hay que corregir.

En `return NewBookingModal.CreateOutcome.QuoteOutdated(ex);`:

Antes que la genérica: el modal necesita saber qué cambió para
volver a cotizar, no solo el texto.

En `return NewBookingModal.CreateOutcome.Failed(ex.Message);`:

Aquí caen las negativas del servicio: unidad ocupada o bloqueada,
sesión sin propiedad, folio duplicado.

En `await ReloadAsync();`:

La tabla de detrás se refresca aunque el modal siga encima: al
cerrarlo, lo recién creado ya está en su sitio.

### [`Features/Hospitality/Bookings/Models/ActiveBookingRow.cs`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/Models/ActiveBookingRow.cs)

#### `ActiveBookingRow`


El estado es el del dominio y no el `BookingStatus` de la vista: el padrón se arma directo de la base.

### [`Features/Hospitality/Bookings/Models/Booking.cs`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/Models/Booking.cs)

#### `BookingServiceCharge`


**Parámetro `Code`:** El folio del pedido: `SRV-0012`.

**Parámetro `Summary`:** Lo que se consumió: `2× Desayuno continental`.

**Parámetro `Paid`:** Si se cobró al entregar. Entonces el importe está también en los cobros, y el saldo no se mueve.

No se llena en las listas, solo al abrir una reserva: pedirlo en cada consulta de tabla sería un recorrido más de líneas para una columna que la tabla no enseña. Lo trae `BookingService.GetServiceChargesAsync`.

#### `Unit`


**Parámetro `MaxAdults`:** Capacidad en adultos. Es el tope de venta, no la ocupación.

**Parámetro `MaxChildren`:** Plazas extra para menores (sofá cama, cuna).

#### `Booking.GuestName`


Huésped

#### `Booking.UnitName`


Unidad y estancia

#### `Booking.HouseTimes`


Viaja con la reserva en vez de leerse donde se pinta: la fila sabe de qué propiedad es y la vista no, y una pantalla que tuviera que ir a buscarlo acabaría con una hora inventada por defecto en cada sitio que se olvidara.

#### `Booking.RatePerNight`


Importes

Ninguno es `required`, y es deliberado: los pone todos de una vez
BookingPricing.WithQuote, que es el único traslado de una cotización a
una reserva. Exigir uno solo en el inicializador invitaría justo a lo
contrario -repartir el dinero entre varias asignaciones sueltas-, que es
como se perdió el descuento por estancia larga.

#### `Booking.LongStayPercent`


Hoy es el 8 % por estancia de 7 noches o más que aplica `BookingQuoteEngine`. Está aparte de `CouponPercent` porque la etiqueta de la vista nombra el cupón y este descuento no tiene cupón que nombrar; y existe porque sin él el modal cotizaba un total y la reserva guardaba otro: el borrador solo llevaba el porcentaje del cupón y el de estancia larga se perdía por el camino.

#### `Booking.NightRates`


Solo la usa el alta: `BookingService` escribe una fila de `core.BookingNightlyRates` por cada una y comprueba antes que las reglas sigan diciendo lo mismo. Las reservas leídas de la base no la cargan.

#### `Booking.Nights`

#### `Booking.RoomSubtotal`


**Se puede fijar, y si no se fija se deriva** de tarifa x noches. La derivación es la que había y sigue valiendo para el caso plano; lo que no puede es representar un subtotal que no sea múltiplo exacto de una tarifa de dos decimales. Siete noches de 12.750,00 con recargo de fin de semana dan 1.821,43 por noche, y multiplicar otra vez devuelve 12.750,01.

Ese céntimo importa desde que esto se escribe en `core.Bookings`: el modal cotizaba una cifra y la reserva guardaba otra. Quien conoce el subtotal de verdad lo pone —el motor de tarifas al cotizar, la fila al leerla— y `RatePerNight` queda como lo que es, el promedio que se enseña.

#### `Booking.ServicesTotal`


Es `Bookings.ServicesAmount`, y **entra en `Total`**: lo que el huésped consumió durante la estancia se paga igual que la habitación. Al cotizar una reserva nueva es cero, porque todavía no ha pedido nada.  No lleva impuesto encima: los precios del catálogo de servicios son los que se le enseñan al huésped en el portal, ya finales. El día que los servicios se coticen con impuesto aparte, esto se parte en base e impuesto como el alojamiento.

### [`Features/Hospitality/Bookings/Models/BookingFilter.cs`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/Models/BookingFilter.cs)

#### `BookingFilter.ResolveRange()`

En `DateRangePreset.ThisWeek => StartOfWeek(today) is var monday`:

Semana de lunes a domingo.

#### `BookingFilter.StartOfWeek()`

En `var delta = ((int)date.DayOfWeek + 6) % 7;`:

lunes = 0

### [`Features/Hospitality/Bookings/Models/Coupon.cs`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/Models/Coupon.cs)

#### `Coupon`


Es el cupón **ya filtrado**: activo, en vigencia y con usos disponibles. El modal no vuelve a comprobar nada, porque no puede: la vigencia y el contador viven en `core.PromoCodes` y solo el store los ve. Lo que no esté en esta lista no se ofrece.

**Solo porcentajes.** La base admite cupones de importe fijo, pero la cotización aplica porcentajes sobre el alojamiento, así que un cupón de importe fijo no se puede cotizar y por eso no llega hasta aquí. Ofrecerlo y cotizarlo a cero sería prometer un descuento que no se descuenta.

**Parámetro `Code`:** El código tal y como está escrito en la base.

**Parámetro `Percent`:** Descuento sobre el alojamiento, en porcentaje (`20m` = 20 %).

**Parámetro `MinNights`:** Noches mínimas para que aplique; `0` si no hay mínimo.

### [`Features/Hospitality/Bookings/Models/StayTimes.cs`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/Models/StayTimes.cs)

#### `StayTimes`


Es la política de la propiedad, no un dato de la reserva. Una reserva solo guarda hora propia cuando se pactó una excepción —un check-in a las 11 para un vuelo que llega de madrugada—, y mientras no la haya, la que vale es esta.

La salida puede ser **anterior** a la entrada en el reloj (11:00 frente a 15:00) y eso es lo normal, no un error: son días distintos. Por eso aquí no hay ninguna validación de orden.

#### `StayTimes.Fallback`


Existe para que un modelo a medio construir no tenga que decidir una hora por su cuenta, y 15:00 / 11:00 es lo que usa medio sector. No es una configuración: lo que manda es lo que esté en `core.Properties`, y esto solo se ve si alguien pinta una reserva sin pasar por el store.

### [`Features/Hospitality/Bookings/NewBookingModal.razor`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/NewBookingModal.razor)

En `@if (_overlay.IsMounted)`:

Alta asistida en recepción, en 2 columnas.

La columna derecha nunca es editable: el total lo calcula BookingQuoteEngine
con las reglas de tarifa de la propiedad, el mismo criterio que el simulador
de tarifas. Recepción elige qué vender, no cuánto cuesta.

Las fechas usan el calendario del tema (Flatpickr) en modo rango: en un hotel
se piensa en estancias, no en dos fechas sueltas.

En `<Flatpickr id="nb-stay" class="form-control"`:

La clave cambia al limpiar: Flatpickr guarda su rango
por dentro y sin remontar seguiría enseñando el de la
reserva anterior.

En `@if (_draft.CheckIn is { } inDate && _draft.CheckOut is { } outDate)`:

Las noches salen de las fechas (_draft.Nights), no de la
cotización: el resumen aún no existe si falta la unidad.

En `<div class="col-sm-3">`:

Las horas arrancan con las de la casa y solo se guardan si se
cambian: una copia de la hora estándar en cada fila haría
indistinguible un check-in temprano negociado de uno heredado.

En `<div class="col-sm-3">`:

No son InputNumber: el max del HTML no frena nada al teclear
-se podía escribir 2343298792- y solo saltaba al enviar. Aquí
el recorte ocurre en la tecla, y la clave cambia para que el
campo se repinte cuando lo que vale no es lo que se tecleó.

En `@if (_draft.GuestCount > 1)`:

── Acompañantes: quién más entra, aparte del titular ──

En `<div class="@(_draft.Companions.Count > 4 ? "overflow-y-auto pe-1 mb-2" : "mb-2")"`:

La lista crece con cada acompañante; sin un alto máximo,
el modal se estira y los botones se van de la pantalla.

En `<TextField class="form-control" IsPersonName="true" MaxChars="80"`:

Mismo saneado que el nombre del titular.

En `<InputFile id="nb-companion-sheet" class="d-none"`:

A partir de tres dígitos de ocupación, añadir de uno en
uno deja de ser una opción razonable: el botón se cambia
por la subida, no se ponen los dos.

En `@if (ResolvedCoupon is { } coupon)`:

El catálogo llega del store ya filtrado por vigencia y
usos, así que lo que aquí se acepta es exactamente lo
que el alta va a admitir.

En `@foreach (var group in RuledNights.GroupBy(n => (n.RuleName, n.Rate)))`:

Por qué el promedio no es la tarifa base: qué regla puso cada precio.

En `<ValidationMessage For="() => _draft.DepositAmount" class="text-danger fs-11" />`:

El propio InputNumber rechaza lo que no es un número y
ese mensaje lo pone Blazor en inglés; se traduce aquí
porque es lo que ve recepción.

En `@if (_outcome is { } outcome)`:

El hueco que queda bajo el pago. El mensaje vive aquí y no en la
cinta de la página porque el modal se queda abierto: una cinta
detrás del backdrop no la lee nadie.

En `[Parameter]`:

Llega por parámetro y no se calcula aquí: era un `0.3m` escrito a mano que coincidía con el `30.00` de `core.Properties` por casualidad. Mientras fue así, cambiar el porcentaje en la base no cambiaba el anticipo que se le propone a recepción, y nada lo delataba porque los dos números eran el mismo.

En `[Parameter]`:

Es un `Func<>` y no un `EventCallback` precisamente por eso: un EventCallback no devuelve nada, y el modal necesita saber si la reserva entró para enseñar el mensaje y limpiarse. A cambio, Blazor no redibuja solo después de invocarlo —el mismo detalle que ya mordió en `Availability.razor`—, así que quien lo llama hace su propio `StateHasChanged`.

En `private LongStayPolicy _longStay = LongStayPolicy.None;`:

El que administra quien opera, en la pantalla de Propiedad.

En `if (!_overlay.IsMounted)`:

Cada apertura empieza de cero: un modal que recuerda el intento
anterior es una fuente clásica de reservas duplicadas.

En `await LoadPricingAsync();`:

Reglas e impuesto se releen en cada apertura: una temporada
creada hace un minuto tiene que cotizar ya.

En `var checkIn = preset?.CheckIn ?? today;`:

Si viene preset, manda; si no, dos noches desde hoy.

En `_stayOptions = new FlatpickrOptions`:

El calendario se monta con estas opciones; como el modal se desmonta
al cerrarse, cada apertura crea una instancia limpia de Flatpickr.

En `MinDate = new DateTimeOffset((checkIn < today ? checkIn : today).ToDateTime(TimeOnly.MinValue)),`:

El mínimo es hoy salvo que el preset apunte antes: bloquear la
fecha que la propia vista acaba de ofrecer sería absurdo.

En `StateHasChanged();`:

OnChange es un Action, no un EventCallback: Blazor no redibuja solo.

En `private static TimeOnly? ReadAgreedTime(ChangeEventArgs e, TimeOnly house)`:

Volver a poner la hora de la casa equivale a no pactar ninguna, así que devuelve `null` en vez de una copia: la fila solo debe decir «pactado» cuando de verdad se pactó algo.

En `private void TypeOccupancy(ChangeEventArgs e, bool adults)`:

El suelo no se aplica aquí a propósito. Subir un 0 a 1 en mitad de la escritura impediría teclear «05»; de eso se encarga `SettleOccupancy` al salir del campo.

En `return;`:

Campo vacío a media edición: no se toca el modelo, y al salir se
repinta con lo que había.

En `_occupancyGeneration++;`:

El campo pudo quedarse vacío sin que el modelo cambiara; repintarlo
es lo que devuelve el número a la vista.

En `private async Task LoadCompanionSheetAsync(InputFileChangeEventArgs e)`:

Sustituye la lista en vez de añadirse a ella: subir dos veces el mismo fichero por no estar seguro de que entró es lo normal, y duplicar a ciento treinta personas por eso sería peor que volver a subirlo.

En `_draft.Companions.Clear();`:

Se vacía antes de leer: la capacidad que se pasa al lector tiene
que ser la de la reserva entera, no la que quede tras la subida
anterior.

En `_sheetNotice = CreateOutcome.Failed(ex.Message);`:

Lo que el lector no pudo entender, con su mensaje ya en español.

En `if (_draft.RegisterDeposit && _quote.IsValid)`:

El anticipo sugerido sale de la propiedad, no de una constante.

En `private int _addonGeneration;`:

Mismo motivo que `_occupancyGeneration`, y hace falta también con `@bind:set`: si el recorte devuelve el valor que ya había —la cantidad en 1 y alguien teclea `0`— el modelo no cambia, Blazor no ve nada que repintar y la caja se queda con el cero escrito. Quedaría un extra que la pantalla dice que va 0 veces y el total cobra una.

En `GuestName = InputSanitizer.PersonName(_draft.GuestName, 80)!,`:

Último saneado antes de persistir. Los campos ya limpian al perder
el foco, pero esto no depende de que el usuario pase por ellos:
un valor restaurado, pegado o inyectado llega igual de limpio.

En `.WithQuote(_quote, ResolvedCoupon, _taxRate);`:

Todo el dinero lo pone WithQuote, de una vez y en un solo sitio.
Repartirlo entre varias asignaciones aquí es como se perdió el
descuento por estancia larga: el campo que falta no da error.

En `StateHasChanged();`:

OnCreate es un Func<>, no un EventCallback: nadie redibuja por
nosotros.

En `public sealed record CreateOutcome(bool Ok, string Message)`:

**Parámetro `Ok`:** Cierto si salió bien; decide color e icono.

**Parámetro `Message`:** Texto ya en español, listo para pintar.

En `public QuoteChange QuoteChanges { get; init; }`:

Lo que permite al modal volver a cotizar (con `BookingService.GetQuoteInputsAsync`) sin comparar el texto del mensaje.

En `_draft.DepositAmount = deposit;`:

La recuperación de tarifas conserva también el anticipo capturado.

En `if (Companions.Count > GuestCount - 1)`:

El titular ocupa una plaza, así que los acompañantes nunca pueden
ser tantos como la ocupación declarada. Al revés sí: la lista
puede estar incompleta y pedirse en el check-in.

### [`Features/Hospitality/Bookings/Services/ActiveBookingsExport.cs`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/ActiveBookingsExport.cs)

#### `ActiveBookingsExport`


**Datos reales, contra SQL Server.** Nació en la pantalla de continuidad, que se retiró; el padrón se quedó aquí, junto a las reservas. La hoja del día impresa es `ReportingService.DaySheetAsync`.

**El aislamiento no está aquí.** `core.Bookings`, `core.Units` y `core.Guests` llevan filtro global por propiedad, así que ninguna lectura nombra `PropertyId`. Solo se pide para las horas de la casa, y `core.Properties` no tiene filtro.

#### `ActiveBookingsExport.ActiveBookingsAsync()`


Es el padrón para llevarse en una hoja de cálculo antes de un corte. Fuera lo cancelado y lo ya cerrado.

#### `ActiveBookingsExport.BuildCsv()`


Punto y coma y números en cultura invariante, como el CSV de Pagos: en un Excel en español la coma es el separador decimal.

Un texto que empieza por `=`, `+`, `-` o `@` lleva un apóstrofo delante: Excel lo tomaría por una fórmula, y el nombre o la nota de una reserva que llega de una OTA no es de fiar. El teléfono no pasa por ahí: lo arma este servicio con dígitos guardados limpios.

#### `ActiveBookingsExport.MovementOn()`


Una estancia de un día para otro que llega y sale el mismo día no existe (`CheckOut > CheckIn`), así que llegar gana sin ambigüedad.

### [`Features/Hospitality/Bookings/Services/BookingLifecycle.cs`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/BookingLifecycle.cs)

#### `BookingLifecycle.AllowedFrom()`

En `BookingStatus.CheckedOut => [],`:

Estados terminales.

### [`Features/Hospitality/Bookings/Services/BookingMapping.cs`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/BookingMapping.cs)

#### `BookingMapping`


**Estática y pura a propósito.** Es la pieza con más reglas del slice y la que más fácil es equivocar, así que no depende de `DbContext`, de una sesión ni de la hora: se le dan filas y devuelve modelos, y por eso se puede probar entera sin base de datos.

Los enums del slice y los del dominio son **listas distintas que coinciden**, no la misma lista con dos nombres. Se traducen con un `switch` exhaustivo que lanza en el caso que falta, igual que hace la semilla: una conversión por nombre acertaría hoy y fallaría en silencio el día que una de las dos crezca.

#### `BookingMapping.ToModel()`


**Esta dirección pierde información**, y no hay forma de que no la pierda: hay cinco proveedores y cuatro métodos, así que Stripe y Mercado Pago caen los dos en «pasarela en línea». El folio de la pantalla dice cómo se cobró, que es lo que recepción necesita; con qué pasarela se cobró sigue estando en la fila, que es donde lo buscará contabilidad.


**Lanza `InvalidOperationException`:** Si no se cargó la categoría.


**Parámetro `row`:** La fila, con `Unit`, `Guest` y colecciones incluidas.

**Parámetro `promo`:** El cupón que se aplicó, o `null`. No es una navegación de `Booking`, así que lo resuelve quien consulta.

**Parámetro `taxRate`:** Impuesto de la propiedad en tanto por uno (`0.16m`), no en porcentaje.

**Parámetro `houseTimes`:** Horario estándar de la propiedad, para resolver las reservas que no pactaron hora. Opcional solo para las pruebas: quien lee de la base lo pasa siempre, y omitirlo cae en `StayTimes.Fallback`.

En `GuestName = FullName(row.Guest),`:

Una reserva sin huésped es legítima: entró por iCal sin datos.
La pantalla tiene que poder pintarla igual.

En `GuestNotes = row.SpecialRequests,`:

La nota de la reserva, no la del huésped: la primera es de esta
estancia y la segunda es del historial de la persona.

En `RatePerNight = nights > 0 ? Math.Round(row.SubtotalAmount / nights, 2) : 0m,`:

El alojamiento es el que está escrito, y la tarifa por noche es
el promedio que se enseña al lado. No al revés: derivar el
subtotal de la tarifa redondeada pierde céntimos cuando las
noches no valen lo mismo -una regla de tarifa que solo pega el
sábado-, y el folio dejaría de sumar lo que dice la fila.

En `ServicesTotal = row.ServicesAmount,`:

Lo que se pidió durante la estancia. Va en el total porque está
en el total de la fila: lo escribió la entrega del pedido.

En `.Where(p => p.Status == D.PaymentStatus.Succeeded && p.PaymentType != D.PaymentType.Refund)`:

Solo lo cobrado y no devuelto. Un reembolso es una fila con
importe positivo y tipo `refund`: sumarlo como cobro diría
que la reserva está pagada justo cuando se devolvió el
dinero.

#### `BookingMapping.ToEntity()`

En `PaymentMethod.OnlineGateway => D.PaymentProvider.Stripe,`:

La pasarela de la demo es Stripe; el día que haya dos, esto sale del
propio movimiento y no de una suposición.

#### `BookingMapping.CouponPercent()`


Con un cupón de porcentaje es el porcentaje del cupón, y sale limpio para la etiqueta «−10 %». Con uno de importe fijo no hay porcentaje que mostrar, así que se deduce de los importes: el modelo no sabe de descuentos fijos, y lo que no puede pasar es que la pantalla se coma un descuento que el huésped sí tuvo.

En `{ Type: D.DiscountType.Fixed } => DerivedPercent(row),`:

Cupón de importe fijo: el descuento sí viene del cupón, así que va
en su cubo aunque el porcentaje haya que deducirlo.

En `_ => 0m`:

Sin cupón, lo que haya descontado NO es del cupón.

#### `BookingMapping.OtherDiscountPercent()`


La fila guarda un único `DiscountAmount` y no su desglose, así que con cupón de porcentaje lo que sobra por encima del cupón es todo lo demás. Se devuelve aparte para que el total de la vista cuadre con el guardado aunque la etiqueta del cupón solo pueda nombrar su parte.

En `if (promo is { Type: D.DiscountType.Fixed })`:

Con cupón de importe fijo, todo el descuento ya se le atribuyó al
cupón: no queda resto que repartir.

En `var resto = DerivedPercent(row) - (promo?.Value ?? 0m);`:

Sin cupón, el descuento entero es de aquí. Con cupón de porcentaje,
solo lo que sobre por encima del suyo.

#### `BookingMapping.Reconcile()`


**Devuelve:** `null` si cuadra al céntimo; la lista de diferencias si no.

El modelo de la pantalla **recalcula** el folio a partir de tarifa, noches, extras, descuento e impuesto; la fila lo tiene ya sumado, y es la fila la que vale. Mientras las dos cuentas coincidan da igual cuál se mire. Esto existe para saber *cuándo dejan de coincidir*, que es el día que una regla de tarifa cobre distinto cada noche o entre un descuento que el modelo no sepa representar.

Avisa y no lanza: una diferencia de un céntimo no es motivo para dejar a recepción sin pantalla, pero sí para que quede escrito en el log con el código de la reserva.

#### `BookingMapping.SplitPersonName()`


Misma regla que usa la semilla, y por eso vive aquí y no duplicada en las dos: un huésped dado de alta desde el panel tiene que quedar partido igual que uno sembrado, o el mismo correo produciría dos filas distintas según por dónde entró.

### [`Features/Hospitality/Bookings/Models/BookingCodeFormat.cs`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/Models/BookingCodeFormat.cs)

La nomenclatura del negocio: sus letras y si el código lleva el año. Sustituye al prefijo `AUR` que estaba fijo en `BookingMapping`. Se elige en Propiedad › Identidad.

#### `BookingCodeFormat.NextNumber()`

Un código que no termine en número cuenta como 0: así una fila importada con otro formato no bloquea el alta siguiente. Por lo mismo, al pasar a «sin año», `AUR-2026-0167` no cuenta para la serie `AUR-`, que empieza en `AUR-0001`.

#### `BookingCodeFormat.Reserved`

Las letras que ya encabezan otros códigos. Si un módulo nuevo estrena un prefijo de 2 a 5 caracteres, se añade aquí. Los de caja (`T-`, `X-`, `Z-`) no hacen falta: el mínimo son dos.

#### `BookingCodeFormat.Suggest()`

Si la última palabra no sirve (una sola letra o reservada) prueba con las anteriores, luego con el nombre entero y al final `RES`. La usan el botón «Generar» y `--setup`.

### [`Features/Hospitality/Bookings/Services/BookingCodeHint.cs`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/BookingCodeHint.cs)

Solo sirve para los textos de ayuda de los buscadores. `MainLayout` la llena y la reparte en cascada; Propiedad la cambia al guardar. Si no se puede leer, el buscador sale sin ejemplo: no es motivo para cortar la pantalla. Otra pestaña abierta la ve al recargar.

### [`tests/Support/Fixtures/BookingSeed.cs`](../../../tests/AuraStay.Tests/Support/Fixtures/BookingSeed.cs)

Datos de la base temporal de las pruebas: los escribe `DatabaseSeeder` y la aplicación no los usa.

#### `BookingSeed.BuildUnits()`

En `new("Cabaña Marea",   "Cabaña frente al mar", 2400m, 2, 1),`:

nombre            categoría                 tarifa  ad  ni

#### `BookingSeed.BuildBookings()`

En `var rng = new Random(20261124);`:

Semilla fija: el dataset es idéntico en cada arranque.

En `BookingSource[] sourceCycle =`:

Patrón fijo de canales. Se recorre cíclicamente en vez de sortearlo:
con muestreo aleatorio salían rachas largas del mismo origen y la
tabla parecía rota. Proporción resultante ≈ 35% web, 25% Booking,
20% Airbnb, 20% manual.

En `var windowStart = today.AddDays(-60);`:

Ocupación secuencial por unidad: se avanza un cursor por el calendario
dejando huecos. Garantiza densidad y, por construcción, que ninguna
unidad se solape consigo misma.

En `var cursor = windowStart.AddDays(rng.Next(0, 6));`:

Arranque escalonado para que las unidades no cambien de huésped el mismo día.

En `GuestPhone = NationalNumber(phoneCountry, rng),`:

Dígitos pelados del número nacional; la lada va en el país.
El "+52 55 1234 5678" lo arma Booking.PhoneDisplay.

En `cursor = checkOut.AddDays(rng.Next(0, 7));`:

Hueco entre estancias: 0 = back-to-back, que es lo que
genera trabajo real de housekeeping.

En `return bookings`:

Orden estable por fecha, para que los códigos no salgan a saltos en la tabla.

#### `BookingSeed.BuildPayments()`

En `BookingStatus.CheckedOut =>`:

Liquidada al salir.

En `BookingStatus.CheckedIn => rng.NextDouble() < 0.7`:

En casa: casi siempre liquidado al hacer check-in.

En `BookingStatus.Confirmed => rng.NextDouble() < 0.75`:

Confirmada: anticipo del 30% en la mayoría.

En `_ => []`:

Pendiente: sin cobrar.

#### `BookingSeed.NationalNumber()`

En `digits[0] = (char)("1"[0] + rng.Next(0, 9));`:

El primero nunca es 0: ningún plan nacional empieza así.

#### `BookingSeed.BuildCompanions()`


No siempre se llena del todo: en la realidad recepción captura los nombres a cuentagotas, y la vista tiene que saber mostrar una lista incompleta ("faltan N nombres"). Los menores heredan el apellido del titular, que es lo que pasa cuando viaja una familia.

En `var slots = adults + children - 1;`:

el titular ya ocupa uno

En `if (rng.NextDouble() < 0.20)`:

Una de cada cinco reservas llega sin ningún acompañante capturado.

En `var captured = rng.NextDouble() < 0.30`:

A veces solo se tiene parte de la lista.

En `var lastName = isChild || rng.NextDouble() < 0.6`:

El menor comparte apellido con el titular; el adulto no siempre.

### [`Features/Hospitality/Bookings/Services/BookingPricing.cs`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/BookingPricing.cs)

#### `BookingPricing`


Son dos cuentas distintas que tienen que dar lo mismo: el motor cotiza noche a noche para el modal, y `Booking` recalcula el folio a partir de tarifa, noches y porcentajes. Mientras los datos vivían en memoria, que no coincidieran solo despintaba una pantalla. Desde que `BookingService` escribe esos importes en `core.Bookings`, la diferencia es lo que se le cobra al huésped.

Por eso el traslado está aquí y no escrito a mano dentro del modal: es un método que la prueba puede llamar. Comprobarlo con una copia del constructor del modal no probaría nada, porque el día que al modal se le olvide un campo la copia seguiría en verde.

#### `BookingPricing.WithQuote()`


**Parámetro `draft`:** La reserva con todo lo demás ya puesto.

**Parámetro `quote`:** Lo que el motor cotizó y el usuario aceptó.

**Parámetro `coupon`:** El cupón ya resuelto contra la base, o `null` si no se aplicó ninguno. Aquí no se decide si vale: eso lo sabe el store, que es quien ve la vigencia y los usos.

**Parámetro `taxRate`:** El impuesto con el que se cotizó, en fracción. Viaja con la cotización porque `Booking.Taxes` se recalcula con él: si la reserva se quedara con su 16 % por defecto y la propiedad cobrara otro, el modal y el folio guardado no valdrían lo mismo.

En `RoomSubtotal = quote.RoomSubtotal,`:

El subtotal del motor, no el que saldría de multiplicar la
tarifa promedio: con recargo de fin de semana los dos difieren
en céntimos, y el que vale es el que se le enseñó al huésped.

En `LongStayPercent = quote.LongStayPercent,`:

El descuento por estancia larga viaja aparte del cupón porque no
tiene cupón que lo nombre. Sin él, la cotización que se acaba de
aceptar y la reserva que se guarda no valen lo mismo.

En `NightRates = quote.NightRates,`:

Lo que se cobra cada noche y qué regla lo puso. Sin esto la
reserva guardaba la tarifa promedio en todas las noches con
«Tarifa Base», aunque una temporada hubiera fijado el precio.

### [`Features/Hospitality/Bookings/Services/BookingQuoteEngine.cs`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/BookingQuoteEngine.cs)

#### `QuotedNight`


**Parámetro `RuleName`:** El nombre de la regla ganadora, o `BookingQuoteEngine.BaseRateName` si ninguna aplicaba. Va a `core.BookingNightlyRates.AppliedRuleName`.

#### `LongStayPolicy`


Lo administra quien opera la propiedad, en la pantalla de Propiedad (`core.Properties.LongStayMinNights` y `LongStayPercent`). Porcentaje 0 = apagado.

#### `BookingQuoteEngine`


Sustituye a `PricingEngineMock`, que cobraba un `+25 %` fijo los viernes y sábados y no miraba `core.RateRules`: para la misma estancia el simulador de tarifas decía un precio y el alta guardaba otro, y cambiar una regla no cambiaba lo que se cobraba.

**Cada noche la resuelve `PricingSimulator.Contenders`**, el mismo criterio que enseña el simulador de `/hospitality/pricing`: mayor prioridad, a igual prioridad la más reciente, y fuera las reglas que piden más noches de las que tiene la estancia. Un solo criterio para las dos pantallas es lo que garantiza que lo simulado y lo cobrado coincidan.

Estático y puro: recibe las reglas ya leídas. El servidor lo vuelve a llamar al guardar para comprobar que las tarifas no cambiaron entre la cotización y el alta.

#### `BookingQuoteEngine.NightsFor()`


**Parámetro `checkOut`:** Exclusivo: quien se va el 12 no durmió el 12.


Existe para el simulador de Tarifas, que trabaja con el otro tipo `Unit` (el de Reglas de tarifa): lo único que el motor necesita de la unidad son esos dos datos.

#### `BookingQuoteEngine.Quote()`


**Es la única cuenta de dinero de una estancia.** La usan el alta y el simulador de Tarifas, para que la misma estancia dé el mismo importe en las dos pantallas.

### [`Features/Hospitality/Bookings/Services/BookingService.cs`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/BookingService.cs)

#### `BookingService`


**El aislamiento no está aquí.** `core.Bookings`, `core.Payments`, `core.Guests` y el inventario llevan filtro global por propiedad en `AppDbContext`, así que ninguna consulta de este archivo nombra el `PropertyId` al leer: si lo nombrara, el día que se olvide en una consulta nueva se verían los datos de otro hotel. Al **escribir** sí hace falta, y de ahí sale de `ITenantContext`.

**Las hijas de la reserva** —acompañantes, extras, noches, bitácora— no llevan filtro global porque solo se leen a través de su padre, que ya está filtrado. Eso obliga a que todas las lecturas pasen por `ConDetalle`: una consulta directa a `BookingGuests` no estaría acotada por propiedad.

**Lo que el mock no podía tener.** Cada transición y cada cobro escriben su fila de bitácora con el usuario que lo hizo; las transiciones simultáneas las resuelve el `RowVersion` de la reserva; y el alta rechaza una estancia que solape con otra reserva viva o con un bloqueo, que es para lo que existe el índice filtrado de `(UnitId, CheckIn, CheckOut)`.

#### `BookingService._policy`


Junta lo que antes eran tres consultas de una columna cada una. Son campos de la misma fila y se piden en el mismo render, así que pedirlos por separado eran tres viajes para traer tres valores que ya venían juntos.

#### `BookingService.GetUnitsAsync()`


Catálogos 
Solo lo vendible: una unidad en mantenimiento no se ofrece en el
alta. El filtro global ya quitó las borradas.

#### `BookingService.GetAddonsAsync()`


Por Id y no por nombre: la semilla los numera en el orden del
catálogo, así que esto conserva el orden con el que se pensaron
(desayuno, traslado, masaje, cena, cuna) en vez de alfabetizarlos.

#### `BookingService.QueryAsync()`

#### `BookingService.CalculateKpisAsync()`

En `var today = Today;`:

«Check-ins hoy» mira el día de hoy aunque se esté filtrando otro
rango, así que no se puede sacar del conjunto que tiene la pantalla:
es su propia consulta. Los otros tres son sobre lo filtrado y ya
están en memoria.

#### `BookingService.GetServiceChargesAsync()`


Solo los entregados **con** referencia de cargo: la referencia es la prueba de que el importe se escribió en la reserva. Un pedido en proceso, uno cancelado o una cortesía no están en el folio y no se enseñan como si lo estuvieran.

Consulta aparte y no un `Include` de la reserva: la tabla de reservas no enseña esto, y pedir las líneas de cada pedido de cada fila de la lista sería un recorrido entero para una columna que no existe. Lo llama quien abre el detalle.

#### `BookingService.TransitionAsync()`

En `return await SingleAsync(row, ct);`:

La máquina de estados manda. Se devuelve la reserva tal cual
para que la pantalla muestre el estado real y no el que creía.

En `_db.BookingStatusHistory.Add(new E.BookingStatusHistory`:

Append-only y en la misma transacción que el cambio: o se guardan las
dos cosas o no se guarda ninguna. Sin esto nadie sabe quién hizo el
check-in ni cuándo.

En `_log.LogWarning(`:

Dos transiciones a la vez: alguien se adelantó. Para esto existe
el RowVersion de la reserva. No se reintenta —el estado al que
iba ya puede no ser legal desde el nuevo— y se devuelve lo que
hay escrito, que es lo que recepción tiene que ver.

#### `BookingService.RevokePortalAccessAsync()`


**El PIN muere con la estancia.** Sin esto el hash se queda en `guest.GuestPortalAccess` para siempre: hoy lo tapa la condición de `checked_in` del portal, pero cualquier arreglo de estado en la base —o un «deshacer check-out» que algún día se añada— volvería a abrir la puerta con el papelito que el huésped se llevó. Borrada la fila no hay nada que verificar.

Va después de guardar la transición y fuera de su transacción, a propósito: si falla, el check-out ya está hecho y el portal sigue cerrado por estado, así que solo se avisa al registro. Lo que no puede pasar es que un fallo al limpiar deje la salida sin registrar.

#### `BookingService.RegisterPaymentAsync()`

Comprueba estado y saldo con `PaymentCommands.Refusal`: el detalle de la reserva no puede cobrar de más. Con el mismo `command`, repetirlo no cobra dos veces.

En `var type = row.PaidAmount <= 0m`:

Mismo criterio que la semilla: un solo cobro que cubre el total es un
pago completo; el primero de varios es anticipo y los siguientes,
saldo.

En `ProviderEventId = null,`:

Sin ProviderEventId: no hubo webhook. La columna existe para la
idempotencia de los cobros en línea de verdad.

En `RecordedByUserId = provider == D.PaymentProvider.Stripe ? null : _user.Id,`:

Cobrado en recepción salvo que haya entrado por pasarela.

En `CashShiftId = await Payments.Services.CashShiftStamp.ForAsync(_db, row.PropertyId, provider, ct)`:

El anticipo cobrado en recepción entra en la caja abierta.

En `row.PaidAmount += amount;`:

Derivado y mantenido en la misma transacción que la fila que lo
mueve, que es lo que la entidad documenta.

#### `BookingService.CreateAsync()`

En `throw new InvalidOperationException(`:

Un SuperAdmin no tiene propiedad fijada: no hay dónde dar de
alta. Es un error de alcance, no del formulario.

En `CheckInTime = draft.CheckInTime,`:

Solo se guarda la hora si se pactó una distinta a la de la casa.
Copiar la estándar dejaría la fila diciendo que se negoció algo
que nadie negoció.

En `SubtotalAmount = draft.RoomSubtotal,`:

Los importes salen del borrador, que es lo que el modal acaba de
mostrar y aceptar. Guardar aquí otra cuenta -recotizar con el
motor, por ejemplo- haría que la reserva valiera algo distinto de
lo que se le dijo al huésped.

En `PaidAmount = 0m,`:

El anticipo es una llamada aparte, para que quede como fila de
cobro y no como un número suelto.

En `CreatedByUserId = _user.Id,`:

Alta desde el panel: hay autor humano.

En `foreach (var night in nightRates)`:

Una fila por noche con la tarifa que se cobró y la regla que la
fijó: el desglose del motor, ya comprobado contra las reglas.

En `AddonNameSnapshot = addon.Name,`:

Snapshot: nombre y precio del momento de la compra, no los
del catálogo de mañana.

En `promo.CurrentUses += 1;`:

Contador derivado que mantiene el servicio al redimir, como
documenta la entidad. Su RowVersion es el que impide que dos
altas simultáneas se pasen del máximo de usos.

En `_log.LogError(ex, "No se pudo guardar la reserva {Codigo}.", row.BookingCode);`:

La vista solo entiende InvalidOperationException, y es a
propósito: una pantalla no tiene por qué saber que detrás hay EF
Core. Lo que sí tiene que poder es decirle a recepción qué pasó.

Desde el 26 de diciembre de 2026 las altas van por turnos
(`DbLocks.Nights`), así que ya no chocan por el folio.

En `_log.LogInformation(`:

Las fechas en ISO y no con el formato de la cultura: el log lo lee
quien opera el servidor, y `03/08/2027` no dice si es marzo o agosto.

#### `BookingService.WithDetail()`


`AsSplitQuery` porque son tres colecciones: en una sola consulta el producto cartesiano repetiría la fila de la reserva por cada acompañante x extra x cobro. Las noches NO se incluyen: el modelo no lleva desglose por noche y sería un cuarto JOIN para nada.

#### `BookingService.PolicyAsync()`


Un SuperAdmin no tiene propiedad fijada, así que no hay nada que leer y se cae a los valores por defecto, diciéndolo en el log: enseñar un impuesto supuesto es menos malo que una pantalla vacía, pero no es algo que deba pasar sin dejar rastro.

#### `BookingService.InvalidatePolicy()`


La caché dura lo que el ámbito, y en Blazor Server eso es el circuito entero. Sin esto, cambiar el impuesto en la pantalla de Propiedad y volver a Reservaciones en la misma sesión seguiría cotizando con el valor viejo hasta cerrar el navegador, **y no habría ningún error que lo delatara**: las cifras saldrían bien formadas y mal.  Lo llama la pantalla que escribe, que por eso inyecta este servicio en concreto y no `IBookingStore`: invalidar una caché no es algo que el contrato deba pedirle a un mock que no cachea nada.

#### `BookingService.GetDepositRateAsync()`


Lo pide el modal de alta, que hasta ahora llevaba un `0.3m` escrito a mano. Coincidía con el `30.00` de la base, pero por casualidad: nada lo ataba, y cambiar el porcentaje en la pantalla de Propiedad no habría cambiado el anticipo que se le propone a nadie.

#### `BookingService.GetTaxRateAsync()`


Lo pide el modal de alta para cotizar. Antes cotizaba con un 16 % fijo y la reserva se guardaba con él aunque la propiedad tuviera otro.

#### `BookingService.GetLongStayPolicyAsync()`


Sin la caché del circuito a propósito: lo cambia quien opera desde la pantalla de Propiedad, quizá en otra sesión, y el alta lo vuelve a pedir al guardar para comprobar que no cambió entre cotizar y guardar. Sin propiedad, ningún descuento.

#### `BookingService.GetRateRulesAsync()`


Todas las de la propiedad; las apagadas las descarta la propia resolución. El filtro de propiedad lo pone la consulta global.

#### `BookingService.GetQuoteInputsAsync()`


Es lo que pide el modal para **volver a cotizar** cuando el alta se negó con `QuoteOutdatedException`: las tres cosas que el alta comprueba, en el estado en que las comprueba. Por eso no pasa por la caché del circuito, que podría seguir con el impuesto de antes.

De paso olvida esa caché, para que lo demás de la sesión (el anticipo, las cifras de la tabla) deje de usar los valores viejos.

#### `BookingService.VerifyQuoteAsync()`


**No recotiza para cambiar el precio**: lo que se guarda es lo que el modal enseñó y se aceptó. Lo que hace es negarse si, entre cotizar y guardar, cambió algo que mueve el importe: una regla de tarifa, el descuento por estancia larga o el impuesto de la propiedad. Sin esto, la reserva quedaría con un precio que ya no dice nadie, y nadie lo notaría.

**Mira las tres cosas antes de negarse** y las nombra todas en `QuoteOutdatedException.Changes`. Parar en la primera haría que el usuario recotizara por la tarifa y se encontrara después con el descuento también distinto, sin que nadie se lo hubiera dicho.

Un borrador sin desglose —una llamada que no pasó por el motor— se cotiza aquí, con las reglas de ahora, para que la fila de cada noche diga la tarifa y la regla verdaderas y no la promedio.

**Lanza `QuoteOutdatedException`:** Si algo de lo cotizado cambió.

En `if (draft.LongStayPercent != inputs.LongStay.PercentFor(draft.Nights))`:

El descuento viaja en el borrador: no se guarda uno que la propiedad
ya no ofrece, ni uno que el cliente del circuito inventó.

#### `BookingService.GetWhatsAppEnabledAsync()`


Era un `const bool ... = true` en Reservaciones y en Disponibilidad, a la espera del módulo CMS. Ya no hace falta esperarlo: la columna existe y ahora hay una pantalla que la escribe.

#### `BookingService.GuardAvailabilityAsync()`


No lo impide la base: no hay restricción de solape en `core.Bookings`, porque una cancelada o una salida sí pueden solapar con la siguiente entrada. Lo que sí hay es el índice filtrado por los tres estados que ocupan inventario, que es exactamente el que sirve esta consulta.

En `var occupied = await _db.Bookings`:

Salida exclusiva en los dos extremos: quien se va el 12 no estorba a
quien entra el 12.

#### `BookingService.ResolveGuestAsync()`


Un huésped por correo y no uno por reserva, igual que la semilla. Es lo que hace que el historial de un recurrente exista en vez de quedar repartido en filas sueltas.

En `if (string.IsNullOrWhiteSpace(existing.PhoneNational) && draft.GuestPhone.Length > 0)`:

El teléfono se actualiza si el borrador trae uno y la ficha no:
completar un hueco no es sobrescribir un dato.

En `NationalityCode = null,`:

NationalityCode queda null a propósito: el formulario no la
captura, y es un dato distinto del país del teléfono.

#### `BookingService.ResolvePromoAsync()`

En `if (promo is null)`:

Antes esto solo avisaba en el log y seguía: la reserva se guardaba
con el descuento aplicado y sin cupón al que apuntar, que es dinero
descontado sin motivo registrado. Si el código no vale, el alta no
sale, y recepción decide si lo quita o cobra el precio entero.

#### `BookingService.PreviewCodesAsync()`

Usa el mismo cálculo que el alta, para que la vista previa de Propiedad no prometa un código distinto. No reserva el número: si entra otra reserva antes, el siguiente cambia.

#### `BookingService.NextCodeAsync()`


La nomenclatura se lee de la base en cada alta y no de la política guardada en el circuito: si alguien la cambia en otra pestaña, la reserva siguiente ya la lleva.

Se traen los códigos de la serie y se calcula en memoria, que no hay que parsear en SQL. El índice único es `(PropertyId, BookingCode)`. Dos altas simultáneas ya no piden el mismo número, porque `CreateAsync` toma antes el turno de `DbLocks.Nights`.

### [`Features/Hospitality/Bookings/Services/CompanionSheet.cs`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/CompanionSheet.cs)

#### `CompanionSheet`


Existe porque teclear ciento y pico nombres de uno en uno no es captura, es penitencia. Un grupo llega con su lista ya hecha, y lo que recepción necesita es pegarla, no transcribirla.

**Sin dependencias.** Un `.xlsx` es un ZIP con XML dentro y .NET trae ambas cosas, así que aquí no entra ninguna librería de Excel para leer dos columnas de texto. A cambio, esto entiende el subconjunto que importa —cadenas compartidas, cadenas en línea y números— y no fórmulas, formatos ni fechas: lo que no sepa leer lo deja en blanco en vez de adivinar.

**Formato esperado.** Primera columna el nombre, segunda —opcional— el tipo: cualquier cosa que empiece por «men», «niñ», «nin» o «child» cuenta como menor, y lo demás como adulto. Si la primera fila parece una cabecera, se salta.

#### `CompanionSheet.Result`


**Parámetro `Companions`:** Acompañantes con nombre válido, ya saneados.

**Parámetro `Read`:** Filas con algo escrito que se llegaron a mirar.

**Parámetro `Rejected`:** Filas con texto que no pasó el saneado de nombre.

**Parámetro `Truncated`:** Cierto si la lista venía con más gente de la que cabe en la reserva.

#### `CompanionSheet.Read()`


**Parámetro `content`:** Contenido completo del fichero, ya en memoria.

**Parámetro `fileName`:** Se usa solo para decidir entre CSV y xlsx.

**Parámetro `capacity`:** Cuántos caben todavía en la reserva. Lo que pase de ahí se descarta y se avisa con `Result.Truncated`; recortar en silencio dejaría a recepción creyendo que entró la lista entera.

**Lanza `InvalidOperationException`:** El fichero no se puede leer: no es un ZIP válido, le falta la hoja, o el XML está roto. El mensaje va en español porque se enseña tal cual.

En `continue;`:

Fila en blanco en medio de la lista: no es un error, no cuenta.

En `var name = InputSanitizer.PersonName(rawName, 80);`:

El mismo saneado que el nombre tecleado a mano. Una lista traída
de fuera es justo donde aparecen los caracteres invisibles y los
nombres de relleno.

#### `CompanionSheet.SkipHeader()`


Mirar el contenido y no asumirlo: hay listas que empiezan directamente con un nombre, y saltarla siempre perdería a una persona sin decir nada.

#### `CompanionSheet.ReadCsv()`


El separador se decide por la primera línea: Excel en español exporta con punto y coma, y rechazar eso obligaría a recepción a reexportar.

En `var text = new UTF8Encoding(false).GetString(StripBom(content));`:

Excel marca el BOM; sin él, UTF-8 es la apuesta correcta hoy.

#### `CompanionSheet.SplitCsvLine()`

En `if (quoted && i + 1 < line.Length && line[i + 1] == '"')`:

Dos comillas seguidas dentro de un campo entrecomillado son
una comilla literal.

#### `CompanionSheet.ReadXlsx()`

#### `CompanionSheet.FirstSheet()`


No se resuelve el orden real del libro a través de `workbook.xml` y sus relaciones: para una lista de nombres, la hoja 1 es la hoja, y montar la indirección completa sería pagar el precio de una librería sin tener una.

#### `CompanionSheet.ReadSheet()`

En `var column = ColumnIndex((string?)cell.Attribute("r"));`:

La columna sale de la referencia ("B7"), no del orden: Excel
se salta las celdas vacías, así que contar posiciones
correría los valores una columna a la izquierda.

#### `CompanionSheet.Load()`

En `return XDocument.Load(stream, LoadOptions.None);`:

Sin resolver entidades externas ni DTD: el fichero es de fuera.

#### `CompanionSheet.CellValue()`

En `return raw;`:

Números y cualquier otro tipo se devuelven como vinieron: no se
interpretan fechas ni formatos, porque aquí solo se esperan nombres.

#### `CompanionSheet.ColumnIndex()`


**Devuelve:** `-1` si la referencia falta o no se entiende.

### [`Features/Hospitality/Bookings/Services/IBookingStore.cs`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/IBookingStore.cs)

#### `IBookingStore`


Es lo que las vistas piden a Reservaciones. Lo implementa `BookingService`, contra SQL Server.

**Todo es asíncrono, incluidos los catálogos.** Leer las unidades y los extras de la base son dos consultas, y una propiedad que abre una conexión por dentro es exactamente la forma de bloquear el hilo del circuito.

**`CalculateKpisAsync` recibe el conjunto ya filtrado y además consulta.** Tres de los cuatro indicadores se calculan sobre lo que la pantalla tiene delante; «Check-ins hoy» mira siempre el día de hoy aunque se esté filtrando otro rango, porque recepción necesita ese número igual. Ese es el que necesita la base.

#### `IBookingStore.GetDepositRateAsync()`


Está en el contrato por lo mismo que el horario: es un ajuste de la propiedad que el modal de alta necesita y que no debe adivinar. Lo adivinaba —llevaba un `0.3m` escrito a mano— y coincidía con el `30.00` de la base por casualidad, no porque nada lo atara.

#### `IBookingStore.GetWhatsAppEnabledAsync()`


Era un `const true` en Reservaciones y en Disponibilidad, a la espera del módulo CMS. La columna existe desde la migración inicial y ahora hay una pantalla que la escribe, así que ya no espera a nada.

#### `IBookingStore.GetCouponsAsync()`


Filtrar aquí y no en la vista es lo que impide que el modal acepte un cupón que el alta va a rechazar. La vigencia y el contador de usos solo los ve el store.

#### `IBookingStore.TransitionAsync()`


**Devuelve:** La reserva actualizada; la reserva **sin cambios** si la transición no estaba permitida; `null` si no existe.

#### `IBookingStore.CreateAsync()`


**Lanza `QuoteOutdatedException`:** Si desde que se cotizó cambiaron las tarifas, el descuento por estancia larga o el impuesto. Hereda de `InvalidOperationException`; atrápese antes para poder volver a cotizar.

**Lanza `InvalidOperationException`:** Si la sesión no tiene propiedad, si la unidad del borrador no existe o si las fechas chocan con otra reserva o un bloqueo.

### [`Features/Hospitality/Bookings/Services/QuoteOutdatedException.cs`](../../../src/AuraStay.Web/Features/Hospitality/Bookings/Services/QuoteOutdatedException.cs)

#### `QuoteChange`


Es una combinación de banderas porque pueden cambiar varias cosas a la vez, y la pantalla tiene que poder decirlas todas: «cambió la tarifa» cuando también cambió el descuento deja al usuario aceptando un importe sin saber por qué es otro.

#### `QuoteOutdatedException`


**Hereda de `InvalidOperationException` a propósito.** Las pantallas que ya atrapan esa excepción siguen enseñando el mensaje sin cambiar nada; la que quiera recuperarse la atrapa antes por su tipo y lee `Changes`. Distinguirla comparando el texto del mensaje es lo que este tipo viene a evitar.

Recuperarse es volver a cotizar con `BookingService.GetQuoteInputsAsync` y pedir al usuario que confirme el importe nuevo. **No se reenvía sola**: el alta no guarda un precio distinto del que se enseñó y se aceptó.

#### `QuoteOutdatedException.Describe()`

En `var verb = parts.Count > 1 || changes == QuoteChange.NightRates ? "cambiaron" : "cambió";`:

«las tarifas» ya es plural aunque sea la única parte.

#### `QuoteInputs`


**Parámetro `Rules`:** Las reglas de tarifa de la propiedad.

**Parámetro `TaxRate`:** El impuesto, en fracción (0.16 = 16 %).

**Parámetro `LongStay`:** El descuento por estancia larga.

## Pruebas

`BookingCreateSqlTests.FarAway` cuenta desde 600 días, y la regla «Fin de Semana» de la semilla llega hasta el 31 de diciembre del año siguiente: hasta 730 días si hoy es 1 de enero. Por eso ninguna prueba usa menos de 131. Del 900 al 1100 son de bloqueos y reglas de tarifa, sobre las mismas unidades.

### Día de llegada y solo ver · 26 de diciembre de 2026

- **`BookingArrivalDayTests`**: la regla sola, con sus bordes.
- **`BookingDetailPanelTests`**: tabla y detalle sin botones para quien solo ve, y check-in apagado hasta su día.
- **`BookingCreateSqlTests.Arrival_requires_full_payment…`**: una llegada futura ya liquidada no entra. Para seguir la prueba, la estancia se mueve a hoy en la base y vuelve a sus fechas; si se quedara, ocuparía la unidad en las pruebas de Disponibilidad.

### Desglose de la tira · 16 de diciembre de 2026

- **`BookingKpisTests`** comprueba que el desglose cuadra con las cifras grandes:
  - el reparto por estado suma las activas, y las canceladas quedan fuera;
  - las tres filas del saldo suman el total;
  - «sin anticipo» más «con pago parcial» da las pendientes;
  - las llegadas nunca salen negativas.
- **`BookingCreateSqlTests.Todays_arrivals_are_split_by_status_in_sql`** ejecuta
  la consulta agrupada contra SQL Server y la compara con el conteo directo. No
  espera cifras fijas, porque la base es compartida.

### [`tests/Bookings/ActiveBookingsExportTests.cs`](../../../tests/AuraStay.Tests/Bookings/ActiveBookingsExportTests.cs)

#### `ActiveBookingsExportSqlTests`


El «hoy» de estas pruebas está a más de ocho años: la base es compartida y el padrón trae todo lo que sigue vivo desde ese día, así que hay que quedarse lejos de la semilla y de las fechas de las demás pruebas. Aun así, cada prueba solo mira sus propios folios.

### [`tests/Bookings/BookingCreateSqlTests.cs`](../../../tests/AuraStay.Tests/Bookings/BookingCreateSqlTests.cs)

#### `BookingCreateSqlTests.Each_night_is_stored_with_its_rate_and_rule()`

En `var (unit, rule) = await RuleAsync(checkIn, checkIn.AddDays(2), 3_333m);`:

La regla cubre las dos primeras noches; la tercera queda a tarifa base.

#### `BookingCreateSqlTests.WithPropertyAsync()`

#### `BookingCreateSqlTests.RuleAsync()`

En `ThroughDate = through.AddDays(-1),`:

Inclusivo: cubre las noches de `from` hasta `through` menos uno.

### [`tests/Bookings/BookingMappingTests.cs`](../../../tests/AuraStay.Tests/Bookings/BookingMappingTests.cs)

#### `BookingMappingTests`


Sin base de datos: `BookingMapping` es estática y pura, así que se le pasan grafos de entidades construidos a mano. Lo que se comprueba es justo lo que un `SELECT` no puede comprobar por sí mismo: que la cuenta que la vista recalcula coincide con la que está escrita en la fila.

#### `BookingMappingTests.Statuses_round_trip_without_loss()`

#### `BookingMappingTests.A_seeded_booking_balances_to_the_cent()`

#### `BookingMappingTests.A_delivered_service_raises_the_folio_and_the_balance()`


Es lo que escribe la entrega de un pedido de Atención al huésped: `ServicesAmount` y `TotalAmount` en la misma transacción. Si el modelo no lo sumara, la pantalla cotizaría un total menor que el de la fila, `BookingMapping.Reconcile` avisaría en cada lectura, y —peor— recepción cobraría un saldo que se come el desayuno.

En `row.ServicesAmount = 240m;`:

Dos desayunos entregados y cargados a la estancia.

#### `BookingMappingTests.With_uneven_nights_the_lodging_still_balances()`

En `row.SubtotalAmount = 2_500m;`:

Una regla de tarifa que solo pegó la segunda noche: 1000 + 1500.

#### `BookingMappingTests.A_subtotal_that_does_not_divide_evenly_still_balances()`


Antes sí: el modelo derivaba el alojamiento de tarifa x noches, y 7.000,03 entre siete noches redondea a 1.000,00, que multiplicado devuelve 7.000,00. Ahora el alojamiento es el que está escrito y la tarifa es el promedio que se enseña al lado. Esta prueba existe para que no se vuelva atrás.

#### `BookingMappingTests.A_row_that_does_not_add_up_is_detected_and_named()`

En `row.TaxAmount = 100m;`:

El impuesto guardado no corresponde a la base: alguien lo tocó a
mano, o se guardó con otro porcentaje del que tiene la propiedad.

#### `BookingMappingTests.Discount_left_over_from_the_coupon_shows_as_long_stay()`

En `row.DiscountAmount = 1_260m;`:

10 % de cupón más 8 % de estancia larga sobre 7.000.

#### `BookingMappingTests.A_discount_without_a_coupon_is_credited_to_the_long_stay()`


Tiene que caer en el cubo que no es del cupón, o la línea del folio se queda en un «Descuento» a secas sin decir de dónde sale.

En `row.DiscountAmount = 640m;`:

8 % de 8.000

#### `BookingMappingTests.A_refund_does_not_count_as_collected()`

#### `BookingMappingTests.A_booking_without_a_guest_can_still_be_rendered()`

#### `BookingMappingTests.The_name_splits_the_same_way_as_in_the_seed()`

#### `BookingMappingTests.CreatePromoSnapshot()`

#### `BookingMappingTests.Recalculate()`

En `row.TotalAmount = taxable + row.TaxAmount + row.ServicesAmount;`:

Los servicios entregados entran en el total sin impuesto encima: los
precios del catálogo son los que ve el huésped en el portal.

### [`tests/Bookings/BookingSeedTests.cs`](../../../tests/AuraStay.Tests/Bookings/BookingSeedTests.cs)

#### `BookingSeedTests.The_current_month_has_enough_volume_for_the_view()`

En `Assert.True(thisMonth.Count >= 16, $"Solo {thisMonth.Count} reservas en el mes en curso.");`:

La tabla pagina de 8 en 8: con menos de 2 páginas la demo se ve pobre.

En `Assert.True(sources.Count >= 3, $"Solo {sources.Count} orígenes distintos en el mes.");`:

Y el mes debe mostrar más de un canal, o los badges parecen rotos.

#### `BookingSeedTests.Companions_never_exceed_the_declared_occupancy()`

En `Assert.True(`:

El titular ocupa una plaza, así que sobran GuestCount - 1.

En `Assert.True(conRoster > 0, "Ninguna reserva trae acompañantes.");`:

La demo tiene que enseñar los dos casos: lista completa e incompleta.

#### `BookingSeedPhoneTests.There_are_guests_from_several_countries()`

En `Assert.True(countries.Count >= 5, $"Solo salieron {countries.Count} países: {string.Join(", ", countries)}");`:

Si el seed solo trajera mexicanos, el selector de país no se vería
nunca en la demo y la vista mentiría sobre a quién recibe el hotel.

#### `BookingSeedPhoneTests.Phones_are_digits_only_without_the_dialling_code()`

En `Assert.DoesNotContain('+', booking.GuestPhone);`:

La lada va en GuestPhoneCountry, no pegada al número.

#### `BookingSeedPhoneTests.Everyone_can_be_reached_on_whatsapp()`

En `Assert.All(bookings, b => Assert.True(b.HasReachablePhone, $"{b.Code} no da enlace."));`:

Ningún país del seed es el comodín, así que todos deben dar enlace.

### [`tests/Bookings/BookingQuerySqlTests.cs`](../../../tests/AuraStay.Tests/Bookings/BookingQuerySqlTests.cs)

Lee con `BookingService` cada reserva sembrada y la compara con lo que se escribió. No compara el estado ni el total: otras pruebas de la misma base registran cobros y llegadas.

### [`tests/Bookings/BookingQuoteTests.cs`](../../../tests/AuraStay.Tests/Bookings/BookingQuoteTests.cs)

#### `BookingQuoteTests`


Son dos cuentas distintas y tienen que dar lo mismo: `BookingQuoteEngine` cotiza noche a noche para el modal, y el modelo `Booking` recalcula el folio a partir de subtotal, noches y porcentajes. Desde que `BookingService` escribe esos importes en `core.Bookings`, la diferencia se convierte en lo que se le cobra al huésped.

Esto ya cazó un fallo real: el borrador llevaba el porcentaje del cupón pero no el de estancia larga. Y antes el motor era un `PricingEngineMock` con un +25 % fijo de fin de semana que no miraba las reglas.

#### `BookingQuoteTests.Without_rules_every_night_is_the_base_rate()`

#### `BookingQuoteTests.The_draft_is_worth_the_same_as_the_quote()`

#### `BookingQuoteTests.CreateDraft()`


Los importes los pone `BookingPricing.WithQuote`, que es **la misma llamada que hace el modal**. Con una copia del constructor del modal, el día que allí se olvidara un campo esto seguiría en verde.

### [`tests/Bookings/CompanionSheetTests.cs`](../../../tests/AuraStay.Tests/Bookings/CompanionSheetTests.cs)

#### `CompanionSheetTests`


Es código que recibe un fichero de fuera, así que lo que se prueba no es solo que entienda un Excel bien formado: también que **no se invente nada** con uno que no lo está. Una lista de ciento treinta personas que entra con los nombres corridos una columna, o con treinta filas perdidas en silencio, es peor que un error.

Los `.xlsx` se construyen aquí a mano porque el lector tampoco usa ninguna librería: si se probara con ficheros generados por la misma librería que los lee, la prueba solo diría que es consistente consigo misma.

#### `CompanionSheetTests.A_csv_with_name_and_type_is_read_whole()`

En `Assert.False(result.Companions[2].IsChild);`:

Sin tipo se cuenta como adulto: es lo que paga tarifa completa, y
equivocarse hacia el lado caro se nota y se corrige.

#### `CompanionSheetTests.Quotes_keep_the_comma_from_splitting_the_field()`


El nombre llega entero y luego el saneado le quita la coma, que no es un carácter de nombre. Lo que esta prueba vigila es lo anterior: que «Ruiz, Ana» no se lea como el nombre «Ruiz» y el tipo « Ana», que es como se corren todas las columnas de la lista.

En `Assert.True(result.Companions[0].IsChild);`:

El tipo siguió en su columna: si la coma hubiera partido el campo,
«Menor» habría caído en una tercera que nadie lee.

#### `CompanionSheetTests.What_is_not_a_name_is_discarded_and_counted()`


El saneador no pone mínimo de longitud, así que una inicial suelta pasa —igual que si se tecleara en el formulario—. Lo que no pasa es algo que no sea un nombre.

En `[InlineData("123456")]`:

no es un nombre

En `[InlineData("   ")]`:

solo espacios con algo en la segunda columna

En `[InlineData("!!!")]`:

ni una letra

#### `CompanionSheetTests.An_xlsx_with_shared_strings_is_read()`

#### `CompanionSheetTests.An_omitted_empty_cell_does_not_shift_the_columns()`

En `[("B1", "s", "1")],`:

Sin celda en A: el tipo está en B y no debe leerse como nombre.

#### `CompanionSheetTests.ReadCsv()`

### [`tests/Bookings/StayTimeTests.cs`](../../../tests/AuraStay.Tests/Bookings/StayTimeTests.cs)

#### `StayTimeTests`


La reserva solo guarda hora cuando se pactó una distinta a la de la casa, y `null` quiere decir «vale la estándar». Eso hace que haya dos cosas que no pueden confundirse: lo que está **escrito** en la fila y lo que se le **promete** al huésped.

Si se guardara una copia de la hora estándar en cada reserva, las dos se volverían la misma y se perderían dos respuestas: si alguien negoció algo, y qué pasa con las reservas vivas el día que la propiedad cambie su política.

#### `StayTimeTests.An_agreed_time_beats_the_house_time()`

En `Assert.Equal(new TimeOnly(11, 0), model.EffectiveCheckOutTime);`:

La salida no se pactó, así que sigue siendo la de la casa.

## Impuesto de hospedaje y tasas guardadas · 30 de diciembre de 2026

### `MealsAmount`

Los alimentos que ya iban en la noche al reservar, sin IVA: importe por persona × huéspedes (adultos y niños) × noches, sin pasar del hospedaje ya descontado. No cambian el total; solo bajan la base del impuesto de hospedaje. Si cambian entre cotizar y guardar, el alta pide volver a cotizar.

### `Booking.LodgingTax` y `LodgingTaxAmount`

El impuesto de hospedaje que **se suma** al precio, solo sobre el alojamiento ya descontado. Si el negocio lo lleva incluido o no lo cobra, vale 0. Entra en `Total` y en `TotalAmount`. Un cambio en Propiedad invalida las cotizaciones abiertas, igual que el IVA.

### `BookingMapping.StoredRate()`

Desde el 31 de diciembre de 2026 la reserva guarda sus tasas (`TaxRatePercent` y `LodgingTaxPercent`) y se usan esas. `StoredRate()` queda para las viejas de las que no se pudo saber: la deduce de sus importes. Antes se usaba la de hoy: al cambiar el impuesto en Propiedad, el detalle de una reserva vieja enseñaba otro total. `Reconcile` ya no compara el impuesto con la tasa de hoy; sigue avisando si los importes de la fila no suman.
