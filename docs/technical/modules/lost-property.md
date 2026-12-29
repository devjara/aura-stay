# Objetos perdidos · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/lost-property.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Features/Luggage/LostProperty/LostProperty.razor`](../../../src/AuraStay.Web/Features/Luggage/LostProperty/LostProperty.razor)

En `private IReadOnlyList<LostPropertyCard> _items = [];`:

Lee y escribe en ops.LostItems.

El aviso al huésped se copia y se envía a mano; «Registrar aviso» solo deja constancia.

En `private void NewDraft() => _draft = new() { Location = _units.FirstOrDefault() ?? "" };`:

El borrador nace en la primera unidad real de la propiedad.

### [`tests/Support/Fixtures/LostPropertySeed.cs`](../../../tests/AuraStay.Tests/Support/Fixtures/LostPropertySeed.cs)

Datos de la base temporal de las pruebas: los escribe `DatabaseSeeder` y la aplicación no los usa.

### [`Features/Luggage/LostProperty/Services/LostPropertyRules.cs`](../../../src/AuraStay.Web/Features/Luggage/LostProperty/Services/LostPropertyRules.cs)

#### `LostPropertyRules`


Puras y en un solo sitio: las usa `LostPropertyService` y se prueban sin base.

Todo es puro: recibe el borrador o el objeto y devuelve el valor saneado, o lanza `InvalidOperationException` con el texto que la pantalla enseña tal cual.

#### `LostPropertyRules.Categories`


etiquetas ↔ dominio 

La pantalla habla con etiquetas en castellano y la base con enums que se
guardan en snake_case. La traducción vive aquí en un solo sitio.

#### `LostPropertyRules.Normalize()`


**Parámetro `units`:** Las unidades válidas. El servicio pasa las de `core.Units`. Por eso no se lee de `PropertyOptions`.

En `if (clean.HighValue)`:

Un área común también admite huésped: unas gafas olvidadas en el
Beach Club tienen dueño si alguien lo identifica.

#### `LostPropertyRules.NormalizeNotice()`

#### `LostPropertyRules.Status()`


Mismo criterio que el folio del guardaequipaje: una columna de estado que dijera «Notificado» con `ClaimedAtUtc` lleno sería un objeto entregado que la bandeja sigue contando como pendiente.

#### `LostPropertyRules.DecodePhoto()`


Acepta las dos formas que llegan: base64, que es lo que produce la carga de imágenes del formulario, y texto escapado, que es como vienen los SVG de muestra de la semilla.

### [`Features/Luggage/LostProperty/Services/LostPropertyService.cs`](../../../src/AuraStay.Web/Features/Luggage/LostProperty/Services/LostPropertyService.cs)

#### `LostPropertyService`


Las unidades salen de `core.Units` (`GetUnitsAsync`).

**Las reglas no están aquí** sino en `LostPropertyRules`. Este archivo solo traduce entre filas y tarjetas.

**El aislamiento tampoco.** `LostItems` y sus fotos llevan filtro global por propiedad en `AppDbContext`; ninguna lectura nombra `PropertyId`. Al escribir sale de `ITenantContext`.

**La base guarda UTC y la tarjeta habla en hora local** en `LostPropertyCard.FoundAt`. La conversión ocurre aquí y en ningún otro sitio. Las demás marcas de la tarjeta ya se llaman `…Utc` y pasan tal cual.

#### `LostPropertyService.GetItemsAsync()`

#### `LostPropertyService.GetRecentStaysAsync()`


Las que ya empezaron y acabaron hace como mucho `RecentStayDays` días: los huéspedes en casa y los que se fueron hace poco. Una reserva futura no puede haber olvidado nada.

#### `LostPropertyService.SaveAsync()`

#### `LostPropertyService.Query()`

#### `LostPropertyService.RequireAsync()`


Las reglas se evalúan sobre la tarjeta —que es lo que conocen— y la tarjeta sale de la misma fila, así que el correo o el teléfono contra los que se valida un aviso son los de la reserva en este momento.

#### `LostPropertyService.NextCodeAsync()`


Máximo más uno, leyendo solo los de esta propiedad por el filtro global. Si dos recepcionistas registran a la vez, el índice único hace fallar al segundo y `SaveOrExplainAsync` le pide repetir: mejor eso que dos bolsas con el mismo QR.

#### `LostPropertyService.ToCard()`

En `Location = row.Area ?? row.Unit?.Name ?? "Unidad dada de baja",`:

Si la unidad se dio de baja, el filtro global la esconde y la
navegación llega nula: se dice en vez de pintar un hueco.

## Pruebas

### [`tests/Luggage/LostPropertyRulesTests.cs`](../../../tests/AuraStay.Tests/Luggage/LostPropertyRulesTests.cs)

#### `LostPropertyRulesTests`


Probarlas aquí es probar las dos implementaciones a la vez, que es justo para lo que se sacaron a `LostPropertyRules`.

## Registrar objeto: diseño, fecha y hora · 17 de diciembre de 2026

### `PropertyEditor.razor` y `PropertyEditor.razor.css`

El editor para altas y cambios agrupa identificación/foto, hallazgo y reserva/contacto en la columna principal, con almacén, plazo y fecha límite en el lateral. Hasta 1100 px, móvil apilado, cuerpo desplazable y pie visible. El botón Guardar está en el Footer del diálogo y usa `form="lost-editor-form"` para enviar el EditForm conservando validación HTML y envío con teclado.

`AppDatePicker` reemplaza datetime-local: máximo hoy y popup compartido, sin calendario nativo móvil. La hora usa selectores separados de 00–23 y 00–59, con etiquetas accesibles; no depende de input time. Ahora toma la hora local del panel a precisión de minuto. Cambiar fecha, hora o minuto preserva las otras partes; no se redondean minutos históricos. La fecha límite deriva de FoundAt y RetentionDays como antes. Se atenúan días futuros deshabilitados mediante una regla global limitada a `body:has(.property-editor)` porque el popup se monta fuera del componente.

Antes de guardar se ejecuta Normalize con las unidades cargadas. Las banderas de carga de fotografía y guardado bloquean controles/envío; el guardado también tiene guardia contra doble llamada. Un rechazo libera el estado y conserva el borrador. Foto opcional con los mismos formatos/límite; alto valor mantiene caja fuerte.

El selector de lugar usa valores explícitos unit/common en lugar de enlazar un bool a opciones de texto; la revisión en navegador detectó que el enlace anterior dejaba vacía la selección y no cambiaba las opciones. El manejador valida el valor, actualiza el lugar inicial y limpia reserva/contacto. Se conserva el filtrado de estancias según lugar.

### `PropertyDialog.razor`

Header y CssClass son parámetros opcionales para el editor. Los otros consumidores mantienen título y estilos originales por defecto; no cambia el cierre animado ni Escape.

### `LostPropertyRules.ValidateFoundAt`

Comparte entre editor y Normalize el rechazo de fecha vacía y futura. Conserva el minuto de tolerancia previo entre relojes; acepta hallazgos pasados sin imponer un plazo retroactivo nuevo. El servicio ya llama a Normalize con su reloj antes de persistir, por lo que también protege el guardado. No se cambia la conversión local/UTC ni la base de datos.

### Validación

30/30 pruebas entre PropertyEditorTests (10 casos nuevos), LostPropertyRulesTests, LostPropertyTests y AppDatePickerTests. Cubren fecha vacía/futura, tolerancia, controles compartidos, preservación/validación de partes de fecha/hora, campos inválidos, doble envío, rechazo/reintento y cambio de lugar que limpia el vínculo. Chromium: diez combinaciones de ancho/tema (320–1440 px), popup de 320 px, edición, Ahora, plazo, alto valor, contacto, foto válida/inválida/eliminada y reintento. Capturas inspeccionadas; callbacks en memoria, sin SQL ni fotos persistidas. Evidencia temporal `aurastay-property-modal-qa`; vista local en el puerto 5190.

## Folio al escanear · 29 de diciembre de 2026

### `PropertyFolio.cs`

`OP-` y de cuatro a ocho números. Lo tecleado pasa a mayúsculas; «Buscar» se enciende con el folio completo, y solo se marca en rojo lo que ya no puede acabar en un folio válido.
