# Restaurantes, cartas y carta pública · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/restaurant-menus.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Features/Restaurant/Menus/DishFilterBar.razor`](../../../src/AuraStay.Web/Features/Restaurant/Menus/DishFilterBar.razor)

En `<div class="card custom-card mb-3">`:

Barra de filtros de la carta, en una línea. Sin estado propio, como las
demás: lee el filtro del padre y emite uno nuevo.

En `<div class="col-xl-4 col-lg-4 col-md-6">`:

Buscador por platillo o descripción

En `<div class="col-xl-3 col-lg-3 col-md-6">`:

Categoría

En `<div class="col-xl-3 col-lg-3 col-md-6">`:

Dietas

En `<div class="col-xl-2 col-lg-2 col-md-6">`:

Disponibilidad

### [`Features/Restaurant/Menus/DishModal.razor`](../../../src/AuraStay.Web/Features/Restaurant/Menus/DishModal.razor)

En `@if (_overlay.IsMounted)`:

Alta y edición de un platillo.

Una sola pantalla y no pestañas, al revés que el modal del restaurante:
son ocho campos y se rellenan de una sentada mientras se teclea la carta.

Presentacional: no habla con el servicio, devuelve el error o null hacia
arriba.

En `<div class="d-flex flex-wrap gap-2">`:

**Foto, desde el 29 de diciembre de 2026.** Se elige aquí, sin pasar por Multimedia. El navegador la reduce a 1200 px antes de mandarla, así que una foto de teléfono de 10 MB viaja ligera. Se sube a Cloudinary al guardar, no al elegirla: cancelar no deja imágenes sueltas.

**«Otra».** Una etiqueta escrita por el restaurante, con icono genérico. Si coincide con una de siempre («vegano»), se marca esa, porque solo las de siempre cruzan con las alergias de la mesa en `DietClash`. Las que ya usa otro platillo se ofrecen como botón, para no escribir «Picante» de tres maneras. Si queda una a medio agregar, se incluye al guardar.

Chips y no un multiselect: son seis y se eligen
de un vistazo, y el color aquí es el mismo que
verá el huésped en la carta.

En `private decimal _priceBeforeIncluded;`:

Marcar la casilla sin querer y desmarcarla no debe borrar los $620 que ya estaban escritos. Se guardan aquí y vuelven al desmarcar.

En `[.. DietTagText.All.Where(_tags.Contains)],`:

En el orden del enum y no en el que se fueron pulsando: la fila
de la tabla pinta las pills en este orden, y dos platillos con
las mismas etiquetas tienen que verse iguales.

### [`Features/Restaurant/Menus/DishTable.razor`](../../../src/AuraStay.Web/Features/Restaurant/Menus/DishTable.razor)

En `<div class="card custom-card">`:

Tabla de platillos de la carta. Presentacional: todo lo que cambia datos
sube por EventCallback y lo resuelve la página.

En `<tr @key="dish.Id" class="@(CanEdit ? "cursor-pointer" : "") @(dish.IsAvailableToday ? "" : "opacity-50")"`:

Un platillo agotado se atenúa entero: hoy no se
puede pedir, así que no compite por la atención
con los que sí.

En `<span class="avatar avatar-sm bg-light text-muted rounded flex-shrink-0">`:

Hueco neutro del mismo tamaño que
la foto: sin él, las filas con y
sin imagen tienen alturas
distintas y la tabla se escalona.

En `<span class="d-block text-muted fs-11 text-truncate"`:

Truncada a una línea con el texto
completo en el title: una
descripción de tres renglones
desalinea la fila contra todas
las demás.

En `<td>`:

Platillo

En `<td>`:

Categoría

En `<td>`:

Dietas y alérgenos

En `<td class="text-end">`:

Precio

En `<td class="text-center" @onclick:stopPropagation="true">`:

Disponible hoy

En `<td class="text-end" @onclick:stopPropagation="true">`:

Acciones

En `private Task AskDelete(Guid id)`:

La confirmación vive en esta tabla, pero el clic llega desde
RowActions: sin StateHasChanged solo se repinta el botón y la fila
nunca enseña el «¿Eliminar?».

En `protected override void OnParametersSet()`:

Sin esto, cambiar de restaurante o de filtro dejaría el «¿Eliminar?» colgado de otra fila, y el «Sí» borraría al que no era.

### [`Features/Restaurant/Menus/MenuKpiRow.razor`](../../../src/AuraStay.Web/Features/Restaurant/Menus/MenuKpiRow.razor)

En `<div class="row g-3 mb-3">`:

Tira de 4 mini-KPIs, mismo molde que Reservaciones, Bloqueos, Reglas,
Motor, Cupones y Extras.

Hablan del catálogo entero, no de lo que el filtro deja ver: un indicador
que cambiara al teclear en el buscador sería un recuento de la tabla.

En `new("Capacidad total por turno",`:

Solo de los activos: un restaurante apagado no sienta a nadie,
y sumarlo daría una capacidad que no se puede vender.

En `new("Platillos en carta",`:

El subtexto en ámbar es el único de la tira que cambia de color:
«3 agotados hoy» es lo que hay que resolver antes del servicio,
y en gris se lee como un dato más.

### [`Features/Restaurant/Menus/MenuQrModal.razor`](../../../src/AuraStay.Web/Features/Restaurant/Menus/MenuQrModal.razor)

En `@if (_overlay.IsMounted && Venue is { } venue)`:

El código QR de la carta, para imprimir y poner en las mesas o en las
habitaciones.

Lo genera BrandQrService (sobre QRCoder), con el color y el logo del
negocio, en SVG: se ve nítido en pantalla y en la imprenta, y lleva el logo
dentro. Lleva a /menu/{id}, la carta pública que sirve esta
misma aplicación: estática, sin sesión, con los platillos disponibles hoy
según la base. La dirección se arma con la raíz del sitio que se está
usando, así que en producción el QR apunta al dominio de producción sin
configurar nada.

Un restaurante apagado también tiene QR —se imprime antes de abrir—, pero
el modal avisa que hoy llevaría a «carta no disponible».

En `if (Venue is { } venue && venue.Id != _rendered)`:

Se genera una vez por restaurante: el QR no cambia mientras no
cambie la dirección, y regenerarlo en cada render no aporta nada.

### [`Features/Restaurant/Menus/Menus.razor`](../../../src/AuraStay.Web/Features/Restaurant/Menus/Menus.razor)

En `<PageTitle>Restaurantes y menús · AuraStay</PageTitle>`:

Vista de Restaurantes y menús (Features/Restaurant/Menus).

Primera vista del módulo Restaurante, y la primera entrada que sale de
`type: "empty"` fuera de Hospitality y Eventos.

Dos pestañas, porque son dos trabajos con ritmos distintos: los centros de
consumo y sus horarios se tocan por temporada, y la carta se toca cada
mañana para marcar lo que se agotó.

Las dos pestañas leen y escriben SQL desde el 4 de diciembre de 2026
(MenuService): `restaurant.Restaurants`, `RestaurantSchedules`, `Dishes` y
`DishDietTags`. Hasta entonces eran maqueta, y lo eran las dos a la vez
para que apagar un restaurante y agotar un platillo no se comportaran
distinto.

El alcance es el de V1 a propósito: nada de comandas, POS, recetas con
gramajes, inventarios de insumos, mermas ni facturación por consumo.

Igual que en las otras vistas, esta página es el único punto que habla con
el servicio y los hijos son presentacionales.

En `else if (_tab == MenuTab.Venues)`:

1. Centros de consumo

En `else if (SelectedVenue is { } selected)`:

2. Carta digital

En `@if (selected.MenuPdfUrl is { Length: > 0 } pdf)`:

El estado del PDF en la cabecera y no en un menú: es lo
que recepción pregunta cuando el huésped pide la carta.

En `<label class="btn btn-sm btn-primary-light mb-0 @(_uploadingPdf || !_canEdit ? "disabled" : "")"`:

El selector de archivo va dentro de la etiqueta: el botón
visible es la etiqueta, y el input real queda oculto.

En `<div class="page-header-breadcrumb mb-3">`:

Start::page-header

En `<div class="card custom-card mb-3">`:

Cabecera contextual de la carta

En `private IReadOnlyDictionary<Guid, int> _dishCounts = new Dictionary<Guid, int>();`:

Se calcula una vez por recarga y se le pasa hecho a la tabla y a las tarjetas: contar dentro del bucle de filas recorrería la carta entera una vez por restaurante.

En `private async Task ReloadAsync()`:

Una sola recarga para las dos pestañas y no una por cada una. Apagar un restaurante cambia la capacidad total, y borrarlo se lleva su carta por delante: refrescar media pantalla dejaría la otra media con cifras de antes, que es exactamente el fallo que la bitácora persigue.

En `if (_venues.All(v => v.Id != _selectedVenueId))`:

Si el seleccionado ya no existe —se acaba de borrar— se cae al
primero en vez de dejar la pestaña de carta en blanco.

En `_dishFilter = new DishFilter();`:

El filtro de la carta se limpia al cambiar de restaurante: un
«Agotados hoy» heredado del anterior haría que la carta nueva
pareciera vacía.

En `private async Task<string?> SubmitVenueAsync(Venue venue)`:

**El `StateHasChanged` del final no sobra.** El modal llama a esto por un `Func<>` y no por un `EventCallback`, y un delegado suelto no repinta al padre: sin él, `_showVenueModal` se pone a `false` pero nadie vuelve a pintar la página, así que el modal se queda abierto encima de una lista que ya se actualizó. Es lo mismo que hace la pantalla de Servicios premium al cerrar el suyo.

En `if (_venueFilter.Scope == VenueScope.Active && !active)`:

Apagar un centro con el filtro en «Activos» lo saca de la lista. Se
avisa, porque una fila que desaparece sin explicación parece un
borrado: es el mismo aviso que da Servicios premium.

En `if (dish.VenueId != _selectedVenueId)`:

Guardar un platillo moviéndolo de restaurante lo saca de la
carta abierta. Se sigue al platillo en vez de dejar al usuario
buscándolo: es lo que acaba de hacer.

En `StateHasChanged();`:

Como en SubmitVenueAsync: el modal llama por Func<>, que no repinta
al padre, y sin esto se quedaría abierto sobre la carta ya recargada.

### [`Features/Restaurant/Menus/Models/MenuFilters.cs`](../../../src/AuraStay.Web/Features/Restaurant/Menus/Models/MenuFilters.cs)

#### `VenueFilter`


Un `record` inmutable, como los filtros de las otras vistas: la barra no guarda estado propio, emite uno nuevo y la página decide.

#### `VenueFilter.Layout`


Vive en el filtro y no en la página porque es lo que el usuario eligió mirar, igual que el estado o el turno, y así se limpia con el resto. No cuenta como «filtro puesto»: ver `HasAnyFilter`.

#### `VenueFilter.HasAnyFilter`


`Active` es el estado por defecto, no un filtro puesto, y el modo de presentación tampoco esconde nada: el botón de limpiar aparece cuando hay filas ocultas, no cuando se cambió de vista.

#### `VenueFilter.MatchesSearch()`


También en la cocina porque es como se pregunta de verdad: nadie recuerda que el japonés se llama «Kōji», pero todo el mundo escribe «asiática».

#### `DietFilter`


Solo las cuatro dietas, no los dos alérgenos: ver `DietTagText.Filterable`.

#### `DishFilter.HasAnyFilter`


El restaurante elegido no cuenta: siempre hay uno, y es el contexto de la pestaña, no un filtro.

#### `DishFilter.MatchesSearch()`


En la descripción también porque es donde están los ingredientes: «pulpo» aparece en «Tostada de la casa» y en ningún título.

### [`Features/Restaurant/Menus/Models/Venue.cs`](../../../src/AuraStay.Web/Features/Restaurant/Menus/Models/Venue.cs)

#### `Venue`


**Se llama `Venue` y no `Restaurant` a propósito.** La entidad EF ya se llama `Restaurant`, y esta solución ya tiene el problema de dos tipos `Unit` con el mismo nombre y verdades distintas, anotado en la bitácora. Un nombre distinto cuesta nada hoy y evita el alias `E.Restaurant` / `MRest.Restaurant` el día que esta vista pase a SQL.

**Esta vista es maqueta.** `restaurant.Restaurants` y `restaurant.RestaurantSchedules` existen en la base, pero **los platillos no tienen tabla**: no hay nada que leer para la carta. Mientras eso siga así, el centro también se sirve del mock, porque partir la pantalla —centros de SQL y carta de memoria— dejaría media pantalla mintiendo y la otra media no.

#### `Venue.CanDelete`


`restaurant.RestaurantReservations` apunta aquí con `DeleteBehavior.Restrict`: un centro con reservas de mesa no se borra, se apaga. La pantalla lo dice en el botón en vez de dejar que lo descubra el error de SQL.

#### `Venue.OrderedSchedules`


No en el orden en que se dieron de alta: una fila que enseña «Cena · Desayuno · Comida» obliga a leerla dos veces, y la tabla existe para mirarla de un vistazo. Manda la hora de apertura, no el orden de Categorías: un servicio nuevo se agrega al final de la lista aunque abra a media mañana.

#### `VenueSchedule`


**Los días son una lista y no una máscara de bits, y es deliberado.** Esta solución ya tiene dos convenios incompatibles: `RateRule` pone el lunes en el bit 0, y `restaurant.RestaurantSchedules` guarda un día suelto con el convenio de .NET, donde el domingo es el 0. Hay pruebas dedicadas —`RateRuleMaskMappingTests`— solo para el puente entre esos dos. Un tercer convenio aquí sería el tercer puente.

Una fila de la base por día y turno; una fila de esta pantalla por turno, con sus días dentro. Es la agrupación que pide la interfaz —siete chips y un rango horario—, y la traducción es un `GroupBy` el día que se conecte.

#### `VenueSchedule.Range`


Con guion largo y espacios finos alrededor, no con un guion corto pegado: «18:30-23:00» se lee como un número partido.

#### `VenueSchedule.IsValid`


Sin cruzar la medianoche: ningún turno de este resort lo hace, y admitirlo obligaría a que todo lo que compare horas supiera de días. Si un día hace falta un after, entra como turno propio del día siguiente.

#### `Dish`


No tiene tabla todavía. Cuando la tenga, el precio cero y el «incluido en estancia» tendrán que ser dos cosas distintas en el esquema: hoy se deducen una de otra —ver `IsIncluded`—, y eso aguanta mientras nadie quiera un platillo de cortesía que no sea del plan.

#### Categoría del platillo


El orden es el que fija el negocio en Configuración › Categorías, y es el de la carta: no se ordena por nombre. Ver [categories](categories.md).

#### `DietTag`


**Mezcla dos cosas a propósito, y conviene saberlo.** «Vegano» es una elección y «Mariscos» es un aviso que puede mandar a alguien al hospital. Van juntas porque el huésped las lee en el mismo sitio de la carta, pero los colores las separan: las dietas en verdes y azules, los alérgenos en ámbar y rojo. Ver `DietTagText.BadgeClass`.

#### `DietTagText`


Etiqueta y color en el mismo sitio, como `GuestKindText`: repartirlos por los componentes garantiza que un día la carta y el modal pinten distinto el mismo alérgeno.

#### `DietTagText.Filterable`


Solo las cuatro dietas. Los dos alérgenos se enseñan en la fila pero no se filtran: quien busca «sin nueces» no quiere los platillos **con** nueces, y un filtro que devuelve justo lo contrario de lo que parece es peor que no tenerlo. El día que haga falta, es un filtro de exclusión y lleva su propio texto.

#### `DietTagText.BadgeClass()`


**`bg-secondary` no aparece aquí**: suena neutro y en este tema es naranja. Y tampoco `bg-light-transparent`, que fija el color del texto a uno casi blanco y solo lo devuelve en `:hover` —la lista de invitados se quedó con el título invisible por eso—.

En `_ => "bg-danger-transparent text-danger"`:

Los dos alérgenos en rojo: no son una preferencia.

#### `WeekDays`


**No es el orden de `DayOfWeek`, que empieza en domingo.** La agenda del resort ya tuvo ese fallo y tiene una prueba dedicada por él. Aquí se escribe una sola vez y lo usan los chips del modal y la tabla.

#### `WeekDays.Initial()`


El miércoles es «X» y no «M», que ya es el martes. Es la convención de toda la vida en castellano y la que usa el resto del panel.

#### `MenuKpis`


Hablan del catálogo entero y no de lo que el filtro deja ver, como en las demás vistas: un indicador que cambiara al teclear en el buscador sería un recuento de la tabla.

### [`Features/Restaurant/Menus/PublicMenuPage.razor`](../../../src/AuraStay.Web/Features/Restaurant/Menus/PublicMenuPage.razor)

En `<PageTitle>@(_menu?.Venue.Name ?? "Carta") · AuraStay</PageTitle>`:

Carta estática: categorías, horarios y PDF funcionan también sin JavaScript.

### [`Features/Restaurant/Menus/Services/MenuRules.cs`](../../../src/AuraStay.Web/Features/Restaurant/Menus/Services/MenuRules.cs)

#### `MenuRules`


Son funciones puras para que el servicio SQL las aplique antes de escribir y las pruebas las usen sin base.

#### `MenuRules.ValidateVenue()`

En `var repeated = venue.Schedules.GroupBy(s => s.Service.Id).FirstOrDefault(g => g.Count() > 1);`:

Dos turnos del mismo servicio se pisarían en la tabla y en la carta:
el huésped vería dos horarios de cena sin saber cuál vale.

#### `MenuRules.SafePdfName()`

En `var name = (fileName ?? "").Split('/', '\\')[^1];`:

Las dos barras y no Path.GetFileName: en Linux «\» no es separador, y
el nombre llega del navegador de alguien con Windows.

#### `MenuRules.NextCopyName()`


Sin esto, duplicar dos veces chocaría contra el nombre repetido y el segundo clic parecería no hacer nada.

### [`Features/Restaurant/Menus/Services/MenuService.cs`](../../../src/AuraStay.Web/Features/Restaurant/Menus/Services/MenuService.cs)

#### `IMenuCatalog`


Existe para que Atención al huésped y las pruebas puedan pedir centros y platillos sin depender de SQL: el portal arma su catálogo con esto.

#### `MenuService`


Lee y escribe `restaurant.Restaurants`, `RestaurantSchedules`, `Dishes` y `DishDietTags`.

**Un contexto por operación**, de la fábrica: la carta convive con la agenda de mesas y con la campana del layout, y compartir el contexto del circuito es lo que dio los «A second operation was started» de Reportes y Pagos.

**Los permisos se comprueban aquí**, no en la pantalla: leer pide `Restaurante · ver` y cualquier cambio `Restaurante · editar`. Sin permiso de edición, cada escritura devuelve el motivo en vez de guardar.

Un turno de la pantalla (días + horario) son varias filas de la base, una por día: se agrupan al leer y se reparten al guardar.

#### `MenuService.VenuesAsync()`

#### `MenuService.KpisAsync()`


La capacidad suma solo los centros activos: uno apagado no sienta a nadie. Los platillos se cuentan de la carta entera, porque la de un centro apagado sigue existiendo y se puede editar.

#### `MenuService.SaveVenueAsync()`

En `row.IsActive = venue.IsActive;`:

MenuPdfUrl no se toca aquí: lo escriben UploadPdfAsync y RemovePdfAsync.
Si la ficha lo guardara, un formulario abierto antes de subir el PDF
lo borraría al guardar.

#### `MenuService.DeleteVenueAsync()`


Un centro con reservas de mesa no se retira: se apaga. El borrado es lógico (`IsDeleted`), así que su carta queda en la base pero sin camino para leerla, igual que el centro.

#### `MenuService.MaxPdfBytes`

#### `MenuService.UploadPdfAsync()`


Se comprueba la firma `%PDF-` y no solo la extensión: un archivo renombrado a .pdf se descargaría en el teléfono del huésped como algo que no abre.

En `venue.MenuPdfUrl = $"{MenuQr.PdfPathFor(venueId)}?v={document.UploadedAtUtc.Ticks}";`:

La versión en la dirección hace que el navegador y el teléfono pidan
el PDF nuevo en vez de enseñar el que tenían en caché.

#### `MenuService.SaveDishAsync()`

#### `MenuService.LoadVenuesAsync()`

#### `MenuService.SaveAsync()`

En `return duplicateMessage;`:

La carrera de dos altas con el mismo nombre la gana el índice
único, no la comprobación de arriba.

### [`Features/Restaurant/Menus/Services/PublicMenu.cs`](../../../src/AuraStay.Web/Features/Restaurant/Menus/Services/PublicMenu.cs)

#### `PublicMenuView`


**Parámetro `PropertyId`:** De qué negocio es: con él la página pide su marca a `BrandingCache`.

#### `PublicMenuReader`


**Sin sesión y solo lectura.** Quien escanea es un huésped o un comensal de paso, sin usuario del personal, así que el filtro global por propiedad no tiene de dónde sacar la propiedad. Por eso la consulta lo ignora y se limita a un restaurante concreto, por su `Id`.

Solo enseña lo que el comensal puede pedir hoy: un restaurante apagado o borrado no tiene carta pública, y los platillos agotados no salen.

#### `MenuPdfEndpoint`


Sin sesión se sirve el de un restaurante **activo**, igual que la carta pública. Con sesión del personal, también el de uno apagado: quien lo acaba de subir a un restaurante que abre el mes que viene tiene que poder verlo.

El caso con sesión usa el contexto con filtro por propiedad, así que nadie ve el PDF de un restaurante de otra propiedad por adivinar su id.

#### `MenuQr`

En `}`:

El QR en sí lo arma BrandQrService (Configuración › Apariencia), con la
marca del negocio: es la pieza única de todos los QR del sistema.

### [`Features/Restaurant/Menus/VenueCards.razor`](../../../src/AuraStay.Web/Features/Restaurant/Menus/VenueCards.razor)

Rediseño aprobado el 29 de diciembre de 2026; la maqueta está en [`docs/design/venue-cards/`](../../design/venue-cards/README.md).

Cada tarjeta enseña si está abierto y los siete días de cada turno. Con dos o cuatro van dos por fila; con tres, los tres juntos; la última suelta ocupa toda la fila. `Catalog` trae la lista completa para que al filtrar nadie cambie de color ni de mesa. La tabla sigue siendo la vista por defecto: es la que deja comparar.

### `VenueSheet.razor`

La ficha a todo el ancho cuando la propiedad tiene **un solo** restaurante, activo o no. Sustituye a la tabla y a las tarjetas, sin barra de filtros. Con dos o más restaurantes y un filtro que deja uno, se siguen usando las tarjetas.

### `VenueActions.razor`

Los botones de la tarjeta y de la ficha. Horarios, desactivar y eliminar van en el menú de tres puntos: con un solo restaurante no hay tabla desde donde hacerlo.

**`VenuesAsync`** (30 de diciembre de 2026): los restaurantes activos de una propiedad para el Inicio del portal del huésped, que no tiene sesión de personal.

### `Models/VenueHours.cs`

**`Today`** es la línea del portal. Sin horarios configurados manda a recepción; no se inventa ninguno.

Deduce de los turnos «Abierto: comida hasta las 16:30» o «Hoy no abre. Mañana, desde las 19:30», con la hora del servidor (`TimeProvider`), como Servicio. `Menus.razor` lo repinta cada minuto sin consultar la base. La mesa ilustrada solo acompaña; no indica capacidad.

### [`Features/Restaurant/Menus/VenueFilterBar.razor`](../../../src/AuraStay.Web/Features/Restaurant/Menus/VenueFilterBar.razor)

En `<div class="card custom-card mb-3">`:

Barra de filtros de centros, en una línea. No guarda estado propio: lee el
filtro del padre y emite uno nuevo, igual que las de Reservaciones,
Bloqueos, Reglas, Cupones y Extras.

En `<div class="btn-group" role="group" aria-label="Forma de ver los restaurantes">`:

Grupo de dos botones y no un `select`: son dos estados y
se ve cuál está puesto sin desplegar nada.

En `<div class="col-xl-4 col-lg-4 col-md-6">`:

Buscador por nombre o tipo de cocina

En `<div class="col-xl-3 col-lg-3 col-md-6">`:

Estado

En `<div class="col-xl-3 col-lg-3 col-md-6">`:

Turno

En `<div class="col-xl-2 col-lg-2 col-md-6">`:

Tabla | Tarjetas, a la derecha

En `private Task OnSearchChanged(string? search) =>`:

El campo ya entrega el texto saneado; aquí solo se propaga.

En `private Task ClearAsync() => EmitAsync(new VenueFilter { Layout = Filter.Layout });`:

Limpiar no cambia de tabla a tarjetas: eso no esconde ninguna fila, y
devolver la vista a su sitio al limpiar un buscador desorienta.

### [`Features/Restaurant/Menus/VenueModal.razor`](../../../src/AuraStay.Web/Features/Restaurant/Menus/VenueModal.razor)

En `@if (_overlay.IsMounted)`:

Alta y edición de un centro de consumo, en dos pestañas.

#### Presentación del 17 de diciembre de 2026

El modal sigue la línea aprobada de Agenda y Solicitudes: hasta 1040 px,
cabecera, pestañas y acciones visibles con cuerpo desplazable. Datos
generales separa restaurante y servicio/capacidad de los ajustes de
estado y la información del PDF. Usa controles nativos, texto y ayudas
de 14 px y variables compartidas para claro y oscuro. En menos de 992 px
se apila la composición; los ajustes pasan a una columna en móvil.

Horarios mantiene un bloque por turno, con servicio, días y horas
claramente separados. Los días tienen área mínima de 44 px, nombres
accesibles y `aria-pressed` como texto explícito `true`/`false`. Los
avisos de cierre inválido o ausencia de días permanecen junto al turno.
Se elimina el `title` nativo de los días y de Quitar; se conservan sus
nombres accesibles. Las pestañas siguen usando `AppTabs` y su navegación
por teclado, con texto que puede partirse en móvil.

El ajuste posterior de centrado configura las variables `--action-padding-*`
a cero y `--action-min-height` a 44 px en los botones de días: la regla global
`.page .btn` usa esas variables con `!important`, por lo que el padding local
anterior no prevalecía y desplazaba las letras a la derecha. Flex centra el
contenido en cuadros de 44 × 44 px. Chromium mide las siete iniciales en
320/1440 px y ambos temas, con días seleccionados y sin seleccionar:
desviación horizontal máxima de 0.008 px y vertical de 0.25 px. Evidencia
`%TEMP%/aurastay-venue-modal-qa/centered-days-results.json` y capturas.

El bloque `@code` es idéntico al previo: sigue iniciando con cena todos
los días, capacidad de 30 y restaurante activo; conserva campos
saneados, validaciones, apertura directa de horarios, salto a la pestaña
del error y callback de guardado. El PDF se sigue gestionando en la carta.

Dos y no una sola pantalla larga porque son dos trabajos distintos: dar de
alta el restaurante se hace una vez, y tocar los horarios se hace cada
temporada. La tabla tiene un botón que abre directamente en «Horarios» por
eso mismo.

Presentacional como los demás modales del panel: no habla con el servicio,
devuelve el error o null hacia arriba.

En `@if (_tab == VenueTab.General)`:

1. Datos generales

En `<select id="vn-dress" class="form-select"`:

Catálogo cerrado y no texto libre: son los
tres que el resort comunica al huésped, y
con texto libre acabarían escritos de seis
maneras distintas en la carta.

En `@foreach (var dress in DressCodes)`:

La variable NO se puede llamar `code`:
`@code` es la directiva de Razor y el
compilador la toma por el bloque de
código, con cinco errores que no
mencionan la palabra.

En `<section class="venue-editor-section" aria-labelledby="vn-pdf-heading">`:

El PDF ya no se escribe aquí: se sube desde la pestaña de
la carta y lo guarda MenuService. Esta ficha lo ignoraba
al guardar, así que un campo editable habría mentido.

En `else`:

2. Horarios por turno

En `<button type="button" @key="day"`:

Chips y no checkboxes: siete
casillas con etiqueta ocupan
dos líneas y se leen peor que
«L M X J V S D».

En `@if (Backwards(shift))`:

El aviso va aquí y no solo al guardar: un
error que aparece al pulsar «Guardar»
obliga a volver a buscar cuál de los tres
turnos estaba mal.

En `private sealed class ShiftDraft`:

Clase mutable y no el `record` del modelo: el modal cambia días y horas campo a campo, y un `with` por pulsación obligaría a reemplazar el elemento de la lista en cada clic de un chip. La `Key` es para el `@key` de Blazor, porque dos turnos recién añadidos son iguales en todo lo demás.

En `Missing`:

Nada se inventa: un restaurante nuevo empieza sin turnos y un turno nuevo sin servicio ni horas. El botón sigue apagado hasta que todo está puesto, y el pie dice qué falta primero.

En `AddServiceAsync`:

«Agregar servicio» lo da de alta en Categorías sin salir del modal. Se guarda en ese momento, aunque luego se cancele el restaurante. Si el nombre ya existe, solo lo elige.

En `private void OnNameChanged(string? value) => _name = value ?? "";`:

El campo ya entrega el texto saneado; aquí solo se recoge. El nombre y
la cocina no admiten nulo en el modelo, así que el nulo del campo vacío
se traduce a cadena vacía y la validación del servicio hace el resto.

En `if (_error is not null && _tab == VenueTab.General && MentionsSchedule(_error))`:

El error de un horario está en la otra pestaña: dejarlo arriba del
todo sin cambiar de pestaña haría que el usuario leyera «el turno de
cena está mal» sin ver ningún turno.

### [`Features/Restaurant/Menus/VenueTable.razor`](../../../src/AuraStay.Web/Features/Restaurant/Menus/VenueTable.razor)

En `<div class="card custom-card">`:

Tabla de centros de consumo. Presentacional: todo lo que cambia datos sube
por EventCallback y lo resuelve la página.

El único estado propio es de interfaz y no del dominio: qué fila está
confirmando el borrado.

En `<tr @key="venue.Id" class="@(CanEdit ? "cursor-pointer" : "") @(venue.IsActive ? "" : "opacity-50")"`:

Un centro apagado se atenúa entero: si no se
puede reservar, no compite por la atención con
los que sí.

En `@if (!shift.IsEveryDay)`:

Los días solo cuando no son
los siete: «Todos los días»
debajo de cada turno es ruido
que tapa al que sí cierra
lunes.

En `<RowActions MenuLabel="@($"Acciones de {venue.Name}")" Actions="@([`:

Eliminar se deshabilita diciendo por
qué, no se esconde: un botón que falta
se lee como un fallo de permisos. Es el
DeleteBehavior.Restrict de las reservas
de mesa.

En `<td>`:

Restaurante

En `<td>`:

Dress code

En `<td @onclick:stopPropagation="true">`:

Turnos y horarios

En `<td class="text-end">`:

Capacidad por turno

En `<td>`:

Menú

En `<td class="text-center" @onclick:stopPropagation="true">`:

Activo

En `<td class="text-end" @onclick:stopPropagation="true">`:

Acciones

En `[Parameter]`:

Se recibe hecho en vez de contarlo aquí: la tabla no habla con el servicio, y contar dentro del `foreach` sería recorrer la carta entera una vez por fila.

En `private Task AskDelete(Guid id)`:

La confirmación vive en esta tabla, pero el clic llega desde
RowActions: sin StateHasChanged solo se repinta el botón y la fila
nunca enseña el «¿Eliminar?».

En `protected override void OnParametersSet()`:

Sin esto, un filtro que reordene las filas dejaría el «¿Eliminar?» colgado de otro restaurante, y el «Sí» borraría al que no era.

### [`Features/Restaurant/Menus/_Imports.razor`](../../../src/AuraStay.Web/Features/Restaurant/Menus/_Imports.razor)

En `@using AuraStay.Web.Features.Hospitality.Bookings.Models`:

Money vive en Reservaciones, que es su dueño.

## Pruebas

### Revisión del modal de restaurante · 17 de diciembre de 2026

Compilación aislada correcta y 17/17 pruebas existentes entre
`MenuRulesTests` y `RestaurantReadOnlyRenderingTests`. Chromium revisa las
dos pestañas en 320/390/768/1024/1440 px y claro/oscuro: veinte combinaciones
sin desbordamientos y con el pie visible. Se comprueban navegación de
pestañas con flechas, estado, capacidad, vestimenta, conservación de los
campos saneados, selección/restauración de días, turnos múltiples, estado
vacío y validación de horas/días con salto a Horarios desde Datos generales.
También edición con PDF e historial previos, apertura directa en horarios
y reinicio de un alta nueva.

La vista temporal usa el componente real, `MenuRules.ValidateVenue` y un
callback en memoria; no consulta ni escribe datos del hotel. Vista local
`http://localhost:5186`; evidencia `%TEMP%/aurastay-venue-modal-qa/results.json`
y capturas de ambas pestañas, error, vacío y múltiples turnos.

### [`tests/Restaurant/RestaurantSqlTests.cs`](../../../tests/AuraStay.Tests/Restaurant/RestaurantSqlTests.cs)

#### `RestaurantSqlTests`


Cada prueba da de alta su propio restaurante con un nombre único: la base es compartida y los cuatro de la semilla los usan otras pruebas.

#### `RestaurantSqlTests.The_seed_leaves_the_four_venues_and_their_menu()`

#### `RestaurantSqlTests.The_slot_capacity_refuses_what_does_not_fit_and_a_cancellation_frees_it()`

#### `RestaurantSqlTests.The_guest_catalog_comes_from_the_database_menu_and_service_catalog()`

#### `RestaurantSqlTests.The_public_menu_shows_today_dishes_and_nothing_for_a_closed_venue()`

#### `RestaurantSqlTests.FakePdf()`

#### `RestaurantSqlTests.An_uploaded_pdf_is_served_and_survives_saving_the_venue()`

En `Assert.Null(await menu.SaveVenueAsync(venue with { CuisineType = "Otra cocina" }));`:

La ficha se guarda con el modelo de antes de subir (sin PDF): no lo pisa.

#### `RestaurantSqlTests.Tomorrow`

#### `RestaurantSqlTests.Grants()`


Admin y anónimo se resuelven sin base: no hace falta proveedor de servicios.
