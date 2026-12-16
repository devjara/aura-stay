# Bloqueos manuales · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/manual-blocks.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### `ManualBlockKpiRow` y `QuickBlockModal`: presentación · 15 de diciembre de 2026

El usuario pidió homologar las tarjetas y «Nuevo bloqueo». Las cuatro tarjetas de Bloqueos manuales adoptan los mismos tokens pastel sólidos, borde, superficie de icono y jerarquía de Reservas/Servicios premium. Títulos y captions de 14 px, cifras destacadas y rejilla de cuatro/dos/una columna. Solo la tinta del icono tiene color contenido: seguimiento cálido, planificación azul e inventario de marca; bloqueo no se presenta como error rojo. Se conservan cifras, captions y mes.

`QuickBlockModal`, compartido por Bloqueos manuales y Disponibilidad, pasa de 500 a un máximo de 980 px. Distribuye unidades/periodo a la izquierda y motivo/notas más canales a la derecha; en móvil se apila con pie visible. Seis motivos como opciones de selección con foco de teclado y estado visual claro, alcance de una/varias unidades, lista de unidades con altura limitada, notas opcionales y texto de 14 px. Botones con altura compartida de 37.5 px. El texto de iCal aclara que los canales reflejan el bloqueo cuando sincronizan. Cabecera y Cancelar deshabilitados y cuerpo inerte al guardar. La edición mantiene unidad fija y oculta el alcance. No se cambió el bloque `@code`: se verificó igualdad exacta con la copia anterior; contratos, reglas, consultas y envío permanecen iguales.

Compilación con 0 errores y 0 advertencias; **34/34 pruebas** de modelos, filtros, reglas y calendario de bloqueos aprobadas, incluidas disponibilidad fallida y conflicto de noches. Chromium compara KPI antes/después (0, 1, 13, 0); verifica fondo uniforme sin degradados, iconos, letra de 14 px y cuatro/dos/una columnas. Modal probado con seis motivos, notas, exportación activada/desactivada, alcance múltiple, ninguna unidad, recuperación, fechas ocupadas, rango incompleto/completo y edición. Doce combinaciones claro/oscuro a 320/390/768/1024/1280/1568 px para tarjetas y doce para modal: sin desbordamientos, acciones dentro de pantalla y sin errores de página. Capturas de escritorio claro y móvil oscuro inspeccionadas. No se guardaron, liberaron ni modificaron bloqueos; no se ejecutó la suite SQL ni la suite completa.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/blocks-before.json`, `blocks-results.json`, `blocks-cards-*.png`, `block-modal-*.png`, `block-edit.png`. Comando `node %TEMP%/aurastay-staff-cash-qa.cjs blocks-final`. Vista en `http://localhost:5183/hospitality/manual-blocks`; artefactos `%TEMP%/aurastay-rate-rule-design`. Sin commit, PR ni despliegue.

### Puntos y conflictos en el calendario de bloqueos

`QuickBlockModal` recibe `LoadCalendar` desde ambas páginas que lo usan:
Bloqueos manuales y Disponibilidad. Cada apertura consulta la ocupación real;
un fallo mantiene el guardado bloqueado y ofrece actualizar la disponibilidad.

`AvailabilityService.BlockCalendarAsync` reúne reservas pendientes, confirmadas
y en casa, bloqueos de la propiedad y retenciones vigentes sin reserva, usando
los servicios existentes e independientemente de los filtros de las tablas.
Devuelve periodos sin datos de huéspedes ni contactos. `ManualBlockService`
expone la misma consulta a su página.

La consulta empieza en `since`: la primera fecha que deja elegir el calendario
del modal (`_calendarMinDate`, la menor entre hoy y el inicio del bloqueo
editado). Hasta el 8 de diciembre de 2026 iba de `DateOnly.MinValue` a
`MaxValue` y leía todo el historial en cada apertura. Las noches anteriores
no se pueden elegir, así que no hace falta conocerlas.

`BlockCalendarRules.ForUnits` limita los periodos a las unidades elegidas y
excluye el id del bloqueo editado. `BlockCalendarPeriod.Overlaps` usa intervalos
semiabiertos `[inicio, liberación)`: puede bloquearse una noche libre entre la
salida de una reserva y la entrada de la siguiente. Varias unidades requieren
que el intervalo esté libre en todas.

El formulario marca conflictos al seleccionar fechas o unidades y bloquea tanto
el botón como el handler de envío. El servicio conserva la verificación SQL
con transacción serializable para conflictos aparecidos después de la consulta.
Los puntos usan el mismo módulo de Flatpickr de Nueva reserva, ampliado con
estados de bloqueo y retención; el texto accesible describe la ocupación.

Validación del 7 de diciembre: 22 pruebas de calendario, modelos y reglas,
más 16 de `ManualBlockStoreSqlTests` en una base temporal. La prueba nueva
crea dos reservas separadas por una noche y verifica que solo el hueco puede
bloquearse. `BlockCalendarTests` comprueba el botón y el handler ante conflicto,
el paso a un intervalo libre y el bloqueo del guardado si la consulta falla.

### [`Features/Hospitality/ManualBlocks/ManualBlockFilterBar.razor`](../../../src/AuraStay.Web/Features/Hospitality/ManualBlocks/ManualBlockFilterBar.razor)

En `<div class="card custom-card mb-3">`:

Barra de filtros en una línea. No guarda estado propio: lee el filtro del
padre y emite uno nuevo, igual que la de Reservaciones.

En `<div class="col-xl-4 col-lg-5 col-md-6">`:

Buscador

En `<div class="col-xl-3 col-lg-3 col-md-6">`:

Alcance temporal

En `<div class="col-xl-3 col-lg-2 col-md-6">`:

Motivo

En `<div class="col-xl-2 col-lg-2 col-md-6">`:

Unidad

En `private Task OnSearchChanged(string? search) =>`:

El campo ya entrega el texto saneado; aquí solo se propaga.

### [`Features/Hospitality/ManualBlocks/ManualBlockKindBadge.razor`](../../../src/AuraStay.Web/Features/Hospitality/ManualBlocks/ManualBlockKindBadge.razor)

En `<span class="badge @Kind.BadgeClass() fs-10 fw-medium">`:

Badge del motivo del bloqueo. Componente propio para que la tabla, el
modal y los avisos no dupliquen el markup ni se desincronicen de color.

### [`Features/Hospitality/ManualBlocks/ManualBlockKpiRow.razor`](../../../src/AuraStay.Web/Features/Hospitality/ManualBlocks/ManualBlockKpiRow.razor)

En `<div class="row g-3 mb-3">`:

Tira de 4 mini-KPIs, mismo molde que la de Reservaciones. Presentacional:
recibe el record ya calculado y no sabe de dónde salió.

### [`Features/Hospitality/ManualBlocks/ManualBlockPhasePill.razor`](../../../src/AuraStay.Web/Features/Hospitality/ManualBlocks/ManualBlockPhasePill.razor)

En `<span class="badge @_phase.PillClass() fs-10 fw-normal">`:

Pill de fase: En curso · Próximo · Finalizado.

La fase se deduce de las fechas contra "hoy", así que el componente recibe
el bloqueo y el día, no un estado ya resuelto: así no hay forma de pintar
una pill que contradiga el periodo que está justo al lado.

### [`Features/Hospitality/ManualBlocks/ManualBlockTable.razor`](../../../src/AuraStay.Web/Features/Hospitality/ManualBlocks/ManualBlockTable.razor)

En `<div class="card custom-card">`:

Tabla principal de bloqueos. Presentacional + paginación local, igual que
la de Reservaciones.

La fase se calcula aquí a partir de Today y no se recibe hecha: así la pill
de estado y el periodo que tiene al lado no pueden contradecirse.

En `<RowActions MenuLabel="@($"Acciones del bloqueo de {block.UnitName}")" Actions="@([`:

Un bloqueo terminado no tiene nada que
devolver a la venta: lo que se pide es
quitar el registro.

En `var signature = HashCode.Combine(`:

Si cambió el resultado del filtro, se vuelve a la primera página:
quedarse en la 3 de un listado que ahora tiene 1 desconcierta.

### [`Features/Hospitality/ManualBlocks/ManualBlocks.razor`](../../../src/AuraStay.Web/Features/Hospitality/ManualBlocks/ManualBlocks.razor)

En `<PageTitle>Bloqueos manuales · AuraStay</PageTitle>`:

Vista de Bloqueos manuales (Features/Hospitality/ManualBlocks).

Es la cara de tabla de lo que el tape chart enseña en forma de cinta: los
mismos bloqueos, leídos del mismo dueño (AvailabilityService, contra
core.ManualBlocks). Aquí se
busca, se filtra por motivo y se mide el inventario perdido; allí se ve
cómo queda el calendario. Ninguna de las dos guarda una copia.

Igual que en Reservaciones, esta página es el único punto que habla con el
servicio y los hijos son presentacionales.

En `<QuickBlockModal IsOpen="_showModal"`:

El mismo modal del calendario, en alta y en edición. Editing null = alta.

En `<div class="page-header-breadcrumb mb-3">`:

Start::page-header

En `@if (_banner is { } banner)`:

End::page-header

En `private bool _canEdit;`:

Solo para no ofrecer lo que va a fallar: el servidor lo vuelve a comprobar.

En `_kpis = Store.CalculateKpis();`:

Los KPIs se piden al servicio y no se calculan sobre _blocks: tienen
que hablar del total, no de lo que el filtro deja ver.

En `private string? Unmanageable(ManualBlock block) =>`:

── Modal ──

En `private void CloseModal() => _showModal = false;`:

El título y el botón del modal se leen del parámetro `Editing`, y el modal sigue pintándose durante la animación de salida. Si se anulara aquí, el encabezado cambiaría de "Editar bloqueo" a "Nuevo bloqueo" a mitad del cierre, a la vista. Se suelta al abrir el siguiente, que es cuando ya no estorba.

En `private async Task<IReadOnlyList<string>> SubmitBlockAsync(QuickBlockModal.BlockRequest request)`:

── Comandos ──

En `private async Task<IReadOnlyList<string>> SubmitBlockAsync(QuickBlockModal.BlockRequest request)`:

Llama a `StateHasChanged` a mano por lo mismo que el calendario: `OnSubmit` es un `Func<,>` —hace falta para devolver los conflictos, y un `EventCallback` no devuelve nada—, así que Blazor no re-renderiza al volver y el modal se quedaría abierto con la tabla sin actualizar aunque el bloqueo ya estuviera guardado.

### [`Features/Hospitality/ManualBlocks/Models/ManualBlockFilter.cs`](../../../src/AuraStay.Web/Features/Hospitality/ManualBlocks/Models/ManualBlockFilter.cs)

#### `BlockListScope`


No es lo mismo que `BlockPhase`: la fase describe un bloqueo suelto y esto describe una consulta. Por defecto se entra en `ActiveAndUpcoming` porque lo que la operación necesita ver al abrir la pantalla es qué tiene fuera de venta ahora y qué viene; el historial se pide aparte cuando alguien lo busca.

#### `ManualBlockFilter`


Record inmutable, igual que `BookingFilter`: la barra no guarda estado propio, emite un filtro nuevo con `with` y la página decide. Así el filtro que se ve en pantalla y el que se consultó son siempre el mismo.

### [`Features/Hospitality/ManualBlocks/Models/ManualBlockKpis.cs`](../../../src/AuraStay.Web/Features/Hospitality/ManualBlocks/Models/ManualBlockKpis.cs)

#### `ManualBlockKpis`


Se calculan sobre **todos** los bloqueos, no sobre los filtrados. Un KPI que cambia al tocar un filtro no sirve para decidir nada: "unidades bloqueadas hoy" tiene que decir 2 aunque la tabla esté enseñando solo mantenimiento.

### [`Features/Hospitality/ManualBlocks/Services/ManualBlockService.cs`](../../../src/AuraStay.Web/Features/Hospitality/ManualBlocks/Services/ManualBlockService.cs)

#### `ManualBlockService`


**No guarda bloqueos.** El dueño es `AvailabilityService`, el mismo que pinta la cinta de Disponibilidad: liberar aquí se ve allí, y la regla de todo-o-nada y los permisos son los mismos desde las dos pantallas. Este servicio solo añade filtro, orden y KPIs.

### [`Features/Hospitality/ManualBlocks/_Imports.razor`](../../../src/AuraStay.Web/Features/Hospitality/ManualBlocks/_Imports.razor)

En `@using AuraStay.Web.Features.Hospitality.Availability`:

El bloqueo vive en el slice de Disponibilidad y su servicio es el dueño de
los datos: esta pantalla los lee y los edita, no guarda una copia. El modal
de alta también es el del calendario, por lo mismo.

En `@using AuraStay.Web.Features.Hospitality.Bookings.Models`:

Money.Culture para las fechas en español y Unit para el desplegable.

## Pruebas

### [`tests/ManualBlocks/ManualBlockModelTests.cs`](../../../tests/AuraStay.Tests/ManualBlocks/ManualBlockModelTests.cs)

#### `ManualBlockModelTests.Nights_inside_the_window_are_clipped_on_both_edges()`

En `var block = Block(new DateOnly(2026, 10, 28), new DateOnly(2026, 11, 3));`:

28 oct – 3 nov: seis noches, de las que solo dos caen en noviembre.

En `Assert.Equal(block.Nights, november + october);`:

Lo repartido suma el total: ni se pierde ni se cuenta dos veces.

### [`tests/ManualBlocks/ManualBlockRulesTests.cs`](../../../tests/AuraStay.Tests/ManualBlocks/ManualBlockRulesTests.cs)

#### `ManualBlockRulesTests.The_list_puts_what_is_in_progress_first()`

#### `ManualBlockRulesTests.Units_blocked_today_counts_distinct_units_not_blocks()`

#### `ManualBlockRulesTests.Scheduled_counts_only_what_starts_within_30_days()`

En `Block(today.AddDays(200), 2)`:

El día 200 no cuenta aunque sea un bloqueo perfectamente real.

#### `ManualBlockRulesTests.The_seed_covers_the_cases_the_screen_must_be_able_to_show()`

### [`tests/ManualBlocks/ManualBlockStoreSqlTests.cs`](../../../tests/AuraStay.Tests/ManualBlocks/ManualBlockStoreSqlTests.cs)

#### `ManualBlockStoreSqlTests`


Liberar devuelve inventario sin falsear el histórico, un alta en lote no entra a medias, editar no choca consigo mismo, y lo que trae la sincronización iCal no se toca a mano. Cada prueba usa fechas propias muy lejos de hoy para no chocar con la semilla ni con otra prueba.

#### `ManualBlockStoreSqlTests.A_bulk_create_makes_the_same_block_on_every_unit()`

#### `ManualBlockStoreSqlTests.Extending_a_block_does_not_clash_with_itself()`

#### `ManualBlockStoreSqlTests.Releasing_an_in_progress_block_cuts_it_at_today()`

#### `ManualBlockStoreSqlTests.UnitsAsync()`
