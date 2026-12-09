# CMS · secciones del sitio web

Editor estructurado de textos, imágenes, tarjetas, preguntas frecuentes y avisos
por idioma. Esta V1 funciona con datos de demostración en memoria; todavía no escribe
las tablas `cms` (ya creadas, ver `staydatabase.md` §3) ni publica cambios en el sitio público. Recargar o abandonar
la pantalla reinicia el catálogo. La autenticación sigue siendo la del panel.

## Rutas y acceso

| Ruta | Alcance |
|---|---|
| `/modulos/cms/secciones` | Tabla, filtros, edición, orden y publicación simulada |
| `/cms/sections` | Alias compatible del enlace anterior |
| `/modulos/cms/medios` | Catálogo de las seis imágenes disponibles, sin carga de archivos |
| `/cms/media` | Alias del catálogo de demostración |

Consultar exige `module:cms:view`. Crear, editar, duplicar, eliminar, publicar y
reordenar exigen CMS · editar. La portada `home · hero` no puede eliminarse.

Además, la propiedad debe tener contratado el sitio web: sin él, el CMS no
aparece en el menú y sus rutas quedan denegadas incluso para Admin. Lo activa
SuperAdmin en [Módulos contratados](contracted-modules.md).

## Catálogo y cobertura

Son 12 bloques lógicos de cinco páginas; cada bloque agrupa sus idiomas.
Se incluyen 12 versiones ES y 10 EN, dos traducciones pendientes y dos bloques
ocultos, entre ellos un banner de temporada. El catálogo de páginas permite
crear también contenido de Romance y Eventos.

Los indicadores cuentan 10/12 bloques con algún idioma publicado, dos sin
publicar, cobertura ES 100 % y EN 83 %. Cobertura significa contenido completo
según el tipo de bloque, independientemente de su visibilidad. Un borrador
incompleto no eleva ese porcentaje. La última actualización considera también
duplicados, cambios de orden y eliminación.

## Edición y publicación

La tabla filtra nombre, titular o clave, página, idioma y estado. Los movimientos
se aplican al orden completo de la página, aunque haya filtros activos, y se
comparten entre idiomas. Duplicar crea una clave única y deja todos los idiomas
en borrador. Eliminar un bloque opcional exige confirmar y elimina sus idiomas.

El editor conserva los cambios de ambos idiomas al alternar pestañas. Copiar
estructura desde ES prepara imágenes, enlaces e ítems con textos vacíos para
traducir; no simula traducción automática. Guardar conserva las versiones
editadas; la acción de publicar o dejar en borrador se aplica al idioma activo.
Cancelar descarta todo el borrador del editor.

Nueva sección impide duplicados de página, clave e idioma. Si el bloque existe
pero falta el idioma solicitado, abre ese idioma del bloque. Un bloque nuevo no
entra en la tabla hasta guardar contenido, por lo que cancelar no deja filas vacías.

Portada y CTA ofrecen botón, destino, biblioteca y alt; beneficios, destacados y
ofertas ofrecen ítems; FAQ permite preguntas, respuestas y orden; el banner
ofrece vigencia opcional y enlace. No hay HTML, CSS ni JSON editables. Los textos
se renderizan escapados y solo se aceptan imágenes del catálogo y enlaces
internos, anclas o URL http/https. Se validan longitudes y rangos de fechas.

La vista previa aproxima la estructura de la plantilla mock Aurea, con modos
escritorio/móvil. El editor definitivo se adaptará a la plantilla real al integrar
el backend. Los avisos duran siete segundos y se pueden cerrar manualmente.

## Biblioteca de medios

Incluye una fotografía local existente y cinco ilustraciones SVG nativas de
unidad, gastronomía, naturaleza, bienvenida y temporada. El selector funciona
en el editor. La ruta de biblioteca muestra ese catálogo; altas, reemplazos,
borrados y persistencia de medios están fuera de esta V1.

## Validación y entrega

- Pruebas del contrato: `tests/AuraStay.Tests/Cms/SectionMockServiceTests.cs`.
- Recorrido en navegador: filtros, idiomas, borrador, publicación, duplicados,
  protección, orden, contenido, vistas previas, medios y uso con teclado.
- No es una validación SQL ni una publicación del CMS público.

Ver [notas técnicas](../technical/modules/cms.md) y
[relevo de frontend](../../frontendhandoff.md) para conectar el contrato a EF Core.

[Volver al índice](README.md)
