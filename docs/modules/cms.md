# CMS · secciones del sitio web

Editor estructurado de textos, imágenes, tarjetas, preguntas frecuentes y avisos
por idioma, guardado en SQL Server (`staydatabase.md` §3). Cada idioma tiene un
**borrador** y una **versión publicada**: guardar el borrador no cambia el sitio,
publicar sí. Empieza vacío en cada propiedad, sin contenido de ejemplo.

El sitio público que lee lo publicado todavía no existe: hoy el CMS prepara el
contenido.

## Rutas y acceso

| Ruta | Alcance |
|---|---|
| `/modulos/cms/secciones` | Tabla, filtros, edición, orden y publicación |
| `/cms/sections` | Alias compatible del enlace anterior |
| `/modulos/cms/medios` | Imágenes de la biblioteca de la propiedad |
| `/cms/media` | Alias de la biblioteca |
| `/cms/media/{id}` | La imagen en sí, sin sesión, para el sitio público |

Consultar exige `module:cms:view`. Crear, editar, duplicar, eliminar, publicar y
reordenar exigen CMS · editar. La portada `home · hero` no puede eliminarse.

Además, la propiedad debe tener contratado el sitio web: sin él, el CMS no
aparece en el menú y sus rutas quedan denegadas incluso para Admin. Lo activa
SuperAdmin en [Módulos contratados](contracted-modules.md).

Hace falta una propiedad en la sesión. SuperAdmin, que no la tiene, ve el aviso
«Entra con un usuario de la propiedad para editar su sitio web» y no puede escribir.

## Indicadores

Secciones con algún idioma publicado, secciones sin publicar, cobertura ES y EN y
la última actualización con quién la hizo. Cobertura significa borrador completo
según el tipo de bloque, publicado o no: un borrador incompleto no la eleva.

## Edición y publicación

La tabla filtra nombre, titular o clave, página, idioma y estado. Los movimientos
se aplican al orden completo de la página, aunque haya filtros activos, y se
comparten entre idiomas. Duplicar crea una clave única (`offers_2`) y deja todos
los idiomas como borrador sin publicar. Eliminar exige confirmar y quita la
sección con todos sus idiomas, también del sitio.

El editor abre el borrador del idioma elegido e indica si ese idioma está
publicado. **Guardar como borrador** solo cambia el borrador: si el idioma ya
estaba publicado, el sitio sigue mostrando la versión anterior hasta publicar.
**Guardar y publicar** guarda y publica a la vez. El interruptor *Visible* de la
tabla publica el borrador actual o retira el idioma del sitio sin borrarlo.

Si otra persona guardó la misma sección mientras la editabas, tu guardado se
rechaza con un aviso en lugar de borrar sus cambios.

Copiar estructura desde ES prepara imágenes, enlaces e ítems con textos vacíos
para traducir; no traduce. Nueva sección impide duplicados de página, clave e
idioma; si el bloque existe y falta el idioma, abre ese idioma. Un bloque nuevo
no se guarda hasta tener contenido, así que cancelar no deja filas vacías.

Portada y CTA ofrecen botón, destino, imagen y texto alternativo; beneficios,
destacados y ofertas ofrecen tarjetas; FAQ permite preguntas, respuestas y
orden; el banner ofrece vigencia opcional y enlace. No hay HTML, CSS ni JSON
editables. Los textos se muestran escapados y solo se aceptan imágenes de la
biblioteca de la propiedad y enlaces internos, anclas o URL http/https.

La vista previa aproxima la estructura de la plantilla, con modos escritorio y
móvil.

## Biblioteca de medios

Sube imágenes PNG, JPEG o WebP de hasta 4 MB y 8000 px por lado a Cloudinary
(ver [Common/Images](../technical/common/images.md)). El tipo se reconoce por el contenido del archivo, no por
su extensión; SVG no se admite. Cada imagen dice en qué secciones se usa, en
borrador o publicadas, y solo se puede borrar cuando no la usa ninguna.
Subir y borrar exige CMS · editar.

## Pruebas

- `tests/AuraStay.Tests/Cms/CmsSectionServiceSqlTests.cs`: borrador y publicado,
  conflicto entre editores, imágenes y referencias, protección y orden, copias,
  sin propiedad o sin permiso.
- `CmsMediaServiceSqlTests` e `ImageHeaderTests`: subida, rechazos, uso y
  borrado de imágenes.
- `CmsContentModelSqlTests`, `BlockCodecTests` y `SectionRulesTests`: esquema,
  tipos de bloque y reglas del contenido.

Ver [notas técnicas](../technical/modules/cms.md).

[Volver al índice](README.md)
