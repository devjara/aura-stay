# Agenda de actividades · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/event-agenda.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Features/Events/Agenda/ActivityModal.razor`](../../../src/AuraStay.Web/Features/Events/Agenda/ActivityModal.razor)

En `@if (_overlay.IsMounted)`:

Alta y edición de una actividad de la agenda.

Mismo patrón de overlay que el resto de la app: clases de Bootstrap
movidas desde C# y OverlayAnimator secuenciando las fases.

La fecha usa `AppDatePicker` y las horas `AppTimePicker`, los compartidos. Al
editar hay dos pestañas: «Datos» y «Participantes». En la segunda cada cambio
se guarda al momento, así que el pie solo cierra.

Cada campo se marca en rojo al salir de él y en verde cuando está bien
(`FieldState`). «Guardar» se apaga mientras falte algo y el pie dice qué. Son las
mismas reglas (`AgendaRules`) que revisa el servidor.

En `<input id="ac-location" type="text" class="form-control"`:

Lista de sugerencias y no un desplegable
cerrado: las ubicaciones salen de lo que ya se
usó, y un sitio nuevo tiene que poder
escribirse sin pasar por una pantalla de
catálogo que no existe.

En `@if (!IsEditing)`:

Solo al crear. Al editar convertiría una actividad
en siete al guardar un cambio de hora, que no es lo
que nadie espera de «Guardar cambios».

En `_days.Remove(_date.DayOfWeek);`:

El día propio no se marca como repetición: ya va incluido. Si la
fecha cambia a un día que estaba marcado, se desmarca para no
contarlo dos veces en «Crear N actividades».

En `private void OnTitleInput(ChangeEventArgs e) => _title = Text(e);`:

Como métodos y no como lambdas en el atributo: el texto vacío al que
caen se escribe "" en C#, y dentro de un atributo Razor delimitado por
comillas eso no hay forma de escribirlo sin pelearse con el escapado.

En `if (_freeAccess)`:

Marcar «acceso libre» limpia el cupo: dejarlo escrito debajo de un
campo deshabilitado haría dudar de cuál de los dos manda.

#### Presentación del 17 de diciembre de 2026

`ActivityModal.razor` conserva su bloque `@code`, parámetros, callbacks y
validaciones. La presentación se organiza en actividad y horario a la
izquierda, con participantes y publicación a la derecha. En menos de 768 px
se apila el contenido; en móvil los ajustes también pasan a una columna.

`ActivityModal.razor.css` limita el ancho a 960 px y desplaza únicamente el
cuerpo para mantener disponibles la cabecera y las acciones. Usa las
variables compartidas del tema para fondos, bordes y texto, y conserva el
foco de los campos y los botones nativos del panel.

Los días de repetición tienen nombre accesible completo y `aria-pressed`;
el día de origen sigue seleccionado y deshabilitado. Las ayudas explican
el cupo deshabilitado y la publicación o el borrador, sin cambiar el valor
inicial de acceso libre ni el de publicación. El formulario se comparte
con Editar actividad, donde sigue sin ofrecer repetición.

### [`Features/Events/Agenda/Agenda.razor`](../../../src/AuraStay.Web/Features/Events/Agenda/Agenda.razor)

En `<div class="d-flex align-items-center justify-content-between flex-wrap gap-2 mb-3">`:

Agenda pública de actividades del resort.

La página es la única que habla con el servicio; los hijos solo pintan y
avisan. Así el estado vive en un sitio, y recalcular los indicadores, la
tabla y el cuadrante tras cualquier cambio es una sola llamada.

**Avisos de resultado** (22 de diciembre de 2026): crear, editar, publicar, duplicar y borrar avisan con `ToastService` (`Common/Ui/Toasts`), abajo al centro. La franja `alert` propia de la página y su registro `Banner` se fueron.

En `private async Task ReloadAsync()`:

Un solo sitio tras crear, editar, duplicar, publicar o borrar: así los indicadores, la tabla y el cuadrante no pueden quedar contándose cosas distintas.

En `private void ShowWeek()`:

Si el filtro deja fuera la semana de hoy —«Pasadas», por ejemplo— el cuadrante saldría vacío y parecería roto. Se va a la semana de la primera actividad visible.

En `StateHasChanged();`:

A mano: OnSubmit es un Func, no un EventCallback, así que Blazor
repinta el modal —que es quien lanzó el evento— pero no esta
página. Sin esto la actividad se guarda y la tabla sigue enseñando
la lista de antes.

### [`Features/Events/Agenda/AgendaFilterBar.razor`](../../../src/AuraStay.Web/Features/Events/Agenda/AgendaFilterBar.razor)

En `<div class="card custom-card mb-3">`:

Barra de filtros en una sola línea, como en Reservaciones, Cupones e iCal.

Emite el filtro entero en cada cambio en vez de guardar estado propio: el
dueño del filtro es la página, que es la única que habla con el servicio.

### [`Features/Events/Agenda/AgendaKpiRow.razor`](../../../src/AuraStay.Web/Features/Events/Agenda/AgendaKpiRow.razor)

En `<div class="row g-3 mb-3">`:

La tira de cuatro indicadores, con el mismo formato horizontal que el
resto del panel. Habla del catálogo entero, no de lo que el filtro deja
ver: es el contexto contra el que se lee la tabla filtrada.

### [`Features/Events/Agenda/AgendaTable.razor`](../../../src/AuraStay.Web/Features/Events/Agenda/AgendaTable.razor)

En `<div class="card custom-card">`:

Modo tabla: la agenda como lista, para revisar y corregir.

Presentacional: no habla con el servicio, solo avisa hacia arriba.

En `protected override void OnParametersSet()`:

`PageSlice{T}.Of` recorta la página al total, así que filtrar estando en la página 4 deja en la 1 en vez de en una página vacía. El número se guarda recortado para que el paginador y la tabla digan lo mismo.

### [`Features/Events/Agenda/AgendaWeekBoard.razor`](../../../src/AuraStay.Web/Features/Events/Agenda/AgendaWeekBoard.razor)

Modo agenda semanal: el cuadrante de lunes a domingo. Rediseño del 22 de diciembre de 2026 según el artboard «Semana: indicadores y tarjetas» de la maqueta [Agenda del resort](https://claude.ai/artifact/5EpbguJGa1hobwCoQWUWCa), aprobado ese día. Los indicadores de arriba no cambian: ya eran `KpiCard` v3.

Es la vista con la que se programa, no con la que se corrige: aquí se ve de un golpe qué día está vacío y cuál tiene tres cosas a la misma hora, que es lo que una tabla ordenada por fecha esconde. Desde el rediseño es la vista inicial de la página.

- **Barra:** Anterior / Hoy / Siguiente, el rango de la semana con «N de M actividades caen en esta semana» y la leyenda Publicada (punto verde) / Borrador (punto punteado). Las actividades llegan ya filtradas; si un día sale vacío puede ser por el filtro, y por eso el contador lo dice.
- **Días:** columna con nombre y número; hoy lleva borde verde, cabecera teñida y la ficha «Hoy»; los días pasados atenúan el número y sus tarjetas. El «+» de la cabecera programa con la fecha puesta. Un día sin nada dice «Sin actividades».
- **Tarjetas:** un `<button>` por actividad (se llega con el tabulador y se abre con Enter), con hora, punto de estado, título, lugar y una ficha con las plazas o «Acceso libre». Los borradores llevan el borde punteado. Ordenadas por hora y luego por título.
- **Sin `title` nativo:** lo que antes iba en el globo del navegador va en `aria-label` (hora, título, lugar, cupo, estado).
- **Anchos:** siete columnas que no se parten; en pantalla estrecha el cuadrante se recorre en horizontal (mínimo 68 rem), porque una semana apilada es la tabla de la otra pestaña. Debajo de 576 px la barra se apila.
- CSS aislado en `AgendaWeekBoard.razor.css` con las variables del tema, así que el modo oscuro sale solo.

En `Agenda.razor`, al entrar: si la semana de hoy no tiene actividades visibles, se abre la semana de la actividad más cercana (la próxima desde hoy o, si no hay, la última). «Hoy» sigue llevando a la semana actual. Los botones Tabla / Agenda semanal llevan `aria-pressed`.

Pruebas en `tests/Events/AgendaWeekBoardTests.cs`: hoy y los días pasados marcados, el día vacío, plazas y «Acceso libre», el borrador, el contador de la semana, el orden por hora y que no haya `title` nativo.

### [`Features/Events/Agenda/ConfirmModal.razor`](../../../src/AuraStay.Web/Features/Events/Agenda/ConfirmModal.razor)

En `@if (_overlay.IsMounted)`:

Confirmación para una acción que no se deshace.

Vive en la slice y no en Common/Ui porque de momento solo la usa esta
pantalla; el día que una segunda la necesite, mudarla es mover el archivo.

Borrar una actividad programada no se parece a pausar un calendario: no
hay papelera ni marca de borrado detrás, así que el clic de más es a
propósito.

### [`Features/Events/Agenda/Models/AgendaModels.cs`](../../../src/AuraStay.Web/Features/Events/Agenda/Models/AgendaModels.cs)

#### `ActivityRow.When()`


Recibe el día en vez de leer el reloj: la tabla, la tira de indicadores y la semana se pintan en el mismo render, y si cada una mirase la hora por su cuenta podrían caer a distinto lado de la medianoche.

#### `AgendaWeek`


Siempre de lunes a domingo, que es como se lee un cuadrante aquí, y no de domingo a sábado como haría `DayOfWeek` por defecto.

#### `AgendaWeek.Of()`

En `var offset = ((int)day.DayOfWeek + 6) % 7;`:

DayOfWeek pone el domingo en 0; se desplaza para que el lunes sea 0
y el domingo 6.

#### `AgendaFilter.Matches()`


Se decide en memoria. La agenda de un resort son decenas de filas al mes, y traducir estos predicados a SQL obligaría a escribir dos veces qué es «esta semana»: aquí y en la consulta. El día que discreparan, la tabla y el cuadrante semanal enseñarían cosas distintas.

#### `AgendaKpis.From()`


«Próximos 7 días» va de hoy inclusive a hoy+6: siete días contando el de hoy, que es lo que alguien espera de «la semana que viene» cuando mira la agenda un martes.

### [`Features/Events/Agenda/Services/AgendaService.cs`](../../../src/AuraStay.Web/Features/Events/Agenda/Services/AgendaService.cs)

#### `AgendaService`


**El aislamiento no está aquí.** `events.ResortActivities` lleva filtro global por propiedad en `AppDbContext`, así que ninguna lectura de este archivo nombra `PropertyId`. Al escribir sí hace falta, y sale de `ITenantContext`.

**Nace contra la base y no contra un mock.** La tabla existe con todas sus columnas —título, fecha, horas, ubicación, cupo y publicada— desde la migración inicial, así que montar un almacén en memoria sería inventar una copia paralela de algo que ya está guardado, y luego migrarla.

**Solo la agenda pública.** Las bodas y los eventos privados viven en `events.PrivateEventInquiries`, que es una bandeja de solicitudes con cliente, presupuesto y seguimiento. Aquí no se mezclan: lo de esta tabla es lo que el huésped ve publicado.

#### `AgendaService.AllAsync()`


Sin filtro y sin paginar: la pantalla necesita el conjunto entero para la tira de indicadores y para poder saltar a cualquier semana sin volver a consultar. Son decenas de filas por mes.

#### `AgendaService.LocationsAsync()`


Salen de los datos y no de una lista fija: el resort abre sitios nuevos, y una lista escrita a mano empieza a mentir el día que alguien programa algo en un lugar que no está en ella.

#### `AgendaService.SaveAsync()`


Al crear puede dar de alta varias de golpe: una por cada día marcado en «repetir». Al editar se ignora la repetición, porque convertir una actividad en siete al guardar un cambio de hora no es lo que nadie espera de un botón que dice «Guardar cambios».

#### `AgendaService.DatesFor()`


La de la propia actividad, más la de cada día marcado dentro de su misma semana. El día propio se añade siempre y las fechas se deduplican: marcar el día que ya tiene la actividad no debe crear dos clases a la misma hora en el mismo sitio.

#### `AgendaService.DuplicateAsync()`


Sin publicar y un día después a propósito: duplicar sirve para repetir una clase, y una copia publicada encima de la original dejaría dos actividades idénticas a la vista del huésped hasta que alguien corrigiera la fecha.

#### `AgendaService.DeleteAsync()`

En `_db.ResortActivities.Remove(entity);`:

Borrado físico: la tabla no tiene marca de borrado y una actividad
no cuelga de nada —ni reservas, ni cobros—, así que no hay historial
que preservar.

#### `AgendaService.PropertyIdAsync()`


Un SuperAdmin no tiene propiedad activa, así que se toma la primera en vez de inventar una.

## Pruebas

### Revisión del modal · 17 de diciembre de 2026

Validación: 29/29 pruebas existentes de `AgendaTests`, compilación aislada y
revisión de Chromium con el componente real en un host temporal sin base de
datos. Diez combinaciones de 320/390/768/1024/1440 px y claro/oscuro, sin
desbordamiento ni acciones fuera del área visible. Se comprueban cupo,
publicación, repetición, envío del borrador a un callback en memoria,
mensaje de error, cancelación, edición y reinicio de un alta nueva.
Evidencia: `%TEMP%/aurastay-activity-modal-qa/results.json` y capturas.

### [`tests/Events/AgendaTests.cs`](../../../tests/AuraStay.Tests/Events/AgendaTests.cs)

#### `AgendaTests`


Son las tres cosas que se pueden equivocar en silencio. Un lunes mal calculado mueve el cuadrante entero una casilla, y nadie lo nota hasta que alguien busca el taller del jueves y le sale en miércoles.

#### `AgendaTests.Friday`


2026-11-27 es viernes; la semana va del lunes 23 al domingo 29.

#### `AgendaTests.Week_starts_on_monday_for_every_day_of_that_week()`

En `[InlineData(23)]`:

lunes

En `[InlineData(25)]`:

miércoles

En `[InlineData(27)]`:

viernes

En `[InlineData(29)]`:

domingo

#### `AgendaTests.Sunday_closes_its_own_week()`


Es el caso que rompe si se usa `DayOfWeek` tal cual, que numera el domingo como 0.

#### `AgendaTests.Without_repetition_only_its_own_date_is_created()`

#### `AgendaTests.Repetition_lands_on_the_marked_days_of_its_own_week()`

En `var draft = Draft(new DateOnly(2026, 11, 25), [DayOfWeek.Friday, DayOfWeek.Saturday]);`:

Miércoles 25, repitiendo viernes y sábado.

#### `AgendaTests.Marking_its_own_weekday_does_not_create_a_second_copy()`


Si no se deduplicara saldrían dos clases idénticas, a la misma hora y en el mismo sitio, sin nada en la pantalla que explicara por qué.

#### `AgendaTests.Repetition_on_a_sunday_stays_inside_the_same_week()`

En `var draft = Draft(new DateOnly(2026, 11, 23), [DayOfWeek.Sunday]);`:

Lunes 23 repitiendo el domingo: el 29, no el 22.

#### `AgendaTests.Empty_filter_lets_everything_through()`

#### `AgendaTests.Period_covers_the_days_it_names()`

En `[InlineData(AgendaPeriod.ThisWeek, 2, true)]`:

domingo 29

En `[InlineData(AgendaPeriod.ThisWeek, 3, false)]`:

lunes 30, ya es otra semana

En `[InlineData(AgendaPeriod.ThisWeek, -4, true)]`:

lunes 23

En `[InlineData(AgendaPeriod.Past, 0, false)]`:

hoy no es pasado

#### `AgendaTests.Kpis_count_the_whole_catalogue()`

En `Row(Friday),`:

hoy

En `Row(Friday, published: false),`:

hoy, borrador

En `Row(Friday.AddDays(6)),`:

último día del horizonte

En `Row(Friday.AddDays(7)),`:

ya fuera

En `Row(Friday.AddDays(-1), capacity: null)`:

pasada y sin cupo

#### `AgendaTests.A_row_without_an_end_time_shows_only_when_it_starts()`

## Participantes · 29 de diciembre de 2026

- `Models/SignupModels.cs`: `SignupRules` (hospedado o anticipo, fechas, horas y personas) y `AgendaRules` (la ficha). Son funciones puras: la pantalla y el servidor preguntan a las mismas.
- `Services/ActivitySignupService.cs`: `SetAsync` toma `DbLocks.Agenda` y vuelve a leer dentro de la transacción, para que dos personas del equipo no repartan el mismo último lugar. Guardar la actividad toma el mismo candado.
- `SignupQueries.ChangeProblemAsync`: lo que impide cambiar fecha, hora o cupo con gente apuntada.
- Un anticipo es `Bookings.PaidAmount > 0`. No se pide un porcentaje: ninguna pantalla define uno para actividades.
- Una actividad sin hora de fin solo choca con otra que incluya su hora de inicio; no se le inventa una duración.

Pruebas en `tests/Events/SignupRulesTests.cs` y `ActivitySignupSqlTests.cs`.
