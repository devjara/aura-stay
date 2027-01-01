# Propiedad y configuración · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/properties.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### `PropertySummaryCard.razor`: simulador vivo

Componente presentacional con `Draft`, `HasUnsavedChanges`, `OnCopyUrl` y
`UrlCopyFeedback`. La página realiza la copia con `IJSRuntime`; el componente
no consulta servicios ni publica un sitio. La URL ilustrativa tiene la forma
`https://aurastay.com/{slug}`. Plantillas e idioma siguen teniendo el alcance
de persistencia existente, aunque sus cambios se previsualizan localmente.

La miniatura usa clases para las cuatro plantillas existentes, sin cambiar
sus claves. WhatsApp se muestra con el switch encendido, aun con un número
pendiente, y se oculta con transición al apagarlo. El número mexicano de doce
dígitos se agrupa para su lectura. Los estados se acompañan de texto e iconos.

La línea operativa usa posiciones porcentuales respecto a 1440 minutos. Una
ventana positiva menor de 120 minutos se advierte en ámbar; horarios iguales
o invertidos muestran el aviso y el tramo de conflicto, sin bloquear el guardado.

`PropertyPreviewQuote.Create` llama a `BookingQuoteEngine.Quote` con tarifa
constante de 2,000, sin reglas de temporada, cupones ni extras. La duración es
3 noches o el mínimo configurado. Se aplica la política real, incluso si el
escenario corto alcanza el mínimo para descuento. Impuesto sobre base neta,
anticipo redondeado y saldo por diferencia conservan los centavos. Se calcula
una vez por renderizado. La moneda seleccionada cambia solo el formato.

CSS nativo `.property-live`, iconos Remix y utilidades Vyzor. En escritorio,
`position: sticky; top: 1rem` y altura máxima del viewport con desplazamiento
interno; por debajo de 1200 px vuelve al flujo normal. Animaciones desactivadas
con `prefers-reduced-motion`. El detalle de reglas es un `details` nativo.

### `Properties.razor`: edición inmediata

Nombre activa `TextField.UpdateOnInput`. Slug conserva el guion final al escribir
y lo normaliza al salir. Porcentajes, horarios y WhatsApp actualizan en `input`;
se mantienen las normalizaciones existentes al cambiar de campo. La duración
mínima acepta estados de escritura intermedios sin forzar el foco a otro nodo;
al salir conserva el límite 2–365. `IsDirty` sigue controlando estado y guardado.
Se conservan la ruta `/hospitality/properties`, permisos, servicio de guardado,
invalidación de políticas de Reservas y enlace al motor.

Verificación: Chromium a 1440, 1280, 768, 390 y 320 px sin desbordamiento ni errores
JavaScript en Propiedad; teclado, copia real al portapapeles, cuatro plantillas,
monedas, escritura de nombres con espacios y duración de dos dígitos, cálculos,
WhatsApp, ventanas de limpieza, descarte y temas claro/oscuro. Sin guardar ajustes.
`PropertyPreviewQuoteTests` cubre importes, mínimo de descuento, desactivación,
anticipo 0/100 y con centavos, máximos válidos y ausencia de conversión de moneda.

### [`Features/Hospitality/Properties/Models/PropertySettings.cs`](../../../src/AuraStay.Web/Features/Hospitality/Properties/Models/PropertySettings.cs)

#### `PropertySettings`


Una sola fila de `core.Properties`: la de la sesión. No hay lista ni alta ni borrado, porque dar de alta una propiedad no es configurarla —es montar un hotel nuevo, con su semilla, sus usuarios y su piel pública— y mezclarlo aquí convertiría la pantalla de ajustes en el sitio desde el que se puede borrar el negocio.

**No todos estos campos hacen algo todavía**, y la pantalla lo dice en voz alta en vez de fingir. Un ajuste que se guarda y no cambia nada es peor que un ajuste que no existe: el día que alguien suba el impuesto y no pase nada, dejará de confiar en los que sí funcionan. Qué está conectado y qué no lo contesta `AppliedFields`.

#### `PropertySettings.Name`

#### `PropertySettings.CheckInTime`

#### `PropertySettings.WhatsAppEnabled`

#### `PropertySettings.TaxRate`

#### `PropertySettings.HasTurnoverWindow`


Con el horario normal —salida 12:00, entrada 15:00— hay tres horas para limpiar. Si la entrada se adelanta por delante de la salida, quien llega se cruza con quien se va: el inventario sigue cuadrando, porque las medias celdas del tape chart cuentan noches y no horas, pero recepción se queda sin ventana. La pantalla lo avisa y **no** lo impide: es una decisión del hotel, no un dato inválido.

#### `PropertySettings.WhatsAppLink`


Se exige que tenga dígitos suficientes para ser un número internacional. Un switch encendido con el campo a medio teclear produciría un enlace roto en las cuatro pieles públicas, que es donde nadie lo vería fallar.

#### `AppliedFields`


Esto no es documentación: lo lee la pantalla para marcar cada bloque. El motivo es el de siempre en este proyecto —un control que no cambia nada parece un fallo—, y aquí la trampa es peor que un botón muerto, porque el valor **sí** se guarda. Quien suba el impuesto y vea que las reservas cambian supondrá, con razón, que cambiar el idioma también hace algo.

La lista se mantiene a mano y **hay un test que la ata al código**: si alguien conecta la moneda y no actualiza esto, la pantalla seguirá diciendo que no está conectada.

#### `AppliedFields.CurrencyState`


`Money.Culture` sigue fijado a `es-MX`, así que poner EUR guarda el código y deja los importes pintados como pesos. Es el pendiente de multi-moneda del CMS.

#### `AppliedFields.LanguageState` · 26 de diciembre de 2026

Parcial: el idioma del alojamiento decide los correos al huésped cuando la reserva no tiene el suyo. El panel sigue en español. Se añadieron francés y alemán.

#### `PropertyThemes`


Un `select` cerrado y no texto libre: el `ThemeKey` elige qué sitio se sirve, y una errata ahí no da un error —da una propiedad que no resuelve a ninguna piel—. La columna admite 50 caracteres, pero los valores válidos son estos cuatro.

### [`Features/Hospitality/Properties/Properties.razor`](../../../src/AuraStay.Web/Features/Hospitality/Properties/Properties.razor)

En `<PageTitle>Propiedad · AuraStay</PageTitle>`:

Vista de Propiedad (Features/Hospitality/Properties).

Novena vista del módulo, y la primera que no administra una lista: es la
única fila de core.Properties, la de la sesión. Por eso no hay tabla, ni
filtros, ni KPIs —no hay nada que contar— y el formulario es la pantalla
entera, en dos columnas: 60% los campos, 40% el resumen de cómo queda.

Lo que esta pantalla cierra es un pendiente concreto: el impuesto, el
anticipo y el horario de la casa ya los leía el código de core.Properties,
pero no había ningún sitio donde cambiarlos salvo SQL a mano. El motor de
precios los dejaba tocar «solo para esa simulación» y lo decía en voz alta,
justo porque esta pantalla no existía.

Igual que en las otras vistas, esta página es el único punto que habla con
el servicio y el resumen es presentacional.

En `<div class="card custom-card">`:

Sin propiedad en la sesión no se inventan valores por defecto: se
enseñarían dentro de un formulario, y guardarlos escribiría un dato
inventado encima del real.

En `<select id="pr-currency" class="form-select" value="@_form.Currency"`:

La variable NO se puede llamar `code`: en
`value="@code"` Razor lo lee como la directiva
@code y rompe el fichero entero con tres
errores que señalan a otra parte. Misma familia
que el `P@Priority` de la pill de prioridad.

En `<div class="col-12">`:

Los tres de arriba se guardan y todavía no los lee
nadie. Se dice aquí, pegado a los campos, además de
en el resumen: quien los cambia está mirando esto,
no la columna de al lado.

En `<span class="text-muted fs-11">`:

Solo dígitos y con el código de país delante: el
formato que wa.me exige. Guardar «+52 55 1234
5678» daría un enlace roto en las cuatro pieles,
que es donde nadie lo vería fallar.

En `<div class="page-header-breadcrumb mb-3">`:

Start::page-header

En `<div class="card custom-card">`:

Identidad

En `<div class="card custom-card mt-3">`:

Operación

En `<div class="card custom-card mt-3">`:

Contacto

En `private bool IsDirty => _saved is { } saved && _form is { } form && !form.Matches(saved);`:

Se compara el formulario entero contra lo guardado en vez de levantar una bandera en cada `@onchange`: así, teclear un 17 y volver a dejar el 16 apaga el botón, que es lo honesto. Con una bandera, la pantalla seguiría ofreciendo guardar algo que ya no cambia nada.

En `private bool _canEdit;`:

Solo para no ofrecer lo que va a fallar: el servicio lo vuelve a comprobar al guardar.

En `private int _numberGeneration;`:

Sin esto el recorte de `ClampPercent` se nota en el modelo pero no en la pantalla: si el valor recortado coincide con el que ya había —modelo en 0 y alguien teclea `-1`, o modelo en 100 y teclea `99999`— Blazor no ve cambio en el atributo y deja la caja con lo escrito. Queda un campo que enseña un número que el formulario no tiene, y que al guardar manda otro.  Sube **siempre** y no solo cuando hubo corrección, a propósito: es la misma decisión que `SettleOccupancy` en el modal de alta. Comparar el texto tecleado con el valor resultante obliga a adivinar formatos —«16,0» y «16» son el mismo número— y repintar en la salida del campo no cuesta nada ni interrumpe la escritura.

En `private void OnWhatsAppNumberChanged(ChangeEventArgs e) =>`:

Se recorta al teclear y no al guardar porque el campo es el que enseña el formato que `wa.me` necesita: pegar «+52 55 1234 5678» y verlo quedar en `525512345678` explica la regla sin un párrafo.

En `private void OnLongStayPercentChanged(ChangeEventArgs e)`:

La columna es `decimal(5,2)`, así que tres dígitos enteros la desbordan. Se recorta en vez de rechazarse para que un 1600 tecleado de más no deje el campo en un estado que el servicio luego niegue sin que se vea por qué.

En `private static string Slugify(string? raw)`:

Quita los acentos por descomposición Unicode en vez de con una tabla de reemplazos: «Cabañas» tiene que dar `cabanas`, y una tabla escrita a mano se queda corta en cuanto aparece una diéresis o una cedilla. La eñe se descompone en `n` + tilde, y la tilde es una marca sin espaciado, que es justo lo que se descarta.

En `builder.Append('-');`:

Un solo guion por tanda de separadores, y ninguno al principio.

En `return slug.Length <= 100 ? slug : slug[..100].TrimEnd('-');`:

El recorte va después del trim y vuelve a recortar: cortar a 100
puede dejar un guion suelto al final, y «aura-cabanas-» no es el
mismo identificador que el que se tecleó.

En `Bookings.InvalidatePolicy();`:

El impuesto, la moneda y el horario los cachea BookingService una
vez por circuito. Sin esto, cambiarlos aquí y volver a Reservaciones
en la misma sesión seguiría cotizando con los valores viejos hasta
cerrar el navegador, y no habría ningún error que lo delatara.

En `private static string Describe(PropertySettings s) =>`:

Se repiten las cuatro cifras que cambian dinero y operación en vez de un «guardado» a secas: es el acuse de que lo que se tecleó es lo que quedó, y el campo que se cambió por error se ve aquí y no en la siguiente reserva.

En `private async Task PreviewCodesAsync()`:

Si no se puede leer el siguiente código, se avisa en la vista previa y el resto de la pantalla sigue: se puede guardar igual. Va con `LatestLoad` porque se pide en cada tecla.

### [`Features/Hospitality/Properties/BookingCodeFields.razor`](../../../src/AuraStay.Web/Features/Hospitality/Properties/BookingCodeFields.razor)

El bloque «Código de reserva» de Identidad. El campo usa `@bind:get`/`@bind:set` y no `value` con `@oninput`: al quitar un signo el valor puede quedar igual que antes, y sin el enlace Blazor no repintaría el campo.

### [`Features/Hospitality/Properties/WebsiteFields.razor`](../../../src/AuraStay.Web/Features/Hospitality/Properties/WebsiteFields.razor)

Quién hace la web del negocio. La elección no es una columna: es la fila
`use:cms` de `core.PropertyModules`, la misma que usan los demás módulos que se
marcan como «No se usa». Así la respetan el menú, las rutas y las fichas sin
código propio. `cms` a secas es el contrato y solo lo cambia SuperAdmin.

- **Solo apaga el CMS**, por decisión del negocio del 26 de diciembre de 2026.
  «Publicar en la web» de Agenda y Apariencia no cambian.
- **`WebsiteUrl` y `ThemeKey` se conservan** al cambiar de opción.
- **La dirección** se valida en `OwnWebsite.Problem`: solo http o https, porque la
  vista previa la abre como enlace.
- **El menú** se arma al abrir el circuito: el cambio se ve al recargar.

### [`Features/Hospitality/Properties/PropertySummaryCard.razor`](../../../src/AuraStay.Web/Features/Hospitality/Properties/PropertySummaryCard.razor)

El simulador vivo del 8 de diciembre sustituye el resumen y el ejemplo estático
anteriores. Su contrato, cálculos y estados están documentados al principio
de esta página. La ventana sin limpieza sigue siendo una advertencia operativa,
no una prohibición para guardar la política del alojamiento.

### [`Features/Hospitality/Properties/Services/PropertyService.cs`](../../../src/AuraStay.Web/Features/Hospitality/Properties/Services/PropertyService.cs)

#### `PropertyService`


**El aislamiento tampoco está aquí**, pero por un motivo distinto al de las otras pantallas: `core.Properties` es la raíz del aislamiento, no una tabla aislada por él, así que no lleva filtro global. Lo que acota la lectura es `ITenantContext.PropertyId`, que se nombra explícitamente en las dos consultas de este archivo. Sin propiedad en la sesión no se lee ni se escribe nada: un SuperAdmin tendría que elegir cuál, y esa pantalla no existe todavía.

No hay alta ni borrado a propósito. Crear una propiedad es montar un hotel entero —semilla, usuarios, unidades, piel pública— y no un formulario de ajustes; dejarlo aquí pondría el botón de borrar el negocio al lado del de cambiar la hora de salida.

#### `PropertyService.AccessAsync()`


**Devuelve:** `CanEdit`: guardar ajustes (Propiedad · editar). `CanEditDiscount`: además, el descuento por estancia larga (Tarifas · editar), que es precio.

#### `PropertyService.GetAsync()`


Devuelve `null` en vez de inventar valores por defecto. Es lo contrario de lo que hace `BookingService`, y a propósito: allí un impuesto supuesto deja la pantalla funcionando con un aviso en el log, mientras que aquí los valores por defecto se enseñarían **dentro de un formulario**, y guardarlos escribiría un dato inventado encima del real.

En `Currency = row.DefaultCurrency.Trim(),`:

La columna es CHAR(3)/CHAR(2) de longitud fija, así que SQL
Server devuelve el valor rellenado con espacios si alguna vez se
escribió corto. Se recortan aquí y no en la vista: un "MX " no
casaría con ninguna opción del select y el desplegable saldría
en blanco sin decir por qué.

#### `PropertyService.SaveAsync()`


**Lo que se guarda aquí cambia dinero en las reservas siguientes** —el impuesto y el anticipo— pero **no** toca las ya escritas: `core.Bookings` guarda su propio `TaxAmount` y su `TotalAmount`, que son el importe que se cobró. Es la misma razón por la que un extra vendido conserva su `UnitPriceSnapshot`.

Con el horario pasa lo mismo al revés, y también es lo correcto: las reservas vivas que **no** pactaron hora se mueven con la política nueva, porque heredan la de la casa, y las que sí la pactaron se quedan como están. Esa distinción es justo para lo que `Bookings.CheckInTime` es anulable.

En `var slugTaken = await _db.Properties`:

El slug es único en la base. Se mira antes para dar una frase en vez
de una violación de índice, y se vuelve a mirar al capturar el fallo
de la base: entre el SELECT y el UPDATE cabe otro usuario.

En `var (canEdit, canEditDiscount) = await AccessAsync();`:

Se comprueba aquí y no solo en la pantalla: el formulario apagado no
impide que alguien mande el circuito con otros valores.

En `row.WhatsAppNumber = string.IsNullOrWhiteSpace(draft.WhatsAppNumber)`:

Un switch apagado no borra el número. Volver a encenderlo tendría
que obligar a teclearlo otra vez, y lo normal es apagarlo una
temporada, no cambiar de teléfono.

En `if (taxChanged)`:

Estos dos se registran aparte porque cambian lo que se cobra y lo
que recepción le dice al huésped por teléfono. Si mañana una reserva
sale con otro impuesto, esta línea del log es la que lo explica.

#### `PropertyService.Validate()`


Los topes repiten los de la tabla a propósito: `Name` son 150 caracteres, `Slug` 100, `ThemeKey` 50 y los dos porcentajes son `decimal(5,2)`, que no admite tres dígitos enteros. Llegar a la base para que los rechace daría un error ilegible en vez de una frase.

En `if (draft.WhatsAppEnabled && !IsUsableWhatsApp(draft.WhatsAppNumber))`:

El switch encendido sin número deja a las cuatro pieles públicas con
un botón de WhatsApp que no lleva a ningún sitio, y ahí no hay nadie
mirando el log.

En `if (BookingCodeFormat.Problem(draft.BookingCodes.Letters)`:

Cambiar la nomenclatura solo afecta a las altas siguientes. Las reservas que ya existen conservan su código, porque el huésped ya lo tiene en su correo.

#### `PropertyDraft`


No lleva `Id` ni `IsActive`. El identificador sale de la sesión, no del formulario —si viniera del cliente, esta pantalla sería la forma de editar la propiedad de otro hotel—, y desactivar la propiedad entera apagaría el panel desde dentro.

### [`Features/Hospitality/Properties/_Imports.razor`](../../../src/AuraStay.Web/Features/Hospitality/Properties/_Imports.razor)

En `@using AuraStay.Web.Features.Hospitality.Bookings.Models`:

Money vive en Reservaciones, que es su dueño.

## Pruebas

### [`tests/Properties/PropertyBookingCodeSqlTests.cs`](../../../tests/AuraStay.Tests/Properties/PropertyBookingCodeSqlTests.cs)

Que la nomenclatura se guarda, que el servidor rechaza letras que no sirven y que la base no admite importes negativos ni letras fuera de formato.

### [`tests/Properties/PropertySettingsTests.cs`](../../../tests/AuraStay.Tests/Properties/PropertySettingsTests.cs)

#### `PropertySettingsTests.Tax_is_stored_as_a_percentage_and_used_as_a_factor()`


Es la confusión que más caro sale de este formulario: guardar el factor en vez del porcentaje cobraría un 0,16 % de impuesto y nadie lo notaría hasta cuadrar caja. `BookingService` divide entre 100 al leer, y esta propiedad hace lo mismo para el resumen.

#### `PropertySettingsTests.Check_out_before_check_in_leaves_a_housekeeping_window()`

#### `PropertySettingsTests.Check_in_before_check_out_is_detected_as_no_window()`


No es un dato inválido —el hotel puede querer eso— pero es la clase de cosa que se teclea al revés sin notarlo, y el único sitio donde se ve es leyendo las dos horas juntas. Por eso la pantalla lo avisa.

#### `PropertySettingsTests.The_whatsapp_link_comes_from_the_stored_number()`

#### `PropertySettingsTests.Switched_off_there_is_no_link_even_if_the_number_remains()`


El switch no borra el número a propósito: lo normal es apagar el concierge una temporada, no cambiar de teléfono. Lo que no puede pasar es que el enlace siga saliendo.

#### `PropertySettingsTests.An_incomplete_number_produces_no_link()`


Un `wa.me/521` fallaría en las cuatro pieles públicas, que es donde nadie lo vería fallar.

#### `PropertySettingsTests.The_four_skins_in_the_spec_are_valid()`


El `ThemeKey` decide qué sitio público se sirve. Una errata no da un error: da una propiedad que no resuelve a ninguna piel, y eso solo se ve cuando el sitio no carga.

#### `PropertySettingsTests.An_unknown_skin_is_rendered_as_is_instead_of_blank()`

En `Assert.Equal("piel-vieja", PropertyThemes.LabelFor("piel-vieja"));`:

Si la base trae un valor viejo, el selector tiene que enseñar algo
antes que un hueco: un desplegable vacío no dice qué hay guardado.

#### `PropertySettingsTests.The_codes_fit_their_columns_exactly()`


`DefaultCurrency` es `CHAR(3)` y `DefaultLanguage` es `CHAR(2)`. Un código más largo se truncaría en la base, y uno más corto volvería rellenado con espacios y no casaría con ninguna opción del desplegable.

#### `PropertySettingsTests.What_the_panel_uses_is_marked_as_in_use()`


**Este test es el que mantiene honesta a la pantalla.** El impuesto, el anticipo, el horario y el switch de WhatsApp los lee `BookingService` de verdad; si alguien los desconectara sin tocar esta lista, el resumen seguiría prometiendo que funcionan.

#### `PropertySettingsTests.What_does_nothing_yet_is_not_advertised_as_in_use()`


El día que se conecten —localización, pieles públicas, multi-moneda— esta prueba falla, y falla a propósito: es el recordatorio de que la pantalla sigue diciendo que no funcionan.

En `Assert.Equal(AppliedFields.Partial, AppliedFields.CurrencyState);`:

La moneda viaja en el modelo de la reserva pero no cambia el
formato, que sigue fijado a es-MX en Money.Culture.

## Impuesto de hospedaje · 30 de diciembre de 2026

**Desde el 31 de diciembre de 2026 se cambia en Facturación › Datos › Impuestos**; aquí solo se enseña. Ver «Impuestos del negocio» en [invoicing.md](invoicing.md).

Lo decide cada negocio, porque depende de su país y su estado. `Property.LodgingTaxMode` y `LodgingTaxPercent`:

- **No lo cobro** (`none`): porcentaje 0.
- **Ya va dentro del precio** (`included`): el huésped paga lo mismo; se separa en la factura.
- **Se suma al precio** (`added`): aparece como línea propia en la cotización, la reserva y el simulador.

Es un porcentaje. Un cobro fijo por noche o por persona, como el de algunos municipios, no está hecho. Los eventos privados tampoco lo suman: llevan un solo impuesto que se escribe en cada uno. Migración `LodgingTax`, que deja a todos en «No lo cobro».
