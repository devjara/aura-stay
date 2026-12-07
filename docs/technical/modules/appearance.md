# Apariencia y Centro de Marca · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/appearance.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Features/Configuration/Appearance/Appearance.razor.cs`](../../../src/AuraStay.Web/Features/Configuration/Appearance/Appearance.razor.cs)

#### `Appearance.RefreshAssetAsync()`

En `_studio = await Store.GetStudioAsync();`:

La subida cambia solo su selección; conserva los demás cambios del borrador.

### [`Features/Configuration/Appearance/BrandQrCode.razor`](../../../src/AuraStay.Web/Features/Configuration/Appearance/BrandQrCode.razor)

En `@if (_error is not null)`:

Un código QR con la marca del negocio, generado en el servidor por
BrandQrService. Es lo que usan la carta, las etiquetas y los tickets: lo
que se ve es lo que escanea.

El SVG no lleva ancho propio y ocupa su contenedor: el tamaño lo pone la
clase o el estilo de quien lo usa. En térmica conviene no bajar de 30 mm,
o el logo del centro empieza a estorbar.

En `var key = $"{Payload}\n{Medium}\n{AriaLabel}";`:

Se genera una vez por contenido: regenerarlo en cada render no
cambia nada y el SVG con logo pesa.

### [`Features/Configuration/Appearance/Models/BrandingViews.cs`](../../../src/AuraStay.Web/Features/Configuration/Appearance/Models/BrandingViews.cs)

#### `LogoInfo`


**Parámetro `Url`:** Ruta con la hora de subida en `?v=`: al cambiar el logo, cambia la dirección y ningún navegador enseña el viejo de su caché.

#### `Branding`


**Parámetro `Color`:** `#RRGGBB`, o `null` si usa el de AuraStay.

**Parámetro `CanEdit`:** Si quien mira puede cambiarla.

#### `BrandStudioSettings`


Los textos van tal cual se escriben. Vacío es «sin texto», salvo `TicketBusinessName`, que vacío toma el nombre de la propiedad: un ticket sin nombre no sirve.

**Parámetro `Radius`:** 2, 8 o 14 px.

**Parámetro `Typography`:** `modern`, `editorial` o `geometric`.

**Parámetro `LoginCover`:** `resort`, `forest`, `boutique` o `custom`. `custom` pide que antes se haya subido la portada propia.

**Parámetro `TicketWidthMm`:** 58 u 80.

**Parámetro `AutoMonochrome`:** `false` pide que antes se haya subido el PNG monocromático.

#### `BrandStudio`


**Parámetro `PropertyName`:** Lo que sale en el ticket si el nombre comercial va vacío.

**Parámetro `Monochrome`:** El PNG a una tinta propio, si se subió.

**Parámetro `Cover`:** La portada propia del login, si se subió.

**Parámetro `UpdatedAtUtc`:** `null` si nunca se ha guardado: son los de AuraStay.

#### `BrandSnapshot`


**Parámetro `PrimaryRgb`:** `"15, 118, 110"`, o `null` sin color propio.

### [`Features/Configuration/Appearance/Services/BrandDefaults.cs`](../../../src/AuraStay.Web/Features/Configuration/Appearance/Services/BrandDefaults.cs)

#### `BrandDefaults`


Las listas están también en los CHECK de `core.PropertyBrandSettings`. Si se añade una opción, van las dos cosas y una migración.

#### `BrandDefaults.Validate()`


**Parámetro `hasCover`:** Si la propiedad ya tiene portada propia subida.

**Parámetro `hasMonochrome`:** Si ya tiene PNG monocromático subido.

**Devuelve:** El error en castellano, o `null` y los ajustes limpios.

### [`Features/Configuration/Appearance/Services/BrandQr.cs`](../../../src/AuraStay.Web/Features/Configuration/Appearance/Services/BrandQr.cs)

#### `QrLogoBox`


**Parámetro `Plate`:** Esquina superior izquierda de la placa blanca, en módulos enteros.

**Parámetro `PlateSide`:** Lado de la placa: el logo más un módulo de margen por lado.

#### `QrLayout`


**Parámetro `Size`:** Lado total en módulos, zona de silencio incluida.

**Parámetro `Quiet`:** Ancho de la zona de silencio: 4 módulos.

#### `BrandQr`


**El código lo genera QRCoder.** Aquí solo se decide la corrección, la versión, el hueco del logo y el color, y se dibuja en SVG.

**Lo que no se negocia es que escanee:**

- Con logo, corrección H (recupera hasta el 30 %). El logo ocupa como mucho el 20 % del lado, sobre una placa blanca con un módulo de margen. Con el mínimo de versión que se fuerza, la placa tapa menos del 10 % del código y nunca alcanza los tres cuadros de las esquinas.
- Sin logo, corrección Q (25 %): un QR impreso se mancha y se raya.
- Los módulos contrastan con el blanco al menos `MinContrast`; un color de marca claro se oscurece, o vuelve al negro.
- Zona de silencio de cuatro módulos, siempre blanca.

SVG y no PNG: se ve igual de nítido en pantalla, en térmica y en una imprenta, y el logo va dentro sin una biblioteca de imágenes en el servidor.

#### `BrandQr.Layout()`


**Lanza `ArgumentException`:** Vacío o más largo de lo que cabe en un QR.

#### `BrandQr.LogoBox()`

En `if ((side - plate) % 2 != 0)`:

Que quede centrado sobre la rejilla: lo que sobra a cada lado, entero.

#### `BrandQr.Svg()`


**Parámetro `logo`:** La imagen del centro, o `null` para un QR sin logo.

**Parámetro `monochromeLogo`:** Pasar el logo a una tinta al pintarlo (térmica y grabado).

**Parámetro `sizeMm`:** Tamaño físico, para el archivo que se descarga. Sin él, ocupa su contenedor.

### [`Features/Configuration/Appearance/Services/BrandQrService.cs`](../../../src/AuraStay.Web/Features/Configuration/Appearance/Services/BrandQrService.cs)

#### `BrandQrService`


Lee la marca de `BrandingCache`, así que no consulta la base por cada QR. Los ajustes son los del bloque «Códigos QR» de Apariencia: color sí o no y logo sí o no.

**Qué logo va en el centro:** en pantalla, el cuadrado. En térmica y grabado, el monocromático propio si el negocio lo eligió; si no, el cuadrado pasado a una tinta. **Nunca el horizontal**: deformado en un cuadrado deja de leerse. Sin logo cuadrado, el QR sale sin logo.

Sin propiedad, o si la marca no se puede leer, el QR sale igual, negro y sin logo: un comprobante no se queda sin código por la marca.

#### `BrandQrService.SvgAsync()`


**Parámetro `payload`:** Lo que se lee al escanear: una dirección o un folio.

**Parámetro `ariaLabel`:** Lo que oye un lector de pantalla, en castellano.

**Parámetro `sizeMm`:** Tamaño físico, para el archivo que se descarga.

**Lanza `ArgumentException`:** Vacío, o demasiado largo para un QR.

### [`Features/Configuration/Appearance/Services/BrandRules.cs`](../../../src/AuraStay.Web/Features/Configuration/Appearance/Services/BrandRules.cs)

#### `BrandRules.MinContrast`


El primario hace de fondo de los botones, con letra blanca, y de color de los enlaces sobre fondo blanco. El contraste entre dos colores es el mismo en los dos sentidos, así que una sola cuenta cubre los dos usos.

#### `BrandRules.TryNormalizeColor()`


**Devuelve:** `false` si no es un color.

#### `BrandRules.ReadableShade()`


Es la salida para el caso de siempre: el negocio quiere su amarillo y los botones con letra blanca no se leen. La pantalla lo ofrece como sugerencia; elegirlo o no es del negocio.

### [`Features/Configuration/Appearance/Services/BrandingCache.cs`](../../../src/AuraStay.Web/Features/Configuration/Appearance/Services/BrandingCache.cs)

#### `BrandingCache`


Singleton, como `AccessGrantCache`. Lee con un contexto propio y sin filtros, por el id de la propiedad que le pasan: lo llaman `App.razor`, antes de que haya circuito, y las páginas del huésped, que no tienen sesión.

`BrandingService` la invalida al guardar, así que quien cambia la marca la ve al recargar. Las demás sesiones abiertas la ven al cumplirse `Lifetime`.

**Si la base falla, la página se pinta igual** con la marca de AuraStay: un color no vale una página en blanco.

#### `BrandingCache.InstallationPropertyAsync()`


**Por instalación y nada más.** Nunca «la última propiedad vista»: eso pintaría el login de un negocio con la marca de otro. Con varias propiedades en la misma instalación hará falta otra señal (la dirección del sitio, por ejemplo), y hasta entonces queda AuraStay.

Si la base falla, `null`: el login no se cae por una marca.

#### `BrandingCache.ImageAsync()`


Va dentro del SVG y no como enlace: así el QR que se descarga o se imprime lleva su logo sin depender de que haya red ni sesión.

### [`Features/Configuration/Appearance/Services/BrandingService.cs`](../../../src/AuraStay.Web/Features/Configuration/Appearance/Services/BrandingService.cs)

#### `BrandingService`


**Es de la propiedad, no del navegador.** La configura quien administra y la ven todos los que entran a esa propiedad. El modo claro u oscuro sigue siendo de cada equipo, en `StateService`.

**Cambiarla pide el mismo permiso que la ficha de Propiedad** (Unidades · editar). Verla, solo la sesión: la marca se ve en todas las páginas de todos modos.

Los métodos que escriben devuelven el error en castellano, o `null` si salió bien, como `MenuService`.

#### `BrandingService.GetStudioAsync()`


Sin nada guardado devuelve `BrandDefaults.Settings` y `UpdatedAtUtc` nulo.

#### `BrandingService.SaveStudioAsync()`


**Todo o nada, y solo lo suyo.** Si un valor no pasa `BrandDefaults.Validate` no se guarda ninguno. El color y las imágenes no se tocan aquí: tienen sus propias operaciones.

La portada propia y el monocromático propio se suben antes con `UploadLogoAsync`; aquí solo se eligen.

#### `BrandingService.SaveColorAsync()`


Un color poco legible **se guarda igual**: es la marca del negocio. La pantalla avisa con `BrandRules.IsReadable` y ofrece `BrandRules.ReadableShade`.

#### `BrandingService.UploadLogoAsync()`


Los logos, hasta 1 MB; la portada, hasta 4 MB. El monocromático, solo PNG.

**Subir la portada la elige**, y subir el monocromático apaga el automático: quien sube una imagen propia es para usarla. Quitarlas vuelve a la portada de AuraStay y al monocromático automático.

En `using var buffer = new MemoryStream();`:

Se lee con tope en vez de fiarse del tamaño que declara el
navegador: un byte de más ya basta para rechazarlo.

#### `BrandingService.UseOwnImageAsync()`

En `if (!own)`:

Quitar algo que nunca se eligió no necesita fila.

## Pruebas

### [`tests/Configuration/BrandQrTests.cs`](../../../tests/AuraStay.Tests/Configuration/BrandQrTests.cs)

#### `BrandQrTests`


El SVG no se puede rasterizar aquí sin una biblioteca de imágenes, así que se rasteriza la disposición (`QrLayout`) y aparte se comprueba que el SVG dibuja exactamente esos módulos. Las dos mitades juntas dicen que el SVG escanea.

#### `BrandQrTests.A_code_with_a_logo_reads_back_even_with_noise_in_the_center()`


Un folio corto forzaría una versión 1 o 2; con logo se sube al menos a la 4 para que la placa no se acerque a los cuadros de las esquinas. La dirección larga prueba una versión alta.

#### `BrandQrTests.The_logo_box_stays_small_centered_and_off_the_finders()`

En `var finderEnd = layout.Quiet + 8;`:

Los cuadros de posición ocupan 7 × 7 más un módulo de separación.

#### `BrandQrTests.Decode()`

### [`tests/Configuration/BrandingSqlTests.cs`](../../../tests/AuraStay.Tests/Configuration/BrandingSqlTests.cs)

#### `BrandingSqlTests`


Cada prueba crea su propia propiedad y la borra al terminar: la de la semilla la comparten otras pruebas, y un color que se quedara puesto las cambiaría sin que nadie lo viera.

#### `BrandingSqlTests.The_color_is_saved_normalized_audited_and_can_be_reset()`

En `Assert.Equivalent(new[] { "Cambió el color del negocio a #1D4ED8", "Volvió al color de AuraStay" }, actions...`:

Sin orden: SQL Server no ordena los uniqueidentifier por fecha de
creación, y las dos entradas pueden caer en el mismo milisegundo.

#### `BrandingSqlTests.Custom`

#### `BrandingSqlTests.The_login_brand_is_the_only_active_property_or_none()`

En `Assert.Null(await BrandingCache.SingleActivePropertyAsync(db));`:

La semilla ya tiene su propiedad activa: con la de la prueba son dos.

#### `BrandingSqlTests.WithPropertyAsync()`

#### `BrandingSqlTests.Service()`

En `var emptyScopes = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();`:

Admin y anónimo se resuelven sin base: no hace falta proveedor de servicios.
