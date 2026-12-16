# Reglas de tarifa · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/rate-rules.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### `RateRuleModal.razor` y CSS aislado · 15 de diciembre de 2026

La revisión posterior amplía el diálogo a un máximo de 1200 px y el resumen a 340 px, con mayor separación entre nombre, precio y datos. «Temporada Alta Invierno» se revisa con su contenido real. Por debajo de 1100 px el resumen pasa debajo para conservar espacio en los campos. En móvil se mantiene el cuerpo desplazable y el pie visible.

La tarjeta «Tu regla, de un vistazo» usa una escala de tres tamaños: 14 px para encabezado, estado, etiquetas, valores, fechas, unidades y ayudas; 18 px para el nombre y 28 px para el precio, con raíz de 16 px. `--rr-summary-text` centraliza el texto de lectura. La jerarquía se apoya en peso y color; se elimina la versal espaciada del encabezado. La escala se conserva en móvil, sin reducir las fechas secundarias ni la nota explicativa.

Los resultados de vigencia, noches cubiertas, unidades y prioridad tienen superficies pastel sólidas de una familia centrada en el teal de marca. Vigencia incorpora un matiz azul; noches un matiz neutro; unidades conserva la marca y prioridad un matiz cálido suave. Se mezclan con la superficie al 6 % y los bordes también se atenúan. El texto usa el color de lectura del tema, sin tintes distintos por dato. Se conservan etiquetas, iconos y la escala de 14 px en ambos temas. El color identifica el dato sin implicar éxito, error ni urgencia.

El resumen se desplaza junto con el formulario. Se elimina su posición fija al desplazar, porque con los resultados destacados puede superar la altura disponible y ocultar la nota final. El pie del modal mantiene las acciones visibles.

«Estancia mínima» comparte el mismo tratamiento de resultado: `rr-result-minimum` usa un teal suavizado con el color de lectura del tema, fondo sólido al 6 %, borde atenuado y texto de 14 px. Los cinco resultados quedan homologados.

El modal organiza los mismos campos en tres bloques: regla y unidades, vigencia y días, y precio y condiciones. La selección múltiple conserva los nombres y tarifas base reales, con desplazamiento acotado; en edición la unidad sigue bloqueada y duplicar vuelve a exigir una selección nueva.

El resumen lateral presenta el borrador existente: nombre, importe con centavos, fechas inclusivas, noches cubiertas ya calculadas, unidades, prioridad y mínimo de noches. No recalcula precios ni decide qué regla gana. El aviso de traslapes conserva el callback y el resultado del servicio. Los contratos y cálculos se mantienen; el modal añade la validación preventiva del botón descrita abajo.

La cabecera y el pie permanecen visibles; el cuerpo se desplaza dentro del viewport. En pantallas estrechas el resumen pasa debajo del formulario. Los botones usan `.btn` nativo; los días conservan el selector específico con `aria-pressed` y nombres completos mediante `aria-label`, sin tooltip nativo. La regla local de foco usa `!important` para vencer el restablecimiento de contorno del tema en los botones.

### `RateRuleKpiRow.razor` y CSS aislado · 15 de diciembre de 2026

Las cuatro tarjetas usan exactamente el mismo pastel sólido de marca que el Motor de precios. `--tariff-card-surface`, `--tariff-card-border` y `--tariff-card-icon`, definidos en `.page`, centralizan fondo al 6 %, borde suave e icono. Se eliminan los colores por tipo de indicador: el título, icono y contenido distinguen cada dato. Los colores de estado se reservan para avisos con significado, no para decorar KPI. Los textos conservan el color de lectura del tema, también en oscuro.

Las cuatro tarjetas conservan los indicadores de `RateRuleKpis` y distinguen catálogo, esta noche, próxima temporada e inventario mediante superficies pastel, tipografía y pies propios. La próxima temporada destaca el nombre, la unidad y la primera noche. La cobertura incluye un medidor proporcional a las unidades con regla activa; no representa ocupación ni altera el cálculo del servicio. Los casos sin temporada o inventario siguen siendo estados reales, sin datos de ejemplo.

### Pruebas de esta revisión visual

Se reutilizan las pruebas existentes de `RateRuleModelTests`, `RateRuleServiceTests`, `RateRulePriorityModalTests`, filtros, máscaras y simulación de precios. Los recorridos de navegador del formulario se realizan sin guardar reglas de prueba en la base del hotel.

### `RateRuleModal.razor`: tarifa por noche

`CanSubmit` bloquea crear y guardar mientras hay errores de parseo en el
`EditContext`, un borrador que incumple sus anotaciones o `IValidatableObject`,
una tarifa escrita inválida o una operación en curso. El botón considera nombre,
unidades, días, rango de fechas y límites de tarifa, mínimo y prioridad. El mismo
control protege `SubmitAsync`, además de `OnValidSubmit` y el servicio existente.

`CurrencyInput.InputValueChanged` avisa del valor que se está escribiendo sin
formatearlo ni sustituir el modelo antes de confirmar el cambio. El modal bloquea
de inmediato `0`, vacío, texto, más de dos decimales e importes superiores a
500,000; al corregir, se habilita cuando el borrador completo vuelve a ser válido.
Los errores de campo siguen apareciendo al confirmar el cambio. El pie explica
que se deben completar los campos requeridos o corregir los errores.

`rr-rate` usa el `CurrencyInput` compartido con `@bind-Value` sobre el mismo
decimal del borrador. Al salir del campo, `2500` se presenta como `$2,500.00`
y `2500.75` como `$2,500.75`, conservando MXN como el resumen existente.
El símbolo se presenta dentro del valor; se elimina el prefijo `$` externo.
No se aplica una máscara que cambie el cursor durante la escritura.

El componente admite como máximo dos decimales y rechaza formatos ambiguos;
los errores se muestran en español mediante `ValidationMessage`. El rango de
1 a 500,000 sigue en las anotaciones del modelo y en la validación de `EditForm`.
La etiqueta y la ayuda conservan su significado y no cambian los contratos,
las consultas de traslapes ni el valor enviado a guardar.

### `RateRules.razor`: duración de avisos

La asignación de `_banner` programa el cierre con `Debouncer` a los 7 segundos,
igual que en Reservaciones. Un mensaje nuevo reinicia la espera y el callback
comprueba la identidad del aviso antes de retirarlo. La actualización se ejecuta
en el contexto de Blazor mediante `InvokeAsync`; `Dispose` cancela el temporizador
al abandonar la página. El cierre manual sigue disponible.

### Límite y validación de prioridad

`RateRuleModal` ofrece un `InputSelect` con las diez opciones entre 1 y 10,
evitando entradas libres como 0 o 100. `@bind-Value:after` actualiza los traslapes
con la prioridad ya seleccionada. `Range` conserva la validación del modelo.
Los servicios SQL y mock
rechazan prioridades fuera del intervalo tanto al crear como al editar.
`RateRuleServiceTests` verifica que esos intentos no agreguen reglas ni alteren
la prioridad guardada, incluyendo el máximo válido de 10.

### [`Features/Hospitality/RateRules/Models/RateRule.cs`](../../../src/AuraStay.Web/Features/Hospitality/RateRules/Models/RateRule.cs)

#### `RuleDays`


Máscara de bits y no una lista: la pregunta que se hace mil veces por pantalla es "¿cubre esta noche?", y con una máscara es una comparación.  Los dos atajos del formulario llevan el rango en el nombre (`FridayToSunday`, `MondayToThursday`) en vez de llamarse "fin de semana" y "entre semana": dónde empieza el fin de semana cambia por hotel y por país, y un nombre genérico invita a asumir el propio. El motor de precios de la demo, por ejemplo, encarece viernes y sábado pero no domingo.

#### `RulePhase`


Habla solo del **rango de fechas**, no de si la regla aplica esta noche: una regla de solo viernes está "Vigente" un martes de su temporada aunque esa noche no toque el precio. Para lo segundo está `RateRule.AppliesOn`, y la tira de KPIs usa esa y no esta. Confundirlas haría que "Vigentes hoy" contara reglas que hoy no cobran.

#### `RateRule`


**La vigencia es inclusiva por los dos extremos**, y por eso el segundo extremo se llama `Through` y no `To`. En el resto del dominio —reservas, bloqueos— el `To` es exclusivo porque marca una salida: quien se va el 12 no durmió el 12. Una temporada no es una estancia: "del 18 de diciembre al 5 de enero" incluye la noche del 5, y es así como lo dicta gerencia y como lo lee cualquiera en la tabla.  Mantener el mismo nombre con otro significado habría sido la forma más rápida de cobrar una noche de más o de menos sin que nadie lo notara, así que el nombre distinto es deliberado: obliga a pensar en el punto de uso.

#### `RateRule.Priority`


Número y no enumeración: el hotel inventa escalones que nadie previó ("puente", "congreso", "fin de año"), y con una enumeración cada uno obliga a tocar código. El formulario orienta con 1 / 5 / 10 sin impedir los de en medio.

#### `RateRule.Overlaps()`


Mirar solo las fechas daría falsos positivos a diario: una regla de viernes a domingo y otra de lunes a jueves pueden cubrir el mismo trimestre sin tocarse ni una noche. Un aviso que salta siempre deja de leerse, y entonces el traslape que sí importa pasa desapercibido.  Por eso hacen falta las dos condiciones: que los rangos se crucen *y* que las máscaras de días compartan algún bit.

#### `RateRule.PercentVsBase()`


Es el dato que convierte "$4,370" en una decisión: un número sin referencia no dice si la temporada alta está bien puesta. Devuelve null si no hay base con la que comparar, para no inventar un 0% que parecería "igual que la base".

#### `RuleDaysExtensions.Week`


`DayOfWeek` de .NET empieza en domingo, así que recorrerlo tal cual pintaría los chips en el orden equivocado para quien lee la tabla.

#### `RateRuleDisplay.PriorityClass()`


Tres escalones y no un color por número: lo que hay que ver de un vistazo es si un festivo está por encima de un fin de semana, no si es P10 u P11. Los umbrales siguen la guía del formulario (1 normal, 5 fin de semana, 10 festivo).

#### `RateRuleDisplay.DeltaClass()`


Verde para encima y azul para debajo, como pide el diseño: una tarifa más baja no es un error que haya que pintar en rojo, es una promoción.

### [`Features/Hospitality/RateRules/Models/RateRuleFilter.cs`](../../../src/AuraStay.Web/Features/Hospitality/RateRules/Models/RateRuleFilter.cs)

#### `RuleListScope`


`Active` es el reposo de la pantalla: lo que gerencia necesita al abrirla es qué está encendido, no el archivo de temporadas pasadas.  `CurrentToday` y `Active` no son lo mismo: una regla puede estar encendida y empezar en diciembre.

#### `RuleDaysFilter`


Pregunta por la **forma** de la regla, no por un día concreto: lo que se busca es "mis reglas de fin de semana", no "las que incluyen el viernes". Por eso `FridayToSunday` pide que la máscara esté contenida en viernes-domingo, y una regla de lunes y viernes no entra en ninguno de los dos grupos: solo aparece en "Todos", que es lo honesto cuando la combinación no tiene nombre.

#### `RateRuleFilter`


Record inmutable, igual que los de Reservaciones y Bloqueos: la barra no guarda estado propio, emite uno nuevo con `with` y la página decide.

#### `RateRuleFilter.Matches()`

En `RuleDaysFilter.FridayToSunday =>`:

Contenida en el grupo, no solapada con él: una regla de lunes y
viernes no es una regla de fin de semana.

### [`Features/Hospitality/RateRules/Models/RateRuleKpis.cs`](../../../src/AuraStay.Web/Features/Hospitality/RateRules/Models/RateRuleKpis.cs)

#### `RateRuleKpis`


Se calculan sobre **todas** las reglas, no sobre las filtradas: un KPI que cambia al tocar un filtro no sirve para decidir nada.


Es el aviso sutil que pide el diseño. No es un error —una unidad puede vivir de su base a propósito—, pero sí lo primero que alguien quiere saber cuando una temporada no se está cobrando.

#### `RateRuleKpis.Equals()`


La que genera el compilador compara cada miembro con su comparador por defecto, y para una lista eso es **igualdad de referencia**: dos cálculos del mismo estado saldrían distintos solo por haber construido dos listas. Un record que promete semántica de valor y no la cumple es peor que una clase que no la promete: aquí engañaría al cambio de parámetros de Blazor, que redibujaría la tira de KPIs en cada recarga, y a cualquiera que compare dos lecturas para ver si algo se movió.

### [`Features/Hospitality/RateRules/RateRuleDayChips.razor`](../../../src/AuraStay.Web/Features/Hospitality/RateRules/RateRuleDayChips.razor)

En `<div class="d-inline-flex gap-1 @CssClass" role="@(Interactive ? "group" : "img")"`:

Los siete días en fila: L M X J V S D, los activos resaltados.

Siete chips y no texto corrido ("viernes, sábado y domingo") porque la
columna se escanea de arriba abajo comparando reglas: con chips, la forma
de la semana se ve sin leer, y dos reglas que difieren en un día saltan a
la vista. En texto hay que leer las dos y compararlas palabra por palabra.

Sirve también como control: con Interactive, cada chip es un botón que
emite el día pulsado. Un solo componente para la tabla y el formulario
evita que la fila y el modal pinten semanas distintas.

### [`Features/Hospitality/RateRules/RateRuleFilterBar.razor`](../../../src/AuraStay.Web/Features/Hospitality/RateRules/RateRuleFilterBar.razor)

En `<div class="card custom-card mb-3">`:

Barra de filtros en una línea. No guarda estado propio: lee el filtro del
padre y emite uno nuevo, igual que las de Reservaciones y Bloqueos.

En `<div class="col-xl-4 col-lg-5 col-md-6">`:

Buscador

En `<div class="col-xl-3 col-lg-3 col-md-6">`:

Unidad

En `<div class="col-xl-2 col-lg-2 col-md-6">`:

Estado

En `<div class="col-xl-3 col-lg-2 col-md-6">`:

Días

En `private Task OnSearchChanged(string? search) =>`:

El campo ya entrega el texto saneado; aquí solo se propaga.

### [`Features/Hospitality/RateRules/RateRuleKpiRow.razor`](../../../src/AuraStay.Web/Features/Hospitality/RateRules/RateRuleKpiRow.razor)

En `<div class="row g-3 mb-3">`:

Tira de 4 mini-KPIs, mismo molde que Reservaciones y Bloqueos manuales.

La cuarta tarjeta cambia de tono cuando falta cobertura: es el aviso sutil
del diseño. No es un error —una unidad puede vivir de su tarifa base a
propósito— y por eso avisa en ámbar y no en rojo.

### [`Features/Hospitality/RateRules/RateRuleModal.razor`](../../../src/AuraStay.Web/Features/Hospitality/RateRules/RateRuleModal.razor)

En `@if (_overlay.IsMounted)`:

Alta, edición y duplicado de una regla de tarifa.

Mismo patrón de overlay que el resto de la app (clases de Bootstrap movidas
desde C# y OverlayAnimator secuenciando las fases).

Lo que distingue a este formulario del de bloqueos: el traslape **no
bloquea**. Dos temporadas que se pisan son normales y para eso está la
prioridad; lo que hace falta es que quien guarda sepa qué va a cobrarse en
las noches compartidas. Por eso el aviso es informativo, se recalcula al
cambiar fechas, días, unidades o prioridad, y dice quién gana.

**Prioridad de 1 a 10 (8 de diciembre de 2026).** Antes la escala iba de 1 a
100, y dev o UAT pueden tener reglas guardadas por encima de 10. El selector
solo ofrece de 1 a 10 y los servicios rechazan lo que quede fuera. Sin ajuste,
esa regla no se podría editar: el selector no enseñaría su valor y el guardado
fallaría sin explicación. `ResetDraft` la acota a 10 y `_formerPriority` hace
aparecer un aviso con el valor anterior. No hay migración de datos: la regla
cambia cuando alguien la guarda.

En `Las dos fechas están incluidas.`:

Se dice explícitamente que la última noche entra: es la
diferencia con el resto del dominio, donde la fecha final
es la salida y no se duerme.

En `<div class="alert @(_anyLost ? "alert-warning" : "alert-info") mt-3 mb-0 py-2"`:

Informativo, no bloqueante. Ámbar cuando esta regla pierde,
azul cuando gana: si pierde, lo que acaba de configurar no se
va a notar en esas noches, y eso merece más atención que un
traslape que resuelve a su favor.

En `<div class="col-12">`:

Nombre

En `<div class="col-12">`:

Unidades

En `<div class="col-12">`:

Vigencia

En `<div class="col-12">`:

Días de la semana

En `<div class="col-md-6">`:

Precio y estancia

En `<div class="col-md-6">`:

Prioridad y estado

En `[Parameter]`:

El duplicado es un alta, no una edición: trae todo relleno pero **sin unidades marcadas**. Precargar la unidad de origen crearía dos reglas idénticas pisándose en la misma unidad, que no es nunca lo que se quiere al duplicar; lo que se quiere es llevarla a otras.

En `[Parameter]`:

Lo contesta el servicio y no el formulario: comparar aquí contra una copia de las reglas daría avisos que no coinciden con lo que acabará cobrando el motor.

En `var source = Editing ?? Duplicating;`:

La fuente de los valores: la regla editada, la duplicada, o nada.

En `UnitNames = IsEditing ? [rule.UnitName] : [],`:

En duplicado no se marca ninguna: ver el comentario de Duplicating.

En `DefaultDate = [from.ToString("yyyy-MM-dd"), through.ToString("yyyy-MM-dd")]`:

Sin MinDate: una temporada pasada se corrige igual que una
futura, y el seed trae reglas expiradas que hay que poder tocar.

En `_ = InvokeAsync(async () =>`:

OnChange de Flatpickr es un Action, no un EventCallback: hay que
volver al contexto del circuito a mano para recalcular y redibujar.

En `if (SpanNights > 730)`:

Dos años es ya una tarifa de catálogo, no una temporada. Más allá
de eso lo normal es cambiar la tarifa base de la unidad.

### [`Features/Hospitality/RateRules/RateRulePriorityPill.razor`](../../../src/AuraStay.Web/Features/Hospitality/RateRules/RateRulePriorityPill.razor)

En `<span class="badge @Priority.PriorityClass() fs-10 fw-semibold"`:

Pill de prioridad: P10, P5, P1. El color agrupa por escalón, no por
número, porque lo que hay que ver de un vistazo es si un festivo está por
encima de un fin de semana.

Los paréntesis de @(Priority) son obligatorios, no estilo: escrito
`P@Priority`, Razor ve el patrón de una dirección de correo —palabra, @,
palabra— y lo deja tal cual para no obligar a escapar los correos en el
marcado. La pill salía literalmente como "P@Priority", sin error ni
warning, y solo se vio al mirar el HTML.

### [`Features/Hospitality/RateRules/RateRuleTable.razor`](../../../src/AuraStay.Web/Features/Hospitality/RateRules/RateRuleTable.razor)

En `<div class="card custom-card">`:

Tabla principal de reglas. Presentacional + paginación local, igual que las
de Reservaciones y Bloqueos.

El orden lo decide el servicio, no este componente: es el mismo con el que
se resuelve el precio, así que en un traslape la fila de arriba es la que
gana y la tabla enseña la jerarquía en vez de obligar a reconstruirla.

En `<tr @key="rule.Id" class="cursor-pointer @(rule.IsActive ? "" : "opacity-50")"`:

Una regla apagada se atenúa entera: si no cobra,
no debe competir por la atención con las que sí.

En `<div class="form-check form-switch mb-0">`:

Switch directo en la fila, como pide el diseño: apagar
una temporada es la acción más frecuente y no merece
abrir un formulario.

En `<div class="btn-list d-inline-flex align-items-center">`:

Borrar en dos pasos, en la propia fila. El diseño pedía
un botón suelto, pero eliminar una temporada de un clic
junto a "duplicar" es un error de un píxel de distancia,
y no hay deshacer. Un overlay sería demasiado para esto.

En `private Task AskDelete(Guid id)`:

La confirmación vive en esta tabla, pero el clic llega desde
RowActions: sin StateHasChanged solo se repinta el botón y la fila
nunca enseña el «¿Eliminar?».

En `_pendingDelete = null;`:

La confirmación pendiente se cancela al cambiar el listado: el
"¿Eliminar?" quedaría sobre otra regla distinta de la que se
pulsó, y se borraría la equivocada.

### [`Features/Hospitality/RateRules/RateRules.razor`](../../../src/AuraStay.Web/Features/Hospitality/RateRules/RateRules.razor)

En `<PageTitle>Reglas de tarifa · AuraStay</PageTitle>`:

Vista de Reglas de tarifa (Features/Hospitality/RateRules).

La pantalla existe para contestar una pregunta: con dos temporadas
traslapadas, qué se cobra. De ahí que el orden de la tabla sea el mismo con
el que se resuelve el precio y que el formulario avise de los cruces
diciendo quién gana, en vez de limitarse a señalarlos.

Igual que en las otras vistas, esta página es el único punto que habla con
el servicio y los hijos son presentacionales.

En `<div class="page-header-breadcrumb mb-3">`:

Start::page-header

En `@if (_banner is { } banner)`:

End::page-header

En `private RateRuleFilter _filter = new();`:

Ya no hay `CurrentStaff = "Gerencia"`: la regla la firma quien está en
la sesión. El servicio lo resuelve de SessionUser y escribe la FK a
auth.Users, así que la página no tiene de qué opinar. Esta constante
llevaba en la bitácora como hardcodeada «a la espera de otros módulos»,
y lo que faltaba era que la tabla guardara el autor.

En `_kpis = Store.CalculateKpis();`:

Los KPIs se piden al servicio y no se calculan sobre _rules: hablan
del total, no de lo que el filtro deja ver.

En `private void OpenNewRule()`:

── Modal ──

En `private void CloseModal() => _showModal = false;`:

El título y el botón se leen de los parámetros y el modal sigue pintándose durante la animación de salida: anularlos aquí cambiaría el encabezado a mitad del cierre, a la vista. Se sueltan al abrir el siguiente, que es cuando ya no estorban.

En `private async Task<IReadOnlyList<RateRuleModal.OverlapNotice>> CheckOverlapsAsync(`:

── Comandos ──

En `private async Task<IReadOnlyList<RateRuleModal.OverlapNotice>> CheckOverlapsAsync(`:

El veredicto viene resuelto por el servicio, con el mismo criterio con el que se calcula el precio. Si el texto lo decidiera esta página, el aviso y el cobro podrían discrepar, y el aviso es justo lo que la gente usa para decidir qué prioridad poner.

En `var where = several ? $"{unitName}: " : "";`:

Con varias unidades seleccionadas hay que decir en cuál: el
mismo nombre de regla existe en varias y el aviso no se
podría ubicar.

En `private async Task<IReadOnlyList<string>> SubmitRuleAsync(RateRuleModal.RuleRequest request)`:

Llama a `StateHasChanged` a mano por lo mismo que las otras pantallas: `OnSubmit` es un `Func<,>` —hace falta para devolver los errores— y Blazor no re-renderiza al volver de uno.

En `var fallback = Store.Resolve(rule.UnitName, FirstCoveredNight(rule));`:

Se dice qué queda cobrando en su lugar: borrar una temporada alta
devuelve esas noches a otra regla o a la tarifa base, y quien la
borra necesita saber a cuál.

Se pregunta por la primera noche que la regla borrada **cobraba de
verdad**, no por su fecha de inicio: una regla de solo viernes puede
empezar un lunes, y resolver ese lunes contestaría por una noche que
la regla no tocaba.

### [`tests/Support/Fixtures/RateRuleMockService.cs`](../../../tests/AuraStay.Tests/Support/Fixtures/RateRuleMockService.cs)

Datos de prueba. Desde el 9 de diciembre de 2026 vive en el proyecto de pruebas y la aplicación no lo usa: la «semilla» que se menciona abajo es la de la base temporal de las pruebas.

#### `RateRuleMockService`


**Ya no es lo que lee la pantalla.** Desde el apartado 25, `/hospitality/rate-rules` y el simulador del motor leen `RateRuleService`, que va contra `core.RateRules`. Esta clase se queda por lo único que hace falta de ella: **generar la jerarquía que siembra `DatabaseSeeder`** —el traslape real, la regla expirada, la apagada, la unidad sin cubrir y la que va por debajo de la base—, que es trabajo de autor y no se saca de la base.

**El criterio ya no vive aquí.** Resolver, decidir traslapes, filtrar y medir están en `RateRuleResolution`, compartido con el servicio de verdad. Mientras estuvieran escritos dos veces, el que siembra y el que cobra podían discrepar sin que el compilador ni las pruebas lo notaran: es la forma de fallo de los dos `* 0.3m` del modal de alta.

Las unidades y su tarifa base se le siguen pidiendo a `BookingMockService`, que es su dueño en la semilla.

#### `RateRuleMockService.Resolve()`


Resolución y consultas 
Todas delegan en RateRuleResolution, que es el mismo núcleo que usa
RateRuleService. Se conservan como métodos de instancia porque las 33
pruebas de RateRuleServiceTests entran por aquí, y lo que prueban —el
desempate, los veredictos, el orden de la lista, los KPIs— es
exactamente lo que hoy ejecuta la pantalla contra la base.

#### `RateRuleMockService.CreateManyAsync()`


Un traslape de reglas no es un fallo —la prioridad está justamente para eso—, así que no hay nada que rechazar. Lo único que se valida es la forma del dato, y eso lo hace el formulario antes de llegar.

#### `RateRuleMockService.UpdateAsync()`


`CreatedOn` se conserva: es lo que desempata los traslapes, y refrescarlo al editar haría que una regla ganara ventaja solo por haberle corregido una errata.

#### `RateRuleMockService.BuildRules()`


Hacen falta casos concretos, así que no se sortean:

- Un **traslape real** —temporada alta P10 sobre fin de semana P5 en la misma unidad— porque es la situación que la pantalla existe para aclarar.
- Una regla **expirada** y otra **apagada**, o dos de los cinco filtros de estado no tendrían nada que enseñar.
- Una **unidad sin reglas**, para que el aviso de cobertura incompleta se vea en la demo en vez de descubrirse en producción.
- Una regla **por debajo de la base**, que es lo que hace visible el micro-dato comparativo en azul.

Las fechas son relativas a hoy salvo las temporadas de calendario (Navidad, Semana Santa), que van en su fecha de verdad: una "Navidad" que cayera en agosto haría dudar del resto.

En `RatePerNight = Math.Round(unit.BaseRate * multiplier / 10m) * 10m,`:

La tarifa se siembra como múltiplo de la base y redondeada a
decenas: así el micro-dato comparativo da porcentajes
redondos y legibles en vez de "+14.73%".

En `var christmasFrom = new DateOnly(today.Year, 12, 18);`:

Navidad y fin de año: la siguiente temporada del calendario.

En `if (christmasThrough < today)`:

Si ya pasó, se empuja al año siguiente: una temporada expirada no
puede ser la "próxima temporada" del KPI.

En `foreach (var unit in units.Take(4))`:

── Temporada alta de invierno: P10, toda la semana, varias unidades ──

En `foreach (var unit in units.Take(5))`:

── Fines de semana todo el año: P5. En las dos primeras unidades se
   cruza con la temporada alta, que es el traslape que hay que ver ──

En `foreach (var unit in units.Skip(2).Take(3))`:

── Entre semana con descuento: por debajo de la base, en azul ──

En `Add("Puente de Noviembre", units[0],`:

── Puente próximo: empieza en unos días, para el filtro "Próximas" ──

En `var easterFrom = new DateOnly(today.Year, 3, 28);`:

── Expirada: Semana Santa de este año ya pasada, o la del anterior ──

En `Add("Congreso Médico (borrador)", units[3],`:

── Apagada: preparada pero sin encender, para el filtro "Inactivas" ──

En `return rules;`:

Las tres últimas unidades se quedan a propósito sin ninguna regla:
así el aviso de cobertura incompleta aparece en la demo con la
tarjeta en ámbar y el pie en plural.

### [`Features/Hospitality/RateRules/Services/RateRuleResolution.cs`](../../../src/AuraStay.Web/Features/Hospitality/RateRules/Services/RateRuleResolution.cs)

#### `RateRuleResolution`


**Estática y pura: se le pasan las reglas y contesta.** No sabe de dónde salen —de SQL Server o de la lista que genera la semilla— y por eso puede ser el único sitio donde estas decisiones están escritas.

**Por qué existe este archivo.** Al pasar la pantalla a SQL hubo que elegir entre reescribir la resolución dentro del servicio nuevo o sacarla de los dos. Reescribirla habría dejado dos copias del desempate de prioridad —una en el servicio que cobra y otra en el que siembra—, que es exactamente la forma de fallo que esta bitácora lleva anotada cuatro veces: dos cuentas válidas de las que solo una usa el dato bueno, y ni el compilador ni las pruebas distinguen cuál.

El efecto práctico es que las 33 pruebas que ya existían sobre el mock siguen cubriendo la lógica que hoy usa la pantalla contra la base: lo que cambió de dueño es el almacén, no el criterio.

#### `RateRuleResolution.Resolve()`


Orden: **mayor prioridad** y, a igual prioridad, **la más reciente**. El desempate por fecha de alta es deliberado y no un detalle: sin él, dos reglas iguales dejarían el precio a merced del orden en que estén en la lista —que en SQL es el que quiera el planificador de consultas, sin ninguna promesa—. Que gane la última registrada además coincide con la intención: si alguien añade hoy una regla con la misma prioridad, es para corregir la de antes.

#### `RateRuleResolution.FindOverlaps()`


No bloquea el guardado —dos temporadas traslapadas son normales y para eso está la prioridad—, solo informa. Se comparan también los días de la semana: avisar de un cruce entre una regla de viernes a domingo y otra de lunes a jueves sería un falso positivo diario, y un aviso que salta siempre deja de leerse.  Las reglas apagadas no cuentan: no cobran nada, así que no hay nada que disputar.

#### `RateRuleResolution.Verdict()`

En `return draft.CreatedOn >= other.CreatedOn`:

Empate de prioridad: gana la más reciente. Un borrador nuevo lleva la
fecha de hoy, así que gana salvo que la otra sea también de hoy.

#### `RateRuleResolution.Filter()`


Primero lo vigente, luego lo próximo, el archivo al final; y dentro de cada grupo, **mayor prioridad arriba**. Es el mismo orden en que se resuelve el precio, así que la primera fila de un traslape es la que gana: la tabla enseña la jerarquía en vez de obligar a reconstruirla.

#### `RateRuleResolution.Kpis()`


A propósito no recibe la lista filtrada: ver «0 activas» por haber filtrado por "Expiradas" haría que el KPI mintiera justo cuando alguien lo está usando para decidir si una temporada está puesta.

En `CurrentToday: active.Count(r => r.AppliesOn(today)),`:

Vigencia y día de la semana: una regla de solo viernes no cobra
nada un martes, aunque su temporada esté en curso.

### [`Features/Hospitality/RateRules/Services/RateRuleService.cs`](../../../src/AuraStay.Web/Features/Hospitality/RateRules/Services/RateRuleService.cs)

#### `RateRuleService`


**El aislamiento no está aquí.** `core.RateRules` lleva filtro global por propiedad en `AppDbContext`, así que ninguna lectura de este archivo nombra `PropertyId`. Al escribir sí hace falta, y sale de `ITenantContext`.

**Y el criterio tampoco.** Resolver quién cobra, decidir traslapes, ordenar la lista y medir los KPIs están en `RateRuleResolution`, que es estático y puro. Este archivo solo traduce filas a modelos y modelos a filas. Es deliberado: la alternativa era reescribir el desempate de prioridad aquí y dejar la copia del mock —que sigue siendo el generador de la semilla— como segunda verdad del mismo dato.

**Por qué hay una instantánea en memoria.** La pantalla pregunta «¿quién cobra esta noche?» una vez por noche de la estancia y el simulador del motor lo hace para los catorce días de la cinta: resolver contra la base sería un viaje por noche. Las reglas de una propiedad son decenas de filas —el mismo orden de magnitud que el catálogo de extras o de cupones, y allí se decidió lo mismo—, así que se leen una vez por circuito y las escrituras refrescan la copia. Cuando dejen de ser decenas, la vuelta es paginar la tabla, no resolver fila a fila contra SQL.

**Lo que esta pantalla todavía no cambia:** el precio que se cobra de verdad. `PricingEngineMock` sigue con su recargo fijo de fin de semana y no consulta estas reglas. Lo que cambió hoy es que las reglas ya no se regeneran en cada arranque: editarlas persiste, y el día que el motor las lea no habrá que volver a sembrarlas.

#### `RateRuleService.Units`


**Todas, no solo las vendibles**, al contrario que el catálogo del alta de reservas. Una unidad en mantenimiento no se vende hoy pero vuelve, y su temporada alta tiene que estar puesta antes: dejarla fuera haría que el KPI de cobertura dijera «8 de 8» escondiendo justo la que falta por configurar.

#### `RateRuleService.Rules`


La consume el simulador de `/hospitality/pricing`, que necesita la jerarquía entera para explicar por qué gana una.

#### `RateRuleService.EnsureLoadedAsync()`


Público porque el simulador del motor lee `Rules` y `Units` directamente, sin pasar por `QueryAsync`: sin esto, la primera carga de esa pantalla vería las dos listas vacías y concluiría que no hay reglas.

#### `RateRuleService.ReloadAsync()`

En `var rows = await (`:

El nombre del autor sale de auth.Users, igual que en Pagos y
Solicitudes: CreatedByUserId es una FK, no un texto. Si el usuario
ya no existe, la fila se queda sin firma en vez de desaparecer de la
tabla: el LEFT JOIN es lo que lo garantiza.

#### `RateRuleService.CreateManyAsync()`


Aquí sí entra todo: a diferencia de un bloqueo, un traslape de reglas no es un fallo —la prioridad está justamente para eso—, así que no hay nada que rechazar. Lo único que se valida es la forma del dato.

**No es todo-o-nada por elección, sino porque es una sola transacción**: las filas se añaden al contexto y se guardan de un golpe, así que o entran las cuatro cabañas o ninguna. En el mock esto era una lista en memoria y la distinción no existía.

En `if (session.Id is not { } userId)`:

core.RateRules.CreatedByUserId no admite null: una regla sin autor no
se puede escribir, y es correcto que no se pueda. Sin sesión no hay
a quién atribuirla, así que se rechaza en vez de inventar un GUID.

En `ThroughDate = through,`:

Through inclusiva en el modelo, ThroughDate inclusiva en la
tabla. El nombre distinto es lo que evita confundirla con el
EndDate exclusivo de los bloqueos.

En `DaysOfWeekMask = (D.RuleDaysMask)(byte)days,`:

Las dos máscaras ponen el lunes en el bit 0, así que el valor
numérico se conserva y la conversión es un cast.

#### `RateRuleService.UpdateAsync()`


Mover una regla de unidad es quitarle la temporada a una y dársela a otra; con el botón de duplicar al lado, hacerlo en dos pasos es más claro y deja rastro de las dos.  `CreatedAtUtc` se conserva: es lo que desempata los traslapes, y refrescarlo al editar haría que una regla ganara ventaja solo por haberle corregido una errata. La columna lleva ese comentario escrito en la entidad por el mismo motivo.

#### `RateRuleService.DeleteAsync()`


**Borrado físico, al revés que extras y cupones.** Una regla de tarifa no deja rastro al que apuntar: las reservas guardan sus noches en `core.BookingNightlyRates` con el importe ya resuelto, así que quitar la regla no reescribe ningún histórico. Un extra o un cupón sí tienen filas que los referencian por FK, y por eso allí el borrado es lógico.

#### `RateRuleService.UnitIdsByNameAsync()`


Esto es el precio de que el modelo de vista identifique la unidad por nombre mientras la tabla usa `Units.Id`: cada escritura tiene que volver a buscarla. Está anotado en la bitácora como el primer trabajo pendiente del mapeo.

#### `RateRuleService.ToModel()`


Interna y estática porque el alta de reservas la usa para recotizar contra las mismas reglas: dos traducciones de la fila acabarían diciendo precios distintos.

En `CreatedOn = DateOnly.FromDateTime(row.CreatedAtUtc),`:

La tabla guarda el instante UTC; la pantalla solo enseña el día, que
es lo que desempata. Convertir a local aquí movería la fecha de alta
de las reglas creadas de madrugada.

### [`Features/Hospitality/RateRules/Services/RuleOverlap.cs`](../../../src/AuraStay.Web/Features/Hospitality/RateRules/Services/RuleOverlap.cs)

#### `RuleOverlap`


Trae el veredicto hecho y no solo las dos reglas: el aviso del formulario y el precio que cobrará el motor tienen que salir de la misma comparación, o el aviso acabará prometiendo algo que no pasa.

### [`Features/Hospitality/RateRules/_Imports.razor`](../../../src/AuraStay.Web/Features/Hospitality/RateRules/_Imports.razor)

En `@using AuraStay.Web.Features.Hospitality.Bookings.Models`:

Unit y Money vienen del slice de Reservaciones, que es su dueño: la tarifa
base con la que se compara cada regla sale del catálogo, no de una copia.

## Pruebas

### [`tests/RateRules/RateRuleFilterTests.cs`](../../../tests/AuraStay.Tests/RateRules/RateRuleFilterTests.cs)

#### `RateRuleFilterTests.Today`

En `private static readonly DateOnly Today = new(2026, 11, 25);`:

miércoles

#### `RateRuleFilterTests.Current_today_requires_the_weekday_to_match()`

En `var friday = new DateOnly(2026, 11, 27);`:

El mismo filtro, un viernes: ahora sí entra.

#### `RateRuleFilterTests.Upcoming_brings_only_what_is_on_and_has_not_started()`

En `Assert.False(filter.Matches(Upcoming with { IsActive = false }, Today));`:

Apagada y futura: no es "próxima", porque no va a cobrar.

#### `RateRuleFilterTests.The_day_filter_requires_the_mask_to_be_contained_in_the_group()`

En `Assert.False(weekendFilter.Matches(Rule(-3, 10, RuleDays.All), Today));`:

Toda la semana incluye el fin de semana, pero no es una regla de fin
de semana: incluirla haría inútil el filtro.

En `Assert.False(weekendFilter.Matches(`:

Y una mezcla a caballo entre los dos grupos no es de ninguno.

#### `RateRuleFilterTests.Filters_combine_and_all_must_hold()`

En `Assert.False(filter.Matches(match with { IsActive = false }, Today));`:

Cada condición por separado basta para dejarla fuera.

### [`tests/RateRules/RateRuleMaskMappingTests.cs`](../../../tests/AuraStay.Tests/RateRules/RateRuleMaskMappingTests.cs)

#### `RateRuleMaskMappingTests`


**Por qué existe este archivo.** `RateRuleService` traduce las dos máscaras con un cast —`(RuleDays)(byte)row.DaysOfWeekMask`— apoyándose en que las dos ponen el lunes en el bit 0. Es cierto hoy, y es una suposición que **ningún compilador vigila**: son dos enumeraciones independientes, en dos ensamblados de ideas distintas, y reordenar cualquiera de las dos seguiría compilando sin un warning.

Lo que pasaría es que las reglas empezarían a cobrar en días distintos de los que gerencia marcó en la pantalla: un recargo de fin de semana aplicado de lunes a miércoles. Es la misma familia de fallo que los dos `* 0.3m` del modal de alta y que la insignia «finde» que no coincidía con su propia fila —dos cuentas válidas, una sola correcta—, y la única defensa posible es una prueba que ate los valores.

#### `RateRuleMaskMappingTests.The_form_shortcuts_add_up_the_bits_they_name()`


`FridayToSunday` no existe en la enumeración de la tabla: allí se guarda como la suma de los tres bits. Es el caso donde un desplazamiento pasaría más desapercibido, porque el valor sigue siendo «tres días» y solo cambian cuáles.

#### `RateRuleMaskMappingTests.All_is_exactly_the_seven_days()`


Un octavo bit encendido en cualquiera de las dos pasaría el resto de las comprobaciones: `All` seguiría conteniendo los siete días y el cast seguiría dando el mismo número. Lo que rompería es la igualdad de una regla leída de la base con la que se escribió.

#### `RateRuleMaskMappingTests.Bit_zero_is_Monday_and_not_Sunday()`


Se comprueba contra `DayOfWeek`, que empieza en domingo: es el desplazamiento que hay que corregir y el que ya se equivocó una vez en la insignia de fin de semana.

#### `RateRuleMaskMappingTests.Every_dotnet_day_falls_on_its_own_bit()`

En `var onlyThatDay = (RuleDays)expected;`:

Y el modelo contesta "sí cubre" para ese mismo día cuando su único
bit encendido es ese. Esto ata las dos máscaras al predicado que de
verdad decide si una noche se cobra.

### [`tests/RateRules/RateRuleModelTests.cs`](../../../tests/AuraStay.Tests/RateRules/RateRuleModelTests.cs)

#### `RateRuleModelTests.Today`

En `private static readonly DateOnly Today = new(2026, 11, 25);`:

miércoles

#### `RateRuleModelTests.The_date_range_includes_the_last_night()`

En `Assert.Equal(19, rule.SpanNights);`:

18 dic a 5 ene, los dos incluidos: 19 noches.

#### `RateRuleModelTests.Being_current_is_not_the_same_as_applying_tonight()`

En `Assert.Equal(RulePhase.Current, rule.Phase(Today));`:

miércoles

En `Assert.True(rule.AppliesOn(new DateOnly(2026, 11, 27)));`:

viernes

#### `RateRuleModelTests.Covered_nights_sieve_the_range_by_weekday()`

En `var week = Rule(new DateOnly(2026, 11, 23), new DateOnly(2026, 11, 29));`:

Lunes 23 nov a domingo 29 nov: una semana entera.

En `Assert.Equal(week.CoveredNights, weekend.CoveredNights + weekdays.CoveredNights);`:

Las dos máscaras complementarias cubren la semana sin repetir noche.

#### `RateRuleModelTests.The_day_labels_name_the_known_groups()`

En `Assert.Equal("L V", (RuleDays.Monday | RuleDays.Friday).Label());`:

Una combinación sin nombre cae a las iniciales, en orden de semana.

### [`tests/RateRules/RateRuleServiceTests.cs`](../../../tests/AuraStay.Tests/RateRules/RateRuleServiceTests.cs)

#### `RateRuleServiceTests.With_no_rule_applying_the_base_rate_is_charged()`

#### `RateRuleServiceTests.The_highest_priority_rule_wins()`

En `Assert.Equal(1000m, store.RateFor(unit, far.AddDays(8)));`:

Fuera del festivo manda la otra.

#### `RateRuleServiceTests.On_equal_priority_the_most_recent_wins()`

En `var old = await SeedRuleAsync(store, unit, far, far.AddDays(10), 1000m, priority: 5, name: "Vieja");`:

La primera se siembra con fecha de alta anterior, a mano, porque
CreateManyAsync pone siempre la de hoy.

En `var winner = store.Resolve(unit, far.AddDays(5));`:

Las dos son de hoy: el desempate cae del lado de la última añadida,
que es la que queda después en la ordenación estable.

En `Assert.Equal(winner.Id, store.Resolve(unit, far.AddDays(5))!.Id);`:

Lo que importa es que sea determinista: dos consultas, misma respuesta.

#### `RateRuleServiceTests.The_weekdays_decide_which_nights_it_charges()`

En `var far = FarFuture(store);`:

Una ventana larga y lejana, cribada a viernes-domingo.

#### `RateRuleServiceTests.The_warning_verdict_agrees_with_who_charges()`

En `var winning = await store.FindOverlapsAsync(unit, far.AddDays(5), far.AddDays(8), RuleDays.All, priority: 10);`:

Borrador con P10: debería ganar.

En `var created = await SeedRuleAsync(store, unit, far.AddDays(5), far.AddDays(8), 3000m, priority: 10, name: "...`:

Si de verdad se crea con P10, cobra ella: el aviso no mentía.

En `var losing = await store.FindOverlapsAsync(unit, far.AddDays(12), far.AddDays(14), RuleDays.All, priority: 1);`:

Y el mismo borrador con P1 pierde, también en los dos sitios.

#### `RateRuleServiceTests.An_overlap_between_disjoint_days_is_not_reported()`

En `var overlaps = await store.FindOverlapsAsync(`:

Mismo trimestre, días complementarios: no comparten ni una noche.

#### `RateRuleServiceTests.The_overlap_counts_only_the_truly_shared_nights()`

En `var monday = FarFuture(store);`:

Lunes a domingo, en una ventana lejana que empieza en lunes.

En `var overlaps = await store.FindOverlapsAsync(`:

Borrador de solo fin de semana sobre la misma semana: 3 noches.

#### `RateRuleServiceTests.A_bulk_create_makes_the_same_rule_on_every_unit()`

#### `RateRuleServiceTests.A_non_positive_rate_creates_no_rule()`

En `[InlineData(0)]`:

sin tarifa

En `[InlineData(-500)]`:

tarifa negativa

#### `RateRuleServiceTests.Editing_changes_neither_the_unit_nor_the_creation_date()`

En `Assert.Single(store.Rules, r => r.Id == rule.Id);`:

Y sigue siendo una, no dos.

#### `RateRuleServiceTests.Switching_a_rule_off_removes_it_from_pricing_without_deleting_it()`

En `await store.SetActiveAsync(rule.Id, true);`:

Y vuelve a cobrar al encenderla.

#### `RateRuleServiceTests.The_list_sorts_by_phase_then_by_priority()`

#### `RateRuleServiceTests.Switching_off_the_last_rule_of_a_unit_leaves_it_uncovered()`

En `var naked = store.Units[^1].Name;`:

La última unidad se siembra a propósito sin reglas.

#### `RateRuleServiceTests.The_seed_covers_the_cases_the_screen_must_be_able_to_show()`

En `Assert.Contains(rules, r => r.Days == RuleDays.All);`:

Las tres formas de semana, para que los chips no sean todos iguales.

En `Assert.Contains(rules, r => r.RatePerNight < store.Units.BaseRateOf(r.UnitName));`:

Una por debajo de la base, para el micro-dato en azul.

En `Assert.NotEmpty(store.CalculateKpis().UncoveredUnits);`:

Y una unidad sin ninguna regla, para el aviso de cobertura.

#### `RateRuleServiceTests.The_seed_brings_a_real_overlap_that_priority_resolves()`

En `var (first, _) = pairs[0];`:

Y en cada cruce hay un ganador deducible: alguna noche compartida
tiene una única regla de máxima prioridad.

### [`tests/RateRules/RateRulePriorityModalTests.cs`](../../../tests/AuraStay.Tests/RateRules/RateRulePriorityModalTests.cs)

Renderiza `RateRuleModal` con `HtmlRenderer`, igual que `BlockCalendarTests`
hace con `QuickBlockModal`. Cubre editar y duplicar una regla de la escala
anterior (prioridad 50) y que una prioridad válida no muestre aviso.
