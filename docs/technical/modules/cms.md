# CMS · secciones · notas técnicas

## Arquitectura V1

`Features/Cms/Sections/Sections.razor` orquesta un `SectionMockService` privado
de la instancia de página. Sin registro de DI, EF Core ni cambios de esquema.
Autorización con las políticas existentes de CMS; las mutaciones comprueban
el permiso de edición en la página, además de deshabilitar las acciones.

`SectionEditor` y `SectionPreview` reciben parámetros y devuelven eventos.
El editor trabaja sobre una copia profunda independiente. Se conservan las
versiones editadas al cambiar de idioma y solo se confirma el borrador al guardar.

## Contrato para backend

`SectionBlock` agrupa por `PageSlug` y `SectionKey`. Cada `SectionTranslation`
aporta `LanguageCode`, `IsPublished` y `ContentJson`; `SortOrder` es común al
bloque. La lectura SQL futura agrupará las filas por clave y página, sin mezclar
propiedades. `Name` es el nombre de panel y se conserva como `panelName` en el
JSON. Los campos calculados como `HasText` no se serializan.

`SectionContent` define textos principales, botón, enlace, imagen, alt,
vigencia y una lista de `SectionItem`. FAQ usa título/respuesta en esa lista.
Las claves canónicas están en `SectionCatalog.Kinds`. Las copias usan sufijos
numéricos (`hero_2`, `offers_2`) para respetar la unicidad de página/clave/idioma.
`home · hero` es la única portada con protección de eliminación; una copia es
un bloque opcional. No hay campos de estructura visual o marcado libre.

Las operaciones de lectura y mutación son asíncronas desde el comienzo:
`AllAsync`, `KpisAsync`, `PrepareAsync`, `SaveAsync`, `SetPublishedAsync`,
`MoveAsync`, `DuplicateAsync` y `DeleteAsync`. `PrepareAsync` no inserta filas:
valida la identidad y prepara el editor. `SaveAsync` valida todo antes de cambiar
el catálogo, conserva idiomas y confirma únicamente el estado del idioma activo.

La cobertura se calcula con la validación de publicación por tipo, no con la
mera existencia de una fila. Copiar estructura no copia textos españoles a EN.
`SetPublishedAsync` rechaza publicar un idioma vacío/incompleto. La página
recrea el switch cuando se rechaza una acción para restaurar el estado del DOM.

`MoveAsync` ordena todos los hermanos, ignora los filtros visuales y renumera
de 1 a N. `DeleteAsync` renumera y registra la última mutación. Las copias
profundas impiden que cancelar o editar modifique el catálogo accidentalmente.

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
- `SectionTranslation.IsPublished` se sustituye por `DraftJson` y
  `PublishedJson`: guardar ya no cambia el sitio, solo publicar.
- Las imágenes se referencian por id de `cms.MediaAssets` y quedan registradas
  en `cms.BlockReferences`, en lugar de apuntar a `SectionCatalog.Media`.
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

#### [`Features/Cms/Sections/Services/SectionContentMapping.cs`](../../../src/AuraStay.Web/Features/Cms/Sections/Services/SectionContentMapping.cs)

Traduce entre el modelo del editor y el record. La pantalla no cambió: el
servicio del paso 4 traduce al guardar y al leer. Las imágenes entran y salen
por dos funciones (URL → id, id → URL) que dará la biblioteca real del paso 5.
En `faq`, `Title`/`Description` del editor son `Question`/`Answer`; en
`announcement_bar`, el titular es `Message` y el texto del botón, `LinkText`.

## UI y accesibilidad

Vyzor/Bootstrap, Remix Icons, cuatro KPIs, filtros en fila y tabla con tarjetas
en móvil. Texto de interfaz y metadatos legibles, sin JSON crudo. Las previews
escapan los textos; no usan `MarkupString`. Los enlaces aceptados son relativos
al sitio, anclas o HTTP/HTTPS, sin rutas de red ni esquemas ejecutables.
Las imágenes deben pertenecer a `SectionCatalog.Media`.

`Sections.razor.js` solo controla foco, ciclo de Tab, retorno al disparador y
restauración de desplazamiento del documento. La página abre/cierra los diálogos;
el JS de Bootstrap no mueve nodos. Escape cierra y descarta el borrador.
Los avisos usan `Debouncer` de siete segundos y se retiran al abrir otro diálogo
para no tapar el pie del editor.

El catálogo de medios de demostración expone seis imágenes locales. La página
`MediaCatalog` evita un enlace roto desde Biblioteca, pero no implementa gestión
de archivos. La plantilla mock es Aurea; no se consulta `core.Properties`.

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

`SectionMockServiceTests` cubre los 12 bloques/22 versiones, 10 publicados,
ES 100 %/EN 83 %, aislamiento de copias, protección, orden con extremos,
duplicados únicos, creación y traducciones pendientes, borradores, publicación,
serialización válida, eliminación, enlaces y validaciones de contenido.

El recorrido Chromium usa el panel autenticado de una copia temporal de UAT;
los cambios CMS permanecen en memoria. No escribe en las tablas
`cms`. Los scripts y capturas temporales quedan fuera de Git.
