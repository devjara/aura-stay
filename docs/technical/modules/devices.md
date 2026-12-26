# Dispositivos, placas y tags · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/devices.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Features/Devices/Registry/DeviceRegistry.razor`](../../../src/AuraStay.Web/Features/Devices/Registry/DeviceRegistry.razor)

En `private IReadOnlyList<PeripheralCard> _peripherals = [];`:

Periféricos y placas en ops.*, y los tags son ops.LuggageTags: el mismo
inventario que usa el guardaequipaje.

La ayuda del campo UID explica cómo leerlo con el lector: nadie lo inventa.

En `private void GoToLuggage() { _release = null; Navigation.NavigateTo("/luggage/storage"); }`:

El servicio real no libera un tag en uso: se libera al entregar su folio.
ReleaseAsync explica quién tiene el tag y dónde se libera.

En `private void ShowAssignment(ReusableTagRow item) => Navigation.NavigateTo("/luggage/storage");`:

Toda asignación es hoy un folio de guardaequipaje: las etiquetas por sus
bultos y las pulseras por el WristbandId del folio.

### [`Features/Devices/Registry/FixedPlateTable.razor`](../../../src/AuraStay.Web/Features/Devices/Registry/FixedPlateTable.razor)

En `private const int PageSize = 10;`:

Diez por página, como el resto de tablas del panel. Cambiar un filtro
vuelve a la primera: quedarse en la página 3 de un resultado de 4 filas
enseñaría una tabla vacía.

### [`Features/Devices/Registry/Models/HardwareQr.cs`](../../../src/AuraStay.Web/Features/Devices/Registry/Models/HardwareQr.cs)

#### `HardwareQr`


El QR no se genera aquí: llega hecho de `BrandQrService`, en su versión de grabado (a una tinta, con el logo del negocio si lo tiene). Antes este archivo tenía un codificador propio de versión 1 a 5 con corrección L, que no admitía logo encima.

#### `HardwareQr.Svg()`


**Parámetro `qrSvg`:** El QR que generó `BrandQrService` con `QrMedium.Engraving`.

**Parámetro `businessName`:** Lo que va arriba: el nombre del negocio.

En `var qr = "<svg x='18' y='24' width='64' height='64' " + qrSvg[5..];`:

El QR va anidado, con su propio viewBox, en el hueco de 64 × 64.

### [`tests/Support/Fixtures/HardwareSeed.cs`](../../../tests/AuraStay.Tests/Support/Fixtures/HardwareSeed.cs)

Datos de la base temporal de las pruebas: los escribe `DatabaseSeeder` y la aplicación no los usa.

Las cartas van a la ruta pública real, la misma que arma `MenuQr`. Antes apuntaban a `/r/...`, una ruta que nunca existió.

### [`Features/Devices/Registry/Services/HardwareRules.cs`](../../../src/AuraStay.Web/Features/Devices/Registry/Services/HardwareRules.cs)

#### `HardwareRules`


Mismo motivo que `LostPropertyRules` y `NotificationRules`: puras y en un solo sitio, se prueban sin base.

#### `HardwareRules.PrinterPorts`


RAW/JetDirect, LPD e IPP. Probar «cualquier IP y cualquier puerto» convertiría el formulario en un escáner de la red interna.

#### `HardwareRules.NormalizePeripheral()`

#### `HardwareRules.ValidatePrinterProbe()`


Solo IPs de red local y solo puertos de impresión. Es lo contrario que en los webhooks, a propósito: allí el destino tiene que estar en Internet, aquí la impresora tiene que estar en la red del hotel.

#### `HardwareRules.NormalizeTag()`

#### `HardwareRules.BatchCodes()`


El número va con **dos dígitos como mínimo** (`TAG-41`), que es como están grabados los cuarenta del guardaequipaje. Con tres (`TAG-041`), el orden alfabético lo colocaría entre `TAG-04` y `TAG-05`.

#### `HardwareRules.NormalizePlate()`

### [`Features/Devices/Registry/Services/HardwareService.cs`](../../../src/AuraStay.Web/Features/Devices/Registry/Services/HardwareService.cs)

#### `HardwareService`


**Los tags son `ops.LuggageTags`**, la misma tabla del guardaequipaje, y no una segunda lista. Que un tag esté en uso **se deduce** de los folios sin entregar —sus bultos para las etiquetas, su `WristbandId` para las pulseras—, igual que lo deduce el mostrador. Así las dos pantallas no pueden discrepar. Lo que aquí sí se guarda es lo que el mostrador no sabe: tipo, UID, material y estado físico.

**Por eso «liberar» no existe para un tag en uso.** Se libera solo al entregar el folio. Liberarlo desde aquí dejaría una maleta en la bodega con una etiqueta que el sistema da por libre.

**Lo que el servidor puede probar y lo que no.** Una impresora de red se prueba de verdad, abriendo una conexión TCP desde el servidor (solo funciona si el servidor está en la red del hotel). Un lector USB o una impresora de navegador están conectados al ordenador del mostrador y el servidor no los ve: su prueba la confirma quien está delante.

#### `HardwareService.GetPeripheralsAsync()`

#### `HardwareService.GetTagsAsync()`

En `var open = await db.LuggageTickets`:

Quién tiene cada tag ahora mismo: los folios que siguen en bodega.

En `var pieceUse = await db.LuggagePieces`:

Cuántas veces se ha usado y cuándo se leyó por última vez, de todo
el historial de folios. No hay contador que mantener.

#### `HardwareService.SavePeripheralAsync()`

En `row.LastProbeOk = clean.LastHeartbeatAtUtc.HasValue ? clean.Connected : null;`:

Una prueba hecha en el formulario antes de guardar sí cuenta.

En `if (changed)`:

Otro aparato u otra dirección: la prueba anterior ya no dice
nada, salvo que se haya repetido en el formulario después.

#### `HardwareService.ProbePeripheralDraftAsync()`


**Parámetro `reportedFailure`:** Para USB y navegador, lo que dice quien está en el mostrador. El servidor no puede ver esos equipos; para red se ignora y se prueba de verdad.

#### `HardwareService.SaveTagAsync()`

#### `HardwareService.CreateTagBatchAsync()`


El UID queda vacío: se rellena al pasar cada tag por el lector.

#### `HardwareService.SavePlateAsync()`

#### `HardwareService.PropertyId`

#### `HardwareService.ToCard()`

En `UsageToday = row.UsageDate == DateOnly.FromDateTime(DateTime.Now) ? row.UsageCount : 0`:

Un contador de ayer no es «hoy».

#### `HardwareService.ToRow()`

En `Scans30Days = 0`:

No hay página pública que registre los escaneos todavía: cero es la
verdad, y una cifra sembrada sería inventada.

### La etiqueta de un periférico · 26 de diciembre de 2026

`PeripheralCard.StatusAt` dice «Última prueba correcta: hace 24 días» en lugar de «Conectado». Nada vigila la conexión: `LastProbeOk` y `LastHeartbeatAtUtc` solo cambian cuando alguien prueba el equipo, así que «Conectado» prometía algo que no se sabe. Por lo mismo, el indicador pasa de «Periféricos en línea · Ahora» a «Periféricos que responden · Última prueba». «Sin conexión» y «En pausa» no cambian.

Pruebas: `PeripheralStatusTests`, con la hora como parámetro.

## Nuevo dispositivo: actualización visual · 17 de diciembre de 2026

### `PeripheralEditor.razor` y `PeripheralEditor.razor.css`

El modal para crear/configurar periféricos usa cabecera con icono del tipo seleccionado, secciones de identificación, conexión y prueba, más lateral de estación y estado. Ancho máximo 1040 px; móvil apilado y pie visible con el cuerpo desplazable. El Guardar del Footer usa `form="peripheral-editor-form"` para enviar el EditForm y conservar validación nativa del formulario.

Etiquetas y ayudas de 14 px, nombre obligatorio y modelo opcional. La ayuda distingue USB de lectura, impresora USB y navegador. En red muestra IPv4/puerto y explica las restricciones que ya aplica ValidatePrinterProbe; el guardado conserva su validación original. La confirmación manual de falta de respuesta se muestra solo en USB/navegador, ya que ProbeAsync la ignora en red y realiza su propia conexión. La prueba tiene bloque propio, aviso de que no guarda y resultado accesible con role status.

El bloque `@code` permanece idéntico al anterior: no se cambian borradores, callbacks, invalidación de prueba, manejo de errores, servicios ni permisos. Cambiar tipo/conexión/IP/puerto sigue descartando el resultado previo. No se añaden restricciones a las combinaciones de tipo y conexión ni se exige probar para guardar.

### `HardwareDialog.razor`

Header y CssClass son opcionales y permiten aplicar este diseño solo al editor. Los diálogos de tags, placas, exportación y prueba de impresión mantienen el título y estilos predeterminados. Busy, cierre animado y Escape no cambian.

### Validación

32/32 HardwareRulesTests y las de inventario, compilación aislada correcta. Chromium recorre 30 combinaciones de cinco anchos (320–1440 px), dos temas y tres conexiones; sin desbordamiento, pie visible y campos condicionales correctos. Verifica nombre, prueba local, errores de IP/puerto, invalidación del resultado, guardado, edición, estación/activo, Escape, reinicio y rechazo. Capturas inspeccionadas. Evidencia temporal `aurastay-peripheral-modal-qa`; vista local en el puerto 5191. Callbacks en memoria, sin SQL ni pruebas contra hardware real.
