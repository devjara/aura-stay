# Pagos, reembolsos y caja · notas técnicas

## Revisión del corte y origen del fondo · 15 de diciembre de 2026

Son los dos datos que pidió Codex en su entrega del 15 de diciembre.

### `CashCutRow`: bandera, tope y revisión

El corte ya guardaba en la base la bandera, el tope congelado y la revisión. Ahora `CashShiftStore.ToRow` los pasa a la vista:

- **`IsFlagged`:** un Z cuya diferencia pasó del tope. Se queda aunque se revise.
- **`DiscrepancyLimit`:** el tope del hotel en el momento del corte. Es `null` en los cortes de antes de las cajitas. La pantalla debe usar este y **no el tope actual**: si gerencia cambia el tope, un corte viejo no cambia de bandera.
- **`ReviewedBy`** (`CashAuditStamp`, con quién y cuándo), **`ReviewNote`** e **`IsReviewed`**.
- **`CanExplain`:** hay diferencia (de efectivo o de bancos), no se ha explicado y gerencia no la ha revisado. Es la misma regla con la que `CashShiftStore.ExplainAsync` acepta la explicación. El historial de «Mi caja» solo trae cortes propios, así que la regla de «solo el dueño» ya viene cumplida; el servidor la vuelve a mirar igual.

`CashCutDetailModal` ya ofrece «Explicar la diferencia» con `Cut.CanExplain`, en vez de deducirlo en la vista.

### `CashShift.FloatSource`: de dónde salió el fondo

Hasta ahora la vista no podía saberlo, porque solo se guardaba el importe. Al abrir, `CashShiftStore.OpenAsync` lee el fondo propio de la persona (`Users.CashFloat`) y el del hotel (`PropertyCashSettings.DefaultFloat`), y guarda el origen con `CashCutRules.FloatSource`:

- `Personal`: el importe es igual a su fondo propio.
- `Hotel`: no tiene fondo propio y el importe es igual al del hotel.
- `Manual`: cualquier otro caso. También cuando tiene fondo propio y escribió por casualidad el del hotel: lo que se le propuso fue el suyo.

`CashShiftRow.FloatSource` y `FloatSourceLabel` («Su fondo propio», «El fondo del hotel», «Escrito al abrir») llegan en la caja abierta, que sigue a ciegas, y en la caja congelada de cada corte. En las cajas anteriores llegan `null` y no se adivinan. Migración `CashShiftFloatSource`: una columna `nvarchar(10)` que admite vacío.

## Frontend de caja y autorización · 15 de diciembre de 2026

### `CashApprovalFields.razor`

Campos compartidos por reembolsos, salidas y cobros de otro día. Recibe la lista de `CashApprover` del servicio, permite elegir a otra persona y captura un `CashApproval`. Los PIN se limpian en `finally` después de cada intento, incluso si el callback falla. Cambiar quién autoriza también borra los PIN. No se persisten ni se guardan en el navegador.

### `Payments.razor`, `CashOperationModal.razor` y `RegisterPaymentModal.razor`

La página carga el tope y los autorizadores al abrir una salida. El modal pide autorización mientras se escribe un importe estrictamente superior al tope; igualarlo no la pide. La apertura de caja conserva su operación independiente. En cobros, el permiso para fechar sin autorización se consulta al abrir; una fecha pasada sin ese permiso muestra los campos compartidos. Hoy no los muestra. Los servicios siguen validando importe, fecha y permisos.

### `CashCutDetailModal.razor`

Después de guardar muestra contado, esperado y diferencia. Ofrece explicar un corte propio mediante `Cut.CanExplain` y `ExplainAsync`; el servidor comprueba que todavía no esté revisado y que no tenga una explicación anterior.

El detalle y el historial presentan `IsFlagged`, `DiscrepancyLimit` y autor, fecha y nota de revisión mediante `CashCutReview`. La bandera permanece después de revisar; el tope mostrado es el congelado en el corte, sin recurrir a las reglas actuales. Los valores históricos nulos no se completan ni se deducen. El fondo de apertura muestra `FloatSourceLabel` cuando existe, tanto en la caja abierta como en el detalle guardado.

### Consulta del día de Cajas de hoy · 16 de diciembre de 2026

El calendario permite consultar desde el primer día del mes actual hasta hoy (`AppDatePicker.Min`/`Max`). `ChangeDayAsync` rechaza también las fechas fuera del rango antes de invocar la consulta. Al regresar a la pestaña después de un cambio de mes, `Payments.LoadBoxDayAsync` sustituye una fecha retenida fuera de rango por hoy. No se modifica el servicio ni el almacenamiento de cajas históricas.

### Presentación de cajas

`CashBoxesToday.razor.css` conserva la tabla en escritorio y presenta sus filas como fichas en móvil. Fecha y tope pueden saltar de línea a 320 px. Los indicadores usan superficies del tema y colores pastel; los estados proceden del modelo. `CashShiftPanel` conserva el conteo a ciegas y añade el nombre real a «Mi caja». Los botones no tienen alturas ni padding locales.

### Pruebas

### Calendario y presentación de Cajas de hoy · 15 de diciembre de 2026

Compilación sin errores ni advertencias. 132/132 pruebas: 126 de Pagos sin SqlTests y seis AppDatePickerTests sobre límites, fecha inválida y estado deshabilitado. Chromium: 24 combinaciones de hoy/fecha anterior a 320/390/768/1024/1280/1568 px y claro/oscuro, sin desbordamientos ni errores de página. Se conserva el resumen 1/0/$0.00/0, los importes/reglas y la fila de caja abierta del 03/12/2026, cuyo esperado sigue como al cerrar. Selección del día 3 desde el calendario y regreso mediante Hoy comprobados; no quedan inputs type=date. Calendario con locale español, año de solo lectura, max 15/12/2026 y futuras deshabilitadas/atenuadas. Emulación móvil de iPhone con touch y viewport 390×844 confirma isMobile=false en Flatpickr, ausencia de input flatpickr-mobile y popup dentro del ancho. Capturas de escritorio/móvil inspeccionadas. No se guardaron reglas, revisiones ni operaciones de caja. Los estados de revisión y listado vacío no tenían registros representativos en esta sesión de navegador. Evidencia: %TEMP%/aurastay-staff-cash-qa/cash-boxes-before.json, cash-boxes-results.json y cash-boxes-*.png; script %TEMP%/aurastay-boxes-design-qa.cjs. Vista http://localhost:5183/operation/payments, pestaña Cajas de hoy; sin commit, PR ni despliegue.


### Presentación de Mi caja y cortes · 15 de diciembre de 2026

Compilación final con 0 errores y 0 advertencias; 126/126 pruebas de Pagos excluyendo SqlTests, incluidas apertura, salida, autorización con dos PIN y ocultación de importes en caja ciega. Chromium: doce combinaciones de panel y 144 de modales, a 320/390/768/1024/1280/1568 px y claro/oscuro. Sin desbordamientos del cuerpo, pestañas fuera del contenedor ni errores de página; acciones visibles. Se verifica salida superior al tope bloqueada en el estado actual sin otra persona con PIN, dos billetes de $1,000 que suman $2,000, Intro para pasar a la siguiente denominación, captura de banco/POS, fondo de $500 y retiro previsto de $1,500, conservación al cambiar pestañas, receptor opcional en X y requerido en Z, cuatro pestañas de detalle, apertura del ticket desde detalle y anchos reales de impresión de 58/80 mm mediante emulación. No se pulsó la confirmación de X/Z ni se abrieron cajas, registraron salidas o guardaron explicaciones. Se comprobó que el texto y las cifras del panel quedan iguales al cancelar. La apertura se cubrió por pruebas de renderizado; no se abrió una caja real para probarla en navegador. No se ejecutaron pruebas SQL ni la suite completa. Evidencia: %TEMP%/aurastay-staff-cash-qa/cash-design-results.json y cash-*.png; script %TEMP%/aurastay-cash-design-qa.cjs. Vista http://localhost:5183/operation/payments, pestaña Mi caja y cortes; sin commit, PR ni despliegue.


### Presentación y caption de reembolsos · 15 de diciembre de 2026

Compilación final sin errores ni advertencias. 126/126 pruebas de AuraStay.Tests.Payments, excluyendo SqlTests; incluyen dos casos nuevos de PaymentKpiRenderingTests para distinguir reembolsos de un periodo sin reembolsos, y las pruebas existentes de autorización por fecha. Chromium en doce combinaciones de tarjetas/corte y doce de modal: 320/390/768/1024/1280/1568 px y claro/oscuro. Sin desbordamientos ni errores de página; footer visible, iconos existentes y botones homologados. Se comprueban filtro de efectivo y retirada con teclado, conservación de totales del corte, validación de reserva vacía, total/pagado/saldo, Liquidar saldo, límite de importe al saldo, transferencia/anticipo/referencia, cambio de reserva y reinicio del borrador al reabrir. KPI originales conservados: $74,593; $1,034,060; 8% Pasarela · 92% Recepción; $390. Cortes originales: $3,389; $2,684; $22,039; $10,835; $35,646. Capturas de escritorio y móvil inspeccionadas. No se registraron pagos ni se ejecutaron pruebas SQL o la suite completa. Evidencia: %TEMP%/aurastay-staff-cash-qa/payments-design-before.json, payments-design-results.json, payments-cards-*.png y register-payment-*.png; script %TEMP%/aurastay-payments-design-qa.cjs. Vista http://localhost:5183/operation/payments, sin commit, PR ni despliegue.


`CashFrontendTests` verifica el límite exacto de una salida, la apertura sin autorización, la ausencia de autorizadores, el envío y limpieza de ambos PIN incluso tras un fallo, la fecha del cobro con o sin permiso crítico, el reembolso, el resultado del corte y la ausencia de importes esperados durante el conteo a ciegas. Las pruebas usan componentes renderizados y callbacks en memoria, sin escribir en la base del hotel.

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/payments.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### `CashBoxesToday`: calendario y presentación · apartado 124

Cajas de hoy integra AppDatePicker, el selector compartido usado en disponibilidad y propinas. Sustituye input type=date, muestra el calendario en español y mantiene disableMobile=true: también con agente de iPhone abre el calendario de AuraStay. Max conserva el límite hasta hoy y el campo de año permanece de solo lectura. Botón Hoy para volver a la fecha actual; fecha consultada y tope visibles en una franja contextual. Las fechas futuras se atenúan solo en este panel mediante un selector global limitado a body:has(.cash-boxes-today). No se modificó el componente compartido.

Cuatro KPI con superficie pastel uniforme e iconos con color contenido, títulos/pies de 14 px y cifras de 1.85 rem. Rejilla de cuatro/dos/una columna. El estado sin banderas usa icono neutro. Las cajas abiertas incluyen fecha y hora de apertura en el caption. Tabla por persona con encabezado, cantidad de cajas, estado vacío y fichas apiladas en móvil; reglas con ayudas para cada importe y campos alineados. La nota del listado explica que el servicio incluye todas las cajas abiertas aunque se iniciaran en otra fecha, conservando el importe esperado oculto hasta cerrar. No se alteraron consultas, datos ni cálculos.

ChangeDayAsync recibe DateOnly desde AppDatePicker, ignora el mismo día, futuras y solicitudes durante una consulta/operación pendiente. La carga temporal deshabilita el calendario, Hoy y los formularios y muestra Consultando cajas. Conserva la retirada de la revisión al cambiar de fecha. Reglas y revisión deshabilitan sus fieldsets y la selección de revisión mientras están ocupadas. El selector compartido sincroniza el día visible con Day después de cada render; el valor no depende de analizar una fecha con formato local. No se guardan reglas ni revisiones por cambiar de día.


### `CashShiftPanel`, `CashDialog` y modales: presentación · apartado 123

Mi caja y cortes presenta el fondo de apertura, las salidas y el resumen del turno como fichas con iconos contenidos, lectura de 14 px y cifras de 26 px. Superficies arena/pastel uniformes, encabezados e historial con bordes y espacios homologados. La caja cerrada conserva la acción de apertura y el historial vacío explica dónde aparecerán los cortes. Se corrige el singular de registro. El modo ciego mantiene ocultos cobros, reembolsos y efectivo esperado en la caja activa.

CashDialog envuelve HardwareDialog para compartir exclusivamente entre apertura/salida, corte X/Z, detalle y ticket una superficie pastel, encabezado de 18 px, cuerpo desplazable, pie visible y dimensiones adaptables. Operación y ticket hasta 760 px; arqueo y detalle hasta 1160 px. El contenido de apertura/salida se separa en explicación y datos, con importe destacado y autorización existente. Arqueo con resumen de contado/conteo ciego, billetes y monedas de 14 px, iconos uniformes, subtotales destacados y responsables/fondo-entrega en dos grupos. En móvil las pestañas quedan completas, sin desplazamiento horizontal; las tablas conservan su desplazamiento cuando lo necesitan. Ver detalle destaca contado/esperado/diferencia y mantiene las cuatro pestañas de responsables, efectivo, bancos y salidas. Explicar diferencias abre expandido cuando está permitido; pestañas deshabilitadas mientras guarda. Ticket conserva el contenido, ambos anchos y CSS de impresión: los nuevos estilos se limitan a pantalla. Los cinco bloques @code de los componentes existentes se verificaron sin cambios; no se modificaron servicios ni reglas de autorización, corte o identidad.


### `PaymentKpiRow`, `PaymentMethodStrip` y `RegisterPaymentModal`: presentación · apartado 122

Pagos y cortes homologa sus cuatro KPI con la superficie pastel compartida, iconos con tinta contenida, títulos/pies de 14 px y cifras destacadas sin truncar el reparto pasarela/recepción. Se mantiene el color de seguimiento únicamente en los iconos y estados reales. Se corrige el caption del cuarto KPI: si hay reembolsos y no hay fallidos/pendientes, describe los reembolsos en lugar de decir que no existen. No cambian sus importes ni cálculos.

Corte por método de pago usa cinco tarjetas seleccionables con fondo arena tenue, icono, importe neto de 24 px y cantidad de movimientos. Borde, indicador y texto Filtrado comunican la selección; se puede quitar con clic o teclado. Conserva aria-pressed, las cinco opciones, sus totales independientes del filtro de método y el callback original. Las fichas son botones nativos sin la clase de acción compacta btn para dejar espacio a su contenido. Rejilla de cinco/tres/dos/una columna. Registrar pago en recepción llega hasta 1040 px, con Reserva y saldo a la izquierda y Datos del pago a la derecha; total/pagado y saldo destacado, textos de 14 px, pie visible y botones de 37.5 px en los anchos comprobados. Liquidar saldo evita repetir el importe en su etiqueta y lo conserva en el título. Se corrigen dos nombres de icono que no existen en la fuente instalada. Reserva deshabilitada mientras se guarda. Los bloques @code de RegisterPaymentModal y PaymentMethodStrip se comprobaron intactos; selección, importe numérico, normalización, fechas, dos PIN y contrato no cambian. No se modificaron los otros paneles de caja en esta entrega.


### [`Features/Hospitality/Payments/Models/PaymentFilter.cs`](../../../src/AuraStay.Web/Features/Hospitality/Payments/Models/PaymentFilter.cs)

#### `PaymentPeriodText.Slug()`


Sin acentos ni espacios a propósito: acaba en el nombre de un fichero que se adjunta por correo, y un "ultimos-7-dias" con tilde viaja mal por sistemas que todavía no hablan UTF-8.

#### `PaymentPeriodText.From()`


Recibe el día de hoy en vez de leer el reloj para que el filtro sea una función pura: un corte que dependiera de `DateTime.Today` por dentro no se podría probar sin viajar en el tiempo.

«Últimos 7 días» incluye hoy, así que arranca seis días atrás. Siete días completos contando el de hoy es lo que entiende quien pide una semana; empezar siete atrás daría ocho.

#### `PaymentPeriodText.To()`


`null` solo en «Todo», donde sí entran los cobros con fecha posterior a hoy —un anticipo puede registrarse con fecha pactada— y esconderlos los haría desaparecer de todas las vistas a la vez.

#### `PaymentFilter`


Vive en el modelo y no en el servicio por lo mismo que el de unidades: la página necesita preguntar si un movimiento recién registrado entra en el filtro para avisar cuando no se va a ver.

#### `PaymentFilter.Period`


Un libro de cobros que abriera en «Todo» daría un total histórico donde se espera el del periodo, y es el número que alguien copiaría al cuadre sin mirar el desplegable.

#### `PaymentFilter.HasAnyFilter`


El periodo por defecto no cuenta: si contara, el botón de limpiar saldría siempre y pulsarlo no cambiaría nada.

#### `PaymentFilter.MatchesExceptProvider()`


**Es lo que usa la tira del corte por método.** Esa tira *es* el desglose por canal: si obedeciera al filtro de método, elegir «Stripe» dejaría sus otros cuatro bloques en cero y la tira perdería justo lo que sirve, que es comparar canales. Se comporta como una faceta: filtra por periodo, concepto, estado y búsqueda, y deja el método abierto.

#### `MethodCut`


El importe es **neto**: lo cobrado menos lo devuelto por ese mismo canal. Un reembolso en efectivo sale del cajón de verdad, así que restarlo es lo que hace que la tira cuadre con el dinero que hay dentro.

#### `PaymentKpis`


**Al revés que en Unidades, aquí los KPIs sí siguen al filtro.** En el inventario un indicador que cambiara al teclear sería un recuento de la tabla; en un libro de cobros el periodo *es* la pregunta: «cuánto entró este mes» no se responde con el histórico.

La excepción es `Outstanding`, que no puede seguirlo: el saldo por cobrar sale de las reservas y no de los pagos, y filtrar movimientos por «Stripe» no dice nada sobre lo que el hotel tiene pendiente. Se pasa aparte y la tarjeta lo advierte.

#### `PaymentKpis.From()`


**Parámetro `shown`:** Lo que está en la tabla.

**Parámetro `outstanding`:** Saldo vivo de las reservas. Llega de fuera porque no se puede deducir de una lista de pagos.

En `decimal NetOf(Func<PaymentProvider, bool> side) =>`:

Neto por lado: un reembolso devuelto por Stripe resta del lado
pasarela, no del de recepción, aunque lo dispare un recepcionista.

#### `PaymentKpis.HasMix`


Se exige base positiva y no solo distinta de cero: un periodo donde se devolvió más de lo que entró da una base negativa, y un porcentaje sobre ella saldría invertido —el lado que más devolvió parecería el que más cobró—.

### [`Features/Hospitality/Payments/Models/PaymentMovement.cs`](../../../src/AuraStay.Web/Features/Hospitality/Payments/Models/PaymentMovement.cs)

#### `PaymentMovement`


Es la proyección de `core.Payments` con lo que la fila necesita ya resuelto —código de reserva, huésped, unidad y quién lo registró—, para que la tabla no tenga que navegar relaciones mientras pinta.

**El importe se guarda siempre positivo**, también en los reembolsos. El signo no es un dato: es una consecuencia de `PaymentType.Refund`, y duplicarlo en la columna daría dos fuentes para lo mismo que podrían discrepar. Quien quiera el número con signo usa `SignedAmount`.

#### `PaymentMovement.ServiceOrderCode`


Sale del vínculo de `ops.ServiceOrders.PaymentId`, no de leer `Reference`: la referencia es texto libre que teclea recepción, y adivinar la relación a partir de ella falla justo en los cobros en efectivo, que son los que no traen referencia.

#### `PaymentMovement.PaidAtLocal`


Lo calcula el servicio al proyectar, en vez de ser una propiedad derivada, para que el filtro de periodo sea una función del dato y no de la zona horaria de la máquina donde corre la prueba.

#### `PaymentMovement.IsRefund`

#### `PaymentMovement.IsSettled`


Un intento fallido y uno pendiente no son dinero: el primero no llegó y el segundo aún no. Sumarlos al corte cuadraría la pantalla con una caja que no tiene ese efectivo.

#### `PaymentMovement.CanRefund`


Un pago `Refunded` queda fuera porque ya se devolvió entero; los parciales siguen en `Succeeded`, y cuánto les queda por devolver lo sabe el servicio, que es quien ve las filas enlazadas.

#### `PaymentText`


Viven aquí y no en `Common.Domain` por lo mismo que las de unidades: el dominio dice qué estados existen, y cómo se llaman y de qué color salen es una decisión de esta pantalla.

#### `PaymentText.Label()`

#### `PaymentText.IsGateway()`


Es la partición que mide el KPI de mezcla, y la decide el proveedor y no `RecordedByName`: un reembolso de Stripe lo dispara una persona desde esta pantalla, pero el dinero sigue viajando por la pasarela y en el corte pertenece a ese lado.

#### `PaymentText.DeskProviders`


Un cobro de pasarela no se registra a mano: lo escribe el webhook con su `ProviderEventId`, que es lo que da idempotencia. Tecleado desde aquí entraría sin ese id y la pasarela lo volvería a insertar al llegar su evento, cobrando dos veces en el corte.

### [`Features/Hospitality/Payments/PaymentDetailModal.razor`](../../../src/AuraStay.Web/Features/Hospitality/Payments/PaymentDetailModal.razor)

En `@if (_overlay.IsMounted && Movement is { } m)`:

Detalle de un movimiento, que hace de recibo.

Es solo lectura. Una fila de core.Payments es un hecho contable y no un
formulario: si está mal, se corrige con un reembolso, que deja las dos
líneas a la vista en vez de reescribir la historia.

En `<div class="text-center border-bottom pb-3 mb-3">`:

Importe y estado arriba y en grande: son las dos cosas
que se vienen a comprobar, y así el recibo impreso las
enseña sin tener que leerlo entero.

En `@if (!string.IsNullOrWhiteSpace(m.ProviderEventId))`:

Solo si lo hay. Una fila «Evento: —» en un cobro en
efectivo sugiere que falta un dato, cuando lo
correcto es que no exista.

En `<dt class="col-5 text-muted fw-normal fs-11">Registrado (UTC)</dt>`:

La hora guardada, al pie y en gris: es la que
cuadra con los registros del proveedor cuando la
local y la del extracto no coinciden.

En `[Parameter]`:

Lo busca la página, que ya tiene la lista entera en memoria: pedirlo aquí sería una consulta por cada vez que se abre el detalle.

En `private async Task PrintAsync() =>`:

Devuelve `Task` y no `ValueTask`: `@onclick` construye un `EventCallback`, y un grupo de métodos que devuelve `ValueTask` no convierte.

### [`Features/Hospitality/Payments/PaymentFilterBar.razor`](../../../src/AuraStay.Web/Features/Hospitality/Payments/PaymentFilterBar.razor)

En `<div class="card custom-card mb-3">`:

Barra de filtros en una línea. Sin estado propio: lee el filtro del padre y
emite uno nuevo, igual que las de las otras diez vistas.

En `<div class="col-xl-4 col-lg-4 col-md-6">`:

Buscador: código, huésped o referencia

En `<div class="col-xl-2 col-lg-2 col-md-6">`:

Periodo

En `<div class="col-xl-2 col-lg-2 col-md-6">`:

Método

En `<div class="col-xl-2 col-lg-2 col-md-6">`:

Concepto

En `<div class="col-xl col-lg col-md-6">`:

Estado

En `private Task OnSearchChanged(string? search) =>`:

El campo ya entrega el texto saneado; aquí solo se propaga.

En `private Task OnProviderChanged(ChangeEventArgs e) =>`:

En los tres que siguen, el fallo de parseo ES la opción válida «todos»:
esa opción manda cadena vacía, igual que el selector de categoría de
Unidades. Por eso no se ignora, se traduce a null.

### [`Features/Hospitality/Payments/PaymentKpiRow.razor`](../../../src/AuraStay.Web/Features/Hospitality/Payments/PaymentKpiRow.razor)

En `<div class="row g-3 mb-3">`:

Tira de 4 mini-KPIs, mismo molde que las otras diez vistas.

Aquí sí siguen al filtro, al revés que en Unidades: un libro de cobros
responde «cuánto entró en este periodo», y el periodo es parte de la
pregunta. La excepción es el saldo por cobrar, que sale de las reservas y
no de los pagos; su propia tarjeta lo advierte.

En `new("Ingresos cobrados",`:

Neto y no bruto: es el dinero que el hotel se quedó. El bruto va
en el subtexto porque sin él no se entiende de dónde sale la
resta, y porque es el número que cuadra con el extracto.

En `new("Saldo por cobrar",`:

No lleva periodo y la leyenda lo dice: filtrar movimientos no
cambia lo que el hotel tiene pendiente.

En `: new KpiCard("En línea vs. recepción",`:

Sin cobros no hay mezcla: un «0% · 0%» se leería como un
reparto medido, y no como la ausencia de movimientos.

En `private string Describe()`:

Los fallidos van en el subtexto y no en la cifra porque no son dinero: son intentos que no llegaron, y sumarlos al importe devuelto mezclaría pesos con reintentos. Lo pendiente se menciona cuando lo hay, que es la tercera cosa que mirar cuando el corte no cuadra.

### [`Features/Hospitality/Payments/PaymentMethodStrip.razor`](../../../src/AuraStay.Web/Features/Hospitality/Payments/PaymentMethodStrip.razor)

En `<div class="card custom-card mb-3">`:

Corte de caja por canal: una tira fina con los cinco métodos.

Es una faceta, no un filtro más: obedece al periodo, al concepto, al estado
y a la búsqueda, pero NO al desplegable de método. Si lo obedeciera, elegir
«Efectivo» dejaría los otros cuatro bloques en cero y la tira perdería lo
único que sirve, que es comparar canales de un vistazo.

Cada bloque es además un atajo: pulsarlo filtra por ese método, y volver a
pulsarlo lo suelta. Es el gesto que ya se espera de una tira así, y ahorra
ir al desplegable para la pregunta más frecuente del cuadre.

En `<span class="d-block fw-semibold @(cut.Count == 0 ? "text-muted" : "")">`:

El cero se apaga: un canal sin movimientos no es un
dato que mirar, y en negro competiría con los que sí
tienen dinero.

### [`Features/Hospitality/Payments/PaymentTable.razor`](../../../src/AuraStay.Web/Features/Hospitality/Payments/PaymentTable.razor)

En `@if (Movements.Count == 0)`:

Libro de movimientos. Siete columnas y dos acciones.

Cada fila es un hecho contable, así que no hay edición ni borrado en
ninguna: un cobro mal registrado se corrige con un reembolso, que deja las
dos filas a la vista. Es la misma razón por la que core.Payments tiene sus
tres claves foráneas en Restrict.

En `<code class="fs-11 text-muted">@m.ReferenceLabel</code>`:

Monoespaciada porque es un
identificador que se compara
carácter a carácter con el extracto
del proveedor.

En `<RowActions MenuLabel="@($"Acciones del cobro de {m.GuestName}")" Actions="@([`:

Devolver solo sale en cobros liquidados
que no sean ya un reembolso. Un pago
«Reembolsado» tampoco lo enseña: ya se
devolvió entero.

En `<td>`:

Fecha y referencia

En `<td>`:

Reserva, huésped y unidad

En `<td>`:

Método

En `<td>`:

Concepto

En `<td class="text-end">`:

Monto

En `<td>`:

Estado

En `<td>`:

Quién lo registró

En `<td class="text-end">`:

Acciones

En `if (!ReferenceEquals(_lastMovements, Movements)) _currentPage = 1;`:

Un filtro o una recarga entrega otra lista: se vuelve a la primera página.

### [`Features/Hospitality/Payments/Payments.razor`](../../../src/AuraStay.Web/Features/Hospitality/Payments/Payments.razor)

En `<PageTitle>Pagos y cortes · AuraStay</PageTitle>`:

Vista de Pagos y cortes (Features/Hospitality/Payments).

Undécima vista del módulo. Las diez anteriores generaban dinero —reservas,
tarifas, extras, cupones— pero ninguna enseñaba el que había entrado.

Va contra SQL como Cupones, Extras, Propiedad y Unidades: core.Payments
existe desde la migración inicial, está sembrada desde las reservas y
tiene cosas que un mock no podría imitar —el índice único de
(Provider, ProviderEventId) que da idempotencia al webhook, y las claves
foráneas en Restrict que impiden que una fila de dinero se borre por
arrastre—.

Desde el 15 de diciembre de 2026, el menú, el dashboard y los avisos enlazan
a `/operation/payments`, dentro de Operación. `/hospitality/payments` y
`/operacion/pagos` siguen como alias de la misma vista para los enlaces anteriores.
Los movimientos usan SQL y los cortes de turno
se guardan en SQL con su instantánea de arqueo.

Dos cosas la separan de las demás vistas del módulo:

1. Los KPIs SIGUEN al filtro, al revés que en Unidades. Allí un indicador
que cambiara al teclear sería un recuento de la tabla; aquí el periodo
es la pregunta: «cuánto entró este mes» no se contesta con el
histórico. La excepción es el saldo por cobrar, que sale de las
reservas y se pide aparte.

2. No hay edición ni borrado de filas. Un movimiento es un hecho
contable: si está mal, se corrige con un reembolso, que deja las dos
líneas a la vista en vez de reescribir lo que pasó.

En `<div class="page-header-breadcrumb mb-3">`:

Start::page-header

En `if (tab == 1) _cashSnapshot = await _cashStore.GetSnapshotAsync();`:

Relee el turno y sus movimientos al entrar en caja.

En `private DateOnly _today = DateOnly.FromDateTime(DateTime.Now);`:

Se guarda en vez de leer el reloj en cada filtrado para que un circuito abierto toda la noche no cambie de «hoy» a mitad de un cuadre, moviendo filas de sitio sin que nadie haya tocado nada. Se refresca en cada recarga, que es cuando el cambio sí tiene sentido.

En `_payable = await Store.PayableBookingsAsync();`:

Las reservas con saldo alimentan el selector del alta y, sumadas,
el KPI de saldo por cobrar. Una sola consulta para las dos cosas.

En `private void Recalculate()`:

Separado de `ReloadAsync` porque cambiar de filtro no necesita ir a la base: el libro entero ya está en memoria, y volver a pedirlo por cada tecla del buscador serían dos consultas por pulsación.

En `var forStrip = _all.Where(m => _filter.MatchesExceptProvider(m, _today)).ToList();`:

La tira ignora el filtro de método a propósito: es el desglose POR
método, y obedecerlo dejaría sus otros cuatro bloques en cero.

En `_reversed = movement.RefundsPaymentId is { } originalId`:

El cobro que revierte sale de la lista que ya está en memoria.

En `_refundable = await Store.RefundableAsync(movement.Id);`:

Lo devolvible se pregunta a la base y no se deduce de la lista: la
suma de lo ya devuelto es justo el dato que no puede ir con retraso.

En `private async Task<string?> RegisterAsync(PaymentDraft draft)`:

Llama a `StateHasChanged` a mano por lo mismo que las otras pantallas: `OnSubmit` es un `Func<,>` —hace falta para devolver el error dentro del modal— y Blazor no re-renderiza al volver de uno.

En `var what = $"Cobro de {saved.AmountLabel} registrado en {saved.BookingCode} "`:

El metodo NO se pasa a minusculas: "Stripe", "Mercado Pago" y
"Terminal POS" son nombres propios y una sigla, y en minusculas se
leen como una errata. El concepto si, que es un nombre comun.

En `var hidden = !_filter.Matches(saved, _today);`:

Si el cobro no entra en el filtro activo se dice. Registrar un pago
con el periodo en «Hoy» y fecha de la semana pasada, y no verlo
aparecer, se lee como que el alta falló.

En `var left = _payable.FirstOrDefault(b => b.Id == saved.BookingId);`:

El saldo que quedó, releído: es la pregunta siguiente de quien cobra.

En `private async Task ExportAsync()`:

Exporta lo filtrado y no el libro entero: el botón está al lado del periodo, y bajar el histórico cuando la pantalla enseña un mes sería lo contrario de lo que se acaba de pedir.

En `private static string BuildCsv(IReadOnlyList<PaymentMovement> rows)`:

Separado por punto y coma y con los números en cultura invariante. Es la combinación que abre bien en un Excel en español: la coma es el separador decimal aquí, así que un CSV con comas partiría «1234,56» en dos columnas.

El importe va con signo, al revés que en la base: una hoja de cálculo suma la columna, y sin signo el total saldría inflado por los reembolsos en vez de descontarlos.

En `private static string Cell(string? value)`:

Un nombre de huésped puede traer punto y coma o comillas, y sin escaparlos la fila se parte en columnas de más y desplaza todo lo que viene detrás, importe incluido.

### [`Features/Hospitality/Payments/RefundModal.razor`](../../../src/AuraStay.Web/Features/Hospitality/Payments/RefundModal.razor)

En `@if (_overlay.IsMounted && Movement is { } m)`:

Confirmación de reembolso, total o parcial.

No modifica el cobro: escribe una fila nueva de concepto «Reembolso» que
apunta al original por RefundsPaymentId. El original solo cambia de estado
cuando ya no queda nada por devolver, y eso lo decide el servicio, que es
quien sabe cuánto se ha devuelto antes.

En `<div class="border rounded p-2 mb-3 fs-12">`:

Qué se está devolviendo, antes de pedir nada. El
botón de la tabla es un icono, así que esta es la
primera vez que se ve de qué cobro se trata.

En `<div class="mb-3">`:

Importe

En `<div class="mb-2">`:

Motivo

En `_form = new RefundForm { Amount = Refundable };`:

Arranca con el total devolvible: devolver entero es el caso
normal, y el parcial es quien tiene que teclear.

En `private string? OverLimit(decimal amount)`:

El tope es lo que queda por devolver, no el importe del cobro:
devolver dos veces lo mismo sacaría dinero que nunca entró. Si se
teclea de más, se avisa y no se envía. Antes se recortaba en silencio y
se podía devolver una cifra distinta de la escrita.

### [`Features/Hospitality/Payments/RegisterPaymentModal.razor`](../../../src/AuraStay.Web/Features/Hospitality/Payments/RegisterPaymentModal.razor)

En `@if (_overlay.IsMounted)`:

Alta de un cobro en recepción.

Mismo patrón de overlay que el resto de la app: clases de Bootstrap movidas
desde C# y OverlayAnimator secuenciando las fases.

Solo cobra por los tres canales manuales. Un cobro de pasarela lo escribe
su webhook con el ProviderEventId que le da idempotencia; tecleado aquí
entraría sin ese id y el evento del proveedor lo insertaría otra vez al
llegar, dejando la reserva cobrada dos veces.

En `@if (_selected is { } selected)`:

El resumen inline es el que evita el error que
importa: cobrar sin saber cuánto se debe. Sale
en cuanto hay reserva elegida y antes de que se
teclee el importe.

En `<Flatpickr id="pg-date" class="form-control"`:

El Flatpickr del tema, como en el resto
del panel. El tope de «hoy» lo pone
MaxDate y no el atributo max: el
calendario deshabilita los días
futuros en vez de dejar elegirlos y
rechazarlos después.

En `<div class="mb-3">`:

Reserva

En `<div class="col-md-6">`:

Método

En `<div class="col-md-6">`:

Concepto

En `<div class="col-md-6">`:

Importe

En `<div class="col-md-6">`:

Fecha

En `<div class="col-12">`:

Referencia

En `private int _numberGeneration;`:

Mismo remedio que en Propiedad, Extras, Cupones, el motor y Unidades: si el recorte devuelve el valor que el modelo ya tenía, Blazor no ve cambio de atributo y deja en la caja lo que se tecleó. Cambiar la clave en cada cambio obliga a redibujar el nodo.

En `_dateOptions = new FlatpickrOptions`:

El calendario no deja elegir mañana: el tope es hoy.

En `private void OnBookingChanged(ChangeEventArgs e)`:

── Campos ──

En `private void OnAmountChanged(ChangeEventArgs e)`:

El tope es el saldo de la reserva elegida, no un número fijo: cobrar de más no es un cobro grande, es un error. El servicio lo vuelve a comprobar porque el saldo puede haber cambiado mientras el modal estaba abierto.

En `_form.PaidOn = date > _today ? _today : date;`:

Hacia atrás sin límite —un cobro se puede registrar tarde— pero
nunca hacia delante: el corte de hoy no puede incluir dinero que no
ha llegado. El calendario ya no ofrece días futuros, pero el
recorte se queda: es la regla de negocio, y no depende de que el
control de turno la respete.

En `_ = InvokeAsync(StateHasChanged);`:

OnChange es un Action, no un EventCallback: hay que volver al
contexto del circuito a mano para redibujar.

En `private async Task SubmitAsync()`:

── Guardado ──

### [`Features/Hospitality/Payments/Services/CashCutRules.cs`](../../../src/AuraStay.Web/Features/Hospitality/Payments/Services/CashCutRules.cs)

#### `CashCutRules`


`Validate` y `Reconcile` los usan el servidor y la vista previa de la pantalla, para que los dos juzguen un corte con la misma vara.

Lo que el servidor añade y la vista no puede: el esperado lo recalcula él con lo que hay en la base, y las identidades se buscan en el personal real de la propiedad, no en una lista que mande el navegador.

#### `CashCutRules.IdentitySource()`


Solo la sesión está comprobada. Si contó otra persona, el ticket lo dice: un arqueo que afirma una identidad que nadie verificó es peor que uno que admite que es declarada.

#### `CashCutRules.Outflow()`


**Parámetro `cashOnHand`:** El efectivo esperado en caja en este momento.

**Desde el 15 de diciembre de 2026 el mensaje ya no dice cuánto hay** («No hay tanto efectivo en tu caja»). Antes enseñaba el importe, y con eso bastaba probar una salida grande para saber el esperado y romper el conteo a ciegas.

#### `CashCutRules.Validate()` · conteo a ciegas

Desde el 15 de diciembre de 2026 **las observaciones ya no son obligatorias cuando hay diferencia**. Pedirlas delataba el esperado: bastaba con que el error saltara o no. El motivo se deja después de guardar, con `CashShiftStore.ExplainAsync`. El tope de las observaciones es `MaxNotes` (1000, igual que la columna).

#### `CashCutRules.HasDifference()`

Se lee del corte guardado, no del borrador: el efectivo contado contra el esperado y las confirmaciones de transferencia y terminal contra lo suyo. Las pasarelas no cuentan, porque en los cortes nuevos van en cero.

### [`Features/Hospitality/Payments/Models/CashShiftViews.cs`](../../../src/AuraStay.Web/Features/Hospitality/Payments/Models/CashShiftViews.cs) · conteo a ciegas

#### `CashShiftRow.Blind()` y `CashShiftRow.IsBlind`

Decisión del usuario del 14 de diciembre de 2026 (apartado 96.1 de la bitácora): quien cierra su caja **no ve lo esperado hasta guardar el corte**. Así cuenta de verdad y no acomoda su número.

- **No basta con esconderlo en la vista:** el dato llegaría al navegador. `CashShiftService.GetSnapshotAsync` aplica `Blind()` a la caja abierta antes de devolverla.
- **Qué se pone en cero:** cobros, reembolsos y el esperado y el confirmado de cada banco. Con eso `ExpectedCash` ya no vale, y la vista lo sabe por `IsBlind`.
- **Qué se queda:** el fondo de apertura y las salidas. Son lo que la persona puso o sacó con su propia mano.
- **Dónde no se aplica:** `CashShiftStore` sigue devolviendo la caja completa, porque la necesitan el corte, las salidas y las pruebas. Por eso la regla va en el servicio, que es lo que llega a la pantalla.
- **Los cortes guardados** (`CashCutRow.Shift`) vienen completos: ya se contó.

#### `CashShiftStamp`


**Desde el 14 de diciembre de 2026 sella con la cajita de quien mueve el dinero**, no con «la caja del hotel»: `ForAsync` recibe el usuario y busca su turno abierto (`OpenedByUserId`). Lo llaman todos los sitios que escriben en `core.Payments` con una persona detrás: el cobro al registrar la llegada (`BookingService`), Pagos (cobro y reembolso), la entrega y la anulación de un pedido (`GuestOrderStore`) y el cobro de una cuenta de mesa (`TableCheckStore`).

- **Efectivo sin cajita abierta se rechaza** (`MissingCashBox`, `RequireAsync`, mensaje `NoOpenBoxMessage`): ese dinero no entraría en ningún corte. Terminal y transferencia sí se registran sin cajita, porque el banco los guarda solos.
- **Las pasarelas no se sellan y ya no entran en ninguna cajita:** con varias cajitas abiertas a la vez, contarlas por la ventana del turno las sumaría dos veces, y no son dinero de nadie. Los importes de Stripe y Mercado Pago de los cortes nuevos quedan en cero.

### [`Features/Hospitality/Payments/Services/CashShiftService.cs`](../../../src/AuraStay.Web/Features/Hospitality/Payments/Services/CashShiftService.cs)

#### `CashShiftService`


**El contrato con la pantalla:**

- `GetSnapshotAsync()` ya no recibe la tarjeta de sesión: la construye el servidor (`SessionStaff`). Desde el 15 de diciembre de 2026 devuelve la caja abierta **a ciegas** (`CashShiftRow.Blind()`). El panel de inicio la lee por aquí, así que su «Caja» tampoco enseña el esperado (`DashboardCash.ExpectedCash` viene `null`).
- `ExplainAsync()` deja el motivo de una diferencia en un corte propio ya guardado. Pide editar Pagos.
- `Active` puede venir `null`: no hay turno abierto y la pantalla tiene que ofrecer `OpenAsync`, con el fondo de `SuggestedOpeningFloatAsync`.
- Las salidas de efectivo se registran con `RegisterOutflowAsync`.
- `Staff` es el personal activo de la propiedad, con ids `Guid` en texto.

Ver: `Pagos y cortes`. Abrir, registrar salidas y cortar: `Pagos y cortes · editar`, el mismo permiso que cobrar.

#### `CashShiftService.OpenAsync()`


**Parámetro `command`:** Generado por la pantalla al abrir el diálogo; un reintento no abre dos turnos.

#### `CashShiftService.RegisterOutflowAsync()`


**Parámetro `command`:** Generado por la pantalla al abrir el formulario.

#### `CashShiftService.PropertyId`

### [`Features/Hospitality/Payments/CashBoxesToday.razor`](../../../src/AuraStay.Web/Features/Hospitality/Payments/CashBoxesToday.razor) · pestaña «Cajas de hoy» · 14 de diciembre de 2026

- **Quién la ve:** solo quien tiene el crítico de Pagos (`_canSeeBoxes` en `Payments.razor`). Para los demás la pestaña no existe.
- **Qué lee:** `DayAsync`, `ReviewAsync` y `SaveRulesAsync`, que ya pedían ese permiso en el servidor.
- **Día:** por defecto hoy; se puede elegir otro día pasado.
- **Columna «Abrió · cerró»:** horas reales, no horarios de turno. No hay fila de «sin abrir», porque eso supondría saber quién debía trabajar, y eso es de RH.
- **Revisar una bandera:** se abre desde su fila. Nadie ve «Revisar» en su propia caja, y el servidor también lo impide.
- **Reglas:** el formulario guarda las tres juntas.
- **Fondo por defecto:** es uno solo para el hotel. Quien necesite otro lo lleva en su ficha (`StaffAccessService.SaveCashFloatAsync`).

La pestaña de antes se llama ahora «Mi caja y cortes». `CashShiftPanel` habla de «mi caja» en lugar de «turno» porque cada caja es de una persona.

### [`Features/Hospitality/Payments/Services/CashShiftStore.cs`](../../../src/AuraStay.Web/Features/Hospitality/Payments/Services/CashShiftStore.cs)

#### `CashShiftStore`


**Implementa el contrato de `CashShiftViews.cs`.** Abre turno, registra salidas y corta.

**Cada turno es la cajita de una persona** (14 de diciembre de 2026): quien la abre es su dueño (`OpenedByUserId`), y solo él cobra en ella, saca efectivo de ella y la cuenta. Puede haber varias abiertas a la vez, una por persona (`UX_CashShifts_OneOpen` es único por propiedad **y** persona). Todos los métodos buscan la cajita del usuario que llama.

**De dónde sale el esperado.** Efectivo, transferencia y terminal: los movimientos de `core.Payments` sellados con la cajita. Las pasarelas ya no cuentan (ver `CashShiftStamp`). Salidas: las de `ops.CashOutflows` y las compras de Insumos pagadas en efectivo **por esa persona** (`SupplyMovements.StaffUserId`), leídas de su fila y nunca copiadas.

- **Cuenta su dueño:** `SaveCutAsync` rechaza un corte cuyo «Contó» no sea el dueño de la cajita. El Z sigue pidiendo que reciba otra persona: a quien se entrega el sobre.
- **Fondo sugerido:** el `CashFloat` de la persona (`auth.Users`) o, si no tiene, el `DefaultFloat` del hotel. Ya no es lo que dejó el último Z: con sobre, cada quien entrega todo y recibe su fondo al abrir.
- **Bandera roja:** al guardar un Z se congela el tope del hotel (`DiscrepancyLimit`) y se marca `IsFlagged` si la diferencia, faltante o sobrante, lo pasa (`CashCutRules.IsFlagged`). Desde el conteo a ciegas, el motivo se deja después con `ExplainAsync`.
- **Vista de gerencia:** `DayAsync` da las cajitas del día (las abiertas ese día y las que siguen abiertas). De una abierta no da lo esperado: nadie puede avisar antes de que cuente. Cuenta también las banderas del mes de cada persona.
- **Revisión:** `ReviewAsync` deja nota y revisor; la bandera se queda. Pide nota, no la hace el dueño de la cajita y no se revisa dos veces.
- **Reglas del hotel:** `SettingsAsync` y `SaveRulesAsync` sobre `ops.PropertyCashSettings`; sin fila valen 50 de tope, 500 de salida sin autorización y 0 de fondo. Desde el 15 de diciembre de 2026, `CashShiftService.RegisterOutflowAsync` aplica el límite: superarlo requiere autorización de otra persona con dos PIN; igualarlo no. La pantalla local ya envía esa autorización. Falta validar el flujo real en dev.
- **Servicio:** `CashShiftService.DayAsync`, `ReviewAsync` y `SaveRulesAsync` piden el permiso crítico de Pagos; `GetRulesAsync`, ver.

**Recibe la propiedad y el usuario de quien llama**, sin sesión propia, igual que `GuestOrderStore`: así se prueba contra la base sin montar un circuito. Los permisos los comprueba `CashShiftService`.

#### `CashShiftStore.GetSnapshotAsync()`

#### `CashShiftStore.CreateDraftAsync()`


El fondo que se queda arranca en el de apertura, que es lo normal: el turno siguiente empieza con lo mismo que empezó este.

Desde el 15 de diciembre de 2026 **las confirmaciones de transferencia y terminal empiezan en cero**. Antes venían con lo esperado, y eso era enseñarlo. Quien cuenta las escribe con sus comprobantes.

#### `CashShiftStore.ExplainAsync()`

El motivo de la diferencia, que se deja ya con el resultado a la vista:

- solo el dueño de la caja;
- solo si hubo diferencia (`CashCutRules.HasDifference`);
- una sola vez;
- antes de que gerencia lo revise.

Una sola vez, para que no se reescriba después de una conversación con gerencia. La escritura es condicional en SQL (`Notes = ''` y sin revisión) porque el corte no tiene `RowVersion`: si gerencia revisa en el mismo instante, gana la revisión.

#### `CashShiftStore.OpenAsync()`


**Parámetro `command`:** El comando del botón: un doble clic devuelve el mismo turno.

**Parámetro `openedBy`:** El usuario de la sesión. Nunca uno elegido en pantalla.

En `if (await OpenShiftAsync(propertyId, tracked: false, ct) is not null)`:

Lo que chocó fue el índice de «una sola caja abierta»: otra
recepción abrió en el mismo instante.

#### `CashShiftStore.RegisterOutflowAsync()`


No deja sacar más de lo que debería haber. Las compras de Insumos no pasan por aquí: ya se cuentan desde su movimiento.

#### `CashShiftStore.SaveCutAsync()`


**Parámetro `recordedBy`:** El usuario de la sesión: el único cuya identidad está comprobada.

El esperado se recalcula aquí, con lo que hay en la base ahora; del borrador solo se toman el conteo, las confirmaciones de banco, las identidades declaradas y las observaciones.

**El PIN de mostrador no se guarda ni se verifica**: no existe todavía un directorio de personal con PIN contra el que comprobarlo. Por eso `IdentitySource` dice «declarada» cuando contó otra persona.

En `draft.CounterPin = "";`:

El PIN no sale de esta llamada, pase lo que pase.

En `return await CutByCommandAsync(propertyId, draft.CommandId, ct)`:

Si el que se adelantó fue este mismo comando —un doble envío—,
el corte ya existe y es el bueno.

#### `CashShiftStore.LiveAsync()`

En `var desk = await db.Payments.IgnoreQueryFilters().AsNoTracking()`:

Lo de mostrador, por el sello. Se traen las filas y se suma aquí: son
las de un turno, y así el criterio de qué cuenta queda en un sitio.

En `var gateways = await db.Payments.IgnoreQueryFilters().AsNoTracking()`:

Las pasarelas, por la ventana: nadie las registra en recepción.

#### `CashShiftStore.OutflowsOfAsync()`


Las compras se leen por la ventana del turno: su hora la pone el servidor al registrarlas, no quien las teclea, así que no hay compra de ayer que caiga hoy.

#### `CashShiftStore.Shifts()`

#### `CashShiftStore.StaffAsync()`


Sale de `auth.Users`. Ya no hay nombres de muestra: un arqueo solo puede nombrar a alguien que tiene cuenta en esta propiedad.

En `return [.. users.Select(u => new CashStaffCard(u.Id.ToString(), u.FullName))];`:

El id se convierte a texto aquí y no en la consulta: SQL Server lo
devuelve en mayúsculas y no casaría con el de la sesión.

### [`Features/Hospitality/Payments/Services/PaymentService.cs`](../../../src/AuraStay.Web/Features/Hospitality/Payments/Services/PaymentService.cs)

#### `PaymentService`


Va contra SQL como Cupones, Extras, Propiedad y Unidades. La tabla existe desde la migración inicial, está sembrada desde las reservas y tiene columnas que un mock no podría imitar: el índice único de `(Provider, ProviderEventId)` que da idempotencia al webhook, y las tres claves foráneas `Restrict` que impiden que una fila de dinero desaparezca por arrastre.

**Todas las escrituras recalculan `Bookings.PaidAmount`** sumando las filas de pago de la reserva. Esa columna es una caché de lo que dice `core.Payments`, y mantenerla sumando o restando el importe del movimiento acumularía desvíos en cuanto un reembolso fallara a medias. Recalcular cuesta una consulta y no puede divergir.

#### `PaymentService.Denied(UserGrants, bool)`


Desde el 14 de diciembre de 2026, **el servidor revisa el permiso antes de mover dinero**. Hasta entonces la página solo pedía «ver» Pagos, y con eso se podía registrar un cobro y reembolsar cualquier importe.

- Registrar un cobro pide **editar** Pagos.
- Pedir un reembolso pide **editar** Pagos, y lo **autoriza otra persona** con el permiso crítico (ver `TwoPinApproval`, antes `RefundApproval`). Unas horas antes, el mismo 14 de diciembre de 2026, reembolsar pedía el crítico a quien lo hacía; la autorización con dos PIN lo cambió.

Es estática para que las pruebas la recorran sin sesión, y la página la usa para esconder «Registrar pago» y «Devolver» a quien no puede. El texto del rechazo vive en `NoRegisterMessage` y `NoRefundMessage`.

#### `TwoPinApproval` y `TwoPinVerifier` · autorización con dos PIN y bloqueo · 15 de diciembre de 2026

El 15 de diciembre de 2026 la autorización del reembolso pasó a ser **una pieza compartida**:

- `RefundApproval` se llama ahora `TwoPinApproval`, y `RefundApprover` se llama `CashApprover`.
- `PaymentService.RefundApproversAsync` pasó a `ApproversAsync`.
- La comprobación contra la base vive en `TwoPinVerifier` (registrado en `Program.cs`).

La usan tres sitios, con la misma regla de dos personas y dos PIN:

- el reembolso (`PaymentService.RefundAsync`);
- la salida de efectivo por encima del tope (`CashShiftService.RegisterOutflowAsync`);
- el cobro fechado en otro día por alguien sin el crítico de Pagos (`PaymentService.RegisterAsync`).

**Bloqueo del PIN.** Lo decidió el usuario el 15 de diciembre de 2026: al **quinto fallo seguido** el PIN se bloquea (`auth.Users.PinLockedAtUtc`), y solo lo desbloquea otra persona con el permiso crítico de Usuarios.

- **Cuenta por persona:** cada fallo cuenta para el dueño del PIN equivocado (`FailedPinAttempts`), sea quien pide o quien autoriza. Un acierto la pone en cero.
- **Escritura atómica:** el incremento y el bloqueo van en un solo `ExecuteUpdate`. Dos intentos a la vez no se pisan.
- **Avisos:** dicen cuántos intentos quedan (`AfterFailure`). En el log queda cada fallo con el id y la acción, nunca el PIN.
- **Lista de quien autoriza:** no ofrece a nadie con el PIN bloqueado.
- **Desbloqueo:** con `StaffAccessService.UnlockPinAsync` o asignando un PIN nuevo. Nadie se desbloquea a sí mismo, ni con un PIN nuevo.
- **Riesgo aceptado:** alguien puede bloquear el PIN de un supervisor tecleando mal a propósito. Queda en el log con su id, y el supervisor sigue entrando al sistema; solo no autoriza hasta que lo desbloqueen.

`CheckAsync` recibe ya leídos los permisos de quien autoriza. `FailureAsync` los lee con `AccessGrantCache` y la llama. Se separó para probar el bloqueo contra SQL sin montar la caché.

#### `TwoPinApproval` (antes `RefundApproval`) · reembolso con dos PIN


Un reembolso lo **pide** quien atiende con su PIN de mostrador y lo **autoriza** otra persona con su PIN y el permiso crítico de Pagos. Así lo decidió el usuario sobre la maqueta: lo autoriza alguien de arriba y lo confirma quien está.

- **Dos personas, siempre:** ni el administrador se autoriza a sí mismo (`SelfApprovalMessage`). En un hotel con una sola persona con permiso crítico, esa persona pide y otra con crítico autoriza; si no hay otra, no hay reembolso desde Pagos.
- **Quién puede autorizar:** se mira con `AccessGrantCache.ForUserAsync(id)`, que lee los permisos de alguien que no es la sesión, con sus excepciones, y da todo al administrador. `RefundApproversAsync` llena la lista del modal: activos de la propiedad, con PIN, sin quien pide.
- **Los PIN:** se comprueban con el `IPasswordHasher<User>` de Identity, el mismo que los cifra en Usuarios y roles. Primero el de quien pide (`PinFailure`). Un PIN que falla deja una advertencia en el log con el id de su dueño, nunca el PIN. Desde el 15 de diciembre de 2026 hay bloqueo al quinto fallo seguido (ver arriba).
- **Qué se guarda:** `Payments.ApprovedByUserId` en la fila del reembolso; el detalle del movimiento lo enseña como «Autorizó». Los PIN no se guardan y el modal los borra tras cada intento.
- La anulación de un pedido de servicio (`GuestOrderStore.ReverseAsync`) también escribe un reembolso, pero no pasa por aquí: la hace quien tiene el permiso crítico de Servicio.

#### `PaymentService.OwingStatuses`


Una cancelada no se cobra, y una que ya salió cerró su folio: si debe algo es una incidencia de cobranza y no saldo de operación.

#### `PaymentService.AllAsync()`

**Todo el dinero, no solo el de reservas** (29 dic 2026). Antes la consulta unía cada cobro con su reserva y dejaba fuera las mesas y los eventos, que sí entran al corte, a los reportes y al panel: Pagos no cuadraba con la caja y el cobro a un comensal externo no tenía dónde consultarse. Ahora las uniones son opcionales y `PaymentMovement.Source` dice de dónde viene: hospedaje, restaurante externo, restaurante hospedado o evento.

- La propina sale como movimiento y suma en la tira por método, igual que en el corte. En «Ingresos cobrados» va aparte, porque es del personal; es la misma regla que en reportes y panel.
- Lo cargado al folio de un hospedado no sale como cobro de mesa: todavía no es dinero. Sale cuando paga su reserva.
- Desde aquí se devuelven los cobros de reservas y de mesas. Los de eventos, desde Solicitudes.
- **Un cobro devuelto entero cuenta como cobrado y lo resta su reembolso** (`PaymentMovement.MovedMoney`). Antes Pagos, Reportes y el panel dejaban fuera el cobro y además restaban el reembolso: lo descontaban dos veces. El corte de caja ya lo hacía bien.

#### `PaymentService.RefundTableAsync()`

Las mismas reglas que una reserva: motivo, dos PIN, caja abierta si es efectivo y nunca más de lo que queda. Toma el candado de la mesa (`DbLocks.Table`) para no cruzarse con un cobro y lo deja en la auditoría de Restaurante. No toca la cuenta ni reabre la mesa. **La propina no se devuelve:** es del personal y puede estar ya repartida.
- Una unidad o un restaurante dados de baja ya no esconden sus cobros.


Una sola consulta con los tres `join` resueltos. La página filtra en memoria sobre esto: el libro de una propiedad son cientos de filas, no millones, y repetir la consulta por cada tecla del buscador costaría más que recorrer la lista.

En `join s in db.ServiceOrders.AsNoTracking() on p.Id equals s.PaymentId into services`:

Un cobro puede venir de entregar un pedido de servicio. El
vínculo lo guarda el pedido, así que se busca desde ahí y no
leyendo la referencia tecleada.

En `join v in db.ServiceOrders.AsNoTracking() on p.Id equals v.RefundPaymentId into reversals`:

Y el reembolso de una entrega anulada, por el vínculo inverso.

En `PaidAtLocal = r.PaidAtUtc.ToLocalTime()`:

La conversión ocurre aquí, una vez, y no en el modelo: así el
filtro de periodo trabaja sobre un dato y no sobre el reloj.

#### `PaymentService.OutstandingAsync()`


No lleva periodo a propósito: es una foto del presente, no un flujo. Un saldo «de la semana pasada» no significa nada —o se debe o no se debe—.

#### `PaymentService.RefundableAsync()`


Suma los reembolsos que apuntan a él por `RefundsPaymentId`. Antes de que esa columna existiera había que adivinarlo comparando referencias, y los cobros en efectivo no traen ninguna.

#### `PaymentService.RegisterAsync()`


Solo los tres canales manuales. Un cobro de pasarela tecleado aquí entraría sin `ProviderEventId`, y cuando llegase el webhook con el suyo el índice único no lo pararía: la reserva quedaría cobrada dos veces y el corte cuadraría con el doble de dinero del que hay.

En `if (amount > balance)`:

Cobrar de más no es un cobro: es un error de tecleo o un depósito
que necesita otro concepto. Se para aquí y no en el formulario
porque el saldo puede haber cambiado desde que se abrió el modal.

En `ProviderEventId = null,`:

Sin evento: no hubo webhook. El índice único está filtrado por
`IS NOT NULL` justo para que estas filas no compitan entre sí.

En `var shift = await CashShiftStamp.ForAsync(db, propertyId, session.Id, draft.Provider, ct);`:

El turno se sella al registrar, no se deduce de `PaidOn`: un
cobro de ayer tecleado hoy entra en la caja de hoy, que es
donde está el dinero.

**La fecha del cobro** (`PaymentService.Dating`, desde el 15 de diciembre de 2026). Cerraba el tercer hueco de Pagos: cualquiera con editar podía fechar un cobro en otro día, y con eso moverlo de periodo en Reportes y en el corte del día.

- **Hoy** pasa sin más.
- **Un día anterior** pasa si quien cobra tiene el crítico de Pagos (`CanBackdateAloneAsync`). Si no, lo autoriza otra persona con dos PIN (`PaymentDraft.RequesterPin`, `ApproverId` y `ApproverPin`), y queda en `ApprovedByUserId`.
- **Una fecha futura** no pasa nunca (`FutureDateMessage`). Antes solo lo impedía el calendario de la pantalla.

#### `CashShiftService.RegisterOutflowAsync()` · salida por encima del tope

Una salida que pasa `OutflowLimit` (`CashCutRules.NeedsApproval`; alcanzarlo justo no cuenta) la autoriza **siempre otra persona**, con el crítico de Pagos y su PIN, más el PIN de quien saca el dinero (`CashApproval`). Ni gerencia se autoriza a sí misma: lo decidió el usuario el 15 de diciembre de 2026.

- **Doble defensa:** el servicio comprueba los PIN, y el almacén vuelve a mirar el tope y rechaza la salida si no trae `approvedBy`. Así nadie que llame al almacén directamente se salta la regla.
- **`ops.CashOutflows.ApprovedByUserId`** guarda a quien autorizó.
- **El reparto de propinas no pasa por el tope** (`computedByServer: true` en `TipPayoutStore`). El tope vigila lo que alguien teclea; el importe del reparto lo calcula el servidor con las propinas del día. Con el tope por defecto de $500, el reparto de un día normal se habría bloqueado.
- **Las compras de Insumos en efectivo tampoco pasan:** no son salidas registradas aquí, se leen de su movimiento.
- `OutflowLimitAsync` y `ApproversAsync` le dan a la pantalla el tope y la lista de quién puede autorizar.

#### `PaymentService.RefundAsync()`


Escribe una fila nueva en vez de tocar la original: el libro es un registro de hechos y el cobro ocurrió. La original solo cambia de estado a `Refunded` cuando ya no queda nada por devolver.

En `Provider = original.Provider,`:

Mismo canal que el cobro: el dinero vuelve por donde vino, y
mezclarlo descuadraría los dos cortes a la vez.

En `Amount = amount,`:

En positivo, como el resto. El signo lo pone el concepto.

En `RecordedByUserId = session.Id,`:

Siempre hay una persona detrás, también si el cobro fue de
pasarela: el reembolso lo decide alguien desde esta pantalla.

En `var refundShift = await CashShiftStamp.ForAsync(db, propertyId, session.Id, original.Provider, ct);`:

El reembolso sale de la cajita de quien lo registra, aunque el cobro
entrara en otro turno.

En `if (amount == refundable)`:

Entero: el cobro pasa a «Reembolsado» y deja de ofrecer el botón.
Parcial: sigue «Exitoso», porque todavía queda dinero devuelto a
medias que puede devolverse del todo más tarde.

#### `PaymentService.CollectedAsync()`


Cobros menos reembolsos. Lo pendiente y lo fallido no cuentan: la columna dice cuánto dinero ha entrado, no cuánto se ha intentado.

**Un cobro en `Refunded` sí cuenta.** Al devolverlo entero cambia de estado y además se crea la fila del reembolso. Antes solo se sumaba lo `Succeeded`, así que se restaba dos veces y la reserva quedaba en negativo.

#### `PaymentService.SaveAsync()`


El movimiento y `Bookings.PaidAmount` van en el mismo guardado. El `RowVersion` de la reserva hace que, de dos cobros o reembolsos cruzados, el segundo no guarde nada y reciba `PaymentCommands.RaceMessage`.

#### `CashShiftStamp.ForAsync()`


Marca la caja como modificada para que su `RowVersion` entre en el guardado. Si la caja se cierra mientras se cobra, el cobro no se registra: antes quedaba sellado en un corte ya hecho, sin contarse.

#### `PaymentService.FullName()`

En `return name.Length == 0 ? "Sin huésped" : name;`:

La reserva puede no tener huésped ligado: GuestId es anulable.

#### `PaymentService.LocalDayToUtc()`


Si es hoy se guarda la hora actual, porque el cobro acaba de ocurrir y esa hora es la que ordena el corte del día. Si es otro día se guarda el mediodía local: una hora inventada es inevitable —el formulario solo pide la fecha— y el mediodía es la única que no se desplaza de día al pasar a UTC en ninguna zona horaria del continente.

**Esta es la única traducción de huso de la pantalla.** Se hace con la hora local del servidor porque `core.Properties` todavía no guarda la zona horaria del hotel; el día que la tenga, este método y la línea de `PaidAtLocal` son los dos únicos sitios que cambian.

### [`Features/Hospitality/Payments/_Imports.razor`](../../../src/AuraStay.Web/Features/Hospitality/Payments/_Imports.razor)

En `@using AuraStay.Web.Features.Hospitality.Bookings.Models`:

Money vive en Reservaciones, que es su dueño.

En `@using D = AuraStay.Web.Common.Domain`:

El dominio NO se importa entero, por lo mismo que en Unidades: BookingStatus
y BookingSource existen con ese nombre en Bookings.Models y las dos
importaciones juntas dejarían el nombre ambiguo.

Aquí además hay un choque propio: Bookings.Models tiene su propio enum
PaymentMethod, que es el del mock de reservas y NO es el PaymentProvider de
core.Payments. Se parecen lo bastante para confundirlos, así que el de la
base se nombra siempre `D.PaymentProvider` y no queda duda de cuál es.

## Pruebas

### [`tests/Payments/CashShiftStoreSqlTests.cs`](../../../tests/AuraStay.Tests/Payments/CashShiftStoreSqlTests.cs)

#### `CashShiftStoreSqlTests`


Lo que se prueba aquí es lo que la vista previa no podía tener: que el esperado sale de los cobros de verdad sellados con la cajita, que el corte congela lo que había, que cada persona tiene una sola cajita abierta aunque abra en dos pantallas, y que un corte no se guarda sobre un turno que cambió mientras se contaba. Desde el 14 de diciembre de 2026 también las cajitas por persona: varias abiertas a la vez, el cobro en la de quien cobra, la bandera roja, la revisión, las reglas y el fondo sugerido.

Desde el 15 de diciembre de 2026:

- `The_shift_remembers_where_its_float_came_from` abre tres cajas: con el fondo del hotel, con el propio y con un importe escrito a mano. Comprueba el origen al abrir y en la caja viva.
- `A_flag_is_reviewed_once_by_someone_else_with_a_note` también comprueba que el historial trae la bandera, el tope congelado, quién revisó y su nota, y que ya no se ofrece explicar.

En `CashCutRulesTests`, `The_float_source_follows_who_proposed_the_amount` cubre el caso fino: quien tiene fondo propio y escribe el del hotel lo escribió a mano. `A_cut_can_be_explained_only_once_and_before_review` cubre `CanExplain`.

La base se comparte entre clases, así que cada prueba empieza cerrando las cajitas que hubiera. Las que tocan `ops.PropertyCashSettings` o `Users.CashFloat` los devuelven a su estado en un `finally`. Las clases de Restaurante y de pedidos abren la cajita de quien cobra con `TestCashBoxes.EnsureOpenAsync`.

#### `CashShiftStoreSqlTests.Opening_twice_with_the_same_command_opens_one_shift()`

#### `CashShiftStoreSqlTests.The_same_person_opening_in_two_screens_at_once_leaves_one_open_box()`


Las dos pasan la comprobación sin cajita abierta. La que guarda segunda choca con `UX_CashShifts_OneOpen` (único por persona) y se entera con un mensaje, en vez de abrir una segunda cajita que partiría sus cobros.

#### `CashShiftStoreSqlTests.The_expected_figures_come_from_payments_stamped_with_the_shift()`


Un cobro en efectivo sin sello no cuenta: no se sabe en qué caja está. Stripe ya no entra en ninguna cajita: con varias abiertas se contaría dos veces.

#### `CashShiftStoreSqlTests.A_service_order_collected_in_cash_lands_in_the_open_shift()`


Es el cuarto sitio que escribe en `core.Payments` desde recepción, y el que más fácil se olvida porque no vive en Pagos.

#### `CashShiftStoreSqlTests.An_outflow_cannot_take_more_cash_than_the_drawer_holds()`

#### `CashShiftStoreSqlTests.A_cash_supply_purchase_is_an_outflow_read_from_its_movement()`


Se lee de `ops.SupplyMovements`, su única fuente. Si se copiara a `ops.CashOutflows` habría dos filas del mismo dinero.

#### `CashShiftStoreSqlTests.A_final_cut_freezes_the_figures_and_closes_the_shift()`


Un cobro posterior no reescribe el corte firmado, y como ya no hay caja abierta, se queda sin sello en vez de colarse en un turno cerrado.

#### `CashShiftStoreSqlTests.A_cut_crossed_by_an_outflow_is_not_saved()`


El corte habría congelado un esperado sin esa salida. El `RowVersion` del turno lo impide y quien contaba vuelve a contar con el dato bueno; no queda ningún corte a medias.

#### `CashShiftStoreSqlTests.Nobody_counts_someone_elses_box_and_the_pin_is_dropped()`


Con cajitas por persona, el conteo de otro sobre tu cajita ya no se acepta, ni como «declarado». El PIN se borra del borrador aunque se rechace.

#### `CashShiftStoreSqlTests.Two_people_hold_open_boxes_at_once()`

#### `CashShiftStoreSqlTests.A_payment_lands_in_the_payers_own_box()`


Es la razón de las cajitas: el cobro de Recepción no aparece en la de Gerencia, aunque las dos estén abiertas.

#### `CashShiftStoreSqlTests.A_final_cut_beyond_the_limit_is_flagged_with_the_limit_frozen()`


Comprueba también la vista de gerencia del día: diferencia, bandera y el conteo de banderas del mes.

#### `CashShiftStoreSqlTests.An_open_box_shows_no_expected_figure_to_management()`

#### `CashShiftStoreSqlTests.A_blind_draft_starts_empty_and_a_difference_saves_without_notes()`

El borrador no trae lo de los bancos, y un corte con faltante se guarda sin observaciones. El resultado (diferencia de efectivo y de bancos) llega con el corte guardado.

#### `CashShiftStoreSqlTests.Only_the_counter_explains_a_difference_and_only_once()`

Otra persona no explica tu corte. El dueño lo explica una vez y el texto se guarda recortado; la segunda vez se rechaza.

#### `CashShiftStoreSqlTests.A_square_cut_has_nothing_to_explain()`

#### `CashShiftStoreSqlTests.A_flag_is_reviewed_once_by_someone_else_with_a_note()`

#### `CashShiftStoreSqlTests.The_suggested_float_is_the_persons_own_else_the_hotel_default()`

#### `CashShiftStoreSqlTests.Store()`

### [`tests/Payments/PaymentFilterTests.cs`](../../../tests/AuraStay.Tests/Payments/PaymentFilterTests.cs)

#### `PaymentFilterTests`


Aquí vive la aritmética del corte de caja: lo que se suma, lo que se resta y lo que no cuenta. Es la parte de la pantalla donde un error no se ve —un total equivocado parece un total— así que es la que más pruebas lleva.

#### `PaymentFilterTests.The_default_filter_is_this_month_and_does_not_count_as_a_filter()`


Si contara, el botón de limpiar saldría siempre y pulsarlo no cambiaría nada, que es la forma más rápida de que nadie vuelva a usarlo.

#### `PaymentFilterTests.Today_is_only_today()`

#### `PaymentFilterTests.The_last_seven_days_include_today_and_add_up_to_seven()`


Por eso arranca seis días atrás y no siete: siete días completos incluyendo el de hoy es lo que entiende quien pide una semana, y empezar siete atrás daría ocho.

En `Assert.True(filter.Matches(On(2026, 11, 26), Today));`:

hoy

En `Assert.True(filter.Matches(On(2026, 11, 20), Today));`:

el séptimo

En `Assert.False(filter.Matches(On(2026, 11, 19), Today));`:

el octavo, fuera

#### `PaymentFilterTests.Only_the_all_period_shows_a_payment_dated_in_the_future()`


Un cobro puede registrarse con fecha posterior a hoy por un error de tecleo, y si ninguna vista lo enseñara nadie podría encontrarlo para corregirlo. «Todo» es la red que lo recoge.

#### `PaymentFilterTests.The_cash_cut_name_is_safe_as_a_filename()`


Acaba adjunto en un correo, y una tilde en el nombre se rompe al pasar por un sistema que no hable UTF-8. Se comprueba tambien que los cuatro periodos den nombres distintos: dos cortes del mismo minuto con el mismo nombre se pisarian al descargarlos.

#### `PaymentFilterTests.Method_concept_and_status_filter_one_by_one()`

#### `PaymentFilterTests.The_cash_cut_strip_does_not_obey_the_method_filter()`


Esa tira *es* el desglose por canal: si obedeciera al desplegable de método, elegir «Stripe» dejaría sus otros cuatro bloques en cero y la tira perdería justo lo que sirve, que es comparar canales. Esta prueba fija ese comportamiento para que no se «arregle» por descuido.

En `Assert.False(filter.Matches(cash, Today));`:

La tabla lo deja fuera…

En `Assert.True(filter.MatchesExceptProvider(cash, Today));`:

…pero la tira lo sigue contando.

#### `PaymentFilterTests.Collected_subtracts_the_refunds()`


El bruto se conserva aparte porque es el número que cuadra con el extracto del proveedor; el neto es el que se quedó el hotel. Enseñar solo uno de los dos obliga a hacer la resta a mano.

#### `PaymentFilterTests.Failed_and_pending_are_counted_but_not_added_up()`


Son intentos, no dinero. Se cuentan aparte, que es donde sirven: para saber qué perseguir cuando el corte no da lo esperado.

#### `PaymentFilterTests.A_payment_already_refunded_adds_nothing_to_the_cut()`


Es el caso que más fácil se cuela: el cobro ocurrió, pero el dinero ya se devolvió, y su reembolso tiene fila propia. Contarlo sumaría el mismo importe dos veces y lo restaría una, inflando el corte.

#### `PaymentFilterTests.The_mix_splits_a_hundred_points_with_nothing_left_over()`


El segundo se calcula como el resto y no redondeando por separado: dos redondeos independientes dan «33% · 68%» en cuanto el reparto no es limpio, y eso en una tarjeta de KPI parece un error de cálculo.

#### `PaymentFilterTests.The_refund_subtracts_from_the_channel_it_left_by()`


Aunque lo teclee una persona: el dinero de un reembolso de Stripe vuelve por Stripe, y restarlo de recepción descuadraría los dos lados a la vez.

En `Make(amount: 3000m, provider: PaymentProvider.Stripe,`:

Reembolso por Stripe, pero tecleado por una persona.

#### `PaymentFilterTests.With_no_payments_there_is_no_mix_to_split()`


La tarjeta enseña «—» en ese caso. Un «0% · 0%» se leería como un reparto medido, y no como que no hay nada que repartir.

#### `PaymentFilterTests.A_negative_period_produces_no_percentages()`


**Esta es la que evita un porcentaje al revés.** Con un lado en negativo, el cociente daría que el canal que más devolvió es el que más cobró —o un porcentaje mayor que cien—, y en una tarjeta ese número no se distingue de uno bueno.

#### `PaymentFilterTests.The_outstanding_balance_does_not_depend_on_the_movements()`


Es la única cifra de la tira que no sigue al filtro, y no puede seguirlo: sale de las reservas, y filtrar movimientos por «Stripe» no dice nada sobre lo que el hotel tiene pendiente de cobrar.

#### `PaymentFilterTests.A_channel_block_sums_up_net_and_movement_count()`

### [`tests/Payments/PaymentPermissionTests.cs`](../../../tests/AuraStay.Tests/Payments/PaymentPermissionTests.cs)

#### `PaymentPermissionTests`


Recorren `PaymentService.Denied` con las combinaciones de ver, editar y crítico, más el perfil de sistema y un usuario sin Pagos. La primera prueba es el hueco que había: con solo ver no se cobra ni se reembolsa. Desde el reembolso con dos PIN también recorren `TwoPinApproval`: sin quien autorice, autorizarse a uno mismo, quien autoriza sin el crítico y el orden de los PIN. Desde el 15 de diciembre de 2026 recorren además la cuenta atrás del bloqueo, la regla de la fecha del cobro (`PaymentService.Dating`) y la del tope de salida (`CashCutRules.NeedsApproval`).

### [`tests/Payments/TwoPinVerifierSqlTests.cs`](../../../tests/AuraStay.Tests/Payments/TwoPinVerifierSqlTests.cs)

#### `TwoPinVerifierSqlTests`

El bloqueo del PIN contra SQL Server, con dos personas creadas para la prueba y borradas al terminar: así no se tocan los PIN del equipo sembrado. Llaman a `CheckAsync` con los permisos ya dados, sin montar `AccessGrantCache`.

- Con los dos PIN bien, la autorización vale y nadie suma fallos.
- Cuatro fallos avisan; el quinto bloquea, y después ni el PIN correcto entra.
- Un acierto pone la cuenta en cero.
- El fallo del PIN de quien autoriza cuenta para quien autoriza.
- Con el PIN de quien autoriza bloqueado, la autorización no pasa.

#### `CashShiftStoreSqlTests.An_outflow_beyond_the_limit_needs_an_approver()`

Sin autorización, una salida por encima del tope no entra. Con autorización, queda el nombre de quien autorizó. El reparto de propinas pasa sin autorización.

### [`tests/Payments/PaymentMovementTests.cs`](../../../tests/AuraStay.Tests/Payments/PaymentMovementTests.cs)

#### `PaymentMovementTests`


De estas cuentas cuelgan el signo del importe en la tabla, el botón de reembolsar, la columna que distingue un webhook de un cobro en mostrador y el reparto pasarela/recepción de la tira de KPIs.

#### `PaymentMovementTests.A_refund_keeps_a_positive_amount_and_the_sign_outside()`


Guardar el negativo en la columna daría dos fuentes para lo mismo —el signo y `PaymentType`— que podrían discrepar, y una fila con concepto «Anticipo» e importe negativo no significaría nada.

#### `PaymentMovementTests.Only_a_succeeded_payment_is_money_moved()`


Un fallido no llegó y un pendiente aún no: sumarlos cuadraría la pantalla con una caja que no tiene ese efectivo dentro.

#### `PaymentMovementTests.Only_a_succeeded_payment_can_be_refunded()`


`Refunded` queda fuera porque ya se devolvió entero. Los parciales siguen en `Succeeded` a propósito: todavía les queda saldo, y cuánto exactamente lo sabe el servicio, que es quien ve las filas enlazadas por `RefundsPaymentId`.

#### `PaymentMovementTests.With_no_name_the_movement_is_automatic()`


Es el significado que `Payment.RecordedByUserId` declara en su propia documentación: `null` quiere decir «no fue una persona». La columna de la tabla lo traduce a «Automático».

#### `PaymentMovementTests.An_empty_reference_is_named()`


Una celda vacía en la columna que sirve para cuadrar con el extracto se lee como un fallo de carga. Un cobro en efectivo legítimamente no tiene folio.

#### `PaymentMovementTests.The_side_of_the_cut_is_decided_by_the_provider()`


Pasarela vs. recepción


**Esta prueba existe por los reembolsos.** Un reembolso de Stripe lo dispara una persona desde la pantalla, así que tiene nombre en `RecordedByName`; si la mezcla se midiera por ahí, ese dinero restaría del lado de recepción, donde nunca estuvo, y los dos cortes quedarían descuadrados a la vez.

En `var withName = Make(provider: provider, recordedBy: "Ana Recepción");`:

Y no cambia aunque el movimiento lleve nombre de persona.

#### `PaymentMovementTests.Manual_entry_offers_only_the_three_desk_channels()`


Un cobro de Stripe tecleado a mano entraría sin `ProviderEventId`, y el índice único filtrado por `IS NOT NULL` no impediría que el webhook lo insertara otra vez al llegar su evento: la reserva quedaría cobrada dos veces.

#### `PaymentMovementTests.All_five_methods_differ_in_label_icon_and_colour()`

#### `PaymentMovementTests.Search_reaches_booking_guest_unit_reference_and_event()`


Quien reclama un cobro trae el código de reserva o su nombre; quien cuadra con el banco trae la referencia; quien depura un webhook trae el id del evento. Son entradas distintas a la misma fila.

#### `PaymentMovementTests.A_booking_balance_is_never_negative()`


Si se cobró de más, eso es una incidencia que se arregla con un reembolso, no un «saldo de -300» que el selector del alta ofrecería como si quedara algo por cobrar.

#### `PaymentMovementTests.A_payment_dated_in_the_past_is_stored_at_local_noon()`


**El mediodía no es decorativo.** El formulario solo pide la fecha, así que alguna hora hay que inventar; la medianoche se desplazaría al día anterior o al siguiente al pasar a UTC en cualquier huso del continente, y el cobro aparecería en el corte del día equivocado.

En `Assert.Equal(day, DateOnly.FromDateTime(utc.ToLocalTime()));`:

Al volver a local tiene que caer en el mismo día que se eligió.

#### `PaymentMovementTests.A_payment_dated_today_stores_the_time_it_was_recorded()`


El cobro acaba de ocurrir, y esa hora es la que ordena el corte del día: clavarla al mediodía pondría los cobros de la tarde por delante de los de la mañana.

## Límites del cobro y del cierre · 29 de diciembre de 2026

### `RegisterPaymentModal.razor`

- El importe ya no se recorta en silencio: si pasa del saldo se marca en rojo y el botón se apaga. El servidor lo sigue comprobando.
- El campo es de texto con `inputmode="decimal"`: en uno numérico, repintar mientras se escribe «12.» borra lo tecleado.

### `PaymentService.BookedOn`

La fecha del cobro va del día en que se creó la reserva a hoy. No se usa la fecha de entrada porque el anticipo se paga antes de llegar. También se comprueba en `RegisterAsync`.

### `CashCutCloseModal.razor`

El cierre Z no se confirma sin quién recibe el dinero, y el corte X explica al abrir para qué sirve.

## Buscador, Excel y PDF de los cortes · 29 de diciembre de 2026

### `CashShiftPanel.razor`

Salidas del turno (cinco por página) y Mis cortes (diez) tienen buscador y paginador. Se busca sobre los cortes ya cargados: los últimos 30 (`CashShiftStore.HistorySize`).

### `CashCutSearch.cs`

Folio, tipo, caja, personas, observaciones o día, sin distinguir mayúsculas ni acentos.

### `CashCutWorkbook.cs`

Descarga lo que está a la vista con la búsqueda. La hoja «Salidas» no repite las de una caja que tiene cortes X y Z. El PDF sale de «Imprimir», como en Reportes: el bloque `cash-history-print` solo existe para el papel y lleva todas las páginas.

### `CashCutCloseModal.razor`

Tampoco se confirma un corte que deja más fondo que lo contado; el servidor ya lo rechazaba.
