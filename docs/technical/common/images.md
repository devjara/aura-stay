# Common/Images · notas técnicas

Todas las imágenes del sistema viven en **Cloudinary** desde el 8 de diciembre
de 2026; en SQL Server queda su referencia (`PublicId` y `Version`), nunca los
bytes. Lo usan la biblioteca del CMS (`cms.MediaAssets`), la marca
(`core.PropertyLogos`) y las fotos de objetos perdidos (`ops.LostItemPhotos`).
`core.UnitImages` ya guardaba solo una URL. Los PDF, como la carta del
restaurante, no son imágenes y siguen en la base.

## [`Common/Images/ImageStore.cs`](../../../src/AuraStay.Web/Common/Images/ImageStore.cs)

### `CloudinaryOptions`

Sección `Cloudinary`:

| Clave | Qué es |
|---|---|
| `Url` | `cloudinary://<api_key>:<api_secret>@<cloud_name>`. **Secreto**: nunca en el repositorio |
| `Folder` | Carpeta raíz del ambiente, para que dev, UAT y producción no se mezclen en la misma cuenta |

Dónde se pone:

- **Local:** secretos de usuario
  (`dotnet user-secrets set "Cloudinary:Url" "cloudinary://…" --project src/AuraStay.Web`).
  `appsettings.Development.json` pone la carpeta `aurastay/local`.
- **Dev y UAT:** los secretos de GitHub `DEV_CLOUDINARY_URL` y
  `UAT_CLOUDINARY_URL`. `deploy-service.yml` los pasa como `Cloudinary__Url` al
  servicio, con la carpeta `aurastay/<ambiente>`.
- **Producción (IIS):** el despliegue no pasa configuración, ni siquiera la
  conexión. Se ponen `Cloudinary__Url` y `Cloudinary__Folder` en las variables
  del grupo de aplicaciones, como la conexión.

Sin `Url`, la aplicación arranca igual. Subir una imagen devuelve
`NotConfiguredMessage`, y lo que siga en la base se sirve desde ahí.

### `IImageStore`

Una interfaz para que las pruebas usen `FakeImageStore` en memoria y no
dependan de la red.

### `CloudinaryImageStore.UploadAsync()`

**El `public_id` lo decide el servidor:**
`<carpeta>/<propiedad>/<área>/<guid>`. El nombre del archivo no participa:
podría tener datos personales o chocar con otro. Sin `Overwrite`: una imagen
nunca se reemplaza en su sitio, se sube otra. Por eso las URL pueden cachearse
como `immutable`.

**La validación es previa.** Firma, tamaño y medidas se comprueban antes de
subir (`ImageHeader`, `BrandRules.DetectImageType`, `LostPropertyRules.DecodePhoto`):
no se gasta una subida en algo que se va a rechazar.

**Orden con la base.** Primero se sube y después se guarda la fila. Si guardar
falla, se borra lo subido. Al reemplazar o quitar, primero se guarda la base y
después se borra la imagen vieja. Así, si algo falla a medias, lo peor que queda
es una imagen huérfana en Cloudinary, nunca una fila que apunta a nada.

### `CloudinaryImageStore.DeleteAsync()`

No lanza nunca: si Cloudinary no responde, lo deja en el log y la imagen queda
huérfana. El usuario ya hizo lo que quería en la base, y una imagen de más en
Cloudinary no rompe nada.

### `CloudinaryImageStore.PublicUrl()`

Con `f_auto,q_auto`: Cloudinary entrega WebP o AVIF al navegador que los admite.

### `CloudinaryImageStore.PrivateUrl()`

Las fotos de objetos perdidos se suben con tipo `private` y se enseñan con
`DownloadPrivate`, un enlace firmado con `expires_at`. Se eligió `private` y no
`authenticated` porque `authenticated` firma la URL pero no la hace caducar; la
caducidad con token es de los planes de pago.

**Comprobado contra Cloudinary real el 9 de diciembre de 2026:** pasado
`expires_at`, Cloudinary responde 401. Pero la descarga llega con
`Cache-Control: public, max-age=2592000`, así que **el navegador que ya vio la
foto puede conservarla 30 días** sin volver a pedirla, y `public` también
permite guardarla en cachés compartidas. La caducidad impide abrir el enlace
en otro sitio, no borra la copia de quien ya la abrió. Pendiente decidir si
basta o si la ruta debe servir los bytes con `private, no-store`.

### `CloudinaryImageStore.DownloadAsync()`

Para el QR, que mete el logo dentro de la imagen y necesita los bytes. Pide el
original, sin `f_auto`: QRCoder no lee AVIF. `BrandingCache` guarda el
resultado cinco minutos.

## [`Common/Images/ImageBackfillService.cs`](../../../src/AuraStay.Web/Common/Images/ImageBackfillService.cs)

**Lotes ordenados por la clave** (16 de diciembre de 2026): los logos por `PropertyId` y `Variant`, y las fotos por `LostItemId`. Sin orden, EF avisaba al arrancar (`10102`, `Take` sin `OrderBy`). El resultado no cambia, porque cada lote sale de la consulta en cuanto se sube; el orden solo hace el recorrido predecible.

Al arrancar sube a Cloudinary los logos y las fotos que aún tienen bytes, de
20 en 20, y pone a `null` la columna de bytes. Si se corta, sigue en el próximo
arranque: solo toca filas con bytes y sin `PublicId`.

Mientras tanto, las rutas `/branding/…` y `/luggage/lost-property/photo/…`
sirven los bytes de la base. Las columnas `Content` y `Data` se podrán borrar
en una migración posterior, cuando todos los ambientes las tengan vacías.

## Rutas

| Ruta | Acceso | Respuesta |
|---|---|---|
| `/cms/media/{id}` | Pública | Redirige a Cloudinary; caché de un año, `immutable` |
| `/branding/{propiedad}/logo/{forma}` | Pública | Redirige a Cloudinary, o los bytes; caché de un día |
| `/luggage/lost-property/photo/{objeto}` | Ver objetos perdidos | Redirige a un enlace que caduca en 10 min, o los bytes; caché privada de 5 min y CSP con `sandbox` |

Las tres URL de la aplicación son estables: la base guarda ids y la pantalla no
cambia si un día cambia el proveedor. La CSP de la foto existe porque las fotos
antiguas pueden ser SVG, y un SVG servido desde nuestro dominio ejecutaría su
script si alguien lo abriera directamente.

## Pruebas

`CmsMediaServiceSqlTests`, `BrandingSqlTests` y `LostPropertyPhotoSqlTests`
usan `FakeImageStore`:

- lo subido va al almacén con su acceso (público o privado) y la fila no guarda bytes;
- si la subida falla no queda fila;
- reemplazar o quitar borra la imagen vieja;
- un logo antiguo se sirve desde la base hasta que `ImageBackfillService` lo sube.

**No hay prueba contra Cloudinary real:** dependería de la red y de una cuenta.

[Volver al índice](../README.md)
