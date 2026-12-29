# KPI, reportes y metas · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/reporting.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### `ReportKpiRow` y `FinanceTab`: tarjetas e importes visibles · 16 de diciembre de 2026

Los cuatro KPI de cabecera usan los tokens pastel compartidos del panel, iconos contenidos, texto de lectura de 14 px y cifras completas de 1.85 rem. La variación respecto al periodo anterior conserva sus valores y sentido; puede pasar a otra línea para no truncar el importe. Rejilla de cuatro/dos/una columna. Las cuatro fichas del resumen financiero adoptan la misma superficie y jerarquía, con cifras de 26 px y ayudas de 14 px.

El desglose «Importes por semana» deja de ser `details`/`summary` y se presenta como una sección permanente con encabezado, siempre visible cuando existen ingresos para desglosar. No puede cerrarse; conserva los grupos y totales originales. El rótulo sigue cambiando a día o mes según el periodo. Los estados sin ingresos conservan su presentación, sin filas de ejemplo.

Los bloques `@code` de `ReportKpiRow`, `FinanceTab` y `Reports` son idénticos a HEAD. No cambian filtros, cálculos, servicios, exportaciones ni permisos. La barra de acciones de la página permite envolver los botones en móvil.

### [`Features/Hospitality/Reporting/ChannelsTab.razor`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/ChannelsTab.razor)

En `<div class="row g-3">`:

Pestaña 3 · Canales y desempeño comercial.

50/50: a la izquierda cuánto trajo cada canal, a la derecha lo que esa
tabla no dice a simple vista —lo que cuestan las OTAs— y los dos «top 3»
del periodo.

En `<div class="card custom-card">`:

Sin `h-100` a propósito. La columna de al lado lleva tres bloques
apilados y es más alta; con `h-100` esta tarjeta se estiraba para
igualarla, pero dentro solo hay cuatro canales, así que quedaban
casi 200 px de blanco bajo la última fila. Repartir ese hueco
entre las filas las dejaría de 95 px, que es peor: mejor que la
tarjeta acabe donde acaba su contenido.

En `<div class="progress progress-sm mb-2">`:

Una sola barra con los dos lados: el reparto se ve de un
vistazo sin leer dos porcentajes y restarlos mentalmente.

En `<div class="alert alert-success-transparent border-0 mb-0 fs-12" role="note">`:

El ahorro se calcula sobre el «directo» de ESTA tarjeta
—web y mostrador—, no sobre el del indicador de la
cabecera, que cuenta solo la web. Las dos cifras son
correctas y responden a preguntas distintas, pero
puestas a diez píxeles una de otra sin avisar parecen
un error de cuentas: el lector divide y no le sale.

En `<div class="row g-3">`:

Los dos rankings en su propia fila a lo ancho, no apilados bajo el bloque
de impacto. Metidos en la media columna, esta colgaba 223 px por debajo de
la tabla de canales y las dos listas quedaban pegadas al bloque de arriba.
En su propia fila las columnas acaban a la par y cada lista respira.

En `private decimal DirectSaved;`:

Sobre web Y mostrador, que es el «directo» de esta tarjeta. El indicador de la cabecera usa solo la web y por eso da menos: allí la pregunta es cuánto vende el canal propio, aquí cuánto dinero esquivó la comisión.

En `var direct = Channels.Where(c => !c.Channel.ChargesCommission()).ToList();`:

«Directo» aquí son web y mostrador juntos: lo que importa en este
bloque es qué parte del dinero NO pagó comisión. El indicador de
la cabecera es más estricto y cuenta solo la web, porque allí la
pregunta es otra: cuánto vende el canal propio por sí solo.

### [`Features/Hospitality/Reporting/DailySheetTab.razor`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/DailySheetTab.razor)

En `<div class="card custom-card mb-3">`:

Pestaña 4 · Operación diaria.

La hoja que recepción imprime cada mañana por si se cae internet. Todo lo
que hace falta para operar el día sin pantalla: quién llega, quién se va,
quién duerme aquí y a quién hay que cobrarle al llegar.

No obedece a la barra de filtros de arriba: tiene su propia fecha. Una
hoja de llegadas recortada por «Airbnb» o por «últimos 90 días» sería una
hoja incompleta sin que nadie se diera cuenta, y el día que se usa es
justo el día que no se puede comprobar.

En `<div style="width: 11rem;" @key="Day">`:

El Flatpickr del tema, como en el resto del panel. Lleva
@key con el día: el control guarda su propia fecha por
dentro, así que sin esto el botón «Hoy» cambiaría el
reporte pero dejaría la otra fecha escrita en la caja.

En `<div id="aurastay-daysheet">`:

Todo lo imprimible va dentro de este id, que es lo que el JS aísla.

En `<div class="d-none d-print-block mb-3">`:

Cabecera que solo existe en papel: en pantalla el título ya está
arriba, pero una hoja suelta en el mostrador tiene que decir de qué
día es y de qué propiedad sin que nadie lo recuerde.

En `private const int PageSize = 6;`:

Las tres se apilan en la misma pestaña, así que el alto de la pantalla es la suma de las tres. Seis cada una deja la hoja de un día normal entera a la vista y evita que un fin de semana lleno la convierta en un rollo de papel.

En `[Parameter]`:

Hay dos botones que acaban imprimiendo esta hoja: el suyo propio y el «Imprimir / PDF» de la cabecera del reporte. El de arriba no pasa por `PrintAsync` de aquí, así que sin esta bandera imprimiría la página actual y se dejaría filas fuera sin avisar.

En `if (_slicedDay != Sheet.Day)`:

Cambiar de día es cambiar de hoja. Quedarse en la página 2 de la
hoja de ayer enseñaría media tabla sin decir por qué.

En `var size = _printing || Printing ? int.MaxValue : PageSize;`:

Al imprimir no hay páginas: una hoja de recepción con la mitad de
las llegadas es peor que no tener hoja, porque nadie nota lo que
falta hasta que el huésped está en el mostrador.

En `_ = InvokeAsync(async () =>`:

OnChange es un Action, no un EventCallback: hay que volver al
contexto del circuito a mano para emitir y redibujar.

En `private async Task PrintAsync()`:

Devuelve `Task` y no `ValueTask` a propósito: un `EventCallback` no sabe convertir un grupo de métodos que devuelve `ValueTask`, y el error que da apunta al atributo del botón, no aquí. Ya pasó una vez en el recibo de Pagos.

En `StateHasChanged();`:

El renderizado y la llamada a JS viajan por el mismo circuito y en
orden, pero hay que soltar el hilo para que el lote de render salga
antes: sin esto se manda a imprimir el DOM viejo, el de una sola
página, y el fallo solo se ve en el papel.

### [`Features/Hospitality/Reporting/FinanceTab.razor`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/FinanceTab.razor)

En `<div class="row g-3 mb-3 finance-charts">`:

Finanzas: ingresos devengados y movimientos de caja conservan sus fuentes independientes.

En `<div class="alert alert-light border mt-3 mb-0 fs-12" role="note">`:

Esta nota no es decorativa. Las dos primeras cifras se cuentan de
formas distintas y alguien va a intentar que cuadren con los
ingresos de arriba; decirlo aquí ahorra esa media hora.

### [`Features/Hospitality/Reporting/KpiGoalsTab.razor`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/KpiGoalsTab.razor)

En `protected override async Task OnParametersSetAsync()`:

Se carga aquí y no en el tablero: este componente pinta también el botón
«Asignar meta», que depende de los permisos que trae la carga.

### [`Features/Hospitality/Reporting/Models/ReportFilter.cs`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/Models/ReportFilter.cs)

#### `DateRange`


Inclusivo por los dos lados a propósito, al revés que el `CheckOut` de una reserva. Aquí los extremos no son días de calendario sino **noches**, y una noche se nombra por el día en que se duerme: el tramo «del 1 al 3» son tres noches, no dos. Es la misma unidad que guarda `BookingNightlyRate.StayDate`, que es de donde sale todo el reporte.

#### `ReportFilter.HasAnyFilter`


«Este mes» es el reposo y no cuenta, por lo mismo que en Pagos: si contara, el botón de limpiar nacería encendido sin que nadie hubiera tocado nada y dejaría de significar «hay un filtro puesto».

#### `ReportFilter.Resolve()`


Ninguna ventana se asoma al futuro salvo la personalizada: «este mes» termina hoy y no el día 31, porque un reporte que promediara con noches que todavía no se han dormido daría una ocupación falsa a la baja todos los días del mes menos el último.  La personalizada sí deja mirar adelante: ahí el usuario escribe las fechas, y pedir el puente de diciembre para ver cómo va la venta es justo para lo que sirve.

En `ReportPeriod.Custom => Straighten(CustomFrom ?? today, CustomTo ?? today),`:

Al revés que las demás, puede apuntar al futuro. Si las fechas
vienen cruzadas se enderezan en vez de devolver un tramo vacío:
tecleando «hasta» antes que «desde» se pasa por ese estado un
instante, y parpadear a cero mientras se escribe es peor que
enseñar el tramo que el usuario claramente quiere decir.

#### `ChannelText.ChargesCommission()`


Manual no es una OTA: es recepción tecleando, y no hay intermediario que cobre. Cuenta como venta sin comisión, pero NO como venta directa en el indicador: el mérito de la web es haber vendido sin que nadie levantara el teléfono.

### [`Features/Hospitality/Reporting/Models/ReportModels.cs`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/Models/ReportModels.cs)

#### `StayNight`


Todo se mide por noche y no por reserva, y esa es la decisión que sostiene la pantalla entera. Una estancia del 28 de noviembre al 2 de diciembre no pertenece a noviembre ni a diciembre: aporta tres noches a uno y dos al otro. Colgarla entera de su fecha de entrada —que es lo barato— inflaría un mes y vaciaría el siguiente, y los dos números serían falsos.

El hospedaje es exacto: sale de `core.BookingNightlyRates`, que ya guarda el importe de cada noche con la regla de tarifa que ganó. Los extras y el descuento no tienen fecha propia —cuelgan de la reserva, no de la noche—, así que se reparten a partes iguales entre las noches de su estancia. Es una aproximación, y está dicha en la pantalla: a cambio, las cifras de dos periodos contiguos suman exactamente el total de la reserva, que es la propiedad que hace que un reporte sirva para cuadrar.

#### `ReportKpis.Adr`


Solo hospedaje, y es lo estándar: meter los extras subiría el ADR sin que nadie hubiera subido una tarifa, y dejaría de poder compararse con el del año pasado o con el de la competencia.

#### `ReportKpis.RevPar`


El que de verdad manda: el ADR puede ser altísimo vendiendo dos noches al mes. Este reparte entre todo el inventario, así que castiga lo vacío y premia llenar.

#### `ReportKpis.DeltaPct`


`null` cuando el periodo anterior fue cero, y no 100 %: crecer desde nada no es un porcentaje, es estrenar. La tarjeta lo dice con palabras en vez de inventar una cifra.

#### `FinanceSummary`


Mezcla dos formas de contar y por eso lleva su propia advertencia en pantalla. `Collected` y `Refunded` son **caja**: salen de `core.Payments` por fecha de cobro, y cuadran con la vista de Pagos. `Outstanding` y `Discounts` son **devengado**: salen de las reservas.  No suman entre sí, y es correcto que no sumen: un anticipo cobrado en octubre por una estancia de diciembre es caja de octubre e ingreso de diciembre. Fingir que cuadran sería el error.

#### `UnitPerformance.BarClass`


Los cortes son los de la industria: por debajo de la mitad una unidad está parada, y por encima de tres cuartos va bien. Lo de en medio es lo que hay que mirar, que es justo lo que hace el ámbar.

#### `DaySheet`


Se pide con su propia fecha y NO obedece a la barra de filtros de arriba. Es deliberado: esta hoja se imprime para tenerla en el mostrador si se cae internet, y una hoja de llegadas recortada por «Airbnb» o por «últimos 90 días» sería una hoja incompleta sin que nadie se diera cuenta. El día es el único filtro que tiene sentido aquí, y lo pide ella.

#### `ReportData`


Un único objeto y no ocho llamadas sueltas: así las cuatro pestañas enseñan siempre el mismo periodo. Con llamadas independientes bastaría que una fallara o llegara tarde para que la gráfica y la tabla de abajo hablaran de semanas distintas sin avisar.

### [`Features/Hospitality/Reporting/Models/TeamGoals.cs`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/Models/TeamGoals.cs)

#### `GoalOrigin`


`Catalog`: de la lista de indicadores sugeridos para el puesto. `Custom`: escrito por gerencia. **En los dos el avance lo registra gerencia**: el sistema no mide a nadie por su cuenta.

#### `TeamMember`


**Parámetro `Role`:** El perfil de acceso, para leer, no para decidir permisos.

#### `StaffGoal.Version`


Si otra persona la cambió entretanto, guardar falla en vez de pisarla.

#### `TeamGoalRules.Validate()`


Pura, para que la llame el servidor antes de escribir y las pruebas sin base. Lo que necesita la base —que la persona sea de la propiedad, que no haya otra igual en la vigencia— lo comprueba el almacén.

### [`Features/Hospitality/Reporting/OccupancyTab.razor`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/OccupancyTab.razor)

En `<div class="card custom-card">`:

Pestaña 2 · Ocupación por unidad.

Ordenada por lo que genera cada unidad, de más a menos: la pregunta que
trae a alguien a esta tabla es «cuál me está dando el dinero», y la
respuesta tiene que estar en la primera fila sin ordenar nada.

Sin paginador, a diferencia de Pagos: el inventario son unas pocas
unidades y partirlo en páginas rompería la fila de totales.

En `[Parameter]`:

El botón de la cabecera imprime la pestaña que esté abierta. Sin esto, una propiedad de treinta unidades sacaría en papel las seis de la primera página con el pie de totales sumando las treinta: el papel se contradiría solo, y nadie sabría cuál de las dos cifras creer.

En `private const int PageSize = 10;`:

Más que en las otras tablas porque esta es la única de su pestaña y se lee comparando filas entre sí: partir diez unidades en dos páginas obliga a recordar la primera mitad para entender la segunda.

En `var signature = HashCode.Combine(Rows.Count, Rows.Count > 0 ? Rows[0].UnitId : Guid.Empty);`:

Al cambiar el filtro la lista es otra; seguir en la página 3 de la
anterior enseñaría unidades que ya no cumplen el filtro.

En `private static string Pct(double value) =>`:

Invariante y no es un detalle: la cultura del panel es es-MX y usa coma, pero CSS solo entiende el punto. Con coma el ancho se ignora y todas las barras salen vacías.

### [`Features/Hospitality/Reporting/ReportFilterBar.razor`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/ReportFilterBar.razor)

En `<div class="card custom-card mb-3">`:

Barra de filtros en una línea. Sin estado propio: lee el filtro del padre y
emite uno nuevo, igual que las de las otras once vistas.

El rango solo aparece con «Personalizado». Tenerlo siempre visible y en
gris sería enseñar un control muerto en cinco de los seis periodos.

Un solo Flatpickr en modo rango y no dos campos de fecha, igual que en
Reservaciones: el datepicker nativo cambia de aspecto en cada navegador y
dos campos sueltos dejan pasar un «hasta» anterior al «desde».

En `<div class="mt-2">`:

El tramo resuelto, escrito con todas las letras. «Últimos 90 días»
no dice qué noches entran, y el usuario necesita saberlo antes de
creerse una ocupación.

En `<div class="@(IsCustom ? "col-xl-2 col-lg-3 col-md-6" : "col-xl-3 col-lg-4 col-md-6")">`:

Periodo

En `<div class="@(IsCustom ? "col-xl-3 col-lg-3 col-md-6" : "col-xl-4 col-lg-4 col-md-6")">`:

Categoría

En `<div class="@(IsCustom ? "col-xl-2 col-lg-3 col-md-6" : "col-xl-4 col-lg-3 col-md-6")">`:

Canal

En `<div class="col-xl-1 col-lg-1 col-md-6 d-grid">`:

Restablecer

En `protected override void OnParametersSet()`:

Flatpickr las lee al inicializarse, así que rehacerlas en cada render no cambiaría nada en pantalla y sí generaría diffs de parámetros inútiles. Mismo criterio que en la barra de Reservaciones.

En `private void OnRangeChanged(List<DateTimeOffset> dates)`:

Flatpickr avisa también al elegir la primera, con la lista a medias. Recargar ahí dejaría el reporte en un tramo de un día durante el segundo que tarda el usuario en elegir el final.

En `_ = InvokeAsync(async () =>`:

OnChange es un Action, no un EventCallback: hay que volver al
contexto del circuito a mano para emitir y redibujar. Mismo
apaño que en la barra de Reservaciones.

En `private Task OnPeriodChanged(ChangeEventArgs e)`:

Sin esto los dos campos nacen vacíos y el reporte se queda en un solo día hasta que el usuario teclea las dos fechas: parece que elegir «Personalizado» hubiera borrado los datos.

### [`Features/Hospitality/Reporting/ReportKpiRow.razor`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/ReportKpiRow.razor)

En `<div class="row g-3 mb-3">`:

Tira de 4 mini-KPIs ejecutivos, mismo molde que las otras once vistas.

Siguen al filtro como en Pagos: un reporte responde «cómo fue este
periodo», y el periodo es parte de la pregunta.

En `private Delta? CompareWithPrevious()`:

Se calla cuando el periodo anterior fue cero: «+100 %» sobre nada no es un crecimiento, es el primer dato, y poner una flecha verde ahí sugiere una tendencia que no existe. Tampoco pinta nada si el periodo actual está vacío.

En `private string OccupancyTone() => Kpis.NightsAvailable == 0`:

Los mismos que la barra de cada unidad en la segunda pestaña, para que el ámbar signifique lo mismo en las dos pantallas.

### [`Features/Hospitality/Reporting/Reports.razor`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/Reports.razor)

En `<PageTitle>KPI y Reportes · AuraStay</PageTitle>`:

Vista de KPI y Reportes (Features/Hospitality/Reporting).

Duodécima vista del módulo, y la única que solo lee: no tiene entidad
propia, no hizo falta migración y no escribe una sola fila. Agrega lo que
las once anteriores fueron dejando —reservas, noches tarifadas, extras,
cupones, bloqueos y pagos— y lo cruza.

Desde el 15 de diciembre de 2026, la ruta principal `/operation/reporting`
es el destino del menú y del acceso a KPI del dashboard. `/hospitality/reporting`
y `/operacion/reportes` son alias del mismo reporte. La migaja y la ruta
principal corresponden al grupo «Operación».

Dos decisiones sostienen toda la pantalla:

1. Se mide por NOCHE, no por reserva. Una estancia a caballo entre dos
meses reparte sus noches entre los dos. Colgarla entera de su fecha de
entrada —que es lo barato— inflaría un mes y vaciaría el siguiente.

2. Conviven dos formas de contar y se dicen con todas las letras. Los
ingresos son devengado (la noche cuenta el día que se duerme) y lo
cobrado es caja (el día que entró el dinero). No cuadran entre sí, y
es correcto que no cuadren: un anticipo de octubre por una estancia de
diciembre es caja de octubre e ingreso de diciembre.

La cuarta pestaña se sale del resto a propósito: es la hoja que recepción
imprime cada mañana y tiene su propia fecha, sin obedecer a los filtros.

En `<div class="btn-group">`:

Dos formatos tras un solo botón. Excel va primero y es el que
se lleva el clic directo: es lo que pide quien va a trabajar
con las cifras. El CSV sigue ahí para quien lo mete en otro
sistema, donde un xlsx estorba.

En `<div id="aurastay-report">`:

Lo que se manda a la impresora: la pestaña que está a la vista. No el
panel entero, porque imprimir todas las pestañas de las que se ve una
sola sorprende, y no un modal de vista previa, porque el navegador ya
enseña una en su propio diálogo.

En `<div class="page-header-breadcrumb mb-3">`:

Start::page-header

En `<AppTabs TValue="ReportTab" Id="report-tabs" Label="Secciones de reportes" Items="UnifiedTabs" Value="_tab"...`:

Start::tabs

En `<div id="report-panel" role="tabpanel" aria-labelledby="@($"report-tabs-tab-{Array.FindIndex(Tabs, tab => t...`:

End::tabs

En `private TeamGoalsState _teamGoals => TeamGoals;`:

Metas del personal: SQL vía StaffGoalService. Se cargan al abrir Personal.

En `private DateOnly _today = DateOnly.FromDateTime(DateTime.Now);`:

No se vuelve a leer el reloj en cada recálculo: un circuito abierto toda la noche vería cambiar el periodo «hoy» a mitad de una sesión, y el usuario no entendería por qué sus cifras se movieron solas.

En `private async Task PrintAsync()`:

Avisa antes a las pestañas de que quiten la paginación. El renderizado y la llamada a JS van por el mismo circuito y en orden, pero hay que soltar el hilo para que el lote de render salga primero: sin esto se imprime el DOM de una sola página y el fallo solo se ve en el papel.

En `private async Task ExportExcelAsync()`:

El libro se arma en el servidor y baja en base64. Podría armarse en JS con una librería de hoja de cálculo, pero serían cientos de KB más en cada carga de la aplicación entera para una pantalla que casi nadie exporta dos veces seguidas.

En `private string BuildCsv()`:

Punto y coma y no coma: la cultura del panel es es-MX, Excel en español espera punto y coma, y los importes ya llevan coma decimal. Con coma como separador cada importe partiría su celda en dos.

Los números van en invariante y sin símbolo de moneda. Una hoja de cálculo tiene que poder sumarlos, y «$1,234» es texto.

En `private static string Cell(string? value)`:

El nombre de una unidad o de un extra puede llevar punto y coma, comillas o un salto de línea. Sin esto, uno solo corre todas las columnas de esa fila y el fichero deja de cuadrar a partir de ahí.

### [`Features/Hospitality/Reporting/Services/ReportWorkbook.cs`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/Services/ReportWorkbook.cs)

#### `ReportWorkbook`


Un `.xlsx` y no un CSV renombrado. La diferencia no es cosmética: aquí los importes son **números** con formato de moneda, no texto con signo de pesos, así que se suman, se ordenan y se grafican sin tocarlos. En un CSV «$1,234.00» llega como texto en cuanto la configuración regional de quien lo abre no coincide con la de quien lo generó, y entonces no se puede sumar una columna.

Cuatro hojas en vez de un bloque largo, porque cada una tiene una forma distinta y mezclarlas obliga a dejar columnas vacías entre secciones, que es lo que rompe el autofiltro y las tablas dinámicas.

#### `ReportWorkbook.Build()`


Devuelve `byte[]` y no escribe a disco: el fichero lo guarda el navegador de quien pulsa, no el servidor. Guardarlo aquí dejaría basura en la máquina que hospeda y no le serviría a nadie.

#### `ReportWorkbook.Summary()`

En `row += 2;`:

La misma advertencia que lleva la pantalla. El fichero viaja por
correo y se lee lejos del panel, así que tiene que explicarse solo:
quien lo abra en una semana no va a recordar por qué lo cobrado no
cuadra con los ingresos.

#### `ReportWorkbook.Units()`

#### `ReportWorkbook.Channels()`

#### `ReportWorkbook.Methods()`

#### `ReportWorkbook.Title()`

#### `ReportWorkbook.Finish()`


El autofiltro se detiene antes de la fila de totales: metida dentro del rango, Excel la ordena junto con las demás y el total acaba en mitad de la tabla.

En `foreach (var column in sheet.Columns(1, lastColumn))`:

AdjustToContents deja columnas de dos caracteres cuando el
encabezado es corto y el dato también; un mínimo evita el «###».

### [`Features/Hospitality/Reporting/Services/ReportingService.cs`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/Services/ReportingService.cs)

En `using Money = AuraStay.Web.Features.Hospitality.Bookings.Models.Money;`:

Solo Money, con alias: importar Bookings.Models entero dejaría ambiguo
BookingStatus, que existe con ese nombre en el dominio y en el mock.

#### `ReportingService`


Va contra SQL como Pagos, Cupones, Extras, Propiedad y Unidades, pero es el único servicio del módulo que **solo lee**: no hay migración, no hay entidad propia y no escribe una sola fila. Un reporte que modificara algo sería un reporte roto.

El aislamiento por propiedad y el borrado lógico los pone el `AppDbContext` con sus filtros globales, así que aquí no se repite ni un `WHERE PropertyId`. Lo que sí se repite, a propósito, es la conversión de día local a UTC para los pagos: el periodo que elige el usuario son días de calendario suyos, y `core.Payments` guarda instantes en UTC.

#### `ReportingService.OccupyingStatuses`


Todos menos la cancelada. Una reserva pendiente de pago sigue teniendo la unidad retenida y nadie más puede venderla, así que para ocupación cuenta; dejarla fuera haría parecer libre algo que no se puede vender.

#### `ReportingService` · un contexto por consulta · 15 de diciembre de 2026


Cada método público abre su contexto con la fábrica y se lo pasa a los `*CoreAsync`. Antes había un semáforo (`_gate`) porque cambiar dos filtros seguidos lanzaba dos `BuildAsync` sobre el mismo `AppDbContext` del circuito, y EF rechazaba el segundo. Con un contexto por llamada ya no hace falta y se quitó.

El semáforo hacía otra cosa de paso: al ir en fila, el último filtro era el último en pintarse. Eso lo cuida ahora `Reports.razor` con dos `LatestLoad`, uno para el reporte y otro para la hoja del día: solo se pinta la carga más reciente, aunque una anterior termine después.

#### `ReportingService.BuildCoreAsync()`


Cinco consultas y el resto en memoria. Son ocho unidades y unos cientos de noches: traerlas y agregarlas aquí cuesta menos que cinco viajes más a SQL, y deja que las cuatro pestañas salgan del mismo juego de datos, que es lo que garantiza que no se contradigan.

En `var unitsInScope = await UnitsAsync(filter.CategoryId, ct);`:

El inventario NO obedece al filtro de canal, y sí al de categoría.
Una categoría es inventario —si solo miras las cabañas, el
denominador son las cabañas—, pero un canal no posee habitaciones:
restarle inventario a Airbnb porque se filtró por Airbnb daría una
ocupación del 100 % en cuanto vendiera una noche.

#### `ReportingService.NightsAsync()`


El hospedaje viene exacto de la tabla de tarifas por noche. Los extras y el descuento cuelgan de la reserva y no tienen fecha, así que se dividen entre las noches de la estancia **completa** —no entre las que caen dentro del periodo—: si no, una estancia a caballo entre dos meses cobraría el extra entero en cada uno.

En `var stayNights = Math.Max(1, r.CheckOut.DayNumber - r.CheckIn.DayNumber);`:

Nunca cero: una reserva sin noches no tendría filas de
tarifa y no estaría aquí, pero dividir a ciegas por un dato
que viene de la base es cómo se cuelan los NaN.

#### `ReportingService.UnitsAsync()`


Se excluyen las inactivas y se incluyen las que están en mantenimiento. Una unidad retirada de la venta no debería diluir la ocupación de las demás; una en mantenimiento sí, porque existe, se podría estar vendiendo y no se está. Esa pérdida es justo lo que la columna de noches bloqueadas enseña al lado.

#### `ReportingService.BlockedNightsAsync()`


`EndDate` es exclusiva en la tabla, igual que el `CheckOut` de una reserva: quien libera el día 23 no tuvo bloqueada la noche del 23. Un bloqueo ya liberado no cuenta.

#### `ReportingService.PaymentRowsAsync()`


Esta es la única consulta que cambia de unidad de medida: todo lo demás se mide por noche de estancia y esto se mide por fecha de cobro. El periodo son días locales del usuario y la columna guarda UTC, así que el tramo se convierte a instantes antes de comparar; comparar la fecha en UTC movería el corte varias horas y las madrugadas caerían en el día equivocado.

#### `ReportingService.OutstandingAsync()`


No obedece al periodo, y la tarjeta lo advierte: un saldo es un **stock**, no un flujo. «Cuánto me deben» no cambia porque mire últimos 7 días. Categoría y canal sí lo recortan, porque esos sí parten la cartera en trozos con sentido.

#### `ReportingService.TopListCap`


Techo de las dos listas de ranking.

Antes era un «top 3» y la pantalla lo pintaba entero. Ahora la pantalla pagina, así que el corte vive aquí y no allí: trae lo que una propiedad real puede tener en catálogo sin que la consulta se vuelva ilimitada, que es lo que pasaría sin tope el día que alguien pida el reporte de un año entero.

#### `ReportingService.BuildKpis()`

#### `ReportingService.PickBucket()`


Los cortes están puestos para que nunca salgan ni dos barras ni cuarenta: un trimestre en barras diarias es ilegible y una semana en barras mensuales es una sola barra, que no compara nada.

#### `ReportingService.BuildBuckets()`

En `foreach (var start in BucketStarts(range, size))`:

Se siembran todos los tramos del periodo, incluso los vacíos: un
hueco en la serie es información —esa semana no se vendió nada— y
saltárselo dibujaría una gráfica continua que miente sobre el ritmo.

#### `ReportingService.BuildMethods()`

En `var net = rows.Sum(p => p.Concept == PaymentType.Refund ? -p.Amount : p.Amount);`:

El reembolso resta del canal por el que salió el dinero, que es
el mismo por el que entró: devolver por Stripe no es un cobro en
efectivo negativo.

En `var positive = shares.Where(s => s.Net > 0m).Sum(s => s.Net);`:

El porcentaje se reparte sobre lo positivo. Un canal en negativo
—más devuelto que cobrado— no tiene participación: restaría puntos a
los demás y la suma dejaría de dar cien.

#### `ReportingService.BuildUnits()`

En `return`:

Se recorren las unidades y no las noches: así una unidad que no
vendió nada sale igualmente, con sus ceros. Es la fila más útil de
la tabla y agrupando por noche desaparecería.

#### `ReportingService.DaySheetCoreAsync()`


No recibe el filtro, solo el día: es la hoja que recepción imprime cada mañana, y recortarla por canal o por categoría la dejaría incompleta justo el día que se cae internet y es lo único que hay.

En `var inHouse = rows`:

Duerme aquí quien entró hoy o antes y se va después de hoy. Quien se
va hoy ya no duerme esta noche: el día de salida es exclusivo.

#### `ReportingService.LocalMidnightToUtc()`


El mismo criterio que usa el alta de pagos, y por el mismo motivo: el usuario piensa en días de su calendario y la columna guarda instantes.

### [`Features/Hospitality/Reporting/Services/StaffGoalService.cs`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/Services/StaffGoalService.cs)

#### `StaffGoalAccess`


**Parámetro `CanManage`:** Asignar, editar y registrar avances (KPI y Reportes · editar).

**Parámetro `IsOwner`:** Admin o SuperAdmin: notas privadas, áreas y sus propias metas.

#### `StaffGoalService`


**Todo se comprueba aquí, en el servidor**; la pantalla solo esconde botones.

- Ver: `KPI y Reportes · ver`.
- Asignar, editar, aplicar plantillas y registrar avance: `KPI y Reportes · editar`. Nadie toca sus propias metas salvo Admin o SuperAdmin: las metas vienen de arriba.
- Notas privadas y área del puesto: solo Admin o SuperAdmin.

#### `StaffGoalService.PropertyId`

#### `StaffGoalService.IsOwner()`


Se busca la claim a mano, como en SessionTenantContext, en vez de IsInRole.

### [`Features/Hospitality/Reporting/Services/StaffGoalStore.cs`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/Services/StaffGoalStore.cs)

#### `StaffGoalActor`


**Parámetro `IsOwner`:** Admin o SuperAdmin: puede tocar sus propias metas y las notas privadas.

#### `StaffGoalStore`


Recibe la propiedad y quien actúa de forma explícita: así se prueba contra la base sin sesión. Los permisos los decide `StaffGoalService`; aquí se sostiene lo que no depende de quién pregunta —que la persona sea de la propiedad, que no haya dos veces el mismo indicador en una vigencia, que nadie pise el cambio de otro— y que nadie se asigne o actualice sus propias metas si no es Admin o Dueño.

Cada escritura deja una línea en `auth.AuditEntries`, módulo `reports`: quién cambió qué meta de quién.

**Un contexto propio por operación**, de la fábrica: comparte pantalla con los reportes, que usan el contexto del circuito, y dos consultas a la vez sobre el mismo contexto es justo el error que Reportes ya tuvo.

#### `StaffGoalStore.MembersAsync()`

#### `StaffGoalStore.SaveAsync()`


**Devuelve:** La meta como quedó, con su versión nueva.

En `db.Entry(existing).Property(x => x.RowVersion).OriginalValue = draft.Version ?? [];`:

La versión con la que se abrió: si otro guardó entretanto, falla.

#### `StaffGoalStore.ApplyTemplateAsync()`


**Devuelve:** Cuántas metas se asignaron.

En `var members = (await MembersAsync(propertyId, ct))`:

Quien aplica no se asigna metas a sí mismo, salvo Admin o Dueño.

#### `StaffGoalStore.SaveNoteAsync()`

En `Audit(db, propertyId, actor, $"Guardó la nota privada de {member.Name} ({first:yyyy-MM})", now);`:

Sin el texto de la nota: la bitácora la leen más perfiles que la nota.

#### `StaffGoalStore.MemberAsync()`

### [`Features/Hospitality/Reporting/Services/TeamGoalsState.cs`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/Services/TeamGoalsState.cs)

#### `TeamGoalsState`


Antes era una demostración en memoria con cinco personas de ejemplo y valores «automáticos» simulados. Ahora es una copia de lo que hay en SQL, que se relee después de cada cambio: lo que se ve es lo que quedó escrito.

Los métodos de escritura devuelven el mensaje de error para el usuario, o `null`. Los permisos los decide el servidor; `Access` solo sirve para no ofrecer botones que van a fallar.

#### `TeamGoalsState.SaveAsync()`

En `if (ex.Message == StaffGoalStore.ConcurrencyMessage) await LoadAsync();`:

Si otro la cambió, se relee para que el formulario muestre lo vigente.

### [`Features/Hospitality/Reporting/TeamGoalDetail.razor`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/TeamGoalDetail.razor)

En `ResetActuals();`:

Tras guardar (o tras un choque) la lista se releyó de SQL.

### [`Features/Hospitality/Reporting/TeamGoalEditor.razor`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/TeamGoalEditor.razor)

En `private IEnumerable<TeamMember> Recipients => State.Members.Where(m => State.Access.CanManageMember(m.Id) |...`:

Solo a quien la sesión puede asignar: nadie se pone metas a sí mismo salvo Admin o Dueño.

### [`Features/Hospitality/Reporting/TeamGoalsBoard.razor`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/TeamGoalsBoard.razor)

En `private TeamMember MemberOf(Guid id) => State.Member(id) ?? new(id, "Usuario inactivo", "Sin cuenta activa"...`:

Una meta de alguien que ya no está activo sigue contando en su mes: se
enseña con una tarjeta neutra en vez de romper la tabla.

### [`Features/Hospitality/Reporting/TopList.razor`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/TopList.razor)

En `<div class="card-body pb-0" style="height: 10.5rem; overflow-y: auto;">`:

Las dos listas de ranking de la tercera pestaña. Misma pinta las dos, así
que un solo componente: extras y cupones se leen mejor si se leen igual.

Ya no es un «top 3» fijo. El servicio trae la lista entera y aquí se
pagina, porque una propiedad con veinte extras en catálogo quiere poder
ver el número 11 sin exportar a Excel. El alto es fijo para que las dos
tarjetas midan lo mismo pase lo que pase con los nombres largos, y lo que
se salga se recorre con la barra.

En `<span class="avatar avatar-sm bg-light text-default avatar-rounded fs-12 fw-semibold">`:

El número de puesto en vez de un icono: lo que se busca
en un ranking es el orden. Cuenta desde el principio de
la lista y no de la página, así que en la página 2 el
primero es el «4» y no otro «1».

En `private const int PageSize = 3;`:

Son las dos tarjetas más pequeñas de la pestaña y van en la columna estrecha. Con más filas la tarjeta crece por encima de la tabla de canales de al lado y desequilibra la fila entera, que es justo lo que se acaba de arreglar.

En `var signature = HashCode.Combine(Items.Count, Items.Count > 0 ? Items[0].Name : "");`:

Al cambiar el filtro la lista es otra; seguir en la página 3 de la
lista anterior enseñaría un ranking que ya no existe.

### [`Features/Hospitality/Reporting/_Imports.razor`](../../../src/AuraStay.Web/Features/Hospitality/Reporting/_Imports.razor)

En `@using AuraStay.Web.Features.Hospitality.Bookings.Models`:

Money vive en Reservaciones, que es su dueño.

En `@using D = AuraStay.Web.Common.Domain`:

El dominio NO se importa entero, igual que en Pagos y Unidades:
BookingStatus y BookingSource existen con ese nombre en Bookings.Models y
las dos importaciones juntas dejarían el nombre ambiguo. Aquí el que se usa
a cada rato es el canal de venta, que se escribe siempre `D.BookingSource`.

## Pruebas

### [`tests/Reporting/ReportFilterTests.cs`](../../../tests/AuraStay.Tests/Reporting/ReportFilterTests.cs)

#### `ReportFilterTests`


Es la pieza de la que cuelga todo lo demás: si el tramo está mal, la ocupación, el ADR y la comparación contra el periodo anterior están mal a la vez y de una forma que parece plausible. Por eso se prueba contra un «hoy» fijo y no contra el reloj.

#### `ReportFilterTests.This_month_does_not_reach_into_the_future()`


Si llegara al día 30 el denominador de la ocupación contaría noches que todavía no se han podido dormir, y el porcentaje saldría bajo todos los días del mes menos el último.

#### `ReportFilterTests.A_backwards_custom_range_is_straightened_instead_of_emptied()`


Se endereza en vez de devolver un tramo vacío: parpadear a cero mientras se escribe la fecha es peor que enseñar lo que el usuario claramente quiere decir.

#### `ReportFilterTests.The_previous_range_has_the_same_length_and_ends_the_day_before()`


Sin la misma longitud la variación compararía peras con manzanas: un mes de 30 días contra uno de 31 ya sale un 3 % peor sin que nada haya cambiado.

#### `ReportFilterTests.Only_the_two_otas_charge_commission()`


Manual no es una OTA: es recepción tecleando, y no hay intermediario. Si contara como comisionable, el ahorro de la venta directa saldría más bajo de lo que es.

### [`tests/Reporting/ReportModelTests.cs`](../../../tests/AuraStay.Tests/Reporting/ReportModelTests.cs)

#### `ReportModelTests`


ADR, RevPAR y ocupación son tres cifras que se parecen y significan cosas distintas; confundir sus denominadores es el error clásico y no se nota a ojo, porque el número sigue saliendo razonable. Estas pruebas fijan cuál divide entre noches vendidas y cuál entre noches disponibles.

#### `ReportModelTests.Adr_ignores_the_extras()`


Meter los extras lo subiría sin que nadie hubiera tocado una tarifa, y dejaría de poder compararse con el del año pasado.

#### `ReportModelTests.A_previous_period_of_zero_yields_no_delta()`


Devolver 100 % pintaría una flecha verde que sugiere una tendencia donde solo hay un primer dato. La tarjeta se calla cuando esto es `null`.

#### `ReportModelTests.Unit()`

#### `ReportModelTests.Blocked_nights_do_not_shrink_the_available_nights()`


Descontarlas maquillaría la ocupación: una unidad bloqueada medio mes saldría al 100 % por vender las pocas noches que quedaban. El denominador es el inventario completo, así que el bloqueo se ve como lo que costó.

#### `ReportModelTests.A_night_nets_its_lodging_plus_extras_minus_its_share_of_the_coupon()`

#### `ReportModelTests.Arrival()`

#### `ReportModelTests.A_bucket_totals_lodging_plus_extras()`

### [`tests/Reporting/StaffGoalStoreSqlTests.cs`](../../../tests/AuraStay.Tests/Reporting/StaffGoalStoreSqlTests.cs)

#### `StaffGoalStoreSqlTests`


Cada prueba crea sus propias personas y usa un mes propio, lejos del presente, para no chocar con la semilla ni con otra prueba: la plantilla se aplica a toda el área de la propiedad.

#### `StaffGoalStoreSqlTests.The_same_metric_is_refused_inside_an_overlapping_period()`


La segunda empieza un mes después, dentro de la trimestral: el índice único no la ve —otro inicio—, la comprobación de traslape sí.

En `await Store.SaveAsync(Property, Catalog(clerk, "upsell", month.AddMonths(3)), Actor(boss));`:

Pasada la trimestral, sí.

#### `StaffGoalStoreSqlTests.Staff_cannot_assign_or_grade_their_own_goals()`

En `var goal = await Store.SaveAsync(Property, Catalog(supervisor, "chat", month), Actor(boss));`:

Asignada por gerencia, tampoco puede subir su propio avance.

En `await Store.SaveAsync(Property, Catalog(boss, "revpar", month), Actor(boss));`:

Un Admin sí puede llevar las suyas (sin área fijada, cuenta como Gerencia).

#### `StaffGoalStoreSqlTests.Catalog()`

#### `StaffGoalStoreSqlTests._owners`


Quien actúa es Admin si la cuenta lo es; se resuelve al crearla.

### [`tests/Reporting/TeamGoalsTests.cs`](../../../tests/AuraStay.Tests/Reporting/TeamGoalsTests.cs)

#### `TeamGoalsTests`


Lo que toca la base —duplicados, versiones, plantillas, notas— está en `StaffGoalStoreSqlTests`.

## Resumen arriba y tablas iguales · 29 de diciembre de 2026

### `FinanceSummaryCard.razor`

El resumen financiero salió de Finanzas y está encima de las pestañas. Al imprimir Finanzas se vuelve a pintar dentro del reporte, porque el papel solo lleva `aurastay-report`.

### `TopList.razor` y `DailySheetTab.razor`

Usan la misma tabla que Reservas. En Operación diaria las tres empiezan por Código, Huésped y Unidad.
