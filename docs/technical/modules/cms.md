# CMS · secciones · notas técnicas

## Arquitectura

`Sections.razor` usa `CmsSectionService` (*scoped*). `SectionEditor` y
`SectionPreview` reciben parámetros y devuelven eventos; el editor trabaja sobre
una copia profunda y solo confirma al guardar.

### [`Features/Cms/Sections/Services/CmsSectionService.cs`](../../../src/AuraStay.Web/Features/Cms/Sections/Services/CmsSectionService.cs)

#### `CmsSectionService`

**Un contexto por operación** con `IDbContextFactory`, como `BrandingService`:
en un circuito de Blazor el `AppDbContext` es uno por pestaña y dos acciones
seguidas chocarían. **Filtra por la propiedad de la sesión de forma explícita**,
además del filtro global, y comprueba `module:cms:edit` con
`IAuthorizationService` en cada escritura. Así cuenta también el módulo
contratado, que el atajo de `AccessGrantCache` no ve.

El contrato es el que tenía el mock (`AllAsync`, `PrepareAsync`, `SaveAsync`,
`SetPublishedAsync`, `MoveAsync`, `DuplicateAsync`, `DeleteAsync`), para que la
pantalla cambiara de fuente sin cambiar de modelo. `KpisAsync` pasó a `Kpis()`,
estático, sobre la lista ya leída: evita leer dos veces.

#### `CmsSectionService.SaveAsync()`

**Guarda solo el idioma activo.** El mock guardaba todos los idiomas del
borrador; aquí el otro idioma no se toca aunque viaje en el editor, porque
nadie lo editó en esa sesión.

**Borrador y publicado.** Escribe `DraftJson`; `PublishedJson` solo si se pidió
publicar. El `IsPublished` que manda el editor se ignora: lo decide el botón.

**Concurrencia.** El `RowVersion` leído viaja en `SectionTranslation.Version` y
se pone como valor original: si otro guardó en medio, `DbUpdateConcurrencyException`
se traduce en `ConflictMessage`. Si el idioma no existía al abrir (`Version`
nulo) y ahora existe, o al revés, también es conflicto.

**Imágenes.** Cada URL del editor se traduce a id con `CmsMediaPaths.Parse` y
debe pertenecer a la biblioteca de la propiedad; si no, se rechaza. Esta
comprobación estaba en `SectionRules.Validate` contra la lista de ejemplo y se
mudó aquí, que es donde se conoce la biblioteca.

**Páginas.** `cms.Pages` se crea al guardar el primer bloque de esa página, con
el orden del catálogo.

#### `CmsSectionService.SetPublishedAsync()`

Publicar copia el borrador actual y exige que esté completo; retirar pone
`PublishedJson` a `null` sin tocar el borrador.

#### `CmsSectionService.SyncReferences()`

Reescribe `cms.BlockReferences` con la unión de las imágenes del borrador y de
lo publicado. Una imagen que el borrador ya no usa pero sigue publicada no
debe poder borrarse de la biblioteca.

#### `CmsSectionService.UpgradePublished()`

Borrador y publicado comparten `SchemaVersion`. Si el tipo sube de versión al
guardar el borrador, lo publicado se convierte en el mismo momento; si no,
quedaría marcado con una versión que no es la suya.

#### `CmsSectionService.Decode()`

Un contenido que no se puede leer se muestra vacío y deja un aviso en el log,
en lugar de tumbar la pantalla entera.

### [`Features/Cms/Media/Services/CmsMedia.cs`](../../../src/AuraStay.Web/Features/Cms/Media/Services/CmsMedia.cs)

`/cms/media/{id}` redirige sin sesión a la imagen en Cloudinary, solo de
propiedades activas. La URL lleva `?v=` con la hora de subida y la respuesta es
`immutable`: una imagen no se reemplaza en su sitio, se sube otra con otro id.
Ver [Common/Images](../common/images.md).


### [`Features/Cms/Media/Services/CmsMediaService.cs`](../../../src/AuraStay.Web/Features/Cms/Media/Services/CmsMediaService.cs)

#### `CmsMediaService.UploadAsync()`

**El tipo lo dice el contenido.** El nombre y la extensión no cuentan: un PNG
llamado `portada.jpg` se guarda como PNG. Se guarda el nombre limpio
(`Path.GetFileName` más `InputSanitizer.Text`) solo para mostrarlo.

**Límites.** 4 MB, el mismo que `CK_MediaAssets_Size`, comprobado antes de
tocar la base para devolver un mensaje y no un error de SQL. 8000 px por lado:
una imagen así cabe en 4 MB comprimida y luego pesa cientos de megas al
pintarla en el navegador.

**Una imagen no se reemplaza.** Se sube otra con otro id; por eso
`/cms/media/{id}` puede responder `immutable`.

#### `CmsMediaService.DeleteAsync()`

Se niega si la imagen aparece en `cms.BlockReferences`, que guarda las del
borrador y las de lo publicado (ver `SyncReferences`). El mensaje dice qué
secciones la usan. La pantalla ya desactiva el botón, pero la regla está en el
servicio por si dos personas trabajan a la vez.

#### `CmsMediaService.ListAsync()`

Lee la imagen sin su contenido (solo id, nombre, tipo, medidas y fecha): la
miniatura la pide el navegador a `/cms/media/{id}`, que redirige a Cloudinary.

### [`Features/Cms/Media/Services/ImageHeader.cs`](../../../src/AuraStay.Web/Features/Cms/Media/Services/ImageHeader.cs)

Lee ancho y alto de la cabecera sin decodificar la imagen, para no añadir una
librería de imágenes por tres formatos. PNG: el bloque `IHDR`. JPEG: recorre
los segmentos hasta el primer marco SOF (descarta DHT, JPG y DAC, que comparten
rango). WebP: `VP8 `, `VP8L` y `VP8X`. No comprueba que la imagen entera sea
válida: una imagen rota con cabecera buena se guarda y el navegador no la pinta.

### Modelo del editor

`SectionContent` (textos, botón, enlace, imagen, alt, vigencia e ítems) sigue
siendo el modelo del editor; lo que se guarda es el record de su tipo (ver
«Tipos de bloque»). Las copias usan sufijos (`hero_2`, `offers_2`). Solo
`home · hero` está protegida (`cms.Blocks.IsRequired`).

## Modelo de datos del sitio

Decidido el 8 de diciembre de 2026, antes de conectar el CMS a la base. Las
tablas están en [`staydatabase.md`](../../../staydatabase.md#3-esquema-cms-contenido-web-y-medios):
`cms.Pages`, `cms.Blocks`, `cms.BlockContents`, `cms.BlockReferences` y
`cms.MediaAssets`. Las crea la migración `CmsContentModel`, que retiró `cms.CmsSections` (nunca se escribió).

### El problema: N diseños

Habrá muchas pieles, no una. Un único `ContentJson` de forma libre por sección,
pensado para la plantilla de turno, se rompe en cuanto llega la segunda: cada
diseño querría sus propios campos y la base acabaría con tantos esquemas
implícitos como diseños.

### La solución: separar diseño, tipo de bloque y contenido

- **Diseño:** código. Cada piel es un paquete de componentes con un manifiesto
  de páginas y tipos de bloque que sabe pintar. La propiedad lo elige con
  `core.Properties.ThemeKey`, que ya existe. No hay tabla de sitios.
- **Tipo de bloque:** un record de C# por tipo (`hero`, `gallery`, `faq`…), con
  versión, compartido por todos los diseños. Es el contrato entre editor, base
  y plantilla. Añadir un campo es cambiar el record y subir `SchemaVersion`:
  sin migración de base. Al leer una versión anterior, el record la sube.
- **Contenido:** filas. Página, bloque, idioma, orden, visibilidad y
  publicación son columnas; solo los campos del tipo van en JSON.

### Por qué JSON dentro de SQL Server y no archivos ni MongoDB

**Archivos `.json` en disco:**

- `deploy-service.yml` copia la aplicación con `robocopy /MIR`, que borra todo
  lo que no venga en el paquete. Los archivos escritos ahí desaparecerían en
  cada despliegue.
- En una instalación en el negocio, la base es lo único que se respalda (la
  misma razón por la que logos y cartas en PDF viven en la base).
- Sin transacciones ni control de concurrencia entre dos editores.

**MongoDB:**

- No resuelve el problema de los N diseños: guarda el mismo JSON y seguiría
  necesitando tipos de bloque y versiones.
- Sería un segundo motor que instalar, respaldar y mantener en marcha en cada
  instalación, en el equipo que compra el cliente.
- El sitio depende de datos que viven en SQL (unidades, tarifas, imágenes,
  permisos, `core.PropertyModules`). Con dos motores se pierden los cruces y
  las transacciones, como impedir borrar una unidad que un bloque muestra.
- Pruebas y CI corren sobre SQL Server; Mongo añadiría otro servicio al runner
  y a cada entorno.
- Tendría sentido con miles de sitios alojados o con un constructor libre donde
  el cliente compone componentes arbitrarios. Aquí los diseños los hace el
  equipo y el catálogo de bloques es finito.

### Lo que cambia respecto a la V1 en memoria

- **Hecho (paso 3):** lo que se guarda ya no es `SectionContent`, sino un
  record por forma de bloque (ver «Tipos de bloque»). `SectionContent` sigue
  siendo el modelo del editor.
- **Hecho (paso 4):** `DraftJson` y `PublishedJson` separan borrador y
  publicado: guardar ya no cambia el sitio, solo publicar.
- **Hecho (paso 4):** las imágenes se referencian por id de `cms.MediaAssets` y
  quedan registradas en `cms.BlockReferences`.
- **Hecho (paso 1):** `core.PropertyModules('cms')` decide si el editor existe
  para la propiedad. Ver [Common/Modules](../common/modules.md).

### Tipos de bloque

#### [`Features/Cms/Blocks/BlockPayloads.cs`](../../../src/AuraStay.Web/Features/Cms/Blocks/BlockPayloads.cs)

Cinco formas para ocho tipos: `VisualBlockV1` (`hero`, `cta`), `TextBlockV1`
(`manifesto`), `CardsBlockV1` (`trust_bar`, `highlights`, `offers`),
`FaqBlockV1` (`faq`) y `AnnouncementBlockV1` (`announcement_bar`). Cada una
guarda solo sus campos: una portada no arrastra tarjetas vacías.

Las imágenes van por **id** de la biblioteca, nunca por URL, para que
`MediaIds()` alimente `cms.BlockReferences`. **Ningún record lleva precio**;
una prueba lo vigila por reflexión.

El nombre del bloque («Portada principal (Hero)») no va en el JSON: es
estructura y vive en `cms.Blocks.Name`, igual en todos los idiomas.

#### [`Features/Cms/Blocks/BlockCodec.cs`](../../../src/AuraStay.Web/Features/Cms/Blocks/BlockCodec.cs)

`BlockTypes.All` es el catálogo compartido por todos los diseños: clave, record
y versión vigente. `SectionCatalog.Kinds` se queda con lo que el editor
enseña (nombre, descripción, icono), y una prueba exige que cada tipo del
editor tenga su record.

**Cambiar un record es subir de versión.** Se crea `HeroBlockV2` (o el que
sea), se sube `Version` en el catálogo y `Read` convierte lo de la versión
vieja al leer. Hoy solo hay V1, así que `Read` rechaza cualquier otra versión.

**Lectura estricta.** `RespectNullableAnnotations` y
`RespectRequiredConstructorParameters`: un JSON al que le falta un campo o que
trae `null` donde no cabe falla con un mensaje, en vez de pintar un bloque a
medias con textos nulos.

**Tildes legibles.** El codificador por defecto guarda «Mía» como `Mía`.
`JavaScriptEncoder.Create(UnicodeRanges.All)` deja las letras como son y sigue
escapando `<`, `>`, `&` y comillas, así que el JSON se lee en la base sin dejar
de ser seguro si alguien lo incrusta en HTML.

#### [`Features/Cms/Sections/Services/SectionContentMapping.cs`](../../../src/AuraStay.Web/Features/Cms/Sections/Services/SectionContentMapping.cs)

Traduce entre el modelo del editor y el record. La pantalla no cambió: el
servicio traduce al guardar y al leer. Las imágenes entran y salen
por dos funciones (URL → id, id → URL) que pone `CmsSectionService`.
En `faq`, `Title`/`Description` del editor son `Question`/`Answer`; en
`announcement_bar`, el titular es `Message` y el texto del botón, `LinkText`.

## UI y accesibilidad

Vyzor/Bootstrap, Remix Icons, cuatro KPIs, filtros en fila y tabla con tarjetas
en móvil. Texto de interfaz y metadatos legibles, sin JSON crudo. Las previews
escapan los textos; no usan `MarkupString`. Los enlaces aceptados son relativos
al sitio, anclas o HTTP/HTTPS, sin rutas de red ni esquemas ejecutables.
Las imágenes deben pertenecer a la biblioteca de la propiedad; lo comprueba el servicio.

`Sections.razor.js` solo controla foco, ciclo de Tab, retorno al disparador y
restauración de desplazamiento del documento. La página abre/cierra los diálogos;
el JS de Bootstrap no mueve nodos. Escape cierra y descarta el borrador.
Los avisos de resultado van por `ToastService` (`Common/Ui/Toasts`), abajo al centro,
desde el 22 de diciembre de 2026: el éxito dura 4 s y el error se queda hasta cerrarlo.
Quedan por debajo del fondo de los diálogos, así que ya no hace falta retirarlos al abrir uno.

`MediaCatalog` sube, lista y borra con `CmsMediaService`. La plantilla del encabezado
aún dice Aurea; no se consulta `core.Properties.ThemeKey`.

## Pruebas

`CmsContentModelSqlTests` prueba el esquema nuevo contra SQL Server, con una
página y un bloque por prueba y sin datos de ejemplo:

- la base rechaza un borrador que no es JSON y un SVG en la biblioteca;
- `RowVersion` da conflicto al segundo editor;
- otra propiedad no ve páginas, bloques, contenidos ni referencias;
- borrar la página arrastra todo lo suyo.

`BlockCodecTests`, sin base y con un contenido por forma: cada tipo del editor
tiene record, el viaje editor → JSON → editor no pierde campos, cada tipo
guarda solo lo suyo, las imágenes salen como referencias sin repetirse, se
rechazan versiones desconocidas y JSON incompletos, y ningún record lleva precio.

`CmsSectionServiceSqlTests`, contra SQL Server y sin datos de ejemplo: borrador
y publicado por separado, conflicto del segundo editor, imágenes solo de la
biblioteca y referenciadas mientras sigan publicadas, portada protegida y orden
tras borrar, copias sin publicar con clave propia, y nada escrito sin propiedad
o sin permiso. Limpian el contenido CMS de la propiedad antes y después.

`SectionRulesTests`: enlaces seguros y validación de textos y fechas.

`CmsMediaServiceSqlTests`: se guarda tipo y medida de la cabecera aunque el
nombre diga otra cosa; SVG, más de 4 MB o más de 8000 px no entran; una imagen
en uso dice dónde y no se borra; sin permiso no se sube nada.

`ImageHeaderTests`, sin base: PNG, JPEG con un segmento antes del marco y las
tres variantes de WebP con bytes mínimos; SVG, archivos cortados y medidas en
cero se rechazan.

