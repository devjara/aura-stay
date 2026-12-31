# Common/Ui · notas técnicas

Notas técnicas del código.

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Common/Ui/Kpis/`](../../../src/AuraStay.Web/Common/Ui/Kpis/) · tarjetas de indicadores · 16 de diciembre de 2026

Todas las tarjetas iniciales del panel salen de aquí: Reservas, Reglas de tarifa,
Motor de precios, Unidades, Cupones, Servicios premium, Bloqueos manuales, Insumos,
Pagos, Cajas de hoy, Sincronización iCal, KPI y Reportes, Atención al huésped,
Catálogo de servicios, Agenda del resort, Solicitudes de eventos, Restaurantes y
menús, Reservas de mesa, Guardaequipaje, Objetos perdidos, Notificaciones,
Dispositivos y Usuarios y roles.

**Iconos:** la fuente de Tabler que se carga (`assets/css/icons.css`) es un
subconjunto, y un icono que no está se pinta vacío sin dar error. Antes de usar
uno nuevo hay que buscar su clase en ese archivo (`grep -c "\.ti-nombre:"`).
El 16 de diciembre de 2026 se cambiaron los que faltaban:

| Faltaba | Se usa ahora |
|---|---|
| `ti-users-group` | `ti-users` |
| `ti-tools-kitchen-3` | `ti-chef-hat` |
| `ti-file-type-pdf` | `ti-file-text` |
| `ti-calendar-week` | `ti-calendar-stats` |
| `ti-restore` | `ti-arrow-back-up` |
| `ti-building-off` | `ti-building` |
| `ti-binoculars` | `ti-eye` |
| `ti-desk` | `ti-table` |

Los dos últimos viven en `StayUnit.AmenityIcons`, que es código C#: la búsqueda
también tiene que mirar los `.cs`, no solo los `.razor`. El diseño es la v3 aprobada por el usuario
(maqueta en claude.ai, «Tarjetas KPI»). Sustituye a la antigua paleta
`.tariff-kpi` y a los `*-kpi` de cada pantalla, que se borraron.
`.tariff-icon` sigue vivo porque lo usan los modales de Extras y del motor de precios.

**La regla de color: cada color dice una sola cosa.**

- **Por defecto, la tarjeta está tranquila**: es blanca, y el tono solo pinta la
  ficha del icono, las barras y los puntos.
- **`Attention`** tiñe la tarjeta con su tono y cambia el periodo por una pastilla
  («Revisar», «Reponer»). Solo se usa cuando hay algo que resolver: fallidos,
  faltante de caja, stock bajo o mensajes sin leer.
- **`KpiTone.Neutral`** apaga la cifra a gris. Se usa cuando el valor es cero o no
  hay datos. Así un cero no se lee como una buena noticia.
- **Tonos**: los pastel del panel de inicio (`primary`, `info`, `success`,
  `warning`, `danger`, `neutral`, `purple`, `orange`), con la tinta más clara en
  el tema oscuro. Los define `KpiCard.razor.css`.

**Estructura fija:**

- arriba, icono, etiqueta y periodo (o la pastilla de atención);
- la cifra, con el `$` o el `%` más chicos (`Split`) y un `Suffix` opcional
  («de 8», «min»);
- al pie, una o varias de estas piezas, en este orden:
  - `Meter` (con `Target` opcional);
  - `Segments` (barra repartida con leyenda);
  - `Details` (dos o tres filas);
  - `Caption` con `Trend`;
  - `Action`.

`KpiGrid` reparte las tarjetas con `auto-fit` y 16 px de separación: nunca van
pegadas. Pasan a una columna por debajo de 576 px.

**Detalles:**

- El `Meter` se recorta a 0–100.
- En el tiempo de respuesta no se pone meta, porque ahí menos es mejor y no hay
  ninguna meta acordada. No se inventa una.
- `Action` solo se usa si la página de destino ya filtra lo que la tarjeta
  señala. Hoy ninguna lo usa.
- La etiqueta de cada tarjeta es un `h2`. La rejilla es una `section` con
  `aria-label`.
- Las pruebas están en `tests/AuraStay.Tests/Common/KpiCardRenderingTests.cs`.

### Tamaño compartido de acciones · 15 de diciembre de 2026

Por petición del usuario, los botones de Reglas de tarifa son la referencia para todas las vistas del panel. `aurastay.css` define en `.page` los tokens `--action-font-size`, `--action-padding-block`, `--action-padding-inline` y `--action-min-height`: 13 px, 8 px, 22 px y 37.5 px respectivamente con raíz de 16 px. `.btn-sm`, `.btn-lg` y los grupos heredan el mismo tamaño; los botones de icono y las flechas de menú dividido conservan una caja cuadrada de la misma altura. El radio sigue dependiendo de la marca.

Las propiedades de tamaño usan `!important` porque las utilidades del tema y los estilos de CMS antes imponían tamaños distintos. No se alteran colores, estados, permisos ni manejadores. Los días de calendario, chips, pestañas y cierres mantienen su control específico. Las cabeceras con breadcrumb envuelven sus acciones en móvil; `RowActions` también permite varias líneas. El tamaño es mínimo para admitir etiquetas que requieran más de una línea.

### `Carousel/CardSlider.razor`

- Fila de tarjetas: caben cuatro y con más se desliza, con el dedo o con flechas. Las flechas solo salen si sobra contenido, así que en una pantalla angosta aparecen antes.
- El script mira tamaño y número de tarjetas; la pantalla no le avisa de nada.

### `Forms/AppDatePicker.razor` y `AppDatePicker.razor.js`

- Calendario compartido de AuraStay con Flatpickr en español, entrada visible de solo lectura y formato de presentación local. `Min` y `Max` se aplican al selector y a `SelectAsync`; `MonthOnly` conserva el selector mensual de Disponibilidad.
- `Disabled` es opcional y vale falso por defecto. Deshabilita la entrada original y la visible, cierra el calendario y descarta callbacks de selección; los consumidores existentes conservan su comportamiento.
- `OpenAsync` enfoca la entrada visible y abre el calendario mediante el módulo del componente. No actúa cuando está deshabilitado, eliminado o aún sin inicializar. Propinas lo usa desde «Consultar otro día».
- `Value` admite vacío: se ve `Placeholder` y la pantalla decide si es obligatorio. `Invalid` marca el campo en rojo; el mensaje lo pone la pantalla debajo.
- `Inline` deja el calendario abierto dentro de la pantalla, sin campo. Las flechas del teclado recorren los días. `ClosedDays` tacha días de la semana enteros; `SelectAsync` también los rechaza. Si la fecha puesta cae en uno, `Invalid` la pinta en rojo. Lo usa «Nueva reserva de mesa».
- `OnClear` muestra el botón para quitar una fecha opcional. Sin él, una fecha ya elegida solo se puede cambiar.
- Dentro de un `AppDialog` el calendario se cuelga del propio `<dialog>` y se coloca con `position: fixed`: colgado del `body` quedaría detrás de la ventana y sin poder tocarse. Escape cierra primero el calendario y el siguiente, la ventana.
- Si `Min` y `Max` coinciden, el popup recibe `aurastay-date-single-day`: el tema atenúa los demás días y les quita interacción de puntero. Propinas usa este modo operativo y abre desde «Ver día del servicio». Los demás calendarios conservan sus propios límites.

### `Common/Ui/Forms/CodeField.razor`: `UpdateOnInput`

El parámetro opcional `UpdateOnInput` permite publicar el valor saneado mientras
se escribe, además de al salir del campo. Nueva reserva lo activa para bloquear
el alta inmediatamente ante un cupón inválido. Por omisión permanece en falso,
conservando el comportamiento de los otros campos de códigos.

### `Common/Ui/Forms/CurrencyInput.razor`

Campo monetario sobre `InputBase<decimal>`: edita texto con teclado decimal y
aplica formato `es-MX` con símbolo, miles y dos decimales al confirmar el cambio
(al salir del campo). Mantiene el valor decimal para el formulario y participa
en la validación de `EditForm`, sin convertir importes a punto flotante.

Admite números sin formato o moneda con agrupación válida, como `3500`,
`3,500.75` y `$3,500.75`. Rechaza agrupaciones ambiguas como `3,5`, notación
exponencial, texto, vacío y más de dos decimales. Una entrada inválida conserva
lo escrito para corregir y no sustituye el último valor válido del modelo.
Los límites de negocio corresponden a las validaciones del modelo consumidor.

`InputValueChanged` es un callback opcional con el importe decimal provisional
o `null` cuando el texto no se puede interpretar. Usa el mismo parser del campo
y se notifica al escribir, sin aplicar formato ni actualizar `Value` hasta el
cambio confirmado. Reglas de tarifa lo usa para deshabilitar crear/guardar de
inmediato si el importe es inválido o está fuera de rango. Los consumidores que
no lo suscriben conservan el comportamiento de confirmar al salir del campo.

Se usa en el importe de «Registrar pago» de `BookingDetailPanel`. Las pruebas
`CurrencyInputTests` verifican conversión, rechazo y edición repetida con centavos.

También se usa en «Tarifa por noche» de `RateRuleModal`, conservando MXN y
la validación de rango del borrador. El símbolo se muestra una sola vez dentro
del campo; el resumen continúa usando el mismo importe decimal con centavos.

`AddonModal` lo usa con rango 0–1,000,000: a diferencia de la tarifa por noche,
el cero es válido porque representa un servicio de cortesía. Usa el callback
provisional para bloquear entradas inválidas sin cambiar el formato al escribir.

`CurrencyInput.razor.js` también impide el signo negativo al teclear, pegar o
arrastrar texto. Rechaza el pegado completo de un importe negativo, sin quitar
el signo y convertirlo en un cobro positivo. Un evento `input` que introduzca
un negativo restaura el último texto permitido. El parser del servidor sigue
rechazando negativos aunque no se ejecute JavaScript. Los listeners se retiran
al desmontar el campo.

### [`Common/Ui/Actions/RowAction.cs`](../../../src/AuraStay.Web/Common/Ui/Actions/RowAction.cs)

#### `RowAction`


**Parámetro `Label`:** El texto junto al icono: una o dos palabras.

**Parámetro `Icon`:** Clase completa del icono (`ti ti-pencil`, `ri-edit-line`).

**Parámetro `Tone`:** Decide el color.

**Parámetro `OnClick`:** Lo que hace.

**Parámetro `Disabled`:** Se ve, pero no se puede pulsar.

**Parámetro `Hint`:** Por qué está desactivada, o un matiz que no cabe en el texto.

**Parámetro `AriaLabel`:** Etiqueta para lectores de pantalla, con el nombre de la fila.

#### `RowAction.Color()`

En `_ => "dark",`:

No `secondary`: en Vyzor es rosa y se confunde con el rojo de
Eliminar. `dark` es el gris del tema y se invierte en modo oscuro.

#### `RowAction.ButtonClass()`


Utilidad es la excepción: `btn-dark-light` en Vyzor casi no tiene fondo y el botón se leía como texto suelto. `btn-light` es el gris sólido.

### [`Common/Ui/Actions/RowActions.razor`](../../../src/AuraStay.Web/Common/Ui/Actions/RowActions.razor)

En `@if (Visible.Count == 0)`:

Las acciones de una fila, iguales en todas las tablas del panel.
Toda acción es icono + texto + color de su tono: un icono solo obliga a
pasar el puntero por encima para saber qué hace. Hasta tres van como
botones y se pulsan de un clic. A partir de cuatro ya no caben en la
columna y van todas a un menú de tres puntos, con el mismo icono, texto y
color. Por eso las etiquetas son de una o dos palabras («Duplicar»,
«Devolver»), y el matiz largo va en `Hint`, que sale como tooltip.

En teléfono y tableta, en vertical y en horizontal, todas van al menú aunque
sea una sola (desde el 23 de diciembre de 2026). Lo decide `RowActions.razor.css`
por debajo de 1200 px, y hasta 1400 px si la pantalla es táctil (un iPad Pro
horizontal mide 1366). Se pintan las dos formas y el CSS esconde una. Una
tarjeta con acciones usa este componente, no botones sueltos. `Href` es para
la acción que solo abre un documento en otra pestaña.

El menú usa `strategy: fixed`: dentro de `.table-responsive`, que recorta
lo que se sale, el menú de la última fila quedaba cortado.

En `private IReadOnlyList<RowAction> Visible => Actions.OfType<RowAction>().ToArray();`:

Se aceptan nulos para poder escribir `cond ? new(...) : null` en la
lista sin un `if` alrededor de cada acción condicional.

### [`Common/Ui/Actions/_Imports.razor`](../../../src/AuraStay.Web/Common/Ui/Actions/_Imports.razor)

En `@using Microsoft.AspNetCore.Components`:

Las carpetas fuera de Components/ no heredan su _Imports, así que los
usings del framework hay que repetirlos aquí. Sin
Microsoft.AspNetCore.Components.Web, Razor no reconoce @@onclick como
directiva y lo escribe como un atributo HTML literal, sin avisar: los
botones de RowActions se pintaban y no hacían nada.

### [`Common/Ui/Empty/`](../../../src/AuraStay.Web/Common/Ui/Empty/) · vistas sin contenido · 23 de diciembre de 2026

#### `EmptyState`

- Va centrado en todo el ancho de lo que sustituye. Si comparte fila o cuadrícula, ocupa la fila entera (`grid-column: 1 / -1`), y las columnas que sin datos no sirven se quitan, como la lista y la carta de Servicio sin mesas.

La única forma de decir «aquí no hay nada» en el panel. La pantalla dice **por
qué** está vacía (`EmptyKind`) y el componente pone color, icono y botón:

| `EmptyKind` | Cuándo | Botón de serie |
|---|---|---|
| `FirstUse` | Nunca se ha creado nada | El que diga la pantalla |
| `NoMatches` | Hay datos, pero no con esos filtros | Limpiar filtros |
| `NoneInPeriod` | Esa fecha o periodo no tiene nada | Elegir otro día |
| `AllDone` | Que esté vacío es buena noticia | Ninguno |
| `LoadFailed` | La carga falló; se anuncia con `role="alert"` | No se usa directo: ver `LoadError` |
| `Notice` | Falta elegir algo o no hay acceso | Ninguno |

- **Fondo · 25 de diciembre de 2026:** el de la superficie (`--custom-white`), sin
  tinte por situación; el color queda en el dibujo, el icono y el botón. `Line` va
  transparente. Solo el inicio (`.dash`) conserva los fondos teñidos y el azul de
  «sin nada en el periodo», al final de `EmptyState.razor.css`. En su vista de
  Restaurante, «Requiere atención» y «Próximos 7 días» van también sin tinte
  (`.restaurant-support`), igual que los pedidos del detalle de la unidad
  (`.unit-orders`).
- **Tamaño (`EmptySize`):** `Page` si la lista entera está vacía, `Block` dentro
  de una tarjeta y `Line` para listas cortas y ventanas. `Line` nunca pinta la
  ilustración.
- **Sin `OnAction` ni `Href` no hay botón.** `Policy` lo esconde a quien no
  tiene ese permiso.
- **Las tablas no deciden el vacío:** reciben `Empty` y la pantalla lo escribe en
  `EmptyView`, porque es la que sabe si hay filtros y si existe algo fuera de ellos.
- **En una tabla con cabecera va debajo de `</table></div>`**, no en una fila: en
  una celda se centraría en el ancho desplazable y en el teléfono quedaría fuera.

#### `EmptyArt`

Un SVG por módulo en `wwwroot/assets/images/aurastay/empty/`. Se pinta con
`<use href="…#art">` y no con `<img>`: así hereda las variables `--empty-*` y
cambia de color en modo oscuro.

**Cuándo va:** siempre que de verdad no hay nada (`FirstUse`, `NoneInPeriod`,
`AllDone`) en tamaño `Page` o `Block`; lo vigila `EmptyStateTests`. El icono
queda para filtros, «elige algo» y sin acceso, salvo en Servicio: «Elige una mesa para atenderla» lleva `TableService` porque ocupa el centro de la pantalla. El «+» del dibujo solo aparece si
el botón crea algo (`data-create`, variable `--empty-badge`).

Un dibujo nuevo necesita `id="art"`, sus colores
en variables y su valor en el enumerado; lo vigila `EmptyStateTests`.

#### `LoadError` y `LoadFailure` · 26 de diciembre de 2026

La única forma de decir «esto no cargó». Maqueta aprobada:
https://claude.ai/artifact/4kaxPDHUVMw3KMF4XzH6PQ. La pantalla pone `What` («las
categorías») y `OnRetry`; el componente pone dibujo, texto y botones.

- **Se registra y se enseña a la vez.** `Log.ReportLoad(ex, "las categorías")`
  escribe el error y devuelve el `LoadFailure` que se pasa al aviso. El código
  corto de la pantalla es el mismo del log: se busca por él.
- **Qué texto llega a la pantalla.** Si el motivo lo escribió AuraStay
  (`InvalidOperationException` sin causa interna, lanzada desde nuestro código) se
  enseña y no lleva código. EF usa ese mismo tipo para los cortes de la base, con
  un mensaje técnico en inglés: ese sale solo con código.
- **Reintentar.** Mientras trabaja dice «Reintentando…» y no admite otro clic. Si
  vuelve a fallar, el texto cambia y sugiere avisar al administrador. Para que eso
  se vea, la pantalla **no quita el aviso al empezar a reintentar**: pone
  `_failure = null` al terminar bien, no al principio.
- **Tamaño.** `Page` si no cargó la pantalla, `Block` una parte y `Line` dentro de
  una ventana. `Line` no lleva dibujo ni código.
- **Nunca un vacío en su lugar.** Una lista vacía por un fallo no es una lista
  vacía: Bloqueos decía «Todo está a la venta» y Servicio «Aún no hay restaurantes».
- **`RetryHref`** cambia el botón por un enlace en las páginas sin interactividad
  (la carta pública y `/Error`), donde un `@onclick` no hace nada.
- Lo que una pantalla no atrapa lo recoge `SectionErrorBoundary`, con este mismo
  aviso. `LoadErrorTests` vigila que nadie use `EmptyKind.LoadFailed` por su cuenta.
- **Un SVG usado con `<use>` no hereda el `fill="none"` de su raíz:** cada trazo
  del dibujo necesita el suyo o sale relleno de negro.

#### `ActionFailures` · cuando falla una acción

`LoadError` es para lo que no cargó; esto, para guardar, cobrar, borrar. La pantalla
atrapa **cualquier** error y enseña `Log.ReportAction(ex)`:

```csharp
catch (Exception ex) when (ex is not OperationCanceledException) { _error = Log.ReportAction(ex); }
```

- **Por qué no basta `catch (InvalidOperationException ex)`.** EF envuelve en ese mismo
  tipo los cortes, los tiempos agotados y los interbloqueos de SQL Server, con un
  mensaje técnico en inglés que acababa en pantalla. Y lo que no era de ese tipo
  cerraba la ventana y se perdía lo escrito.
- **`IsExplained()`** dice si el mensaje lo escribió AuraStay para la persona. Va en el
  `when` cuando el tratamiento cambia según el motivo. Un motivo propio **no lleva
  causa interna**: se registra antes de lanzarlo.
- **Lo demás** sale con código, el mismo del log, y con un texto que no afirma que el
  cambio no se hizo: tras un tiempo agotado no se sabe.
- **El huésped no ve códigos:** el portal tiene sus propios textos.
- `ActionFailuresTests` revisa que ninguna pantalla atrape
  `InvalidOperationException` sin `when`, ni `Exception` sin nombrarla.

### [`Common/Ui/Skeletons/`](../../../src/AuraStay.Web/Common/Ui/Skeletons/) · cargas · 23 de diciembre de 2026

#### `Skeleton`

La única forma de decir «esto se está cargando» en una pantalla del panel. Usa
`placeholder` y `placeholder-wave` del template. La pantalla elige la forma
(`SkeletonShape`) que se parezca a lo que va a llegar y escribe en `Label` lo que
anuncia el lector de pantalla.

- **Lo que ya se sabe no se tapa.** Título, encabezados, filtros y pestañas se
  ven desde el principio. Por eso `SkeletonWave` envuelve solo lo gris: la onda es
  una máscara y apagaría también los textos.
- **Aparece a los 150 ms.** Una carga más rápida no llega a enseñar gris.
- **`Columns` lleva los mismos encabezados que la tabla real.** Al cambiar una
  columna hay que cambiar las dos; lo vigila `SkeletonTests`.
- **`Framed="false"`** cuando ya está dentro de una tarjeta.
- **`Kpis`** solo si las tarjetas de indicador llegan en la misma carga y todavía
  no se sabe cuáles son. Si la fila ya está pintada, se usa `KpiGrid.Loading`.
- **Los botones conservan `spinner-border-sm`** al guardar o subir. Un giro de
  página completa hace fallar `SkeletonTests`. El portal del huésped queda fuera.
- Con «reducir movimiento» no hay onda.

#### `KpiGrid.Loading`

Pasa en cascada a cada `KpiCard`: se ven el icono y el nombre, y la cifra y el
pie salen en gris, sin tono de atención. Antes se leía un cero falso. Solo cuenta
hasta la primera carga; al cambiar un filtro se quedan las cifras anteriores.

Una pantalla que consulta al abrir necesita su bandera (`_loading` o `_loaded`).
Sin ella enseña «Aún no hay…» antes de saberlo.

### [`Common/Ui/LatestLoad.cs`](../../../src/AuraStay.Web/Common/Ui/LatestLoad.cs) · 15 de diciembre de 2026

#### `LatestLoad`


Con un contexto de base por operación, dos cargas de la misma pantalla ya no chocan: corren las dos. La que se pidió primero puede terminar después y pintar datos de un filtro anterior encima de los buenos. `LatestLoad` numera las cargas y solo deja asignar a la última.

- **`RunAsync(cargar, aplicar)`** para una sola carga. Devuelve si la aplicó.
- **`RunAsync(ticket => ...)`** para varias cargas seguidas. Se mira `ticket.IsCurrent` antes de cada asignación, porque entre un `await` y otro puede haber llegado un filtro nuevo.
- **El error de una carga que ya no es la última se descarta**: nadie espera ya su resultado. El de la última sí llega a la pantalla, y de ahí al límite de errores.
- **El filtro se copia a una local al empezar** (`var filter = _filter;`), para que lo que se calcula después de cargar use el mismo filtro con que se cargó.

Lo usan Reservas, Disponibilidad, Cupones, Bloqueos, Tarifas, Reportes, Equipaje y Reservas de mesa. Unidades y Extras no lo necesitan: traen todo y filtran en memoria con el filtro vigente.

### [`Common/Ui/Debouncer.cs`](../../../src/AuraStay.Web/Common/Ui/Debouncer.cs)

#### `Debouncer`


Para los buscadores que filtran mientras se teclea. Sin esto, «Camila» son seis consultas de las que solo la última importa: las cinco primeras ya están obsoletas cuando vuelven, y en una lista de verdad son cinco viajes a la base por una respuesta que nadie llega a leer.

**Cada llamada cancela la anterior.** El reloj se reinicia en cada tecla, así que una persona escribiendo seguido dispara una sola vez, al parar. Es un «debounce», no un «throttle»: aquí interesa lo que acabó de escribir, no una muestra cada medio segundo.

**La acción no vuelve sola al circuito.** El retardo corre fuera del hilo de renderizado de Blazor, así que lo que se le pase tiene que envolverse en `InvokeAsync` o tocará el estado del componente desde donde no debe. Es responsabilidad de quien llama, no de esta clase, porque esta no conoce ningún componente.

Recibe un `TimeProvider` (por omisión `TimeProvider.System`) para que `DebouncerTests` use un reloj falso. Con el reloj real, `A_burst_of_keystrokes_runs_once` fallaba de vez en cuando en el runner de CI (9 de diciembre de 2026).

#### `Debouncer.DefaultDelay`


350 ms. Por debajo de 250 una mecanógrafa rápida sigue disparando entre palabra y palabra; por encima de 500 se nota el retraso y da la sensación de que el buscador no responde.

#### `Debouncer.OnError` · 15 de diciembre de 2026


La acción corre en una tarea que nadie espera (`_ = RunAsync(...)`). Antes, un error de la acción, como una consulta que falla al filtrar, se quedaba en esa tarea y se perdía: el buscador no hacía nada y no quedaba rastro. Ahora va a `OnError`. `TextField` lo conecta a `DispatchExceptionAsync`, que lo entrega a Blazor como si se hubiera lanzado en un evento del componente: queda en el log y lo recoge el `ErrorBoundary` que haya.

Solo se callan las cancelaciones propias (`when (cts.IsCancellationRequested)`), es decir, que llegó otra tecla. Una `OperationCanceledException` que lance la acción por su cuenta es un error más.

#### `Debouncer.FlushAsync()`


Para el Enter y para el botón de limpiar: quien pulsa Enter ya decidió, y hacerle esperar el retardo es el tipo de medio segundo que se nota.

#### `Debouncer.RunAsync()`

En `}`:

Llegó otra tecla antes de tiempo. Es el caso normal, no un fallo.

En `if (ReferenceEquals(_pending, cts))`:

Solo si sigue siendo el vigente: si ya lo sustituyó otro, ese
otro es el dueño de _pending y no se le puede quitar de debajo.

#### `Debouncer.Cancel()`

En `try`:

Puede estar ya desechado por su propio `finally` si se cruzaron:
cancelar algo que terminó es inofensivo, pero hay que atraparlo.

### [`Common/Ui/Forms/CodeField.razor`](../../../src/AuraStay.Web/Common/Ui/Forms/CodeField.razor)

En `<input @ref="Element"`:

Código alfanumérico en mayúsculas: cupones, referencias de pago.

### [`Common/Ui/Forms/EmailField.razor`](../../../src/AuraStay.Web/Common/Ui/Forms/EmailField.razor)

En `<input @ref="Element"`:

Correo: sin espacios y en minúsculas.

### [`Common/Ui/Forms/PhoneField.razor`](../../../src/AuraStay.Web/Common/Ui/Forms/PhoneField.razor)

En `<input @ref="Element"`:

Número nacional, sin lada: la lada la aporta el selector de país de
PhoneInput. Guarda y muestra dígitos pelados mientras se escribe; el
formato bonito ("55 1234 5678") lo pone quien lo lee, vía
InputSanitizer.FormatPhone. Formatear aquí pelearía con el filtro del
navegador, que quita todo lo que no sea dígito en cada pulsación.

### [`Common/Ui/Forms/PhoneInput.razor`](../../../src/AuraStay.Web/Common/Ui/Forms/PhoneInput.razor)

En `<div class="input-group @(string.IsNullOrEmpty(Size) ? "" : $"input-group-{Size}")">`:

Teléfono con selector de país.

En un hotel la mitad de los huéspedes son extranjeros, así que el número no
puede estar clavado a 10 dígitos mexicanos. El país se guarda aparte (ISO
alfa-2) y el campo solo guarda el número nacional; así el mismo dato sirve
para mostrarlo agrupado, para un enlace tel: y para WhatsApp, sin tener que
adivinar después dónde acaba la lada.

Reenvía Value/ValueChanged/ValueExpression a PhoneField para que la
validación de EditForm siga apuntando a la propiedad del modelo.

En `<PhoneField Country="Country"`:

Value lleva @ a la fuerza: en un parámetro de tipo string, un valor
entrecomillado sin @ es un literal, no una expresión.

En `var renormalized = InputSanitizer.Phone(Value, next);`:

El número se vuelve a sanear con las reglas del país nuevo: si el
anterior admitía más dígitos, lo que sobra se recorta ahora y no al
guardar, que es cuando el usuario ya no está mirando.

### [`Common/Ui/Forms/SanitizedInputBase.cs`](../../../src/AuraStay.Web/Common/Ui/Forms/SanitizedInputBase.cs)

#### `SanitizedInputBase.TryParseValueFromString()`

En `result = Sanitize(value);`:

Sanear no falla nunca: corrige y sigue. Si lo que queda no sirve, lo
dirá la validación, que es la que sabe qué exige cada campo.

#### `SanitizedInputBase.OnAfterRenderAsync()`

En `var signature = $"{GuardKind}:{MaxLength}";`:

El filtro puede cambiar en caliente: al elegir otro país, el teléfono
pasa a admitir otro número de dígitos. Se reengancha solo si cambió.

En `}`:

El circuito se cerró mientras montábamos el campo. No hay nada
que hacer y tampoco nada que reportar.

#### `SanitizedInputBase.DisposeAsync()`

En `}`:

Circuito ya cerrado: el módulo se fue con la página.

### [`Common/Ui/Forms/SearchField.razor`](../../../src/AuraStay.Web/Common/Ui/Forms/SearchField.razor)

En `<div class="input-group @(Small ? "input-group-sm" : null)">`:

Buscador de una barra de filtros: lupa y campo, pegados.

Existe porque las trece barras del panel repetían estas mismas doce líneas,
y en dos versiones distintas: diez con la lupa pegada al campo y tres con
una rayita en medio. Teniéndolo en un sitio, la rayita no puede volver.

El freno viene puesto de fábrica. Esa es la otra mitad de su razón de ser:
la barra catorce que alguien añada el mes que viene nace buscando al
teclear sin que nadie se acuerde de pedirlo.

En `[Parameter, EditorRequired]`:

Obligatorio y aparte del placeholder: la lupa es un icono decorativo y el campo se quedaría sin nombre accesible. Además el placeholder desaparece al escribir, y la etiqueta no.

En `[Parameter]`:

Opcional: fuera de un `EditForm` —que es donde viven las barras de filtros— no hace falta, y obligar a escribirlo en las trece sería devolver una línea de las que vinimos a quitar. Si no llega, se apunta al propio parámetro.

En `[Parameter]`:

Lo pide Reservas de mesa, que mete buscador, navegador de fecha, tres desplegables y el botón de limpiar en la misma línea. Va aparte y no por `class` porque el tamaño en Bootstrap se pone en el `input-group`, que desde fuera ya no se ve.

En `[Parameter]`:

350 porque es la ventana donde no molesta por ninguno de los dos lados: por debajo de 250 una mecanógrafa rápida vuelve a disparar entre palabra y palabra, y por encima de 500 se nota el retraso y parece que el buscador no responde.

Se puede subir en una pantalla cuya consulta sea cara. Ponerlo a 0 deja el campo buscando solo al salir o con Enter, como antes de que esto existiera.

### [`Common/Ui/Forms/TextAreaField.razor`](../../../src/AuraStay.Web/Common/Ui/Forms/TextAreaField.razor)

En `<textarea @ref="Element"`:

Texto multilínea saneado: conserva los saltos de línea, quita controles.

### [`Common/Ui/Forms/TextField.razor`](../../../src/AuraStay.Web/Common/Ui/Forms/TextField.razor)

En `@implements IDisposable`:

Texto libre saneado: sin caracteres de control ni invisibles.

En `[Parameter]`:

Apagado por defecto, y a conciencia: un campo de un formulario no tiene por qué avisar en cada tecla, y encenderlo para todos convertiría cada modal en una ráfaga de repintados. Lo pide quien lo necesita, que son los buscadores.

Con esto puesto, el campo avisa al parar de teclear, al salir del campo y al pulsar Enter. Sin esto, solo al salir o con Enter, como siempre.

En `private string? _typed;`:

Hace falta para el Enter: entre la última publicación y la tecla puede haber tres letras más, y `CurrentValue` no las conoce todavía.

En `private void HandleInput(ChangeEventArgs e)`:

El valor se lee aquí y no dentro del retardo porque el `ChangeEventArgs` no sobrevive al salto de hilo.

En `private Task HandleKeyDown(KeyboardEventArgs e)`:

Quien lo pulsa ya decidió, y hacerle aguantar el retardo es justo el medio segundo que se nota. No se comprueba que el campo esté en modo vivo: sin freno, el Enter ya lo resuelve el `change` del navegador.

En `private Task Commit(string? value)`:

No compara contra el valor actual porque `InputBase` ya lo hace: su `CurrentValue` solo lanza `ValueChanged` si el valor cambió de verdad. Eso es lo que hace que escribir una letra y borrarla no acabe en una recarga para pintar lo que ya estaba en pantalla.

### [`Common/Ui/Forms/_Imports.razor`](../../../src/AuraStay.Web/Common/Ui/Forms/_Imports.razor)

En `@using Microsoft.AspNetCore.Components`:

Las carpetas fuera de Components/ no heredan su _Imports, así que los
usings del framework hay que repetirlos aquí. Sin
Microsoft.AspNetCore.Components.Web, Razor no reconoce @@onchange como
directiva y lo escribe como un atributo HTML literal, sin avisar.

### [`Common/Ui/OverlayAnimator.cs`](../../../src/AuraStay.Web/Common/Ui/OverlayAnimator.cs)

#### `OverlayAnimator`


**Parámetro `refresh`:** Normalmente `() => InvokeAsync(StateHasChanged)`. Las esperas continúan fuera del contexto de sincronización del circuito, así que el redibujado tiene que volver a él.

#### `OverlayAnimator.OffcanvasClass`


Bootstrap distingue `show` de `hiding`: la regla `.offcanvas.show:not(.hiding)` es la que quita el `translate`, y `.hiding` mantiene la visibilidad mientras el panel sale.

### [`Common/Ui/Toasts/`](../../../src/AuraStay.Web/Common/Ui/Toasts/) · avisos breves · 22 de diciembre de 2026

Los «Actividad guardada» y «No se pudo guardar» de toda la app, abajo al centro. Es la opción B de la maqueta [Toasts y avisos en vivo](https://claude.ai/artifact/XtTE8wWfAEYEE9nBuWFmZ2), aprobada el 22 de diciembre de 2026. Lo que *llega* (mensajes, pedidos, alertas) no pasa por aquí: va al panel «Acaban de llegar» de la campana (`docs/technical/app/components.md`, `HeaderAlerts`).

- **`ToastService`**, con ámbito: uno por circuito, registrado en `Program.cs`. `Success(texto)` y `Error(texto)`; una pantalla lo inyecta y llama, sin pintar nada propio.
  - Un éxito corto se va solo a los 4 s (`SuccessLifetime`); pasados los 60 caracteres suma 50 ms por cada uno, con tope de 10 s (`LifetimeOf`, `LongestLifetime`), para que dé tiempo a leerlo. Un error se queda hasta que la persona lo cierra.
  - Caben 3 a la vista (`Visible`). El cuarto saca primero al éxito más viejo, nunca a un error sin leer.
  - El mismo texto repetido reemplaza al anterior en vez de apilarse; un texto vacío no se enseña.
  - `Pause()` / `Resume()`: con el ratón o el foco encima, el tiempo se detiene; al salir, cada éxito vuelve a contar su plazo entero. Al irse el último aviso la pausa se quita sola: si se cierra con la ✕, el navegador puede no avisar de que el foco salió, y sin esto los éxitos siguientes no se irían nunca.
  - Los temporizadores salen de `TimeProvider`, así que `Changed` puede llegar fuera del circuito: la lista va con candado y quien escucha repinta con `InvokeAsync`.
- **`ToastHost.razor`**, montado una vez en `MainLayout`. Región `aria-live="polite"`; cada error lleva `role="alert"` y cada éxito `role="status"`. `z-index` 1090, por encima de los modales: hay acciones que avisan sin cerrar su ventana («PIN copiado», «Mensaje copiado») y por debajo del fondo (1050) no se leerían. En el teléfono, con un modal abierto, los avisos suben a 6 rem del borde para no tapar los botones del pie: un error se queda hasta cerrarlo y dejaba «Guardar» sin poder pulsarse. En pantallas angostas se separa 1 rem del borde de abajo. Colores pastel con las variables del tema y su versión para modo oscuro; la entrada se anima solo si el sistema no pide reducir el movimiento.
- **Quién lo usa:** todos los módulos del panel, desde el 23 de diciembre de 2026. Se fueron las franjas `alert` de resultado, los `Banner` de cada página, `TimedNotice` y las clases `.care-toast`, `.supply-toast`, `.staff-goal-toast` y `.brand-toast`.
- **Qué va en rojo:** lo que no se hizo o pide atención (falló, ya no existe, un conflicto de calendario). Una acción que salió bien va en verde aunque su efecto sea apagar o cancelar: desactivar un cupón, pausar el lector NFC, una entrega parcial.
- **Qué sigue dentro de su pantalla:** los errores de validación de un formulario, los avisos permanentes de una página, y los mensajes de una ventana que se quedan junto a lo que describen (metas del equipo, pulseras, correo del alojamiento). Login no tiene `MainLayout`, así que conserva los suyos.

Pruebas en `tests/Common/ToastServiceTests.cs`: el éxito se va y el error se queda, la pausa detiene el plazo, el tope de tres con los errores por delante, el final de la pausa al cerrar el último y el plazo según el largo del texto.

### [`Common/Ui/Paging/PageSlice.cs`](../../../src/AuraStay.Web/Common/Ui/Paging/PageSlice.cs)

#### `PageSlice`


Vive aquí y no dentro de cada tabla porque en esta pestaña hay cinco listas paginadas —llegadas, salidas, en casa, extras y cupones— y la aritmética de «cuántas páginas hay» y «qué pasa si la página actual se queda fuera de rango» es la misma en las cinco. Repetirla cinco veces es repetir cinco veces el mismo error de redondeo.

#### `PageSlice.Of()`


La página se recorta en vez de rechazarse: al cambiar un filtro la lista encoge y la página 4 puede dejar de existir. Devolver una lista vacía dejaría una tabla en blanco con el paginador diciendo que hay datos; recolocar a la última página enseña algo cierto.

#### `PageSlice.Window`


Ventana y no la lista completa: el número de extras o de alojados no tiene techo conocido, y cuarenta botones de página ocupan más que la tabla que paginan.

### [`Common/Ui/Paging/TablePager.razor`](../../../src/AuraStay.Web/Common/Ui/Paging/TablePager.razor)

En `@if (Slice.TotalItems > 0)`:

El paginador que comparten las listas de esta pestaña.

Se pinta en cuanto hay una fila, aunque quepa todo en una página. Antes se
escondía con una sola página y el resultado era peor: unas tablas lo
tenían y otras no según el día, y eso se lee como que a unas se les olvidó
el paginador, no como que no les hace falta. Con una sola página los
botones salen desactivados y el «1–3 de 3» sigue diciendo cuántos hay.

Con la lista vacía no se pinta: encima ya está el mensaje de «sin llegadas
este día», y un paginador debajo de eso no pagina nada.

`Large` da el tamaño de Reservas, Bloqueos y Reglas, para las tablas principales de una vista. Sin él sale el chico, el de tarjetas y paneles.

Nunca sale en papel: `d-print-none`.

En `@if (!Slice.Window.Contains(1))`:

La primera y la última siempre a la vista: sin ellas, volver
al principio de una lista larga es pulsar «Anterior» nueve
veces.

En `@foreach (var number in Slice.Window)`:

La variable no se llama `page`: a principio de línea
Razor lee `@page` como la directiva de ruta y el error que
da no menciona el bucle.

### [`Common/Ui/Paging/_Imports.razor`](../../../src/AuraStay.Web/Common/Ui/Paging/_Imports.razor)

En `@using Microsoft.AspNetCore.Components`:

Las carpetas fuera de Components/ no heredan su _Imports, así que los
usings del framework hay que repetirlos aquí. Sin
Microsoft.AspNetCore.Components.Web, Razor no reconoce @@onclick como
directiva y lo escribe como un atributo HTML literal, sin avisar.

### [`Common/Ui/Tabs/AppTabs.razor`](../../../src/AuraStay.Web/Common/Ui/Tabs/AppTabs.razor)

Con `TabOption.Hint` en alguna pestaña, todas se reparten el ancho con el icono en recuadro y una línea de explicación (`app-tabs--rich`). En teléfono van de dos en dos y sin explicación. La usa la cuenta de la mesa.

En `private Task SelectAsync(TValue value) => Disabled ? Task.CompletedTask : ValueChanged.InvokeAsync(value);`:

Mantiene el foco durante recargas asíncronas; el bloqueo se aplica también al evento.

## Pruebas

### `Availability/AppDatePickerTests.cs`

Verifican selección con límites, días cerrados, fecha inválida y estado deshabilitado. Chromium comprobó el cambio de día y el límite futuro en Propinas y la apertura mensual en Disponibilidad. Sin cambios de persistencia.

### [`tests/Common/DebouncerTests.cs`](../../../tests/AuraStay.Tests/Common/DebouncerTests.cs)

#### `DebouncerTests`


Se prueba aquí y no mirando la pantalla porque lo que hace es descartar trabajo: en el navegador, un buscador con freno y uno sin freno se ven exactamente igual. La diferencia está en cuántas veces se fue a buscar, y eso solo se ve contando.

Los retardos son cortos a propósito, pero las esperas de comprobación van holgadas: un temporizador de 40 ms no dispara a los 40 ms clavados, y una prueba que lo diera por hecho fallaría un día de cada veinte en el servidor de integración sin que nadie supiera por qué.

#### `DebouncerTests.A_burst_of_keystrokes_runs_once()`


Es la razón de existir de la clase. «Camila» son seis pulsaciones y una consulta: las cinco primeras respuestas ya estarían obsoletas al llegar.

#### `DebouncerTests.The_last_value_of_the_burst_is_the_one_that_runs()`


Quedarse con la primera llamada de la ráfaga buscaría «C» habiendo escrito «Camila», que es el fallo que convierte el freno en un error.

#### `DebouncerTests.Two_separate_pauses_run_twice()`


El freno descarta lo de la misma ráfaga, no lo que viene después. Quedarse callado tras la primera dejaría el buscador muerto al segundo término.

#### `DebouncerTests.Flushing_runs_now_and_cancels_what_was_waiting()`


Si no cancelara lo pendiente, pulsar Enter buscaría dos veces: una ahora y otra cuando venciera el reloj que ya no hacía falta.

En `Assert.Equal(1, Volatile.Read(ref flushed));`:

Ya corrió, sin esperar nada.

#### `DebouncerTests.Disposing_cancels_the_pending_search()`


**Este es el que importa.** El componente se desecha al salir de la pantalla, y una búsqueda que vence después tocaría el estado de un componente que ya no existe. En Blazor Server eso no es un dato de más: es una excepción en el circuito del usuario.

#### `DebouncerTests.A_disposed_debouncer_is_inert()`


Blazor puede llamar a `Dispose` más de una vez, y un componente que explote al cerrarse se lleva por delante la navegación.

### [`tests/Common/PageSliceTests.cs`](../../../tests/AuraStay.Tests/Common/PageSliceTests.cs)

#### `PageSliceTests`


Se prueba aquí y no en el navegador a propósito: la base de ejemplo tiene cuatro extras y ocho unidades, así que nunca llega a una segunda página de alojados ni de lejos a una ventana con puntos suspensivos. Los casos que rompen un paginador —la última página a medias, la página que deja de existir al filtrar, la lista vacía— solo aparecen con volumen, y el volumen aquí es una lista de enteros.

#### `PageSliceTests.LastPageMayBePartial()`

En `Assert.Equal([19, 20], slice.Items);`:

20 entre 6 son tres páginas llenas y dos sueltos.

#### `PageSliceTests.APageBeyondTheEndFallsBackToTheLastOne()`

En `var slice = PageSlice<int>.Of(Items(10), page: 9, size: 6);`:

Es lo que pasa al filtrar: la lista encoge bajo los pies y la
página 9 deja de existir.

#### `PageSliceTests.ASingleFullPageHidesThePager()`

En `var slice = PageSlice<int>.Of(Items(6), page: 1, size: 6);`:

El caso de casi todos los días en la hoja de recepción.

#### `PageSliceTests.PrintingWithAHugePageSizeTakesEverythingInOnePage()`

En `var slice = PageSlice<int>.Of(Items(43), page: 1, size: int.MaxValue);`:

Lo que hace la hoja del día al imprimir: sin esto el papel sale con
la primera página y nadie nota lo que falta.

### `Forms/TextField.razor`: actualización inmediata opcional

`UpdateOnInput` publica cada entrada saneada sin debounce, conservando un
espacio al final mientras se escribe para permitir nombres de varias palabras.
El evento `change` mantiene el saneado completo y elimina el espacio final.
Es optativo; los usos existentes conservan su comportamiento y su debounce.
Propiedad lo usa para actualizar el simulador sin esperar a perder el foco.

### `Forms/AppTimePicker.razor` · 29 de diciembre de 2026

El selector de hora compartido. Usa el Flatpickr que ya trae el template, con el mismo módulo que `AppDatePicker` (`timeOnly` en `sync`).

- Sustituye a `<input type="time">`, que pinta el reloj del navegador. No se usa ninguno más.
- Entrega la hora **al cerrar** el reloj, no con cada flecha: así un repintado del servidor no pisa lo que se está eligiendo.
- El idioma español de Flatpickr fuerza 24 horas; por eso se pasa `time_24hr: false`.
- Con `OnClear` la hora es opcional.
- Los días fuera de rango se ven tachados en cualquier calendario (`aurastay.css`), también en los que aún usan `<Flatpickr>` directo.

## Validación de formularios · 29 de diciembre de 2026

`Common/Ui/Forms/FieldState.cs` y `FieldProblem.razor` son la forma compartida de marcar un campo: rojo al salir de él si está mal, verde cuando está bien, y el mensaje debajo. El formulario apaga su botón mientras `Problem` no sea nulo y dice en el pie lo primero que falta. Las reglas van en una clase aparte que también usa el servidor.

Desde el 30 de diciembre de 2026 todos los formularios de captura siguen esta forma. Hay dos caminos, según cómo esté hecho el formulario:

- **A mano:** `FieldState` guarda qué campos ya se visitaron, `FieldProblem` pinta el mensaje y `FormNote` dice en el pie lo primero que falta. Los campos usan `@bind:event="oninput"` para que el botón se encienda al escribir y se apague al borrar.
- **Con `EditForm`:** `FieldColors`, justo después de `DataAnnotationsValidator`, da los mismos colores a los controles que heredan de `InputBase`. `SubmitGate` envuelve el botón y le pasa lo primero que falta.

`FieldRules` reúne lo que se repite: texto, número, correo y `Explain`, que pregunta a la misma regla que aplica el servidor al guardar. Así la pantalla y el servidor no se separan. `Explain` solo convierte en mensaje los errores explicados; cualquier otro sigue su camino.

Detalles que conviene saber:

- Los campos opcionales no se pintan de verde: el color solo aparece donde hay una regla.
- `SanitizedInputBase.HandleBlur` valida al salir de un campo vacío. Sin eso, el navegador no avisa y el obligatorio se quedaba sin marcar.
- `EmailField` y `PhoneField` con `UpdateOnInput` esperan a que el dato esté completo antes de publicarlo, para no marcar en rojo a quien todavía escribe.
- `CashApprovalFields.Missing` dice qué falta para autorizar, sin enseñar los PIN.

Quedan fuera `Login` y `SetPassword`: se envían sin circuito y un botón apagado estorba a los gestores de contraseñas.

### [`Common/Ui/Dialogs/ConfirmModal.razor`](../../../src/AuraStay.Web/Common/Ui/Dialogs/ConfirmModal.razor)

Confirmación para una acción que no se deshace. La usan la agenda de eventos y los datos extra por cliente de Facturación; estuvo en `Features/Events/Agenda` hasta que una segunda pantalla la necesitó (30 de diciembre de 2026).

Sin su `@using`, Razor la pintaba como una etiqueta HTML desconocida y el botón no hacía nada. Desde entonces ese aviso (`RZ10012`) es un error de compilación en `AuraStay.Web.csproj`.
