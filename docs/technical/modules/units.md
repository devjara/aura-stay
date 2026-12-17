# Unidades y galerías · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/units.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### `UnitCategoryDoors` · 16 de diciembre de 2026

La sección plegable «Puertas por categoría» está en Unidades, después de los filtros. Cada categoría permite elegir Según precio (`null`), Estándar, Premium o Suite y guardar explícitamente con `UnitService.SetDoorStyleAsync`. Las vistas previas reutilizan `DashboardArt.Door` y `DashboardShapes`; el modo automático muestra una etiqueta de precio, sin inventar un estilo resuelto. No cambia tarifas ni disponibilidad y no añade un editor de nombres/categorías.

`AuthorizeView` usa `module:units:edit` para habilitar la edición; en consulta no se ofrecen botones de guardar. El servicio conserva su comprobación de permisos. Durante el guardado se bloquean cambios, se recarga el catálogo y se informa mediante el aviso temporizado existente. Las selecciones son borradores locales hasta pulsar Guardar puerta.

### `UnitCards` y `Units`: fondo y avisos · apartado 120

Las fichas de la vista Tarjetas de Unidades usan un fondo arena muy suave: mezcla de #bfa777 al 10 % con --custom-white, adaptable a claro/oscuro. Conserva distribución, tamaños e iconos; los cuatro KPI no cambian. Units conecta todos sus avisos Banner al TimedNotice compartido de 7 segundos. Un aviso nuevo reinicia el plazo, el cierre manual sigue funcionando y Dispose cancela el temporizador al salir. No cambian las operaciones de persistencia.

Verificación: compilación de Web y pruebas correcta; 4/4 TimedNoticeTests (caducidad, reinicio, cierre manual y descarte al salir). Chromium en doce combinaciones de ancho/tema, sin desbordamientos ni errores de página, con capturas claras/oscuras inspeccionadas. No se guardaron unidades para provocar avisos en SQL: la temporización se comprobó mediante las pruebas del componente compartido y la conexión de la página se revisó en código. El catálogo cambió externamente a siete amenidades en la primera ficha; el verificador ahora compara el contador restante con el total actual. Evidencia: %TEMP%/aurastay-staff-cash-qa/unit-cards-rich-results.json y unit-cards-rich-*.png. Vista local en http://localhost:5183/hospitality/units; sin commit ni despliegue.


### `UnitCards`: fichas compactas · apartado 119

La vista Tarjetas de Unidades sustituye la portada de 190 px por una miniatura de 72 × 72 px junto a categoría, nombre e identificador. Las fichas muestran descripción (hasta dos líneas), estado, fotos, capacidad total y desglose de adultos/menores, superficie y tres amenidades con contador de las restantes. Conservan la tarifa monetaria, los estados, los iconos del catálogo y las acciones Editar/Galería. Fondo pastel uniforme, nombres de 18 px, lectura de 14 px y botones de 37.5 px. No se modificaron los cuatro KPI ni el modal en este ajuste. Sin cambios en servicios, datos o contratos; el bloque @code de UnitCards permanece igual.

Compilación: 0 errores y 0 advertencias. Chromium: doce combinaciones de 320/390/768/1024/1280/1568 px en claro/oscuro, sin desbordamientos; ocho fichas y KPI originales conservados. Capacidad, amenidades y moneda comprobadas; Editar abre la unidad correcta y Galería conserva sus tres fotos. Altura de las fichas de escritorio: 500 px a 1568 × 1004, frente a unos 520 px anteriores, con más información visible. Capturas de escritorio y móvil inspeccionadas. Sin errores de página ni unidades guardadas. Las 81/81 pruebas del apartado 118 son la verificación anterior; no se repitieron por este cambio de presentación. Evidencia: %TEMP%/aurastay-staff-cash-qa/unit-cards-rich-results.json y unit-cards-rich-*.png; comando node %TEMP%/aurastay-staff-cash-qa.cjs unit-cards-rich. Vista local en http://localhost:5183/hospitality/units; sin commit ni despliegue.


### `UnitKpiRow`, `UnitCards` y `UnitModal`: presentación · 15 de diciembre de 2026

El usuario pidió mejorar Unidades en Inventario. Los cuatro KPI adoptan el fondo pastel sólido compartido, borde e iconos con tinta contenida. Lectura de 14 px, cifras destacadas y rejilla de cuatro/dos/una columna; los pies comienzan a la misma altura. El KPI sin unidades fuera de servicio conserva icono neutro. Se reemplaza el icono inexistente `ti-users-group` por `ti-users`. La vista Tarjetas también se renueva: portada de 190 px, estado, categoría, nombre de 18 px sin truncar, identificador, capacidad/área, precio de 26 px, fotos/amenidades y acciones homologadas. Rejilla de tres/dos/una columna, sin bajar la opacidad de toda una ficha por estado. Portada de respaldo, precio, contadores, estados y callbacks conservados.

`UnitModal` hasta 1040 px, con cuerpo desplazable y pie visible. Datos generales se divide en Ficha de la unidad y Tarifa/capacidad, conservando todos los campos y sus manejadores. Galería con fotos de 180 px, portada, orden, eliminación y descripción alternativa; controles que se acomodan en móvil. Amenidades como opciones pastel con `aria-pressed` explícito, foco de teclado y estado seleccionado. Crear una amenidad sigue siendo una acción que se guarda al momento, y su aviso permanece visible. Las tres pestañas quedan completas en móvil; no hace falta desplazarlas horizontalmente. Campos y ayudas de 14 px, títulos de 15/18 px y acciones de 37.5 px. Cuerpo inerte, pestañas y cierre deshabilitados al guardar o crear una amenidad. No se cambiaron los bloques `@code` de `UnitModal` y `UnitCards`: comprobados contra copias previas. Contratos, servicios, normalizaciones de números e identificador y reglas de publicación permanecen iguales.

Compilación con 0 errores y 0 advertencias; **81/81 pruebas** de Unidades aprobadas. Chromium conserva los KPI anteriores: 8/8, 0, 29 huéspedes y $3,144. Doce combinaciones claro/oscuro a 320/390/768/1024/1280/1568 px para tarjetas; 36 combinaciones para las tres pestañas. Comprueba tipografía, fondos uniformes sin degradados, iconos existentes, falta de desbordamiento, botones dentro de pantalla y pestañas completamente visibles. Verifica identificador automático/manual, precio y ocupación, estado de mantenimiento, alta de fotos en borrador, cambio de portada, orden, eliminación con respaldo de portada, texto alternativo, amenidades por clic/teclado y conservación al cambiar pestañas. Edición e inicio directo en Galería desde una ficha comprobados. Capturas de escritorio y móvil oscuro inspeccionadas. Sin errores de página; no se guardaron unidades ni se crearon amenidades. No se repitió la suite completa ni pruebas SQL.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/units-before.json`, `units-results.json`, `units-cards-*.png` y `unit-modal-*.png`. Comando `node %TEMP%/aurastay-staff-cash-qa.cjs units-final`. Vista en `http://localhost:5183/hospitality/units`; artefactos `%TEMP%/aurastay-rate-rule-design`. Sin commit, PR ni despliegue.

### [`Features/Hospitality/Units/Models/StayUnit.cs`](../../../src/AuraStay.Web/Features/Hospitality/Units/Models/StayUnit.cs)

#### `StayUnit`


**Se llama `StayUnit` y no `Unit` a propósito.** Ya hay dos tipos con ese nombre: `Common.Persistence.Entities.Unit`, que es la fila de `core.Units`, y `Bookings.Models.Unit`, el record de cinco campos que consumen Disponibilidad, Reglas de tarifa, Bloqueos y el motor de precios. Un tercero obligaría a aliasar en cada fichero que toque dos de los tres, y ya hay precedentes de lo cara que sale esa colisión —`BookingStatus` existe en el dominio y en el slice, y por eso el modal de Cupones usa `D =`.

**No sustituye a `Bookings.Models.Unit`, y no debe.** Aquel es la unidad vista desde la venta: nombre, categoría, tarifa y capacidad, lo justo para cotizar. Este es la ficha de inventario, con galería, amenidades, m², estado publicable e historial de reservas. Darle los dos papeles a un solo tipo cargaría la rejilla del calendario con fotos que no pinta.

#### `StayUnit.BookingsEver`


Es lo que decide si se puede borrar, y por eso es el total y no el del mes: una unidad que se vendió la temporada pasada sigue citada por esas reservas aunque hoy esté vacía.

#### `StayUnit.Capacity`

#### `StayUnit.CapacityLabel`


Se abrevia porque va en una celda estrecha junto a los m². «2 adultos · 1 niño» desbordaba la columna en pantallas de portátil y partía la línea justo entre el número y su unidad, que es donde peor se lee.

#### `StayUnit.Cover`


El respaldo a la primera no es cosmético: `IsCover` puede quedarse sin dueño si se borra la foto que lo era, y una unidad con seis fotos y el hueco de «Sin portada» se lee como que la galería está vacía.

#### `StayUnit.IsPublishable`


Activa y con al menos una foto. Una unidad activa sin ninguna imagen se vende igual por recepción, pero en la web pública sale como un hueco gris, y eso no se ve desde este panel. Por eso la tabla lo señala en la columna de media en vez de dejarlo en un cero que se lee como adorno.

#### `StayUnit.CanDelete`


Mismo criterio que en Cupones y en Extras: una unidad con reservas está citada por `core.Bookings.UnitId` en estancias que se cobraron. Para retirarla del inventario están los estados «Mantenimiento» e «Inactiva».

**Aquí la base sí respalda la regla, al revés que en Extras.** La FK de `Bookings.UnitId` es `Restrict` y el borrado de esta pantalla es lógico, así que no la tocaría; pero también lo son las de `RateRules` y `ManualBlocks`, y el servicio las comprueba todas antes de marcar la fila. Lo que se evita es que reglas y bloqueos vivos apunten a una unidad que el filtro global esconde de golpe.

#### `UnitPhoto`


`AltText` no es un adorno de accesibilidad opcional: es lo que leen los buscadores de las cuatro pieles públicas y lo que se enseña cuando la imagen no carga. Se edita desde la pestaña de galería por eso.

#### `UnitAmenityRef`


Se usa el mismo tipo para «las que tiene la unidad» y «las que hay en el catálogo» porque la pestaña de amenidades pinta las dos cosas a la vez: la rejilla entera, con las de la unidad encendidas. Dos tipos obligarían a cruzarlos en la vista para saber qué chip va marcado.

#### `UnitStatusText`


Los textos viven juntos y no repartidos entre la tabla, las tarjetas y el modal: los tres sitios tienen que llamar igual a la misma cosa, y «Fuera de servicio» en uno con «Mantenimiento» en otro se lee como dos estados.

#### `UnitStatusText.Caption()`


La diferencia entre mantenimiento e inactiva no se adivina del nombre, y es la que decide si la unidad sigue apareciendo en el calendario.

#### `AmenityIcons`


`core.Amenities.IconKey` es texto libre de 50 caracteres y puede venir vacío: el catálogo se amplía desde el propio modal, y pedir un icono al crear una amenidad al vuelo convertiría un campo en dos. Cuando falta, se adivina por el nombre, y si tampoco se reconoce queda un punto neutro.

**Nunca devuelve cadena vacía.** Un `<i class="">` colapsa a cero de ancho y el chip queda con el texto descentrado respecto a los demás, que es más feo que un icono genérico.

#### `AmenityIcons.ByName`


Es una lista y no un diccionario porque **el orden importa**: «vista al mar» contiene «mar» y también «vista», y la primera que casa es la que gana. Con un diccionario el resultado dependería del orden de enumeración, que no está garantizado.

#### `AmenityIcons.Resolve()`

En `if (!string.IsNullOrWhiteSpace(iconKey))`:

Una clave guardada manda sobre la adivinanza: si alguien la escribió
es porque el nombre no bastaba.

### [`Features/Hospitality/Units/Models/UnitFilter.cs`](../../../src/AuraStay.Web/Features/Hospitality/Units/Models/UnitFilter.cs)

#### `UnitScope`


Reproduce `UnitStatus` con un «todas» delante, igual que `AddonPricingFilter` hace con el tipo de cobro. Se escribe como enum propio y no se reutiliza el del dominio con un nulo porque un `select` necesita un valor para la opción «todas».

#### `UnitCapacityFilter`


Tres tramos y no un número exacto porque la pregunta que trae quien abre esta pantalla es «¿qué tengo para una pareja / para una familia / para un grupo?», no «¿qué unidades caben exactamente cuatro?». Los cortes salen de las ocho unidades del inventario: los loft y cabañas quedan en «hasta 2», las suites en «3–4», y la villa sola en «5+».

#### `UnitFilter`


Un `record` inmutable, como los filtros de las otras vistas: la barra no guarda estado propio, emite uno nuevo y la página decide.

#### `UnitFilter.Matches()`


Vive en el filtro y no en el servicio para que la página pueda preguntarlo sin ir a la base: al cambiar el estado de una unidad desde su fila hace falta saber si con eso se sale de la lista, y avisar, porque una fila que desaparece sin explicación parece un borrado.

#### `UnitFilter.MatchesSearch()`


También en el slug, y no por completitud: el slug es lo que aparece en la URL de la web pública, así que quien llega aquí desde un enlace roto —«/suites/cabana-marea no carga»— trae el slug y no el nombre.

#### `UnitFilter.MatchesCapacity()`


Total y no solo adultos: quien busca sitio para una familia de cuatro no distingue si el cuarto duerme en el sofá cama. Filtrar por `MaxAdults` escondería una suite de 3+1 a quien busca «3–4».

#### `UnitLayout`


Vive en el modelo y no como un `bool` en la página porque el toggle lo lee y lo escribe, y un `bool esTabla` obliga a recordar en cada sitio cuál de los dos es `true`.

#### `UnitKpis`


Hablan del inventario entero y no de lo que el filtro deja ver, igual que en Cupones, Reglas de tarifa y Extras.

Es un `readonly record struct` con todos los miembros de valor, así que el `Equals` generado compara como se espera. **Si algún día se le añade una lista hay que escribirlo a mano**, por lo que ya pasó con `RateRuleKpis`.

**Parámetro `ActiveCount`:** Unidades en venta.

**Parámetro `TotalCount`:** Unidades del inventario, en cualquier estado.

**Parámetro `MaintenanceCount`:** Fuera de venta temporalmente.

**Parámetro `InactiveCount`:** Retiradas del inventario.

**Parámetro `TotalCapacity`:** Huéspedes que caben sumando solo las activas.

**Parámetro `AverageBasePrice`:** Tarifa base media de las activas.

#### `UnitKpis.From()`


Vive aquí y no en el servicio porque **lo llaman dos**: la página, que ya tiene la lista leída y no quiere repetir la consulta en cada recarga, y `UnitService.CalculateKpisAsync`, para quien tenga el servicio y no la lista. Con una copia en cada sitio bastaría cambiar el criterio en uno para que la tira y el servicio dieran cifras distintas del mismo inventario, y nada lo delataría.

**La capacidad y la tarifa media cuentan solo las activas**, y es la decisión que más cambia lo que se lee. Una villa de ocho plazas en mantenimiento no es aforo disponible: sumarla prometería a gerencia una capacidad que el calendario no puede vender.

### [`Features/Hospitality/Units/Services/UnitService.cs`](../../../src/AuraStay.Web/Features/Hospitality/Units/Services/UnitService.cs)

#### `UnitService`

**Fotos y amenidades en consultas separadas** (16 de diciembre de 2026): las tres consultas que cargan `Images` y `Amenities` juntas llevan `AsSplitQuery()`, como Reservas y Caja. En una sola consulta salía el producto de las dos listas: con 8 fotos y 10 amenidades, 80 filas por unidad. EF avisaba (`20504`).


**El aislamiento no está aquí.** `core.Units`, `core.UnitCategories` y `core.Amenities` llevan filtro global por propiedad y por borrado lógico en `AppDbContext`, y `core.UnitAmenities` lo hereda navegando a su unidad. Por eso ninguna lectura de este archivo nombra `PropertyId` ni `IsDeleted`. Al escribir sí hace falta la propiedad, y sale de `ITenantContext`.

**Nace contra la base y no contra un mock**, como Cupones, Extras y Propiedad. Las cinco tablas existen enteras desde la migración inicial —portada, orden, texto alternativo, clave de icono, estado, m², borrado lógico y `RowVersion`— y las ocho unidades están sembradas. Montar un mock sería un almacén paralelo de algo ya guardado.

**Lo que esta pantalla destapa.** La semilla escribía las unidades con lo justo para cotizar —nombre, categoría, tarifa y capacidad— y dejaba en blanco m², descripción, fotos y amenidades, con las ocho en `Active`. No era una limitación del esquema: las columnas y las dos tablas hijas estaban desde el principio. Es el mismo patrón que tenía `core.Addons` con su tipo de cobro.

#### `UnitService.AllAsync()`


**Dos consultas y no una por fila.** Las unidades vienen con sus hijas en un `Include`, y el recuento de reservas sale de una agrupación aparte. Pedir el historial unidad por unidad sería un viaje a la base por cada tarjeta de la rejilla para decidir si un botón va deshabilitado.

El orden lo pone la categoría y luego el nombre, y no la tarifa: el inventario se lee por tipo de alojamiento —«enséñame las cabañas»— y ordenarlo por precio mezclaría suites con villas en cada recarga.

#### `UnitService.QueryAsync()`


El filtrado se hace en memoria a propósito, igual que en Cupones y Extras: los predicados son los del modelo, y traducirlos a SQL significaría escribirlos dos veces. Un inventario de hotel son decenas de filas; cuando deje de serlo, la vuelta es paginar, no duplicar las reglas.

#### `UnitService.BookingsByUnitAsync()`


**Sin filtrar por estado, al revés que las ventas de un extra.** Ahí se mide dinero que entró y una reserva cancelada no cuenta; aquí se responde si la fila está citada por otra, y una cancelada la cita igual: su `UnitId` sigue apuntando a esta unidad y seguirá haciéndolo cuando alguien audite el año.

#### `UnitService.CalculateKpisAsync()`


La cuenta la hace `UnitKpis.From` y no este método: la página ya tiene la lista leída y llama ahí directamente para no repetir la consulta en cada recarga. Esto es el atajo para quien tenga el servicio y no la lista.

#### `UnitService.AmenityCatalogAsync()`


Es el catálogo y no las de una unidad: la pestaña de amenidades pinta la rejilla completa con las de la unidad encendidas, que es lo que convierte «añadir una amenidad» en un clic y no en escribir un nombre que ya existe con otra ortografía.

#### `UnitService.CreateAsync()`


**Las tres pestañas se guardan juntas.** El id se genera aquí —`ValueGeneratedNever` en toda la base— así que las fotos y las amenidades de una unidad que todavía no existe pueden colgar de él desde el principio. La alternativa, guardar la ficha y luego sus hijas, dejaría una unidad a medias si el segundo paso falla, y obligaría a que «Descartar» tuviera que deshacer algo ya escrito.

El slug se comprueba antes de intentar el `INSERT` porque hay índice único en `(PropertyId, Slug)` y una violación de índice llega como `DbUpdateException`, que no se puede traducir a una frase sin leer el número de error del motor. Es la misma precaución que toma `PropertyService`.

#### `UnitService.UpdateAsync()`


**El slug se puede cambiar, y conviene saber qué rompe.** Al revés que el código de un cupón, que circula impreso, el slug solo vive en la URL de la web pública: cambiarlo deja en 404 los enlaces antiguos a esa unidad. No se impide —una unidad renombrada debe poder corregirlo— pero la pantalla lo avisa antes de guardar.

**Las hijas se reemplazan, no se mezclan.** Las fotos y las amenidades se borran y se vuelven a escribir desde el borrador. Es lo correcto porque el borrador es el estado completo que el formulario enseña: intentar casar cuáles cambiaron obligaría a comparar por contenido —dos fotos con la misma URL y distinto orden— y a resolver empates que no tienen respuesta buena. Las filas de `UnitImages` no las cita nadie más, así que reescribirlas no arrastra nada.

#### `UnitService.SetStatusAsync()`


Es la forma correcta de retirar una unidad que ya se vendió: deja de ofrecerse y las reservas que la citan siguen apuntando a una ficha que existe. Los tres estados viven en el mismo método porque el menú de la fila los ofrece juntos; separarlos daría tres métodos idénticos salvo por la constante.

#### `UnitService.DuplicateAsync()`


**Nace inactiva, y es deliberado.** Un hotel duplica una unidad para dar de alta la de al lado —«Cabaña Coral» a partir de «Cabaña Marea»— y lo primero que hace después es cambiarle el nombre y las fotos. Si la copia naciera activa, entre el duplicado y la corrección habría una unidad vendible llamada «Cabaña Marea (copia)», visible en el motor de reservas y en la web.

El nombre y el slug llevan sufijo porque el slug tiene índice único: sin él el `INSERT` fallaría, y con un sufijo numérico que buscara el primer hueco libre el usuario no sabría cuál de las dos acaba de crear.

En `Status = D.UnitStatus.Inactive,`:

Inactiva: ver el remark. La copia no se vende hasta que alguien
la revisa.

#### `UnitService.DeleteAsync()`


Borrado **lógico**: el filtro global de `AppDbContext` ya esconde las filas con `IsDeleted`, así que desaparece de todas las consultas sin que ninguna tenga que acordarse.

**Se comprueban tres tablas y no una.** Las reservas son la obvia, pero una unidad también la citan sus reglas de tarifa y sus bloqueos manuales, y esas dos no las ve quien mira el historial de reservas. Una unidad sin ninguna reserva puede tener una temporada alta configurada: esconderla dejaría esa regla apuntando a algo que ninguna pantalla vuelve a enseñar, y el día que se reactivara volvería con una tarifa que nadie recuerda haber puesto.

#### `UnitService.CreateAmenityAsync()`


**Se escribe al momento y no viaja en el borrador de la unidad**, al revés que las fotos. Una amenidad es del catálogo compartido: crearla aquí la deja disponible para las otras siete unidades, y meterla en el borrador significaría que descartar los cambios de esta unidad borrara una entrada del catálogo que quizá ya usa otra.

El duplicado se rechaza sin distinguir mayúsculas. No hay índice único en `core.Amenities.Name` —no se añade uno desde una pantalla— pero «Wi-Fi» y «wi-fi» como dos chips distintos convertirían la rejilla en una lista de erratas en pocas semanas.

En `IconKey = null`:

Sin clave: el icono se adivina del nombre. Pedirla al crear
convertiría un campo en dos y la mayoría acertaría sola.

#### `UnitService.Validate()`


Repite lo que el formulario ya valida, y debe hacerlo: el formulario evita el viaje, pero el servicio es quien responde de la regla.

Los topes salen de las columnas, no de una opinión: `Name` y `Slug` son `NVARCHAR(150)`, `Description` es `NVARCHAR(1500)` y `BasePrice` es `decimal(12,2)`. La capacidad la respalda además un `CHECK` en la base —`MaxAdults >= 1 AND MaxChildren >= 0`— y el precio otro —`BasePrice >= 0`—: validarlos aquí convierte una violación de restricción en una frase.

#### `UnitService.UniqueNameAsync()`


Se busca el primer hueco libre en vez de pegar un número al azar para que duplicar dos veces seguidas dé «(copia)» y «(copia 2)» y no dos nombres que haya que leer enteros para distinguir.

En `return candidate.Length <= 150 ? candidate : candidate[..150];`:

El tope de la columna manda sobre la estética del sufijo.

#### `UnitService.BuildImages()`


**El orden se reescribe aquí y no se confía al borrador.** Mover una foto en el modal deja huecos en la numeración —0, 1, 3— y eso ordena bien pero hace ilegible cualquier consulta a mano. Se guarda 0..n.

**Y la portada se fuerza a una.** El modal ya solo deja marcar una, pero nada en la base lo impide: no hay índice filtrado sobre `IsCover`. Si llegaran dos, la galería pública elegiría una al azar según el plan de ejecución. Si no llega ninguna y hay fotos, la primera pasa a serlo.

#### `UnitService.BuildAmenities()`


El `Distinct` no es defensivo de más: la clave primaria de `core.UnitAmenities` es `(UnitId, AmenityId)`, así que un id repetido en el borrador no da un aviso, da una violación de clave primaria al guardar.

#### `UnitService.Slugify()`


Misma implementación que `Properties.razor`: quita los acentos por descomposición Unicode en vez de con una tabla de reemplazos, porque «Cabañas» tiene que dar `cabanas` y una tabla escrita a mano se queda corta en cuanto aparece una diéresis.

#### `UnitPhotoDraft`


Sin `SortOrder`: el orden es la posición en la lista, y llevarlo además como campo daría dos verdades que se contradicen en cuanto alguien reordene sin renumerar.

#### `UnitDraft`


No lleva `Id` ni historial de reservas: el primero lo pone el servicio y el segundo es derivado de `core.Bookings`. Dejarlos aquí invitaría a que algún día se pudiera inventar un historial, que es el fallo que tuvo la semilla con `CurrentUses` de los cupones.

#### `UnitResult`


`Unit` es `null` en un borrado correcto: la fila ya no se puede leer porque el filtro global la esconde, y devolver la copia en memoria invitaría a pintarla.

### [`Features/Hospitality/Units/UnitCards.razor`](../../../src/AuraStay.Web/Features/Hospitality/Units/UnitCards.razor)

En `@if (Units.Count == 0)`:

Modo tarjetas: la misma lista que la tabla, mirada por la foto.

No es una tabla bonita. Responde otra pregunta: la tabla sirve para auditar
el inventario —qué falta, qué no se publica, qué se puede borrar— y esto
sirve para ver cómo se ve el catálogo, que es lo que el huésped verá en la
web. Por eso aquí manda la portada y desaparecen el historial de reservas y
el borrado, que son decisiones administrativas y no visuales.

En `<span class="badge @unit.Status.BadgeClass() position-absolute fs-10"`:

Superpuestos y no debajo: ocupan un sitio que la foto
ya paga, y así el cuerpo de la tarjeta queda para lo
que se compara entre unidades. Sutiles, con el fondo
translúcido de la plantilla, para no tapar la
imagen.

En `<span class="badge text-white position-absolute fs-10 fw-normal"`:

El fondo va en línea y no con `bg-dark-transparent`:
esa clase de la plantilla es translúcida sobre el
color del tema, y sobre una foto clara el texto
blanco se perdía. Un negro al 60 % se lee sobre
cualquier imagen, que es el único requisito de un
badge superpuesto.

En `<div class="position-relative">`:

Portada con los dos badges superpuestos

### [`Features/Hospitality/Units/UnitFilterBar.razor`](../../../src/AuraStay.Web/Features/Hospitality/Units/UnitFilterBar.razor)

En `<div class="card custom-card mb-3">`:

Barra de filtros en una línea. No guarda estado propio: lee el filtro del
padre y emite uno nuevo, igual que las de Reservaciones, Bloqueos, Reglas,
Cupones y Extras.

En `<div class="col-xl-4 col-lg-4 col-md-6">`:

Buscador por nombre o slug

En `<div class="col-xl-3 col-lg-3 col-md-6">`:

Categoría

En `<div class="col-xl-2 col-lg-2 col-md-6">`:

Estado

En `<div class="col-xl-2 col-lg-2 col-md-6">`:

Capacidad

En `[Parameter]`:

Llegan del padre y no se piden aquí: la barra es presentacional, como el resto de hijos de las nueve vistas, y pedirlas por su cuenta sería una segunda consulta por cada recarga de la lista.

En `private Task OnSearchChanged(string? search) =>`:

El campo ya entrega el texto saneado; aquí solo se propaga.

En `private Task OnCategoryChanged(ChangeEventArgs e) =>`:

Por eso el intento de parseo decide entre filtrar y no filtrar, en vez de ignorarse como en los otros tres desplegables: aquí el fallo de parseo **es** la opción válida «todas las categorías».

### [`Features/Hospitality/Units/UnitKpiRow.razor`](../../../src/AuraStay.Web/Features/Hospitality/Units/UnitKpiRow.razor)

En `<div class="row g-3 mb-3">`:

Tira de 4 mini-KPIs, mismo molde que Reservaciones, Bloqueos, Reglas,
Motor, Cupones y Extras.

Hablan del inventario entero, no de lo que el filtro deja ver: un indicador
que cambiara al teclear en el buscador sería un recuento de la tabla.

En `new("Fuera de servicio",`:

Los dos estados se cuentan juntos en el número y separados en el
subtexto: quien mira la tira quiere saber cuántas no se venden,
y quien se detiene quiere saber si es por obra o por retirada.

En `new("Capacidad máxima",`:

Solo las activas. Una villa de ocho plazas en mantenimiento no
es aforo disponible, y sumarla prometería una capacidad que el
calendario no puede vender.

En `: new KpiCard("Tarifa base promedio",`:

Sin unidades activas no hay media que dar: un «$0» se leería
como una tarifa de cero y no como la ausencia de dato.

### [`Features/Hospitality/Units/UnitModal.razor`](../../../src/AuraStay.Web/Features/Hospitality/Units/UnitModal.razor)

En `@if (_overlay.IsMounted)`:

Alta y edición de una unidad, en tres pestañas.

Mismo patrón de overlay que el resto de la app: clases de Bootstrap movidas
desde C# y OverlayAnimator secuenciando las fases.

Dos cosas lo separan de los otros modales del módulo:

1. Las pestañas las controla Blazor y no el data-api de Bootstrap. Hace
falta porque el botón «Galería» de la tabla abre el modal directamente
en la segunda: con las pestañas en manos de Bootstrap habría que decirle
desde C# cuál activar, y eso es interop para algo que es estado.

2. Las tres pestañas se guardan a la vez, en un solo `SaveChanges`. El id
se genera en el servicio —`ValueGeneratedNever` en toda la base— así que
las fotos y las amenidades de una unidad que aún no existe pueden colgar
de él desde el principio. Guardar la ficha primero y sus hijas después
dejaría una unidad a medias si lo segundo falla, y obligaría a que
«Cancelar» tuviera que deshacer algo ya escrito.

En `@if (_tab == UnitTab.General)`:

1. Datos generales

En `<span class="d-block text-warning fs-11">`:

Avisa y no bloquea. Una unidad renombrada
tiene que poder corregir su slug; lo que no
puede es que nadie se entere de que los
enlaces viejos dejan de funcionar.

En `<span class="text-muted fs-11">@_draft.Status.Caption()</span>`:

El subtexto cambia con la opción elegida: la
diferencia entre mantenimiento e inactiva no se
adivina del nombre, y es la que decide si la
unidad sigue en el calendario.

En `@if (_tab == UnitTab.Gallery)`:

2. Galería

En `<div class="border border-dashed rounded p-3 mb-3">`:

Sin `bg-light-transparent`: en esta plantilla las
clases `bg-*-transparent` fijan además el color
del texto al de su variante, así que la
«-light» dejaba el título en blanco sobre
blanco. El borde discontinuo ya delimita la
zona sin tocar el color de lo que hay dentro.

En `<span class="d-block text-muted fs-11 mt-2">`:

Se dice en voz alta lo que NO hace. La alternativa
—pintar un arrastrar-y-soltar que no sube nada y
una nota de «compresión automática a WebP» que no
comprime— es exactamente el fallo que la lista de
«qué está conectado» de Propiedad existe para
evitar: un ajuste que parece funcionar y no
funciona es peor que uno que falta.

En `var position = index;`:

`position` es una copia local del índice: sin
ella, las lambdas de los botones capturarían la
variable del bucle y todas actuarían sobre la
última foto.

En `@if (_tab == UnitTab.Amenities)`:

3. Amenidades

En `<button type="button" @key="amenity.Id"`:

Chips y no casillas: son veinte opciones
cortas y una rejilla de checkboxes ocuparía
el triple de alto para decir lo mismo. El
estado se lee del relleno, no de una marca
de 12 px.

En `<span class="d-block text-muted fs-11 mt-1">`:

Se dice que esto no es como el resto del
formulario. Una amenidad es del catálogo
compartido por las ocho unidades: si viajara en
el borrador, cancelar los cambios de esta unidad
borraría una entrada que quizá ya usa otra.

En `<div class="col-md-7">`:

Nombre

En `<div class="col-md-5">`:

Slug

En `<div class="col-md-4">`:

Categoría

En `<div class="col-md-4">`:

Tarifa base

En `<div class="col-md-4">`:

Área

En `<div class="col-md-4">`:

Capacidad

En `<div class="col-md-4">`:

Estado

En `<div class="col-12">`:

Capacidad total, calculada

En `<div class="col-12">`:

Descripción

En `clases 'bg-*-transparent' fijan además el color`:

Zona de alta

En `[Parameter]`:

Existe por el botón «Galería» de la tabla y de las tarjetas: es la tarea más repetida del inventario y llegar a ella costaba abrir el modal y encontrar la pestaña.

En `[Parameter]`:

Es un `Func<,>` y no un `EventCallback` porque tiene que devolver algo: el aviso va dentro del modal, no detrás del backdrop, que es donde nadie lo lee. La contrapartida conocida es que Blazor no re-renderiza al volver de uno, así que la página llama a `StateHasChanged` a mano.

En `private int _numberGeneration;`:

Los `min` del HTML no impiden teclear: solo marcan el campo como inválido. Los recortes de abajo son los que mandan, y esto es lo que los hace visibles cuando el valor recortado coincide con el que ya había. Mismo patrón que en Propiedad, Cupones y Extras.

En `_draft.SlugTouched = true;`:

En edición el slug ya existe: no se vuelve a generar del nombre,
o corregir una tilde del título cambiaría la URL pública sin que
nadie lo pidiera.

En `CategoryId = Categories.Count > 0 ? Categories[0].Id : Guid.Empty`:

La primera categoría y no un hueco: con una sola opción posible
el desplegable vacío solo añade un clic. Si no hay categorías,
queda en Empty y la validación lo dice.

En `private void OnNameChanged(string? name)`:

Una bandera y no una comparación con el slug generado: si alguien escribe a mano justo el mismo texto que saldría solo, seguir regenerándolo después le borraría su edición sin motivo visible.

En `_draft.Slug = UnitService.Slugify(slug);`:

Se saneaa igual que si saliera del nombre: el campo acepta lo que se
teclee, pero lo que se guarda tiene que ser una URL válida.

En `private void OnAreaChanged(ChangeEventArgs e)`:

`AreaSqm` es `int?` en la base justo por esto: un hotel puede no tener medidos los metros de una cabaña, y escribir 0 diría que mide cero, que es un dato distinto de «no se sabe».

En `private void RemovePhoto(int index)`:

Sin el ascenso quedaría una galería con fotos y ninguna portada. El servicio lo arregla igual al guardar, pero el formulario tiene que enseñarlo ya: una unidad con cinco fotos y el aviso de «sin portada» parece un fallo.

En `private async Task AddAmenityAsync()`:

Marcarla sola es lo que esperaría cualquiera: nadie añade «Tina exterior» al catálogo estando en la ficha de una cabaña para luego no ponérsela. La página devuelve el catálogo recargado y el id nuevo.

En `var created = AmenityCatalog`:

El catálogo ya llegó recargado por parámetro; la recién creada es la
que casa por nombre.

En `if (_draft.CategoryId == Guid.Empty)`:

La validación que no puede expresar una anotación: una categoría sin
elegir es Guid.Empty, no un campo vacío, así que [Required] no la ve.

En `if (_error is not null)`:

Un error del servicio casi siempre es de la primera pestaña —nombre,
slug repetido, tarifa—, así que se vuelve a ella: dejar el aviso
visible sobre la rejilla de amenidades no dice dónde mirar.

En `private sealed class UnitForm`:

Mutable y clase, no `record`: `EditForm` necesita una instancia estable a la que atarse, y un `record with` en cada pulsación le cambiaría el modelo debajo. Es el mismo molde que `AddonForm` y `CouponForm`.

En `private sealed class PhotoRow`:

Lleva `Key` propia y no se usa la URL como clave de Blazor: dos fotos pueden apuntar a la misma imagen —una suite y su gemela— y dos `@key` iguales en la misma rejilla hacen que Blazor reutilice el nodo equivocado al reordenar. Con un Guid por fila, mover una foto mueve su caja y no el contenido de la de al lado.

### [`Features/Hospitality/Units/UnitTable.razor`](../../../src/AuraStay.Web/Features/Hospitality/Units/UnitTable.razor)

En `<div class="card custom-card">`:

Tabla de unidades. Presentacional: todo lo que cambia datos sube por
EventCallback y lo resuelve la página.

El único estado propio es de interfaz y no del dominio: qué fila está
confirmando el borrado.

En `<tr @key="unit.Id"`:

Una unidad que no se vende se atenúa entera: si no
se puede reservar, no compite por la atención con
las que sí.

En `<img src="@cover.Url"`:

El alt sale del AltText guardado y no
del nombre: si alguien se molestó en
describir la foto, esa descripción es
mejor que «Cabaña Marea».

En `<span class="badge bg-light text-default fs-11 fw-normal">`:

Badge neutro y no de color: la categoría
agrupa, no califica. Darle color competiría
con el del estado, que sí dice si algo va
mal.

En `<div class="d-flex align-items-center gap-3 fs-12">`:

Los dos contadores juntos porque la pregunta
que responden es una: qué unidades están a
medio llenar. Una ficha sin fotos no se
publica bien y una sin amenidades no se
filtra en la web.

En `<span class="d-block text-warning fs-10 mt-1">`:

Solo se avisa en las activas: una unidad
inactiva sin fotos no es un problema,
porque no se publica.

En `<div class="btn-list d-inline-flex align-items-center">`:

En dos pasos y en la propia fila, igual
que en Reglas de tarifa, Cupones y
Extras: el botón de borrar está a un
píxel del de duplicar y no hay deshacer.

En `<td>`:

Unidad: portada + nombre + slug

En `<td>`:

Categoría

En `<td>`:

Capacidad y m²

En `<td class="text-end">`:

Tarifa base

En `<td>`:

Media y extras

En `<td>`:

Estado

En `<td class="text-end" @onclick:stopPropagation="true">`:

Acciones

En `private IEnumerable<RowAction?> ActionsFor(StayUnit unit) =>`:

La galería es un atajo al mismo modal, abierto en la pestaña de fotos: es la tarea más repetida del inventario.

Los tres estados van como opciones y no como interruptor, porque «mantenimiento» e «inactiva» no son lo mismo: una sigue en el calendario y la otra no. El estado actual queda desactivado en vez de oculto, para que la lista no cambie de tamaño según la fila. Eliminar también se desactiva diciendo por qué, no desaparece.

En `private Task AskDelete(Guid id)`:

La confirmación vive en esta tabla, pero el clic llega desde
RowActions: sin StateHasChanged solo se repinta el botón y la fila
nunca enseña el «¿Eliminar?».

En `protected override void OnParametersSet()`:

Sin esto, un filtro que reordene las filas dejaría el «¿Eliminar?» colgado de la fila que ahora ocupa ese sitio, que es otra unidad.

### [`Features/Hospitality/Units/Units.razor`](../../../src/AuraStay.Web/Features/Hospitality/Units/Units.razor)

En `<PageTitle>Unidades · AuraStay</PageTitle>`:

Vista de Unidades de alojamiento (Features/Hospitality/Units).

Décima vista del módulo. Administra el inventario que las cinco pantallas
anteriores solo consumían: Disponibilidad pinta sus filas, Reglas de tarifa
les cuelga precios, Bloqueos les cierra noches y el alta de reservas las
vende. Ninguna podía crear una, renombrarla ni retirarla.

Va contra SQL Server, como Cupones, Extras y Propiedad: core.Units,
core.UnitCategories, core.UnitImages, core.Amenities y core.UnitAmenities
existen enteras desde la migración inicial, y las ocho unidades están
sembradas. Un mock sería un almacén paralelo de algo ya guardado.

La ruta es /hospitality/units y no la que pedía el SPEC de la vista
(/hospitality/inventario/unidades): el menú ya la declaraba así y las nueve
rutas del módulo son en inglés —/hospitality/promo-codes, /addons,
/properties—. Mezclar idiomas en una sola ruta rompería el patrón en el
sitio donde más se nota, que es la barra de direcciones.

Igual que en las otras vistas, esta página es el único punto que habla con
el servicio y los hijos son presentacionales.

En `<div class="btn-group btn-group-sm" role="group" aria-label="Modo de visualización">`:

Toggle de vista. Dos botones y no un desplegable: son dos
opciones y el desplegable costaría dos clics para alternar
entre ellas.

En `<div class="page-header-breadcrumb mb-3">`:

Start::page-header

En `@if (_banner is { } banner)`:

End::page-header

En `_categories = await Store.CategoriesAsync();`:

Los dos catálogos se piden una sola vez: ni las categorías ni las
amenidades cambian al filtrar, y recargarlos en cada ReloadAsync
serían dos viajes de más por cada tecla del buscador. El catálogo de
amenidades sí se refresca al crear una, que es cuando cambia.

En `var all = await Store.AllAsync();`:

Una sola lectura del inventario y el filtro en memoria sobre ella:
la consulta trae galería, amenidades e historial, y no conviene
repetirla dos veces por recarga.

En `_kpis = UnitKpis.From(all);`:

Los KPIs hablan del inventario entero, no de lo que el filtro deja
ver, así que salen de `all` y no de `_units`. Se calculan aquí en
vez de pedirlos al servicio para no repetir la consulta: es la misma
lista, y la cuenta es la misma función que usa el servicio.

En `private void OpenNew()`:

── Modal ──

En `private void CloseModal() => _showModal = false;`:

El título y el botón se leen de los parámetros y el modal sigue pintándose durante la animación de salida: anularlos aquí cambiaría el encabezado a mitad del cierre, a la vista. Es el mismo fallo que ya tuvieron el panel de detalle, Bloqueos manuales, Cupones y Extras; se sueltan al abrir el siguiente, que es cuando ya no estorban.

En `private async Task<string?> SubmitAsync(UnitDraft draft)`:

── Comandos ──

En `private async Task<string?> SubmitAsync(UnitDraft draft)`:

Llama a `StateHasChanged` a mano por lo mismo que las otras pantallas: `OnSubmit` es un `Func<,>` —hace falta para devolver el error dentro del modal— y Blazor no re-renderiza al volver de uno.

En `var leavesList = !_filter.Matches(saved);`:

Si lo guardado no entra en el filtro activo, se dice. Crear una
unidad en mantenimiento con el filtro en «Activas» y no verla
aparecer se lee como que el alta falló, y el siguiente paso de quien
la cree es volver a crearla.

En `private async Task ChangeStatusAsync((StayUnit Unit, D.UnitStatus Status) args)`:

Si la unidad se sale del filtro activo al cambiar, se avisa: la fila desaparece de la tabla y sin explicación parecería que se ha borrado.

En `private async Task DuplicateAsync(StayUnit unit)`:

No abre el modal con una copia por rellenar, al revés que Extras y Cupones: aquí la copia arrastra fotos y amenidades, y el formulario tendría que sostener ese estado sin que nada esté guardado todavía. Se crea ya, inactiva, y se abre para corregirla —que es el paso siguiente de todas formas.

En `private async Task<string?> CreateAmenityAsync(string name)`:

Se recarga el catálogo entero y no se añade la nueva a la lista en memoria: el modal necesita el id que generó el servicio para marcarla, y construirlo aquí a partir del nombre sería adivinar lo que la base ya sabe.

En `private static string Describe(StayUnit unit) =>`:

Se repiten tarifa, capacidad y estado en vez de un «guardada» a secas porque es el acuse de que lo que se eligió es lo que quedó. El estado va el último y solo si no es «activa»: es el campo que decide si la unidad se vende, y el que más sorprende haber dejado mal.

### [`Features/Hospitality/Units/_Imports.razor`](../../../src/AuraStay.Web/Features/Hospitality/Units/_Imports.razor)

En `@using AuraStay.Web.Features.Hospitality.Bookings.Models`:

Money vive en Reservaciones, que es su dueño.

En `@using D = AuraStay.Web.Common.Domain`:

El dominio NO se importa entero, y es a propósito: BookingStatus y
BookingSource existen con ese mismo nombre en Bookings.Models, así que las
dos importaciones juntas dejarían el nombre ambiguo en cuanto alguien lo
escribiera. UnitStatus se nombra con el alias `D`, como hacen el modal de
Cupones y el de Extras.

Ojo además con `Unit`: hay tres tipos con ese nombre en el proyecto
—la entidad de core.Units, el record de Bookings.Models y la entidad de
EF—. El modelo de este slice se llama StayUnit precisamente para que
importar Bookings.Models aquí arriba no obligue a aliasar nada.

## Pruebas

### [`tests/Units/StayUnitTests.cs`](../../../tests/AuraStay.Tests/Units/StayUnitTests.cs)

#### `StayUnitTests.Capacity_adds_adults_and_children()`

#### `StayUnitTests.The_capacity_label_omits_children_when_none_are_allowed()`


«2 ad · 0 ni» ocupa lo mismo que el dato útil y dice que la unidad admite cero menores, que es ruido en una celda estrecha.

#### `StayUnitTests.With_no_area_the_label_says_the_data_is_missing()`


`AreaSqm` es anulable en la base justo por esto: un hotel puede no tener medidos los metros de una cabaña, y un cero diría que mide cero, que es un dato distinto de «no se sabe».

#### `StayUnitTests.The_cover_is_the_photo_marked_as_such()`

#### `StayUnitTests.With_no_cover_marked_the_first_one_is_promoted()`


`IsCover` se queda sin dueño si se borra la foto que lo era, y una unidad con tres fotos enseñando el hueco de «Sin portada» se lee como que la galería está vacía. El servicio lo arregla al guardar; esto es lo que lo tapa mientras tanto.

#### `StayUnitTests.Only_an_active_unit_with_a_cover_is_publishable()`


Una unidad activa sin ninguna imagen se vende igual por recepción, pero en la web pública sale como un hueco gris, y eso no se ve desde el panel. Es lo que señala la columna de media.

#### `StayUnitTests.Only_a_unit_never_booked_can_be_deleted()`


Mismo criterio que en Cupones y Extras: está citada por `core.Bookings.UnitId` en estancias que se cobraron. Para retirarla están los estados «Mantenimiento» e «Inactiva».

#### `StayUnitTests.The_three_statuses_differ_in_label_icon_and_colour()`

#### `StayUnitTests.The_slug_comes_from_the_name_without_accents_or_symbols()`


Misma regla que en Propiedad: «Cabañas» tiene que dar `cabanas`, y una tabla de reemplazos escrita a mano se queda corta en cuanto aparece una diéresis o una cedilla.

#### `StayUnitTests.The_slug_is_trimmed_to_the_column_length()`


`Slug` es `NVARCHAR(150)`. Cortar sin recortar el guion final dejaría «…-marea-» como identificador, que da una URL con una barra colgando.

#### `StayUnitTests.The_icon_is_guessed_from_the_amenity_name()`


`IconKey` puede venir vacío: el catálogo se amplía desde el modal y pedir un icono al crear una amenidad convertiría un campo en dos.

#### `StayUnitTests.The_first_matching_word_is_the_one_that_decides_the_icon()`


**Esta prueba existe por el orden de la lista.** El nombre contiene las dos palabras, y la tabla de adivinanza es una lista y no un diccionario precisamente para que la más específica gane. Si alguien la reordena, esto rompe en vez de cambiar el icono en silencio.

#### `StayUnitTests.A_stored_key_overrides_the_guess()`

En `Assert.Equal("ti ti-star", AmenityIcons.Resolve("star", "Wi-Fi"));`:

Si alguien la escribió es porque el nombre no bastaba.

#### `StayUnitTests.An_unknown_name_yields_the_neutral_icon()`


Un `<i class="">` colapsa a cero de ancho y deja el texto del chip descentrado respecto a los demás.

### [`tests/Units/UnitFilterTests.cs`](../../../tests/AuraStay.Tests/Units/UnitFilterTests.cs)

#### `UnitFilterTests`


El filtro vive en el modelo y no en el servicio para que la página pueda preguntarle sin ir a la base: al cambiar el estado de una unidad hace falta saber si con eso se sale de la lista, y avisar. Estas pruebas son las que aseguran que ese aviso dice la verdad.

#### `UnitFilterTests.The_default_filter_is_active_units_and_does_not_count_as_a_filter()`


`HasAnyFilter` decide si aparece el botón de limpiar. Si «Activas» contara como filtro, el botón saldría siempre y limpiar no cambiaría nada, que es la forma más rápida de que nadie vuelva a usarlo.

#### `UnitFilterTests.The_scope_filters_one_by_one()`

#### `UnitFilterTests.Search_looks_at_name_and_slug_ignoring_case()`


El slug es lo que aparece en la URL de la web pública, así que quien llega aquí desde un enlace roto —«/suites/cabana-marea no carga»— trae el slug y no el nombre.

#### `UnitFilterTests.The_slug_rescues_an_accent_free_search()`


Teclear «cabana» sin eñe no casa con «Cabaña», y es justo lo que escribe quien copia la URL. Buscar también en el slug lo resuelve sin tener que normalizar el texto en cada comparación.

#### `UnitFilterTests.The_category_filters_by_id_and_null_leaves_them_all()`

#### `UnitFilterTests.The_capacity_bands_count_adults_plus_children()`


Quien busca sitio para una familia de cuatro no distingue si el cuarto duerme en el sofá cama. Filtrar por `MaxAdults` escondería una suite de 3+1 a quien busca «3–4».

#### `UnitFilterTests.The_bands_cover_the_whole_scale_without_overlapping()`


Una capacidad que no entrara en ninguno dejaría una unidad invisible para los tres filtros; una que entrara en dos la contaría dos veces al comparar resultados. Se comprueba de 1 a 12, que cubre de sobra el inventario de un hotel boutique.

#### `UnitFilterTests.The_criteria_combine_with_logical_and()`

En `Assert.False((match with { Search = "marea" }).Matches(unit));`:

Cada uno roto por separado deja la unidad fuera.

#### `UnitFilterTests.Capacity_and_average_rate_ignore_what_is_not_for_sale()`


Es la decisión que más cambia lo que se lee en la tira. Una villa de ocho plazas en mantenimiento no es aforo disponible: sumarla prometería a gerencia una capacidad que el calendario no puede vender. Si algún día se decide contarlas todas, esta prueba rompe y obliga a decidirlo en voz alta.

En `Assert.Equal(6, kpis.TotalCapacity);`:

2 + 4 de las activas. Las 8 de la villa en obra no se suman.

En `Assert.Equal(3000m, kpis.AverageBasePrice);`:

(2000 + 4000) / 2. Ni la de 9000 ni la de 1000 entran.

#### `UnitFilterTests.With_no_active_units_there_is_no_average_to_divide()`


La tira enseña «—» en ese caso, no «$0»: un cero se leería como una tarifa de cero y no como la ausencia de dato.
