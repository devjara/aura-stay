# Extras y servicios premium de la reserva · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/addons.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### `AddonModal.razor` y CSS aislado · revisión del 15 de diciembre de 2026

Modal de hasta 1040 px con tres secciones: información del servicio, precio y
cobro, y disponibilidad. La vista previa lateral muestra nombre, descripción,
estado, precio exacto y el ejemplo existente de tres noches y dos huéspedes.
En pantallas estrechas pasa debajo; el cuerpo se desplaza y las acciones siguen
visibles. Fondos pastel compartidos con Tarifas y texto de lectura de 14 px,
nombre de 18 px y precio de 28 px. El aviso de nombre parecido y el de duplicado
se conservan, con nombres y descripciones accesibles en el diálogo.

Precio mediante `CurrencyInput`, sin prefijo de moneda duplicado. `0` es válido
y se explica como cortesía. Vacío, texto, más de dos decimales y exceso de
1,000,000 bloquean crear/guardar de inmediato; las entradas inválidas se
conservan para corregir en lugar de recortarse o redondearse silenciosamente.
`CanSubmit` considera el valor provisional, los mensajes del `EditContext`,
las anotaciones del modelo, el tipo de cobro válido y el guardado en curso.
También protege `SubmitAsync`. Nombre hasta 150 y descripción hasta 500
caracteres, de acuerdo con los límites de los campos.

El resumen usa `Simulation` y `AddonPricingText.TotalFor` existentes. Se mantienen
los tres multiplicadores, el estado de cortesía, el aviso de duplicado y el
contrato de guardado. Cabecera, cancelar y campos quedan deshabilitados mientras
se guarda. El foco visible usa el mismo contorno de los otros modales.

### `AddonKpiRow.razor` y CSS aislado · 15 de diciembre de 2026

Los cuatro indicadores comparten fondo pastel sólido, borde y superficie de icono
con Reglas de tarifa, Motor y Cupones mediante los tokens `--tariff-card-*`.
La tinta del icono recibe el mismo acento contenido de `.tariff-icon`; no se
añaden colores al fondo por indicador. Títulos y descripciones de 14 px, cifras
destacadas y pie separado por una línea. Rejilla de cuatro/dos/una columna.

El nombre del servicio más vendido usa 18 px y permite varias líneas en lugar de
truncarse. El caso sin ventas conserva el estado vacío original y su icono
neutro. No cambian cálculos, textos de resultados, precios ni contratación.

### `Addons.razor`: duración de avisos

La propiedad `_banner` programa el cierre con `Debouncer` a los 7 segundos,
igual que Reservaciones y Reglas de tarifa. Cada aviso reinicia la espera;
el callback comprueba la identidad del mensaje y actualiza la vista mediante
`InvokeAsync`. `Dispose` cancela el temporizador al abandonar la página.

### [`Features/Hospitality/Addons/AddonFilterBar.razor`](../../../src/AuraStay.Web/Features/Hospitality/Addons/AddonFilterBar.razor)

En `<div class="card custom-card mb-3">`:

Barra de filtros en una línea. No guarda estado propio: lee el filtro del
padre y emite uno nuevo, igual que las de Reservaciones, Bloqueos, Reglas y
Cupones.

En `<div class="col-xl-5 col-lg-5 col-md-6">`:

Buscador por nombre o descripción

En `<div class="col-xl-3 col-lg-3 col-md-6">`:

Estado

En `<div class="col-xl-3 col-lg-3 col-md-6">`:

Tipo de cobro

En `private Task OnSearchChanged(string? search) =>`:

El campo ya entrega el texto saneado; aquí solo se propaga.

### [`Features/Hospitality/Addons/AddonKpiRow.razor`](../../../src/AuraStay.Web/Features/Hospitality/Addons/AddonKpiRow.razor)

En `<div class="row g-3 mb-3">`:

Tira de 4 mini-KPIs, mismo molde que Reservaciones, Bloqueos, Reglas,
Motor y Cupones.

Hablan del catálogo entero, no de lo que el filtro deja ver: un indicador
que cambiara al teclear en el buscador sería un recuento de la tabla.

En `Kpis.TopSeller is { } top`:

El más vendido se decide por dinero, no por número de ventas:
cuarenta cunas gratis no son el servicio estrella, y coronarlas
mandaría a gerencia a promocionar lo que no deja margen.

En `: new KpiCard("Más vendido",`:

Sin ventas no se inventa un campeón: un «—» dice que el mes
está en blanco, y un nombre cualquiera al lado de $0 se lee
como un fallo de cálculo.

### [`Features/Hospitality/Addons/AddonModal.razor`](../../../src/AuraStay.Web/Features/Hospitality/Addons/AddonModal.razor)

En `@if (_overlay.IsMounted)`:

Alta, edición y duplicado de un servicio premium.

Mismo patrón de overlay que el resto de la app: clases de Bootstrap movidas
desde C# y OverlayAnimator secuenciando las fases.

Lo que distingue a este formulario: el campo que más daño hace es el que
menos lo parece. Un precio equivocado se ve; un tipo de cobro equivocado
cobra bien en la demo de tres noches y se desvía en la estancia larga,
porque la diferencia entre «por estancia» y «por noche» en dos semanas es
un factor de catorce. De ahí el simulador del pie, que no es un adorno:
es la única forma de ver, antes de guardar, qué va a sumar de verdad.

En `<div class="alert alert-warning py-2 fs-11 mt-2 mb-0" role="alert">`:

Avisa pero no bloquea: «Masaje» de 50 minutos
y «Masaje» de 80 son dos fichas legítimas, y
la base no exige nombres únicos. Lo que hace
daño es crear el duplicado sin verlo.

En `<span class="text-success fs-11">`:

El cero es legítimo —la cuna del bebé— pero
también es lo que queda si alguien no teclea
nada, así que se nombra en voz alta en vez de
dejarlo pasar en silencio.

En `<div class="p-3 rounded bg-light">`:

El tipo de cobro es la única decisión de este
formulario que no se puede comprobar leyéndola:
«por huésped» y «por noche» suenan igual de
razonables hasta que se ven multiplicados. El
ejemplo es fijo a propósito —3 noches, 2
adultos— porque lo que tiene que quedar claro es
el multiplicador, y un ejemplo que cambiara
obligaría a comparar dos cosas a la vez.

En `<div class="col-12">`:

Nombre

En `<div class="col-12">`:

Descripción

En `<div class="col-6">`:

Precio

En `<div class="col-6">`:

Tipo de cobro

En `<div class="col-12">`:

Activo

En `<div class="col-12">`:

Simulador en vivo

En `[Parameter]`:

Llega ya cargado en vez de consultarse: la página lo tiene en la mano y una consulta por tecleo sería un viaje a la base por carácter.

En `[Parameter]`:

Es un `Func<,>` y no un `EventCallback` porque tiene que devolver algo: el aviso va dentro del modal, no detrás del backdrop, que es donde nadie lo lee. La contrapartida conocida es que Blazor no re-renderiza al volver de uno, así que la página llama a `StateHasChanged` a mano.

En `var source = Editing ?? Duplicating;`:

La fuente de los valores: el servicio editado, el duplicado, o nada.

En `Name = IsEditing ? addon.Name : $"{addon.Name} (copia)",`:

Una copia nace diciendo que lo es. Nada en la base obliga a
que el nombre sea único, así que dejarlo idéntico crearía dos
fichas indistinguibles en la tabla y en el checkout.

En `private void OnNameChanged(string? name) => _draft.Name = name ?? "";`:

Los campos ya entregan el texto saneado; aquí solo se guarda.

El antiguo `OnPriceChanged` y `_numberGeneration` se sustituyen por
`CurrencyInput` y la validación preventiva descrita al principio. No se recortan
importes negativos a cero ni se redondea una entrada con más de dos decimales:
debe corregirse antes de poder crear una cortesía o guardar un precio.

En `private string? SimilarName`:

Compara sin distinguir mayúsculas ni espacios de sobra, que es por donde se cuelan los duplicados de verdad: «Traslado Aeropuerto» frente a «traslado aeropuerto ». Se excluye el que se está editando, porque una ficha siempre coincide consigo misma.

En `private string Simulation`:

El multiplicador sale de `AddonPricingText.TotalFor`, que es la misma función que el resto del slice usa para el dinero. Si la frase lo calculara por su cuenta, el ejemplo y el cobro podrían discrepar, y el ejemplo es exactamente lo que la gente usa para elegir el tipo de cobro.

### [`Features/Hospitality/Addons/AddonTable.razor`](../../../src/AuraStay.Web/Features/Hospitality/Addons/AddonTable.razor)

En `<div class="card custom-card">`:

Tabla de servicios premium. Presentacional: todo lo que cambia datos sube
por EventCallback y lo resuelve la página.

El único estado propio es de interfaz y no del dominio: qué fila está
confirmando el borrado.

En `<tr @key="addon.Id" class="cursor-pointer @(addon.IsActive ? "" : "opacity-50")"`:

Un servicio apagado se atenúa entero: si no se
puede contratar, no compite por la atención con
los que sí.

En `<span class="d-block text-muted fs-11 text-truncate"`:

Truncada a una línea con el texto
completo en el title: una descripción
de tres renglones desalinea la fila
contra todas las demás.

En `<span class="badge @addon.PricingType.BadgeClass() fs-11">`:

Tres colores porque son tres facturas
distintas: lo que escala con las noches,
lo que escala con las personas y lo que
no escala. Confundirlos de un vistazo es
el error que esta columna evita.

En `<span class="d-block text-muted fs-10">`:

Distingue «nunca se vendió» de «este
mes no»: lo primero cuestiona la
ficha, lo segundo solo el mes.

En `<div class="btn-list d-inline-flex align-items-center">`:

En dos pasos y en la propia fila, igual
que en Reglas de tarifa y Cupones: el
botón de borrar está a un píxel del de
duplicar y no hay deshacer.

En `<RowActions MenuLabel="@($"Acciones de {addon.Name}")" Actions="@([`:

Eliminar se deshabilita diciendo por
qué, no se esconde: un botón que
desaparece en unas filas y no en
otras parece un fallo de pintado.

En `<td>`:

Servicio

En `<td>`:

Tipo de cobro

En `<td class="text-end">`:

Precio

En `<td style="min-width: 8rem;">`:

Ventas del mes

En `<td class="text-center" @onclick:stopPropagation="true">`:

Activo

En `<td class="text-end" @onclick:stopPropagation="true">`:

Acciones

En `private const string CurrencyCode = "MXN";`:

Escrita aquí mientras `Money` sigue fijado a `es-MX` y la pantalla de configuración de la propiedad no existe. Es el mismo pendiente que arrastran las otras vistas, y el sitio de cambiarlo cuando el CMS exponga multi-moneda es `Money.Culture`, no esta constante.

En `private Task AskDelete(Guid id)`:

La confirmación vive en esta tabla, pero el clic llega desde
RowActions: sin StateHasChanged solo se repinta el botón y la fila
nunca enseña el «¿Eliminar?».

En `protected override void OnParametersSet()`:

Sin esto, un filtro que reordene las filas dejaría el «¿Eliminar?» colgado de la fila que ahora ocupa ese sitio, que es otro servicio. Y aquí reordenan solas: la lista va por dinero del mes, así que una venta nueva cambia el orden sin que nadie toque el filtro.

### [`Features/Hospitality/Addons/Addons.razor`](../../../src/AuraStay.Web/Features/Hospitality/Addons/Addons.razor)

En `<PageTitle>Servicios premium · AuraStay</PageTitle>`:

Vista de Servicios premium (Features/Hospitality/Addons).

Octava vista del módulo. Administra el catálogo de extras que el alta de
reservas y el motor de precios solo consumían.

Va contra SQL Server desde el primer día, como Cupones: core.Addons existe
entera desde la migración inicial —nombre, descripción, precio,
PricingType, activo y borrado lógico—, así que un mock sería un almacén
paralelo de algo ya guardado.

Lo que esta pantalla arregla de fondo no es la falta de una lista: es que
el tipo de cobro de cada extra no se podía administrar. La columna estaba
poblada con per_stay en los cinco extras sembrados y no la leía nadie, así
que un desayuno por huésped se cobraba como cargo único. La diferencia en
una estancia larga es un factor de veinte.

Igual que en las otras vistas, esta página es el único punto que habla con
el servicio y los hijos son presentacionales.

En `<div class="page-header-breadcrumb mb-3">`:

Start::page-header

En `@if (_banner is { } banner)`:

End::page-header

En `private IReadOnlyList<Addon> _catalog = [];`:

Lo necesita el modal para avisar de nombres repetidos, y tiene que ser el completo y no `_addons`: con el filtro en «Activos», un nombre que choca con un servicio apagado no se vería, y al guardar quedarían dos fichas iguales.

En `_catalog = await Store.AllAsync();`:

Una sola lectura del catálogo y el filtro en memoria sobre ella: las
ventas salen de una consulta agrupada que no conviene repetir dos
veces por recarga.

En `_kpis = await Store.CalculateKpisAsync();`:

Los KPIs se piden al servicio y no se calculan sobre _addons:
hablan del catálogo entero, no de lo que el filtro deja ver.

En `private void OpenNew()`:

── Modal ──

En `private void CloseModal() => _showModal = false;`:

El título y el botón se leen de los parámetros y el modal sigue pintándose durante la animación de salida: anularlos aquí cambiaría el encabezado a mitad del cierre, a la vista. Es el mismo fallo que ya tuvieron el panel de detalle, Bloqueos manuales y Cupones; se sueltan al abrir el siguiente, que es cuando ya no estorban.

En `private async Task<string?> SubmitAsync(AddonDraft draft)`:

── Comandos ──

En `private async Task<string?> SubmitAsync(AddonDraft draft)`:

Llama a `StateHasChanged` a mano por lo mismo que las otras pantallas: `OnSubmit` es un `Func<,>` —hace falta para devolver el error dentro del modal— y Blazor no re-renderiza al volver de uno.

En `var leavesList = !_filter.Matches(saved);`:

Si lo guardado no entra en el filtro activo, se dice. Es el mismo
aviso que el interruptor ya daba, y hace más falta aquí: crear un
servicio con el filtro en «por noche» y no verlo aparecer se lee
como que el alta falló, y el siguiente paso de quien lo cree es
volver a crearlo.

En `private async Task ToggleActiveAsync((Addon Addon, bool IsActive) args)`:

Si el servicio se sale del filtro activo al cambiar, se avisa: la fila desaparece de la tabla y sin explicación parecería que se ha borrado.

En `private static string Describe(Addon addon) =>`:

Se repite el precio y la forma de cobro en vez de un «guardado» a secas porque es el acuse de que lo que se eligió es lo que quedó. El tipo de cobro es justo el campo cuyo error no se nota hasta la factura, así que es el que más falta hace ver escrito.

### [`Features/Hospitality/Addons/Models/Addon.cs`](../../../src/AuraStay.Web/Features/Hospitality/Addons/Models/Addon.cs)

#### `Addon`


No se reutiliza `Bookings.Models.BookingAddon` y es deliberado: aquel es un **extra ya contratado** —nombre, precio unitario y cantidad, con el importe ya resuelto— y por eso ni siquiera tiene interruptor. Esto es la ficha del catálogo: lo que se vende, a cuánto, cómo se multiplica y si sigue ofreciéndose.

La diferencia que importa está en el tiempo. El extra contratado guarda un *snapshot* del momento de la compra (`AddonNameSnapshot`, `UnitPriceSnapshot`), así que subir el precio aquí no reescribe lo que ya se cobró. Darle los dos papeles a un solo tipo haría que editar el catálogo cambiara facturas pasadas.

#### `Addon.SalesThisMonth`


Ventas (no viven en core.Addons) 

Las dos cifras salen de core.BookingAddons, que es donde el extra se
vendió de verdad. Viajan dentro del modelo y no se piden por fila: con
una consulta por servicio, una tabla de veinte extras serían veinte
viajes a la base para pintar una columna.

#### `Addon.SalesEver`


Es lo que decide si se puede borrar, y por eso es el total y no el del mes: un extra que se vendió el año pasado sigue citado por esas reservas aunque este mes no se haya vendido ninguno.

#### `Addon.IsComplimentary`


Un extra de precio cero es legítimo —la cuna del bebé es el caso real en el catálogo— y tiene que seguir apareciendo en el checkout. Pintar «$0» dejaría dudando si es gratis o si falta el dato.

#### `Addon.CanDelete`


Mismo criterio que en Cupones, y por el mismo motivo: un extra ya contratado está citado por `core.BookingAddons.AddonId` en reservas que se cobraron. Para retirarlo de la venta está el interruptor.

**Aquí la base no respalda la regla, y conviene saberlo.** El `DeleteBehavior.Restrict` de la FK solo muerde en un borrado físico, y el de esta pantalla es lógico: poner `IsDeleted` no viola ninguna restricción. Lo que se evita es que 48 filas de venta apunten a una ficha que ninguna consulta vuelve a ver, porque el filtro global la esconde de todas a la vez.

#### `AddonPricingText`


Los textos viven juntos y no repartidos por la tabla y el modal: los dos sitios tienen que llamar igual a la misma cosa, y «por noche» en un sitio con «cada noche» en el otro se lee como si fueran dos reglas.

#### `AddonPricingText.TotalFor()`


**Esta es la regla de dinero del slice** y es la misma que aplica `Pricing.Models.PremiumAddon.TotalFor`: por noche multiplica por noches, por huésped multiplica por personas —no por personas y noches— y por estancia no multiplica nada.

Que haya dos copias es una deuda declarada, no un descuido: el motor de precios nació con su propio `AddonCharge` porque se creyó que `core.Addons` no guardaba el tipo de cobro, y sí lo guarda. Hasta que el motor lea el catálogo de la base, **un test ata las dos funciones** para los tres tipos: el día que una cambie, la otra rompe la prueba en vez de cobrar distinto en silencio.

### [`Features/Hospitality/Addons/Models/AddonFilter.cs`](../../../src/AuraStay.Web/Features/Hospitality/Addons/Models/AddonFilter.cs)

#### `AddonScope`


Tres estados y no seis como en Cupones, y no por ahorrar: un extra no caduca ni se agota. Lo único que lo saca de la venta es el interruptor, así que inventar estados derivados sería ofrecer filtros que siempre devuelven lo mismo.

#### `AddonPricingFilter`


Reproduce `AddonPricingType` con un «todos» delante. Se escribe como enum propio y no se reutiliza el del dominio con un nulo porque un `select` necesita un valor para la opción «todos», y un `AddonPricingType?` obligaría a tratar el nulo en cada comparación.

#### `AddonFilter`


Un `record` inmutable, como los filtros de las otras vistas: la barra no guarda estado propio, emite uno nuevo y la página decide. Así no hay dos copias del filtro que puedan desincronizarse.

#### `AddonFilter.Matches()`


Vive en el filtro y no en el servicio para que la página pueda preguntarlo sin ir a la base: al apagar un extra desde su fila hace falta saber si con eso se sale de la lista, y avisar, porque una fila que desaparece sin explicación parece un borrado.

#### `AddonFilter.MatchesSearch()`


También en la descripción, al revés que el buscador de Cupones, que solo mira el código: ahí se busca una etiqueta exacta que alguien dictó, y aquí se busca «masaje» sin recordar si la ficha se llama «Masaje en suite» o «Spa a domicilio».

#### `AddonKpis`


Hablan del catálogo entero y no de lo que el filtro deja ver, igual que en Cupones y Reglas de tarifa: un KPI que cambiara al teclear en el buscador no sería un indicador, sería un recuento de la tabla.

Es un `readonly record struct` con todos los miembros de valor, así que el `Equals` generado compara como se espera. **Si algún día se le añade una lista hay que escribirlo a mano**, por lo que ya pasó con `RateRuleKpis`: un miembro de referencia se compara por referencia y dos cálculos del mismo estado salen distintos.

**Parámetro `ActiveCount`:** Extras encendidos, visibles en checkout y motor.

**Parámetro `SalesThisMonth`:** Veces que se contrató un extra este mes.

**Parámetro `RevenueThisMonth`:** Dinero que generaron los extras este mes.

**Parámetro `TopSeller`:** El más vendido del mes, o `null` si no hubo ventas.

#### `TopAddon`


Lleva el importe además del nombre porque el KPI sin cifra no dice si es una estrella de verdad: el más vendido de un mes flojo puede ser una sola venta, y el número es lo que lo pone en contexto.

### [`Features/Hospitality/Addons/Services/AddonService.cs`](../../../src/AuraStay.Web/Features/Hospitality/Addons/Services/AddonService.cs)

#### `AddonService`


**El aislamiento no está aquí.** `core.Addons` lleva filtro global por propiedad y por borrado lógico en `AppDbContext`, así que ninguna lectura de este archivo nombra `PropertyId` ni `IsDeleted`. Al escribir sí hace falta la propiedad, y sale de `ITenantContext`.

**Nace contra la base y no contra un mock**, como Cupones. La tabla existe entera desde la migración inicial —nombre, descripción, precio, `PricingType`, activo, borrado lógico— y el conversor del enum a `per_stay`/`per_night`/`per_guest` también. Montar un mock sería inventar un almacén paralelo de algo que ya está guardado.

**El tipo de cobro es el motivo de esta pantalla.** La columna estaba poblada con `per_stay` en los cinco extras sembrados y no la leía nadie: el mapeo de Reservaciones la descartaba y el motor de precios llevaba su propia tabla escrita a mano. Mientras el reparto no se pueda administrar, un desayuno por huésped y noche se cobra como un cargo único, y la diferencia en una estancia larga es un factor de veinte.

#### `AddonService.QueryAsync()`


El filtrado se hace en memoria a propósito, igual que en Cupones: los predicados son los del modelo, y traducirlos a SQL significaría escribirlos dos veces. El día que discreparan, la tabla y el aviso de «ya no entra en el filtro» dirían cosas distintas de la misma fila. Un catálogo de extras son unas decenas de filas; cuando deje de serlo, la vuelta es paginar, no duplicar las reglas.

#### `AddonService.AllAsync()`


**Dos consultas y no una por fila.** Las ventas viven en `core.BookingAddons` y se traen agrupadas de una vez: pedirlas por servicio sería un viaje a la base por cada fila de la tabla para pintar una columna. El orden lo pone el dinero del mes, que es la pregunta que trae quien abre esta pantalla —qué extras convierten—, con el nombre como desempate para que la lista no baile entre recargas cuando dos están a cero.

#### `AddonService.SalesByAddonAsync()`


**Qué cuenta como venta.** Solo las reservas confirmadas, alojadas o ya salidas. Es el mismo criterio con el que `CouponService` mide el ahorro del mes, y la consistencia entre las dos pantallas importa más que cualquiera de las dos opciones: una reserva pendiente puede no pagarse nunca, y un ingreso por extras que la incluyera prometería un dinero que todavía no entró.

**Qué fecha manda.** La de creación de la reserva y no la de entrada, también como en Cupones: el extra se vende al reservar, y medirlo por la estancia pondría en marzo un traslado que se contrató en noviembre.

`SalesEver` no lleva filtro de mes porque responde otra pregunta: si se puede borrar la ficha. Un extra vendido el año pasado sigue citado por esas reservas aunque este mes no haya movido nada.

En `var grouped = await (`:

El join es explícito porque BookingAddon no tiene navegación hacia
la reserva, solo la clave. El filtro global de Bookings sigue
actuando sobre el lado de la reserva, así que el aislamiento por
propiedad lo cubre esa mitad del join.

#### `AddonService.CalculateKpisAsync()`


Se calculan sobre el catálogo entero, no sobre lo filtrado. El más vendido se decide por dinero y no por número de ventas: cuarenta cunas gratis no son el servicio estrella, y un KPI que las coronara mandaría a gerencia a promocionar lo que no deja margen.

#### `AddonService.CreateAsync()`


**El nombre repetido se avisa, no se rechaza.** No hay índice único en `core.Addons.Name` y no se añade uno aquí: «Masaje» de 50 minutos y «Masaje» de 80 son dos fichas legítimas con el mismo nombre corto, y un índice las prohibiría el día que alguien las necesite. Lo que sí haría daño es crear un duplicado sin darse cuenta, y de eso avisa la pantalla antes de guardar.

#### `AddonService.UpdateAsync()`


**Aquí sí se puede cambiar el nombre**, al revés que el código de un cupón. Un cupón circula impreso y renombrarlo rompe los que ya están en la calle; el nombre de un extra es una etiqueta de catálogo, y corregirle una falta de ortografía no rompe nada: las ventas pasadas guardan su propio `AddonNameSnapshot`.

**Y el precio también**, por lo mismo. Subir la cena de $1.800 a $2.000 no reescribe las 48 ya vendidas, que conservan `UnitPriceSnapshot`. Esa es justo la razón de que el snapshot exista.

#### `AddonService.SetActiveAsync()`


Apagar es la forma correcta de retirar un extra que ya se vendió: deja de ofrecerse y las reservas que lo contrataron siguen apuntando a una ficha que existe.

#### `AddonService.DeleteAsync()`


Borrado **lógico**: el filtro global de `AppDbContext` ya esconde las filas con `IsDeleted`, así que desaparece de todas las consultas sin que ninguna tenga que acordarse.

Se niega si tiene ventas, y la pantalla ya deshabilita el botón en ese caso. La comprobación se repite aquí porque un botón deshabilitado no es una garantía: el servicio es el que responde de la regla. Y aquí hace más falta que en Cupones, porque **la base no la respalda**: el `DeleteBehavior.Restrict` de la FK solo actúa en un borrado físico, y este no lo es.

#### `AddonService.Validate()`


Repite lo que el formulario ya valida, y debe hacerlo: el formulario evita el viaje, pero el servicio es quien responde de la regla.

**El precio cero se acepta**, al revés que el valor de un cupón. Un cupón de cero no descuenta nada y solo puede ser un error; un extra de cero es una cortesía que sigue teniendo que aparecer en el checkout —la cuna del bebé es el caso real del catálogo— y que recepción tiene que poder añadir a la reserva. Lo que no se admite es un precio negativo, que sería un descuento disfrazado de servicio y escaparía a todo lo que vigila los descuentos.

#### `AddonDraft`


No lleva ventas: son derivadas de `core.BookingAddons` y no se editan desde la pantalla. Dejarlas en el borrador invitaría a que algún día se pudiera inventar un histórico, que es el fallo que tuvo la semilla con `CurrentUses` de los cupones.

### [`Features/Hospitality/Addons/_Imports.razor`](../../../src/AuraStay.Web/Features/Hospitality/Addons/_Imports.razor)

En `@using AuraStay.Web.Features.Hospitality.Bookings.Models`:

Money vive en Reservaciones, que es su dueño.


El dominio NO se importa entero, y es a propósito: BookingStatus y
BookingSource existen con ese mismo nombre en Bookings.Models, así que las
dos importaciones juntas dejarían el nombre ambiguo en cuanto alguien lo
escribiera. Quien necesite el enum del tipo de cobro usa el alias `D`, como
hace el modal de Cupones. Los textos de AddonPricingType son extensiones y
viven en Addons.Models, así que `tipo.Label()` funciona sin importar nada.

## Pruebas

### [`tests/Addons/AddonFilterTests.cs`](../../../tests/AuraStay.Tests/Addons/AddonFilterTests.cs)

#### `AddonFilterTests.By_default_only_active_addons_pass()`


Es lo que pregunta quien abre la pantalla: qué estoy ofreciendo. Un catálogo que arrancara con los apagados mezclados haría creer que se venden cosas que no.

#### `AddonFilterTests.The_pricing_filter_separates_the_three_types()`

#### `AddonFilterTests.The_filter_covers_every_pricing_type_in_the_domain()`


El día que el negocio añada un cuarto tipo de cobro —«por adulto», por ejemplo— el enum del dominio crece y este filtro se queda corto sin que nada avise: las fichas del tipo nuevo solo saldrían con «todos».

En `Assert.Equal(domain + 1, filter);`:

+1 por la opción «todos»

#### `AddonFilterTests.Search_finds_by_name_ignoring_case()`

#### `AddonFilterTests.Search_also_looks_at_the_description()`


Allí se busca una etiqueta exacta que alguien dictó; aquí se busca «spa» sin recordar si la ficha se llama «Masaje en suite».

#### `AddonFilterTests.Every_criterion_must_hold_at_once()`


Es lo que hace que el aviso de «ya no entra en el filtro» acierte: al apagar un servicio con el filtro en «por noche», la fila se va por el interruptor aunque el tipo siga encajando.

En `Assert.False(filter.Matches(match with { Name = "Traslado aeropuerto" }));`:

Cada uno de los tres, roto por separado.

#### `AddonFilterTests.A_fresh_filter_has_nothing_to_clear()`


De esto depende que el botón de limpiar solo aparezca cuando hay algo que limpiar. Si el estado por defecto contara como filtro, el botón estaría siempre encendido y no significaría nada.

### [`tests/Addons/AddonModelTests.cs`](../../../tests/AuraStay.Tests/Addons/AddonModelTests.cs)

#### `AddonModelTests.The_pricing_type_decides_the_multiplier()`

#### `AddonModelTests.Per_guest_does_not_also_multiply_by_nights()`


Es la confusión que más dinero mueve de las tres, y la que un desayuno invita a cometer: se consume cada día, así que parece que debería escalar con las noches también. El motor de precios ya lo resolvió al revés y este test fija el criterio para que las dos pantallas no discrepen.

#### `AddonModelTests.The_catalog_and_the_engine_multiply_alike()`


**Este es el test que ata las dos copias.** El motor de precios nació con su propio `AddonCharge` porque se creyó que `core.Addons` no guardaba el tipo de cobro, y sí lo guarda. Mientras las dos funciones existan, el día que una cambie esta prueba rompe en vez de que las dos pantallas cobren distinto en silencio.

#### `AddonModelTests.An_empty_stay_never_yields_a_negative_amount()`


El rango de una reserva nunca debería llegar vacío, pero el simulador del modal no pregunta de dónde vienen los números: si alguna vez llega un cero, el extra tiene que costar cero y no un importe negativo que se reste del folio.

#### `AddonModelTests.A_zero_price_reads_as_complimentary()`


La cuna del bebé es el caso real del catálogo. Tiene que seguir apareciendo en el checkout, así que no se puede tratar el cero como «sin precio» ni esconderlo.

#### `AddonModelTests.An_addon_sold_before_cannot_be_deleted_even_with_a_zero_month()`


Un extra vendido el año pasado sigue citado por `AddonId` en esas reservas aunque este mes no haya movido nada. Mirar el mes dejaría borrar la ficha a la que apuntan.

#### `AddonModelTests.The_average_ticket_splits_revenue_across_sales()`

#### `AddonModelTests.Each_pricing_type_differs_in_all_four_labels()`


Si dos compartieran cualquiera de los cuatro, la columna dejaría de distinguir lo que existe para distinguir. Un `switch` con un `_ =>` de más es justo como pasa sin que nadie lo note.
