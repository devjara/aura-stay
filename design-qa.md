# Reservas · revisión del rediseño de cuartos · 11 de diciembre de 2026

**Referencia visual:** primera propuesta elegida por el usuario, `C:/Users/devjara16/.codex/generated_images/01a26621-a13b-7301-9876-567bce14fd35/exec-b1c0e2d8-6987-4ff7-a6df-f91fc8ad3432.png`.

**Implementación:** `https://localhost:7201/?vista=reservas`, con sesión local y datos reales. Ficha inicial de Loft Salina, viernes 11 de diciembre. El usuario añadió la paginación al elegir la propuesta.

## Evidencia y normalización

Evidencias en `C:/Users/devjara16/AppData/Local/Temp/aurastay-reservations-design/`:

- `before-desktop.png`, `before-rooms.png`, `before-mobile.png`: pantalla anterior.
- `after-desktop.png`: vista completa implementada.
- `after-rooms.png`: bloque de cuartos, 1246 × 984 px, capturado en viewport CSS de 1568 × 1004, densidad 1.
- `comparison.png`: referencia completa y captura del bloque en una misma imagen. Referencia de 1568 × 1003 px; ambas imágenes conservan su proporción. La comparación se centra en cuartos y ficha, porque la navegación global existente de AuraStay se conserva.
- `after-grid.png`: cuadrícula a resolución nativa, 884 × 507 px.
- `comparison-grid.png`: comparación enfocada de las ocho tarjetas. Recorte de referencia de 1022 × 422 px; implementación de 884 × 507 px, presentada con el mismo ancho de 1022 px, sin alterar la proporción. Se ven los textos, estados, selección e ilustraciones en el mismo marco de comparación.
- `after-1280.png`, `after-1024.png`, `after-768.png`, `after-390.png`, `after-320.png`: adaptación al ancho del contenido, incluidas tableta horizontal 1024 × 768 y vertical 768 × 1024.
- `after-detail-*.png`: ficha después de seleccionar Cabaña Coral; lateral en escritorio e intercalada en móvil/tableta estrecha.
- `after-dark.png`: mismo estado inicial en tema oscuro.
- `qa-results.json`: sin errores de consola ni errores JavaScript en la ejecución final.

Las capturas enfocadas ocultan temporalmente el encabezado fijo y el botón flotante global para evitar que cubran el componente durante la captura larga. No se modifica su implementación ni la navegación de la aplicación.

## Hallazgos y correcciones

1. **P2 · Búsqueda:** la primera captura mostraba el literal `_search` en el campo. Se corrigió el enlace al valor de estado. La ejecución final comprueba búsqueda por cuarto, resultado único, vacío y limpieza.
2. **P2 · Escala de las puertas:** el margen transparente de los originales reducía demasiado su tamaño visible. Se ajustó el encuadre al contenido alfa con margen, manteniendo proporción y transparencia, y se comprimieron a WebP. La comparación enfocada posterior muestra puertas completas y legibles; los seis archivos suman 162,228 bytes.
3. **P2 · Ficha móvil:** presentar el detalle inicial antes de recorrer los cuartos alargaba la navegación. En pantallas estrechas se abre al tocar una tarjeta y aparece después de su pareja, conservando dos columnas sin huecos. Volver a tocar el mismo cuarto la pliega. La ejecución final comprueba el cambio entre Loft Salina y Cabaña Coral.
4. **P2 · Acentos en oscuro:** el texto de selección, fecha activa y enlaces del detalle mezcla el primario con el color de texto del tema. Se conserva el primario en superficies y botones; la captura final evita depender del teal oscuro sobre la superficie oscura.
5. **320 px · Alcance:** el bloque tiene `scrollWidth == clientWidth == 252`, con todos sus controles dentro del ancho. El documento completo mide 327 px para un viewport de 320; al ocultar el bloque sigue midiendo 327. Esta diferencia procede de la página existente, no de la cuadrícula. No se aplica un `overflow: hidden` global para ocultarla.

## Superficies revisadas

- **Tipografía:** se conserva la fuente del tema; nombres de 16 px en escritorio, sin elipsis ni texto dentro de dibujos. Categoría, huésped y estado se ajustan a varias líneas. La ficha prioriza el nombre y el saldo. Los rótulos auxiliares mantienen la escala compacta del panel.
- **Distribución:** cuatro columnas en escritorio amplio, tres en anchos intermedios y dos en tableta/móvil. La ficha es lateral cuando cabe y se intercala al tocar en anchos pequeños. La cuadrícula real es más alta que la referencia porque conserva categoría, personas y portal, y añade el paginador solicitado. No se imita el menú lateral generado: se conserva el menú funcional de AuraStay.
- **Color:** mint, arena, azul, durazno y lavanda según estado, mezclados con la superficie del tema. Texto e icono refuerzan cada estado. La selección utiliza borde y marca; el color no es su única señal.
- **Imágenes:** seis ilustraciones raster generadas con Image Gen desde la referencia elegida, con transparencia, proporción conservada y resolución de 480 px de alto para su tamaño de uso. «Sale y llega» utiliza el asset de llegada y su etiqueta/icono específicos. Sin dibujo CSS, sustitutos SVG ni imágenes de maqueta como interfaz.
- **Contenido:** nombres, categorías, personas, reservas, saldos y estados vienen de la aplicación. Las diferencias con nombres abreviados de la propuesta se resuelven a favor del dato real. «Ver cuarto» solo se ofrece para hoy y «Nueva reserva» solo para un cuarto libre.
- **Accesibilidad e interacción:** botones nativos, etiquetas de búsqueda y selects, estado seleccionado, contador de resultados anunciado, imágenes decorativas con `alt` vacío, foco de teclado de 3 px comprobado con Tab y respeto a movimiento reducido. No se añaden títulos nativos. Las dos fichas tienen identificadores distintos y la oculta no aparece en el árbol accesible.

## Verificación

- Chromium/Playwright: búsqueda, filtros de estado y categoría, combinación con resultado vacío, limpieza, cambio de día, selección, enlaces con unidad/folio/fechas, navegación por teclado, tamaños y oscuro. Sin escrituras en reservas.
- La propiedad local tiene ocho unidades: el navegador verifica el paginador de una página con datos reales. Las pruebas de componentes usan 19 cuartos solo en memoria para verificar páginas sucesivas, selección visible, reinicio al buscar y tamaño 16.
- `ReceptionViewTests` y `DashboardRenderingTests`: **53/53 aprobadas** tras los últimos cambios.
- Compilación sin errores ni advertencias. `git diff --check` sin errores de formato.
- No se repitió toda la suite SQL ni se validó en un dispositivo físico; el cambio es de presentación.

## Pendientes menores

- P3 externo: revisar el ancho adicional de 7 px de la página existente a 320 px en una tarea de ajuste general del panel. El bloque nuevo no lo genera y sus controles quedan visibles.
- P3 opcional: valorar una densidad más compacta para propiedades grandes después de usar la paginación con datos operativos.

**Lista de entrega:** diseño elegido aplicado; paginación 8/16/24; interacciones y tamaños comprobados; documentación y desvíos actualizados; aplicación local en ejecución. No quedan hallazgos P0/P1/P2 en el alcance del bloque de cuartos.

final result: passed

# Restaurante · revisión de la propuesta 3 · 11 de diciembre de 2026

**Referencia:** tercera imagen mostrada y elegida por el usuario, `C:/Users/devjara16/.codex/generated_images/01a26621-a13b-7301-9876-567bce14fd35/exec-a5e9d291-9987-4b8b-b2e6-b4427ca5f5cb.png`.

**Implementación:** `https://localhost:7201/?vista=restaurante`. Directorio y ficha de mesa; presentación dentro del encabezado y navegación existentes de AuraStay. No cambia el flujo operativo de Servicio, Cuentas ni Propinas.

## Evidencia y comparación

Carpeta temporal: `C:/Users/devjara16/AppData/Local/Temp/aurastay-restaurant-design/`.

- Antes: `before-desktop.png`, `before-tables.png`, `before-mobile.png`.
- Datos locales: `after-live-desktop.png`, `after-live-panel.png`, variantes 1280/1024/768/390/320 y fichas móviles; `after-live-dark.png`.
- Escenario aislado de seis reservas: `after-fixture-desktop.png`, `after-fixture-detail.png`, variantes 1024/768/390/320 y oscuro. Se selecciona Luis Mendoza con seis personas y «Alergia: mariscos», como la propuesta. No escribe a la base.
- `after-pagination.png`: última página, 17–19 de 19, con datos exclusivamente en memoria.
- `comparison-restaurant.png` y `comparison-restaurant-detail.png`: referencia e implementación juntas, con recorte de navegación y escala de ancho para comparar distribución y ficha. Ambas se inspeccionaron visualmente, junto con móvil y oscuro.
- `qa-results.json`: errores de consola/página y medidas de ancho. Ejecución final sin errores JavaScript ni consola.

El registro local del turno contiene una reserva real, Camila Gallardo, dos personas, pendiente y externa. No se sembraron las seis reservas de la propuesta. El host temporal permite comparar la misma densidad y estados sin alterar datos operativos. La ficha de seis usa 19 cubiertos vivos, excluyendo el no-show, sobre capacidad 48.

## Hallazgos resueltos y revisión visual

- **Jerarquía y distribución:** salón primero, directorio a la izquierda, ficha a la derecha y resumen de indicadores desplegable. Se mantienen el encabezado y los estilos de AuraStay. La lista es más alta que en la imagen para conservar controles utilizables y notas completas; la ficha lateral permanece visible al recorrerla.
- **Imágenes y estados:** tres WebP transparentes generadas desde la referencia, con madera clara, vajilla y vegetación. Selección con borde y fondo suave; estado escrito y colores diferenciados. La mesa larga es una nueva ilustración, no una copia píxel a píxel. No se interpreta como plano físico.
- **Ficha y alertas:** nombre completo, personas, turno, origen, estado y dos acciones. La alerta conserva la nota original de dieta y explica compartirla con cocina; evita inferir que está atendida. El resumen inferior conserva la nota textual y capacidad real del turno.
- **Navegación:** búsqueda insensible a acentos por comensal/unidad/dieta; estados combinables; reinicio de página al cambiar contexto; selección siempre dentro de la página. Vacíos de restaurante y filtros tienen explicación y acción. Actualizar datos no deja una ficha desaparecida.
- **Paginación:** `PageSlice` y `TablePager` existentes, 8/16/24, anterior/siguiente y rango anunciado. En navegador se recorrieron tres páginas de 19 reservas y se cambió a 16. Los totales del turno permanecen independientes de la búsqueda y página.
- **Adaptación:** ficha lateral con más de 760 px de contenedor; debajo se abre dentro de la fila seleccionada al tocarla y se pliega al repetir. A 320 px las acciones se apilan y textos largos se ajustan. Sin desbordamiento del bloque ni documento en las mediciones de Restaurante: 1280/1024/768/390/320 reales y 1024/768/390/320 aislados; escritorio de 1568 revisado visualmente.
- **Tema y acceso:** superficies y texto del tema, acento mezclado con el texto para conservar contraste en oscuro, imágenes decorativas sin lectura duplicada, botones y enlaces nativos, etiquetas de búsqueda y paginación, `aria-pressed`, rango de resultados anunciado y foco de 3 px verificado con Tab. La ficha lateral oculta no aparece en la presentación accesible. Movimiento reducido respetado.
- **Pulido final:** singular de reserva/cubierto/sentada, filas compactadas e imágenes recortadas y optimizadas; corrección del ancho del host de pruebas para comparar un contenedor equivalente al escritorio real.

## Verificación y límites

- **66/66 aprobadas:** `RestaurantViewTests`, `ReceptionViewTests`, `DashboardRenderingTests`; incluye búsqueda, filtros, cambio de turno/restaurante, refresco y corrección de página, selección y cubiertos vivos. Compilación final sin errores ni advertencias.
- Chromium/Playwright autenticado: escenarios anteriores, indicadores plegables, enlaces con identificadores correctos, teclado, tema y tamaños. Capturas y revisión conjunta realizadas. Sin escritura en reservas.
- Sin cambios en servicios, modelos, permisos ni reglas de negocio; no se ejecutó una nueva suite SQL completa ni hardware físico. Prueba aislada de paginación, no una propiedad real con 19 reservas.
- Desvíos documentados en `docs/design/dashboard-views/README.md`; funcionamiento en `docs/technical/modules/dashboard.md`; relevo en `frontendhandoff.md`.
- P3 opcional: valorar una densidad todavía más compacta después de uso operativo con varias páginas. No hay hallazgos P0/P1/P2 pendientes en el alcance revisado.

**Entrega:** propuesta 3 aplicada, interacciones verificadas, documentación actualizada y aplicación local abierta en 7201. Sin publicación ni despliegue.

**Ajuste posterior solicitado:** homologadas las medidas de los botones de cabecera y ficha con `.btn`. Comparación de estilos calculados contra «Actualizar el panel»: los cuatro tienen alto 37.5 px, fuente 13 px, interlineado 19.5 px, padding 8 × 22 px, borde 1 px y radio 8 px. A 390/320 px mantienen fuente y padding nativos, sin desbordamiento. Evidencia `after-standard-buttons.png`, `after-standard-buttons-390.png` y `after-standard-buttons-320.png`. Compilación correcta con aviso NU1902 de una dependencia existente; sin cambios de lógica ni nuevas pruebas unitarias por este ajuste de CSS. Guía de ilustraciones añadida en `docs/design/illustration-guide.md`.

final result: passed

# Servicio · propuesta 2 · 11 de diciembre de 2026

**Objetivo:** aplicar la segunda propuesta mostrada al servicio de mesa, con foco en la silla activa, carta contigua, otras sillas plegables y resumen inferior. Mantener las operaciones y permisos de la aplicación.

**Referencia exacta:** `C:/Users/devjara16/.codex/generated_images/01a26621-a13b-7301-9876-567bce14fd35/exec-10921b08-c724-45cd-ae6c-88b118146d5c.png`, segunda imagen presentada antes de la elección «vamos con la 2». No se tomó el orden de nombres de conceptos como sustituto del orden mostrado.

**Implementación real:** `http://localhost:5177/restaurant/service?restaurante=b1a5a000-0000-4000-8000-000000000001&mesa=01a26727-3f50-741b-b54e-13bf45d5421a`. Puerto separado para conservar Visual Studio en 7201. Su mesa real sigue pendiente; no se sentó ni se añadieron pedidos durante la revisión.

## Evidencia y normalización

Carpeta `C:/Users/devjara16/AppData/Local/Temp/aurastay-service-design/`:

- `before-desktop.png`, `before-service.png`, `before-tablet.png`, `before-mobile.png`: capturas previas de la vista real.
- `after-live-desktop.png`, `after-live-service.png`, variantes 1280/1024/768/390/320, carta móvil y oscuro: misma reserva real, pendiente, sin comandar.
- `after-fixture-desktop.png`, `after-fixture-seat.png`: componente real dentro de un host temporal en 5189, con datos solo en memoria. Camila Gallardo, dos personas, externa, sentada, Silla 2 activa; Rib eye $890 pendiente en Silla 1, verduras $280 pendientes y pulpo $620 en cocina con choque de Mariscos en Silla 2. Total $1,790, tres platillos y dos pendientes, igual al escenario de la imagen.
- `after-fixture-1024/768/390/320.png`, `after-fixture-menu-390/320.png`, `after-fixture-dark.png`, `after-many-seats.png`: tamaños, modos y grupo de 40 sillas. `after-flags.png`, `after-confirmation.png`, `after-readonly.png`: estados operativos aislados.
- `comparison-service.png` y `comparison-seat.png`: referencia e implementación juntas, recortadas a la superficie funcional y a la silla activa. Se revisaron ambas imágenes combinadas y las capturas de oscuro y móvil.
- `qa-results.json`: consola/página sin errores y medidas sin desbordamiento horizontal del componente ni documento.

Las imágenes generadas son de aproximadamente 1488 × 1058 px. La comparación recorta navegación y cabecera para confrontar el área de pedido con la misma silla y contenido; la implementación usa un navegador de 1568 × 1004 CSS px y densidad 1. Se normaliza el ancho del área comparada, sin deformar la referencia. La comparación enfocada conserva las acciones reales de quitar y servir, que la propuesta simplificaba.

## Hallazgos y correcciones

- **P2 resuelto · foco de teclado:** el tema anulaba el contorno de los botones. Se reforzó el foco local de 3 px, incluido el selector de alergias, y Chromium lo verificó al avanzar con Tab.
- **P2 resuelto · acciones sobre oscuro:** se fijó el color de texto de los botones con borde mediante una mezcla del acento con el texto del tema, con precedencia suficiente sobre el CSS existente. Se conserva la medida nativa de `.btn`. Capturas finales estabilizan las transiciones del tema para comparar el estado final, evitando juzgar colores a mitad de una animación.
- **Prevención · alergias plegadas:** el choque de otra silla aparece fuera de su `details`, con silla y platillo identificados. Así cambiar la silla activa no oculta una advertencia del pedido.
- **Prevención · grupos grandes:** selector de sillas con altura máxima y desplazamiento propio, sin extender la cabecera indefinidamente. Se revisaron 40 sillas y un nombre largo en escritorio y a 320 px.
- **Captura:** se ocultan por visibilidad solo el encabezado fijo y el botón flotante durante capturas del componente para no cambiar su distribución. Las capturas de página completa conservan el entorno real. Se aparta el puntero y se estabilizan animaciones para no registrar hover/transiciones involuntarias.

## Superficies de fidelidad

- **Tipografía:** familia de AuraStay, titular claro, nombre completo, jerarquía entre silla, platillo, precio, etiqueta y nota. Se mantiene la escala nativa del producto y sus botones de 13 px, en lugar de introducir una fuente diferente o acciones sobredimensionadas. Los textos largos ajustan línea.
- **Distribución y ritmo:** dos columnas proporcionadas, mesa y nombre arriba, silla activa debajo, otras sillas plegables y total inferior. La carta acompaña el desplazamiento y tiene lista acotada. Se conserva «Alergias de la mesa», ausente en el dibujo simplificado, y las acciones reales por línea; por eso la comanda es algo más alta que la referencia.
- **Colores:** superficies y bordes del tema, acento teal, etiquetas pastel y advertencias de tono cálido con texto contrastado. Oscuro revisado con el tema ya estabilizado; no se cambian los colores de Cuentas y Propinas.
- **Imágenes:** misma familia WebP transparente aprobada, sin sustituciones CSS ni SVG. Mesa redonda para dos, cuadrada para tres/cuatro y larga para cinco o más; representación decorativa, con cantidad real escrita. La ilustración es algo más compacta que en la propuesta para priorizar el pedido y conservar la familia existente.
- **Contenido:** la producción no muestra «Propuesta» ni los pedidos de ejemplo. Datos locales intactos; el escenario ilustrativo solo se usa en el host temporal para comparar. La carta usa nombres, precios, etiquetas y disponibilidad reales; no se añaden categorías ni fotografías inventadas.
- **Iconos y controles:** Tabler del proyecto; selects, búsqueda, botones, enlaces y `details` nativos. Las acciones mantienen padding, fuente y bordes del tema. No se añade el botón redundante «Cambiar mesa» porque el selector permanece disponible en la cabecera.

## Interacción, tamaños y permisos

- Seleccionar silla por sus botones o por «Para Silla N» cambia el mismo destino. La búsqueda ignora acentos y permite limpiar resultados vacíos; cambiar reserva reinicia búsqueda y vista móvil.
- Mesa pendiente: imagen, explicación y «Sentar» solo con permiso de edición; carta consultable y agregar deshabilitado. Sin mesas: estado explicativo. Cambiar restaurante elimina la ficha anterior; cambiar turno la elimina si ya no corresponde.
- En el host aislado: agregar/quitar, envío a cocina, servido por lote sin incluir choques, segundo toque «Ya confirmé, servir», selector de alergias y consulta sin controles de escritura. Las acciones de producción siguen llamando los mismos stores a través de `TableServiceDesk`.
- Escritorio de 1568 px, anchos reales 1280/1024/768/390/320 y host aislado 1024/768/390/320. Por debajo de 680 px del contenedor, Comanda y Carta se alternan sin mandar la carta al final de todas las sillas. En móvil se comprobó cambiar de silla desde la carta y volver a la comanda.
- Foco de 3 px comprobado con Tab, etiquetas explícitas, `aria-pressed`, búsqueda con contador anunciado, estados de error del padre, imágenes decorativas sin lectura duplicada y controles deshabilitados cuando corresponde.

## Verificación y entrega

- **39/39 pruebas aprobadas:** siete casos de `ServiceWorkspaceTests`, más permisos de Restaurante, reglas de cuentas y render del dashboard de Restaurante.
- Compilación correcta; aviso NU1902 existente de `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.0.15. Dependencias sin cambios. `git diff --check` sin errores de formato.
- Sin modificaciones de stores, contratos, modelos, reglas de negocio ni registros SQL. No se repitió la suite SQL completa ni se probó un dispositivo físico.
- Documentación técnica, desvíos y bitácora actualizados. Cambios locales, sin commit ni publicación.
- P3 opcional: evaluar la densidad de la carta después de uso operativo en una tableta física. No quedan hallazgos P0/P1/P2 en este alcance.

**Lista de entrega:** opción elegida aplicada; selección, carta, alertas y permisos comprobados; comparación general y enfocada revisadas tras las correcciones; vista nueva disponible en 5177. Visual Studio conserva el puerto 7201 y recogerá los cambios al recompilar.

final result: passed

# Detalle de mesa · propuesta 2 · 11 de diciembre de 2026

**Referencia seleccionada:** segunda imagen mostrada para el detalle, `C:/Users/devjara16/.codex/generated_images/01a26621-a13b-7301-9876-567bce14fd35/exec-2b649652-45de-4ba4-bf70-9f0f0626f877.png`.

**Implementación:** `http://localhost:5177/inicio/mesa/01a26727-3f50-741b-b54e-13bf45d5421a`. La instancia de revisión usa un puerto separado del 7201 del usuario. Reserva real de Camila Gallardo, dos personas, externa, pendiente, sin notas ni pedido; no se modificó durante la revisión.

## Evidencia

Carpeta temporal `C:/Users/devjara16/AppData/Local/Temp/aurastay-table-detail-design/`:

- `before-desktop.png`, `before-768.png`, `before-390.png`: captura previa con plano SVG.
- `after-live-desktop.png`, `after-live-detail.png`, variantes 1280/1024/768/390/320 y oscuro: aplicación con datos reales.
- `after-fixture-desktop.png`, `after-fixture-overview.png`, `after-fixture-activity.png`: componente real en un host temporal, con el mismo escenario pendiente de la referencia para comparar.
- `after-fixture-1024/768/390/320.png`, `after-order.png`, `after-order-dark.png`, `after-order-320.png`, `after-many-320.png`: estados adicionales solo en memoria, con dieta, roles de comensales, comanda, estancia, otras mesas y 40 personas.
- `comparison-detail.png` y `comparison-activity.png`: referencia e implementación juntas para revisar distribución general y panel de comensales/dieta/comanda. Ambas se inspeccionaron tras las correcciones, junto con móvil y oscuro.
- `qa-results.json`: estilos calculados de botones, errores de consola/página y anchos. Ejecución final sin errores ni desbordamiento horizontal del componente o documento.

Normalización: referencia aproximada de 1488 × 1058 px; aplicación capturada en 1568 × 1004 CSS px, densidad 1. Se recorta el encabezado y la navegación y se iguala el ancho de las dos columnas, conservando proporciones. Se compara la misma reserva pendiente, sin inventar un pedido para llenar la comanda. El host temporal aporta estados alternativos sin escribir SQL.

## Hallazgos corregidos

- **P2 · imagen recortada fuera del caso redondo:** el primer encuadre cortaba partes de la mesa cuadrada al usar la misma altura automática. Las mesas cuadrada y larga ahora usan `object-fit: contain` dentro de la altura disponible; la redonda conserva el encuadre de la opción elegida. `after-order.png` final muestra sillas, patas y sombra completas.
- **P2 · hueco sobre la reserva con una comanda extensa:** el estiramiento de ambas columnas empujaba los datos de reserva hacia abajo. La columna izquierda se alinea al inicio y conserva su altura de contenido. Captura final de la comanda y comparación posterior revisadas.
- **Conservación de contexto:** nombres completos en otras mesas del turno, desplazamiento para listas largas y acceso superior a Servicio en móvil. No se duplican acciones visibles ni se muestra una comanda de otra reserva.

## Fidelidad e interacción

- **Tipografía:** se conserva la familia y la escala de AuraStay, con jerarquía entre sección, persona, rol, dato y nota. La tipografía es más compacta que la imagen generada para homologar con el producto. No se introducen fuentes externas. Nombres y notas largos ajustan línea.
- **Distribución:** mesa ilustrada y datos a la izquierda; comensales, dieta y comanda a la derecha. Separadores y superficies del tema, sin las cinco tarjetas verticales anteriores. El estado vacío conserva su explicación. Por debajo de 760 px de contenedor se apilan las columnas y el acceso a Servicio sube a la navegación.
- **Color y tema:** estados pastel, texto del tema y acento teal mezclado con la tinta para oscuro. La dieta original destaca cuando existe; «Sin notas» no se presenta como garantía de ausencia de alergias. Imágenes transparentes revisadas sobre claro y oscuro.
- **Imágenes e iconos:** reutilizadas las tres ilustraciones aprobadas, sin generación nueva ni sustituciones SVG/CSS. Cantidad y estado reales escritos, sin asignación física de mesa. Tabler para iconos y avatares de iniciales/número según información disponible.
- **Contenido:** la reserva mantiene titular, acompañantes, menores o nombres no registrados, estancia y origen. La comanda agrupa líneas vivas por silla, con cantidad, precio, notas y estado. Canceladas excluidas de detalle y alertas; consumo, pagado y cuenta disponibles cuando existe pedido. El enlace a Servicio conserva el identificador correcto.
- **Botones:** comparación calculada de «Abrir Servicio» con «Actualizar»: altura 37.5 px, fuente 13 px, padding 8 × 22 px y radio 8 px idénticos. Se conserva `.btn`; el diseño modifica distribución y color, no medidas propias de acción.
- **Accesibilidad:** foco de 3 px comprobado con Tab, navegación y listas semánticas, desplegable nativo de otras mesas con nombre completo y selección actual, encabezados identificados e imágenes decorativas con `alt` vacío. La acción oculta de escritorio/móvil queda fuera de la presentación accesible.

## Verificación y límites

- **61/61 pruebas aprobadas:** `RestaurantViewTests`, `DashboardRenderingTests`, `ServiceWorkspaceTests`. Cinco casos nuevos verifican imágenes de familias 2/4/12, reserva de la comanda y exclusión de canceladas. Se actualizaron expectativas de estados para chips separados, manteniendo comprobaciones de platillo, consumo y alerta.
- Chromium: refrescar la vista, abrir Servicio de la reserva, regresar al detalle, datos reales, navegación entre otras mesas, vínculo de cuenta/estancia, dieta, cantidad/estado del pedido, vacío, «No llegó», teclado, oscuro, grupos de 40 y tamaños de 320 a 1568 px.
- Compilación final correcta, con el aviso NU1902 existente de Identity 10.0.15. La regeneración completa del CSS aislado se comprobó antes de guardar las capturas finales. `git diff --check` sin errores.
- La conexión del host temporal a recursos compartidos se apuntó al puerto de revisión 5177 para independizarla de si Visual Studio seguía activo en 7201. No se interpreta esa preparación del host como una corrección del producto.
- No se cambiaron servicios, modelos, permisos ni registros de la propiedad. No se repitió una suite SQL completa ni pruebas en dispositivo físico.
- Documentación y desvíos actualizados. P3 opcional: evaluar densidad de personas/comanda después de uso operativo con grupos grandes. No quedan P0/P1/P2 en este alcance.

**Entrega:** propuesta 2 implementada; revisión visual general y enfocada tras ajustes; navegación y tamaños verificados; bitácora actualizada. La revisión queda en 5177 y Visual Studio recoge los cambios al recompilar. Sin commit, publicación ni despliegue.

final result: passed

## Ajuste de Datos de la reserva · 11 de diciembre de 2026

El usuario pidió aprovechar el espacio blanco del bloque. Se aplicó una superficie teal suave del tema, titular a todo el ancho y cuatro datos en dos columnas, con iconos, separadores y etiqueta de estado. Se conservan los valores reales y los botones nativos.

Petición posterior: reforzar los cinco iconos y mejorar «Todavía no pide». Los iconos usan bases teal y la comanda vacía una superficie lila con borde discontinuo, cubiertos/reloj y orientación para registrar el primer platillo en Servicio. Compilación de `aurastay-table-detail-icons` correcta con el aviso NU1902 existente. Chromium comprobó los cinco iconos, ausencia de errores de página y desbordamiento en 768/390/320 px. Se inspeccionaron las capturas `order-empty-light.png`, `order-empty-dark.png`, `order-empty-320.png` y `booking-emphasis-320.png` en la misma carpeta de evidencia. Se conservan lógica y botones. Revisión en 5177.

Compilación aislada correcta en `aurastay-table-detail-accent`, con el aviso NU1902 existente. Chromium verificó los cinco datos, claro, oscuro y anchos de 768, 390 y 320 px, sin errores de página ni desbordamiento del bloque. Se inspeccionaron visualmente `booking-emphasis-light.png`, `booking-emphasis-dark.png` y `booking-emphasis-320.png`; evidencia y resultados en `C:/Users/devjara16/AppData/Local/Temp/aurastay-table-detail-design/`. A 320 px la etiqueta de estado ajusta línea sin recortes. `git diff --check` sin errores. No se repitieron pruebas de lógica para este ajuste de presentación.

final result: passed

## Ficha y ticket · última maqueta aprobada

**Referencia vigente:** `C:/Users/devjara16/.codex/generated_images/01a26621-a13b-7301-9876-567bce14fd35/exec-5382a87a-33c4-40d2-9d48-c56899255ab4.png`, aprobada expresamente después del ajuste de Dieta y alergias. Sustituye la propuesta anterior en los tres bloques. Implementación en la misma ruta del detalle, puerto 5177.

**Resultado:** reserva con cabecera teal, iconos visibles y datos en parejas; dieta con escudo, documento, contenido original y recordatorio; comanda vacía con cabecera, perforaciones y separador de ticket. Se conserva el pedido real por silla, alertas, precios, estado y cuenta. El resumen bajo la mesa se elimina porque los mismos datos aparecen en la reserva.

**Comparación inspeccionada:** `ticket-comparison.png` contiene referencia y aplicación juntas, en la misma reserva de Camila Gallardo y estado pendiente sin pedido. Fuente de 1488 × 1058 px; captura de aplicación en viewport de 1568 × 1004 CSS px, densidad 1. Se recorta la navegación de la captura y se normalizan ambas vistas a 744 px de ancho. Se mantienen las fuentes y medidas nativas del producto: la aplicación es más compacta que la imagen generada. También conserva el dato de comensales sin nombre y la navegación contextual existente. No se añaden datos para rellenar la comanda.

**Corrección tras primera revisión:** faltaba el borde perforado del ticket; se añadió una máscara CSS de su superficie. Se recapturó y comparó después de la corrección. El icono de ticket usa Tabler, sin sustituir las ilustraciones existentes. No quedan P0/P1/P2 en este alcance.

**Evidencia final:** `ticket-after-live-detail.png`, `ticket-after-live-dark.png`, variantes 1280/1024/768/390/320, `ticket-after-order.png`, `ticket-after-order-dark.png`, `ticket-after-order-320.png`, `ticket-after-many-320.png` y `ticket-qa-results.json`, dentro de `C:/Users/devjara16/AppData/Local/Temp/aurastay-table-detail-design/`. Se inspeccionaron comparación, oscuro, móvil y dieta con comanda. Chromium verificó actualización, navegación a Servicio, retorno al detalle, estancia/cuenta, otras mesas, nota original, líneas canceladas, grupos de 40, teclado y «No llegó». Sin errores de página/consola ni desbordamiento horizontal en la ejecución final.

El host temporal de escenarios necesitó servir los recursos del producto mediante un proxy del mismo origen para evitar fuentes bloqueadas por CORS; esta preparación se limitó al host temporal. Los datos de esos escenarios viven en memoria. La reserva real se consultó sin modificarla.

**Validación:** 61/61 pruebas entre `RestaurantViewTests`, `DashboardRenderingTests` y `ServiceWorkspaceTests`. Compilación aislada final `aurastay-table-ticket-polish` correcta, aviso NU1902 existente de Identity 10.0.15. Botones de Servicio y estándar: altura 37.5 px, fuente 13 px, padding 8 × 22 px y radio 8 px iguales. Sin cambios de servicios, permisos o modelos; sin suite SQL completa ni dispositivo físico. Bitácora, desvíos y documentación técnica actualizados. `git diff --check` sin errores.

final result: passed

## Propinas · propuesta 3

**Referencia seleccionada:** `C:/Users/devjara16/.codex/generated_images/01a26621-a13b-7301-9876-567bce14fd35/exec-04d19bd2-eda4-4e4e-8a65-90c3af4de7b9.png`. El usuario eligió la tercera imagen mostrada. Implementación en `http://localhost:5177/restaurant/tips`, sin ocupar el 7201 de Visual Studio.

**Distribución:** saldo y origen en una columna teal, equipo y propuesta de reparto al lado; cuentas e historial debajo. Se conservan el cálculo de `TableCheckRules.Suggest`, selección inicial por cuentas atendidas, monto manual decimal, propuesta parcial, comando de reparto, mensajes de error y permisos de `Tips`. `TipsWorkspace` recibe datos y emite eventos, sin inyectar servicios. Durante el registro se deshabilitan las entradas. Solo el encargado recibe controles de reparto.

**Comparación:** `comparison.png` presenta la referencia y el componente real juntos en el escenario de seis cuentas, terminal $900, efectivo $600, ya repartido $300, saldo $1,200 y tres partes de $400. La fuente mide 1488 × 1058 px; Chromium usa viewport 1568 × 1004 CSS px, densidad 1. Se recorta el menú lateral de la fuente y los controles del host de la captura para comparar el área de Propinas normalizada a 630 px. Tipografía, botones y ritmo de tabla siguen el tema del producto; no se fuerza el tamaño de la imagen generada. El historial presenta cada persona e importe en líneas separadas para mejorar lectura de nombres largos. No se estira la tarjeta de historial hasta el alto de la tabla.

**Datos reales:** el día consultado está en ceros; `live-desktop.png` muestra los estados vacíos de saldo, cuentas e historial. No se inventaron propinas en SQL. El host temporal de escenarios usa únicamente datos de memoria y su registro simulado no llama al servicio ni genera salidas de caja.

**Hallazgo corregido:** P2, el ancho completo del campo manual más su margen podía exceder el espacio de la fila en móvil. Se restó el margen al ancho disponible; se recapturaron `manual-390.png` y `manual-320.png`, se comprobó el ancho interior de la lista y se repitió la revisión. La comparación final, móvil y oscuro fueron inspeccionados después del ajuste. No quedan P0/P1/P2 en este alcance.

**Evidencia:** `C:/Users/devjara16/AppData/Local/Temp/aurastay-tips-design-qa/`: `comparison.png`, `live-desktop.png`, `live-dark.png`, `fixture-desktop.png`, `fixture-dark.png`, variantes live/fixture 1024/768/390/320, manual 390/320, `manual-partial.png`, `read-only.png`, `empty-320.png` y `results.json`. Se revisaron fuentes, iconos, contraste, alineación, bordes y ajuste de texto. La tabla conserva encabezados y totales; en móvil se sustituye visualmente por fichas semánticas con hora, mesa, cuenta, persona que cobró y ambos medios.

**Validación:** 35/35 pruebas entre `TipsWorkspaceTests`, `RestaurantReadOnlyRenderingTests`, `TableCheckRulesTests` y `ServiceWorkspaceTests`, incluidos nueve casos nuevos. Chromium comprobó cambio de fecha y navegación a Servicio con datos reales; selección, tres métodos, exceso, parcial, historial tras registro en memoria, perfil de consulta, estados vacíos, foco de 3 px, claro/oscuro y 320–1568 px. Resultado final sin errores de página/consola ni desbordamiento del componente o documento; el campo manual tampoco desborda su lista. Botón de registro y Servicio: altura 37.5 px, fuente 13 px, padding 8 × 22 px, radio 8 px iguales.

**Entorno y límites:** el host de prueba usa el contenedor `.page` y el proxy de recursos del mismo origen para aplicar el tema de marca real. Sus advertencias de auditoría NuGet al preparar el host no afectan los archivos de dependencia del producto. Compilación final aislada `aurastay-tips-final` correcta con el aviso NU1902 existente de Identity 10.0.15. `git diff --check` sin errores. Sin cambios de servicios/modelos/permisos, sin reparto real, sin suite SQL completa ni dispositivo físico. Bitácora, notas técnicas y desvíos actualizados; cambios locales sin commit o despliegue.

final result: passed

## Propinas · ajuste de estados vacíos

**Alcance:** feedback sobre los vacíos de la propuesta 3 ya implementada y aprobada. Se conserva el diseño circundante. Base visual: `live-desktop.png`; intención del usuario: mejorar la explicación y el siguiente paso, con una presentación menos estática. No se abre una nueva dirección de pantalla.

**Resultado:** reparto sin saldo con guía y enlace a Servicio; cuentas sin propina con acción para enfocar el calendario; historial con explicación de personas, importes, hora y salida de caja. Iconos Tabler sobre tonos teal/azul/ámbar; entrada de 350 ms y movimiento decorativo de cuatro segundos una sola vez. Hover/foco desplaza suavemente el icono. Con movimiento reducido no hay animación, transición ni transformación decorativa. «Todo repartido» conserva su propio mensaje y no se confunde con un día sin propinas.

**Hallazgo corregido:** P2, el enlace de fragmento del calendario desplazaba la página sin enfocar el campo. Se sustituyó por un botón y callback al padre que ejecuta `ElementReference.FocusAsync`. La prueba final con teclado confirma `document.activeElement.id === 'tips-day'`.

**Comparación final inspeccionada:** `empty-refined-comparison.png`, antes y después juntos con el mismo día real en ceros, viewport 1568 × 1004 CSS px y densidad 1; ambas capturas del contenido se normalizan a 630 px de ancho. Se conservan saldo, cabecera y distribución. Los bloques vacíos incorporan jerarquía, guía y acciones sin simular carga o resultados. También se inspeccionaron oscuro y 320 px después de las correcciones. No quedan P0/P1/P2 en este alcance.

**Evidencia:** carpeta `C:/Users/devjara16/AppData/Local/Temp/aurastay-tips-design-qa/`: `empty-refined-desktop.png`, `empty-refined-dark.png`, variantes 1024/768/390/320, `empty-refined-reduced-motion.png`, `empty-refined-comparison.png` y `empty-refined-results.json`. Chromium verifica las tres guías, ausencia de acción de registro sin saldo, navegación a Servicio, foco del calendario con Enter, botones nativos iguales (37.5 px, 13 px, padding 8 × 22 px, radio 8 px), animación finita, preferencia de movimiento reducido y cero desbordamiento de componente/documento. Ejecución final sin errores de página.

**Validación y límites:** las 35 pruebas de Propinas, consulta, reglas y Servicio pasan durante este ajuste. Compilación aislada final `aurastay-tips-empty-focus` correcta con el aviso NU1902 existente. La regeneración completa del CSS aislado se comprobó antes de las capturas finales. No hay cambios de servicios, modelos, reglas o registros SQL, ni reparto real. No se repitió una suite SQL completa ni dispositivo físico. Documentación actualizada; revisión en 5177 y Visual Studio en 7201 al recompilar.

final result: passed

## Propinas · calendario homologado y espacio del historial

**Petición:** el usuario aprobó los vacíos y pidió separar mejor Repartos registrados de la tarjeta principal y utilizar el calendario existente de AuraStay. Se conserva el resto de la propuesta 3.

**Resultado:** `AppDatePicker` compartido sustituye el campo de fecha nativo. Flatpickr en español, sin teclado móvil nativo, hasta hoy, año de solo lectura y apertura desde «Consultar otro día». Se añadieron `Disabled` opcional y `OpenAsync` al componente compartido, manteniendo los valores por defecto de los consumidores anteriores. El botón enfoca la entrada visible y abre el popup. Espacio exterior de 28 px bajo el bloque principal, separación entre columnas de 24 px y margen interior de historial de 24 px en escritorio/20 px en móvil.

**Comparación y evidencia inspeccionadas:** `calendar-spacing-comparison.png` reúne la captura anterior aprobada `empty-refined-desktop.png` y `calendar-spacing-desktop.png` con el mismo día real en ceros; viewport 1568 × 1004 CSS px y densidad 1, contenido normalizado a 630 px de ancho. También se inspeccionaron `calendar-popup-dark.png` y `calendar-popup-320.png`. Se conserva la distribución y no hay nuevos P0/P1/P2. Carpeta `C:/Users/devjara16/AppData/Local/Temp/aurastay-tips-design-qa/`, variantes popup/spacing 768/390/320 y `calendar-spacing-results.json`.

**Validación:** 25/25 entre `AppDatePickerTests`, `TipsWorkspaceTests` y `RestaurantReadOnlyRenderingTests`; seis casos nuevos para fechas válidas, límites, fecha inválida y control deshabilitado. Chromium comprobó apertura con Enter, foco visible, selección del 10 de diciembre y retorno al 11, fechas futuras deshabilitadas, año de solo lectura, oscuro y anchos 768/390/320. El popup queda dentro del viewport (en 320 px: x=8, ancho=304) y el componente no desborda. Se abrió además el selector mensual de Disponibilidad y se comprobaron sus doce meses, para revisar al consumidor previo. Ejecución sin errores de página.

Compilación aislada `aurastay-tips-calendar` correcta, aviso NU1902 existente de Identity 10.0.15. Bitácora y notas del módulo y componente compartido actualizadas. Sin cambios de servicios, reglas de reparto, registros SQL, dependencias ni publicación. No se ejecutó una suite SQL completa ni dispositivo físico. Revisión en 5177, Visual Studio en 7201 al recompilar.

final result: passed

## Propinas · margen exterior inferior de historial

Corrección de `.tips-history`: se añade `margin-bottom: 3rem`. El ajuste anterior de padding y separación superior no resolvía el contacto de la tarjeta con el borde inferior de su contenedor. Chromium mide margen calculado y espacio real de 48 px entre la tarjeta y el final del contenedor, en 1568 y 320 px; sin desbordamiento ni errores de página.

Se inspeccionaron `history-margin-1568.png` y `history-margin-comparison.png`, antes/después juntos sobre la misma vista real en ceros, con ancho normalizado de 630 px. Evidencia, captura móvil y `history-margin-results.json` en la carpeta temporal de Propinas. Sin cambios de comportamiento o nuevos P0/P1/P2. Compilación aislada `aurastay-tips-history-margin` correcta con el aviso NU1902 existente; no se repiten pruebas de lógica para esta regla CSS. Documentación actualizada y `git diff --check` sin errores.

final result: passed

## Servicio · referencia cb47b85e y Propinas solo hoy · 12 de diciembre de 2026

**Referencia vigente:** el usuario indicó expresamente `C:/Users/devjara16/.codex/generated_images/01a26621-a13b-7301-9876-567bce14fd35/exec-cb47b85e-b7cc-4e07-886d-c9f65d1ccaab.png`. Sustituye la referencia previa de propuesta 2. No se generó otra dirección ni se volvió a pedir selección.

**Servicio:** directorio a la izquierda, todas las sillas en tarjetas en el centro y carta a la derecha. Búsqueda de reservas sin acentos, filtros reales de estado y paginación de ocho con `PageSlice/TablePager`. La silla seleccionada determina el destino de la carta, sin plegar las demás. Total y acciones dentro de la comanda; acciones por platillo en menús nativos de puntos. Se mantienen notas existentes, alergias de silla/mesa, cantidades, estados, permiso de consulta, agotados y confirmación individual antes de servir un choque. La página usa los mismos métodos y stores. No se incorporan botones de notas sin función.

**Revisión corregida:** P2, el resumen inferior sticky podía tapar líneas de la comanda al capturar una lista larga. Se dejó en el flujo de la columna, se acotó el desplazamiento de las sillas y se compactaron las acciones en menús por platillo. Tras ello se recapturó y comparó el diseño final. Se ajustaron alturas de las tres superficies y encuadre de la ilustración. No quedan P0/P1/P2 en este alcance; P3 opcional: evaluar densidad de filtros según uso con muchos turnos.

**Comparación inspeccionada:** `comparison.png` muestra fuente y componente real juntos, con la misma reserva de ejemplo Camila Gallardo, dos personas, externa, sentada; Silla 1 activa, Rib eye $890 pendiente, verduras $280 pendientes, pulpo $620 en cocina con choque de mariscos; total $1,790. Fuente 1488 × 1058 px; Chromium 1568 × 1004 CSS px, densidad 1. Se recortan sidebar/cabecera de la fuente y controles del host para normalizar el área de trabajo a 660 px de ancho. Se conserva la tipografía y medidas de botones del producto; etiquetas de dieta y control de alergias de toda la mesa siguen disponibles aunque la imagen los simplifique. La comparación usa solo datos de memoria; no se sembraron pedidos en SQL.

**Datos reales y tamaños:** se consultó la ruta indicada de Servicio y su estado actual sin escribir. No se supuso que la mesa siguiera pendiente: ahora la reserva real ya contiene un pedido y está sentada. La lista diaria proviene de `Desk.Today`; no se fabricaron reservas para poblarla. En anchos menores se conserva el selector compacto y la alternancia Comanda/Carta. Se inspeccionaron escritorio, oscuro y móvil; el escenario de 40 sillas mantiene su desplazamiento acotado.

**Calendario de Propinas:** `Min = Max = Desk.Today` y el callback rechaza fechas distintas al día operativo. Acción renombrada a «Ver día del servicio». Flatpickr solo ofrece el mes actual, año limitado y un único día habilitado; el resto se atenúa. Chromium comprobó `min=max=value=2026-12-12`, un día habilitado y una opción de mes; popup dentro del viewport a 320 px. La restricción pertenece al consumidor Propinas y no limita los otros calendarios.

**Evidencia final:** `C:/Users/devjara16/AppData/Local/Temp/aurastay-service-reference-qa/`: `comparison.png`, `fixture-desktop.png`, `fixture-dark.png`, variantes live/fixture 1024/768/390/320, carta móvil, `confirmation.png`, `many-320.png`, `tips-today.png`, `tips-calendar-today.png` y `results.json`. Chromium prueba búsqueda/filtros, selección de silla, agregar/quitar en memoria, choque y segundo toque de confirmación, consulta, agotado, tamaños, oscuro y calendario diario. Ejecución final sin errores de consola/página ni desbordamiento de componente/documento.

**Validación:** 44/44 entre `ServiceWorkspaceTests`, `ServiceTableDirectoryTests`, `TipsWorkspaceTests`, `AppDatePickerTests`, `RestaurantReadOnlyRenderingTests` y `TableCheckRulesTests`. Tres nuevos casos del directorio verifican búsqueda/filtros, paginación y bloqueo mientras se opera; el caso de alertas de Servicio ahora verifica ambas tarjetas de silla. Compilación final aislada `aurastay-service-reference-final` correcta con el aviso NU1902 existente. `git diff --check` sin errores. Sin cambios de servicios/modelos, escrituras de prueba SQL, suite SQL completa ni dispositivo físico.

Revisión en `http://localhost:5177/restaurant/service?restaurante=b1a5a000-0000-4000-8000-000000000001&mesa=01a26727-3f50-741b-b54e-13bf45d5421a`; Propinas en el mismo puerto. Visual Studio conserva 7201 y recoge el cambio al recompilar. Documentación y bitácora actualizadas; sin commit ni despliegue.

final result: passed


## Detalle de unidad · propuesta 1 · 14 de diciembre de 2026

**Fuente:** primera imagen mostrada, `exec-9f01b4e2-dc64-43a5-9b94-967ad8c89297.png`, en `%CODEX_HOME%/generated_images/01a2752e-63fd-7172-88dc-a1e5cba64849/`. Se abrió la imagen antes de implementar. Se reutiliza la puerta ocupada ya aprobada; no hay imágenes nuevas.

**Implementación:** `DashboardUnitDetail.razor` y su CSS aislado. Revisión con datos reales en `http://localhost:5181/inicio/unidad/0199c0de-0002-7000-8000-000000000000`. Estado idéntico a la fuente: Cabaña Marea, ocupada, tres adultos, Mateo/Diego/Bruno, 14–19 dic, cinco noches, saldo $16,293, sin pedidos, portal sin acceso, cerradura activa y cero de tres pulseras. La aplicación conserva además el folio AUR-2026-0013, omitido por la imagen.

**Comparación conjunta:** `%TEMP%/aurastay-unit-proposals/comparison.png` y `comparison-detail.png`, abiertas y revisadas, muestran fuente e implementación en el mismo input. Fuente 1488 × 1072 px y navegador 1488 × 1072 CSS px, densidad 1; la página real requiere desplazamiento vertical y su captura completa es más alta. La comparación general conserva el mismo ancho; la enfocada recorta la fuente y normaliza el contenido a 720 px. Se mantiene el encabezado, sidebar y tipografía nativos, que tienen proporciones diferentes a la maqueta generada. La comparación enfocada mantiene la navegación en la captura real: esa diferencia de encuadre no se evalúa como defecto.

**Primera revisión y corrección:** el formulario vertical y filas de huéspedes demasiado altas alejaban el ritmo del diseño elegido (P2). Se compactaron las filas y se alinearon Pulsera/Para en dos columnas en escritorio, manteniendo los controles originales; las superficies principales comparten altura. La recaptura final y comparación enfocada confirman la corrección. No quedan P0/P1/P2. P3: el icono Tabler del vacío es una campana de servicio en lugar de la bandeja ilustrada de la maqueta; no afecta lectura ni acciones.

**Cinco superficies revisadas:** tipografía y botones originales del producto; espaciado y jerarquía de dos columnas con pedidos debajo; color teal/pasteles mediante variables del tema y mezclas adaptables a oscuro; puerta WebP nítida, completa y sin deformación; contenido real, nombres, roles, fechas, saldo y estados conservados. La ilustración es decorativa y no representa distribución física. Iconos Tabler, sin dibujos SVG propios ni title nativo nuevo. La lista conserva los roles de menores/sin nombre y el borde punteado antes de llegada.

**Verificación final en Chrome:** anchos 1568/1280/1024/768/390/320 px, componente y documento con cero desbordamiento; `after-dark.png`, `after-320.png` y escritorio inspeccionados. Menú de unidades con ocho enlaces reales y unidad actual marcada, apertura con teclado y foco de 3 px; formulario con autocomplete off, Poner desactivado vacío/activado con entrada, selector de destinatario y limpieza sin enviar; enlaces al folio y Atención al huésped, actualización y conservación del saldo. Botones estándar y Abrir la reserva: fuente 13 px, padding 8 × 22 px, radio 8 px y altura 37.5 px. Sin errores de consola/página en la última ejecución fuera del aislamiento; el primer navegador restringido bloqueaba recursos externos. Resultados en `qa-results.json`. No se ejecutaron asignaciones/devoluciones reales ni hardware físico. Los estados de pedidos con líneas y nombres pendientes siguen cubiertos por las pruebas existentes de renderizado; no se introdujeron datos de demostración en SQL.

**Validación:** compilación final correcta en `%TEMP%/aurastay-unit-detail-final`, con NU1902 preexistente de Identity 10.0.15. 53/53 pruebas existentes entre ReceptionViewTests y DashboardRenderingTests, sin base de datos. El proyecto de pruebas también reportó avisos existentes NU1902/NU1903 de Microsoft.Extensions.Identity.Core; no se modificaron dependencias. No se ejecutó la suite SQL completa. Documentación técnica, desvíos y frontendhandoff actualizados. Sin commit, PR ni despliegue; Visual Studio conserva 7201 y recoge el cambio al recompilar.

final result: passed
