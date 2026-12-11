# Multimedia · Penpot · 9 de diciembre de 2026

final result: blocked

## Corrección del dashboard tras rechazo de la primera adaptación

El usuario indicó que la adaptación era genérica y no coincidía con el tablero.
Se abrió nuevamente la fuente 08 y se releyeron medidas: encabezado 28 px,
indicadores 30 px, títulos de panel 16 px y proporción gráfica/lateral 802:494.
Se verificó que el CSS se servía con estado 200; se identificó en código una
herencia incorrecta de h2 fuera de card-header.

Se reemplazaron las tarjetas genéricas por paneles propios, se corrigió la
jerarquía tipográfica, se aplicó la proporción 1.62:1 y se reconstruyeron los
estados con la paleta suave coral/ámbar/teal/azul y versiones oscuras.
Botones y fuente del sistema conservados. Pruebas de render para comprobar
que la revisión de apariencia conserva estados, datos, divisas y permisos.

Estos son cambios de implementación, no hallazgos de una comparación visual:
falta captura del resultado en navegador. Sigue pendiente la autorización de
Playwright requerida por la regla Browser user de critical-overrides.md.
No se marca aprobada la fidelidad ni las vistas móvil/oscuro.

final result: blocked

## Dashboard · revisión de contenido y comportamiento

Se contrastaron los entornos por consultas de solo lectura: la copia UAT
anterior tenía cero unidades y estancias; Development tiene ocho unidades
activas y actividad registrada para hoy. La revisión se cambió a Development.

DashboardWeek muestra periodos concretos, ocupación ponderada, mayor demanda,
llegadas y siete noches seleccionables con cifras. Libres se calcula restando
ocupadas a la capacidad vendible. DashboardToday expone los asuntos de hoy con
sus enlaces. La página se actualiza cada minuto, indica la hora y cancela el
temporizador al cerrarse.

Evidencia: 15/15 pruebas de componentes, incluido cambio de noche, estados sin
capacidad y lista de asuntos. HTTP autenticado 200 en https://localhost:7215/:
se reciben los siete botones, los indicadores de Development y los asuntos de
hoy; el lunes 14 tiene 100% previsto y cero habitaciones libres. Se confirmó
que la llegada de hoy ya fue recibida y que hay dos salidas pendientes. No se
insertaron registros de ejemplo para esta revisión.

No hubo captura ni ejecución de JavaScript en navegador. La lectura del HTML
no acredita que ApexCharts se haya dibujado ni valida interacciones de puntero,
apariencia, móvil, temas o comparación con Penpot. El permiso de Playwright
solicitado anteriormente sigue sin respuesta. Por esa razón se mantiene
bloqueada la validación visual, aun con el contenido autenticado comprobado.

final result: blocked

## Referencia y estado

- Fuente: Penpot, página `mejoras`, tablero `01 · CMS / Biblioteca de medios · Vacío`, ID `103dd190-b701-803e-8009-1225b7eee3b8`.
- Captura fuente: exportación PNG abierta durante esta sesión, 1440 × 960; copia SVG en `C:/Users/devjara16/AppData/Local/Temp/aurastay-media-penpot-reference.svg`.
- Estado objetivo: biblioteca vacía con permiso de edición, tema claro.
- Implementación: `/modulos/cms/medios`, copia temporal en `http://localhost:5173`.
- Captura de implementación, comparación conjunta y normalización: pendientes. No se ha realizado una comparación visual de la implementación.

## Revisión pendiente

El navegador integrado no está disponible. Se solicitó autorización para usar Chromium con Playwright directamente, conforme a la guía de Product Design; la respuesta sigue pendiente. No se declara aprobada la fidelidad visual ni las interacciones.

Revisar tipografía, espacios, colores, ilustración y textos con ambos artefactos abiertos en una misma comparación. Se conserva la tipografía y el color primario configurado del producto; Penpot especifica Open Sans y #0d7b76. El marco de navegación existente queda fuera del cambio solicitado.

## Implementación realizada

- Cabecera CMS / MULTIMEDIA, tarjeta Tus imágenes y contador basado en el catálogo real.
- Estado vacío con ilustración SVG exportada directamente desde las capas originales de Penpot; sin recreación manual.
- Selector nativo de archivos sobre el área central para clic, teclado y soltar archivos. Conserva el servicio de subida y sus permisos y validaciones.
- Notas de formatos, límites, protección de imágenes en uso y consejo inferior.
- Estilos aislados con adaptación móvil y variables para tema oscuro.

## Verificación realizada

- `dotnet build src/AuraStay.Web/AuraStay.Web.csproj --no-restore -o C:/Users/devjara16/AppData/Local/Temp/aurastay-media-preview`: cero errores y cero advertencias.
- `git diff --check`: sin errores de espacios.
- La compilación inicial en la salida habitual encontró el ejecutable en uso; la compilación temporal evita detener las instancias existentes.
- Cloudinary no está configurado en el ambiente local. La subida real a Cloudinary no está validada.
- No se han probado interacciones ni errores de consola en navegador.

## Checklist para cerrar

1. Obtener la respuesta a la autorización pendiente y capturar la implementación en Chromium.
2. Comparar el contenido de multimedia a 1440 × 960, normalizando el ancho del panel respecto a la navegación existente.
3. Comprobar 390 y 320 px, teclado, modo oscuro, selección y arrastre de archivo inválido/superior al límite sin guardar datos.
4. Corregir diferencias P0/P1/P2 y repetir la comparación; actualizar este informe con evidencia antes de declarar aprobado el diseño.

## Modal Nueva sección · actualización del 9 de diciembre

final result: blocked

- Fuente abierta: captura PNG exportada de `103dd190-b701-803e-8009-1225f90e5590`, tablero 02 de la página mejoras. Captura 1576 × 1432 con margen transparente y sombra; contenido del modal 960 × 736 CSS px. Copia SVG de exportación real: `C:/Users/devjara16/AppData/Local/Temp/aurastay-create-penpot-export.svg`.
- Estado objetivo: tema claro, crear sección en Inicio, Portada principal, ES, nombre vacío, publicación desmarcada.
- Implementación: `Sections.razor`, estilos aislados `Sections.razor.css`, `/modulos/cms/secciones`. Copia temporal actualizada en `http://localhost:5174`.
- Captura de implementación, viewport y comparación conjunta: pendientes. No hay navegador integrado y sigue pendiente la autorización para Playwright directo. No se realizaron pruebas de interacción ni revisión de consola.
- Tipografía: se mantiene la familia configurada del producto; el objetivo usa Open Sans. Tamaños del modal: título 25, pasos 15, campos 13, ayudas 11/12 px.
- Espaciado: ancho máximo 960, columnas 558/402, relleno de cabecera y formulario de 28 px, tarjetas de selección de 100 px y campos de 44 px. Pendiente de medición renderizada.
- Colores: encabezados #142e49, ayudas #6d7d92, bordes #e1e8ef y panel de vista previa #f3f8f6. Acentos y selección usan la marca configurada; tema oscuro usa las variables existentes.
- Assets: miniatura extraída del SVG de Penpot con las capas originales en su orden, sin ilustración recreada. Otras vistas previas reutilizan SectionPreview y datos de ejemplo locales que no se transfieren al borrador.
- Texto: se sigue la referencia salvo la tarjeta editorial, denominada Texto de presentación para respetar la capacidad actual del bloque manifesto. Más bloques conserva los ocho tipos del catálogo real.
- Verificación: compilación temporal sin errores ni advertencias; git diff --check correcto.
- Falta: captura y comparación de ambas columnas a ancho 960; comprobar 768, 390 y 320 px, tema oscuro, navegación de teclado, selección de los ocho tipos, nombre obligatorio, cancelación, Escape, preparación y errores de duplicidad sin guardar datos.
- No se declara fidelidad aprobada hasta obtener evidencia visual y corregir cualquier diferencia P0/P1/P2.

## Secciones sin contenido · tablero 04 · 9 de diciembre

final result: blocked

- Fuente visual abierta: exportación PNG del tablero `04 · CMS / Tu sitio aún no tiene secciones`, ID `103dd190-b701-803e-8009-1233925effb2`, 1440 × 960. SVG original exportado en `C:/Users/devjara16/AppData/Local/Temp/aurastay-sections-empty-penpot.svg`.
- Estado objetivo: cero bloques reales, tema claro, edición permitida, filtros iniciales.
- Implementación: `/modulos/cms/secciones`, clase condicional `cms-sections-first-start`; ilustración `cms-sections-empty.svg` extraída del SVG original conservando orden y transformaciones de las capas. Recorte vectorial 220 × 140, sin imágenes externas.
- Tipografía: familia del producto conservada, título de página 26, estado vacío 23, descripción 13 y ayuda 11 px. Penpot utiliza Open Sans.
- Espaciado: cuatro indicadores de 106 px, panel redondeado, ilustración, llamada a crear y ayuda inferior. Estilos específicos solo durante el estado vacío, con adaptación de filtros y tarjetas en móvil.
- Colores: títulos #142e49, ayudas #6d7d92, bordes #e1e8ef, superficies blancas; marca y modo oscuro usan las variables existentes del producto.
- Contenido: copiado del tablero. Indicadores sin porcentajes ni fecha de modificación cuando no hay contenido: ES / EN, Sin contenido todavía, Sin cambios. En solo lectura no se presenta el botón de crear.
- Interacción implementada: Crear mi primera sección prepara home / hero en el modal existente, respetando idioma y permisos y dejando publicación desmarcada; no persiste hasta guardar. Filtros siguen disponibles y su botón de limpiar aparece si se cambian. El estado sin resultados de filtros sigue siendo distinto del sitio vacío.
- Captura de implementación y comparación conjunta normalizada: pendientes, al igual que escritorio/móvil, teclado, transición de vacío a contenido y consola. No hay navegador integrado y continúa pendiente la autorización anterior de Playwright directo. No se declara aprobado el diseño visual.

## Corrección solicitada: legibilidad y botones

El usuario pidió aumentar los textos por considerarlos demasiado pequeños y
homologar Plantilla, Biblioteca de medios y Nueva sección. Esta preferencia
sustituye la escala pequeña del tablero 04: textos de interfaz de 14 px, cuerpo
de bienvenida de 16 px y títulos de 26/28 px. Los tres botones comparten ancho,
altura mínima de 46 px, texto de 14 px, iconos de 20 px, relleno y radios.
En móvil se apilan a ancho completo. Pendiente la comprobación visual en navegador
por la autorización anterior de Playwright; no se declara QA visual aprobado.

## Corrección de homologación: criterio definitivo del usuario

El objetivo es compartir los estilos del resto del panel. Se retiró la escala
independiente y los botones de ancho fijo del ajuste anterior. Referencias de
código: Properties.razor, RateRules.razor, RateRuleKpiRow.razor y ServiceCatalog.razor.
Secciones reutiliza sus clases: page-title fs-18, etiquetas fs-12, ayudas fs-11,
valores h5, avatar-md, botones btn-sm y campos nativos form-control/form-select.
La ilustración y los textos de Penpot se conservan. La nueva indicación del usuario
prevalece sobre el tamaño de texto del tablero y sobre el ajuste local anterior.
Comparación visual de páginas y tamaños renderizados pendiente de autorización
para Chromium/Playwright. final result: blocked

## Multimedia: homologación de acciones con el resto del panel

La cabecera reutiliza las clases nativas del panel (page-title fs-18, descripción
fs-12, btn-sm y gap-2). Orden DOM y visual: Volver a Secciones primero, Subir
imagen al final. Se quitaron tamaños e iconos propios, incluidos los del botón
Subir mi primera imagen. Se conservan autorización y carga nativa de archivos.
No se ha comprobado en navegador: sigue pendiente la autorización de Playwright.
final result: blocked

## Multimedia: márgenes solicitados

Cabecera con 24 px inferiores y acciones separadas 16 px. La regla scoped
.cms-media-page > .cms-media-page-heading.page-header-breadcrumb prevalece
sobre el margen negativo del tema en estilos de cabecera light/dark/color.
Carga inicial con grupo mt-4, gap-3 entre botón y ayuda y gap-2 para icono/texto;
se mantienen los tamaños de botones del panel. Revisión visual pendiente.
final result: blocked

## Reservas: apariencia 05/06 con diseño actual protegido

final result: blocked

- Fuentes abiertas: capturas PNG de tableros 05 y 06 (1440 × 1120), página mejoras. Modales exportados en `C:/Users/devjara16/AppData/Local/Temp/aurastay-booking-05-penpot.svg` y `aurastay-booking-06-penpot.svg`.
- Objetivo del usuario: rescatar apariencia, conservar tamaños actuales de textos y botones, distribución y funcionamiento. Esta restricción prevalece sobre medidas de los tableros.
- Implementación: `NewBookingModal.razor`, `/hospitality/bookings`, nueva hoja aislada `NewBookingModal.razor.css`.
- Tipografía y tamaños: se mantienen las clases fs-12/fs-11, h6, btn y btn-sm existentes. No se introducen reglas de font-size ni cambios de ancho del modal o columnas.
- Colores y superficies: acento de marca, resumen blanco, columna derecha con tinte suave, bordes y fondos seleccionados; variables del panel y adaptación oscura. Sombras y bordes pintados sin modificar dimensiones de controles.
- Assets: ilustración sin extras extraída de las tres capas originales del tablero 06. SVG vectorial 88 × 88, viewBox 36 686 88 88 del modal exportado. Sin imágenes generadas o recreadas.
- Contenido: estados del resumen coherentes con los valores existentes; conteo de extras; vacío solo cuando terminó la lectura sin error. El borrador y los ejemplos no se alteran.
- Diferencias intencionadas: permanecen los tamaños del panel, columnas 7/5, todos los campos requeridos y los botones actuales. No se replica la tipografía pequeña ni la aparente opcionalidad de correo/teléfono del boceto.
- Evidencia funcional: bloque @code idéntico a HEAD; 45/45 pruebas de BookingQuoteTests, BookingCouponValidationTests, BookingPaymentRulesTests y StayTimeTests. Compilación temporal sin errores ni advertencias.
- Captura de implementación, normalización y comparación conjunta: pendientes. No hay navegador integrado y sigue pendiente el permiso de Playwright directo. Falta comprobar modal con/sin extras, selección y cantidades, ambos modos de pago, teclado, scroll, temas y escritorio/móvil en navegador. No se declara aprobado visualmente.

## Ajuste solicitado: iconos y paso 05 Pago

Iconos Tabler verificados en los assets existentes; contenedores con fondo suave
y marca para cabecera/resumen, y pictogramas junto a los números de sección.
Pago con dos etiquetas que contienen los radios originales, textos explicativos,
selección, hover y foco. Anticipo en bloque separado con etiquetas visibles para
importe y método, apilados en móvil. Se conservan utilidades fs-12/fs-11 y tamaños
de campos/botones. Se elimina el mensaje de validación duplicado preexistente.
El bloque @code sigue idéntico al original; no cambian reglas ni registro de pago.
La compilación no sustituye captura visual ni interacción real: ambas permanecen
pendientes de autorización de Playwright. final result: blocked

## Solicitud funcional: importe según divisa y selector de unidad

El anticipo usa CurrencyInput con Currency de QuoteInputs, leído de DefaultCurrency
de la propiedad. Etiqueta con código MXN/USD/EUR y formato cultural con dos decimales;
los importes del modal muestran la misma moneda. El selector conserva su indicación
inicial pero la opción vacía está disabled. Tipografía y tamaños de controles siguen
las clases del panel. Se cubren el parser, formato, centavos y edición renderizada
con pruebas .NET; la prueba de navegación y teclado real sigue pendiente de la
autorización anterior de Playwright. final result: blocked

## Panel de inicio · entrega de Claude del 9 de diciembre

Pantalla implementada sobre el sistema existente: cabecera fs-18, controles
btn-sm, métricas h5, clases de texto nativas y tarjetas custom-card. Estilos
aislados con variables de tema, apilamiento móvil y tabla semanal con scroll
horizontal propio. No se proporcionó un tablero visual nuevo para este panel.

Evidencia funcional: 10/10 pruebas de componentes y 6/6 pruebas SQL del servicio.
No hubo captura ni comparación visual. Siguen pendientes escritorio, 390/320 px,
modo oscuro, teclado y sesiones de Administrador y perfil sin Pagos. No hay
navegador integrado y no se recibió respuesta al permiso anterior para usar
Playwright directo. final result: blocked

## Dashboard · adaptación de la referencia 08 de Penpot

Fuente abierta: tablero `103dd190-b701-803e-8009-1264018d8bda`, «08 · Dashboard /
Dirección y operación · Referencia ejemplodash», 1600 × 2150 px. Se inspeccionó
también la captura ampliada del bloque Control operativo y las medidas de sus
capas. No contiene fotos, avatares fotográficos ni ilustraciones que exportar;
los iconos de interfaz se resuelven con Tabler existente.

Adaptaciones intencionales: tipografía Space Grotesk y escalas nativas del
producto frente a Open Sans del tablero; tamaños existentes de botones y
textos; ingresos mensuales, gráfica semanal y recepción con datos del contrato
actual. No se copian cifras ni usuarios ilustrativos. Personal en turno, metas,
restaurante, paquetes y serie diaria/por hora requieren ampliar el contrato.
La navegación y cabecera globales del producto se conservan.

Código: indicadores separados; gráfica amplia y resumen lateral; tabla de
reservas; seis tarjetas operativas con icono, estado, valor, detalle y enlace
inferior. Se apilan en móvil y las tablas tienen desplazamiento propio.

Evidencia funcional: pruebas de render, permisos por presencia de bloques,
divisas y resumen de pendientes. No equivale a comparación visual.

Bloqueo: no hay navegador integrado. Se solicitó autorización para Playwright
directo según `critical-overrides.md`, sección Browser user: «If you need to use
the Playwright CLI or MCP directly, ask the user before proceeding». No se ha
recibido respuesta. Faltan captura de la implementación y comparación conjunta
con el tablero 08, además de móvil, escritorio, temas y teclado.

final result: blocked

## 2026-12-09 · Revisión final con navegador autorizado

La respuesta «si» autoriza Playwright directo y resuelve el bloqueo de la entrada anterior. El usuario también autorizó datos de ejemplo para revisar los bloques nuevos. Esta revisión corresponde al dashboard completo en Development, con la Vista de ejemplo seleccionada y el mismo contenido ilustrativo del tablero 08.

Fuente: Penpot `08 · Dashboard / Dirección y operación · Referencia ejemplodash`, PNG 1600 × 2150. Implementación: https://localhost:7215/, Chromium autenticado, viewport 1600 × 1100, deviceScaleFactor 1. Evidencia local: `C:/Users/devjara16/AppData/Local/Temp/aurastay-dashboard-design-qa/`.

Se abrieron la referencia, la implementación y `comparison.png`, que coloca ambas juntas con sus áreas de contenido normalizadas al mismo ancho. También se revisaron indicadores ampliados dentro de esa comparación, el panel de detalle de reclamo, capturas móviles y tema oscuro.

### Hallazgos corregidos y recapturados

- P2: elementos accesibles absolutos de las tablas ampliaban el ancho de la página a 534 px en móvil. Se posicionó relativamente cada contenedor de tabla. La recaptura de 320, 390 y 768 px cumple scrollWidth ≤ innerWidth; las tablas conservan desplazamiento propio.
- P2: el teal de enlaces, estados y controles perdía contraste en oscuro. Se añadió el acento claro del dashboard y de la vista de ejemplo. La captura dark.png muestra los controles legibles conservando ámbar y coral.
- P2: el estilo global `a, button { outline: 0 !important; }` ocultaba el foco. Los controles locales lo restablecen en focus-visible. Se verificó Tab hacia Ver ingresos con foco visible y outline solid.

### Comparación visual final

- Tipografía: se conserva Space Grotesk del producto y botones nativos btn-sm. Título 28 px, métricas 32 px y títulos de panel 16 px forman una jerarquía visible. La fuente de Penpot es Open Sans; conservar la fuente existente es una adaptación intencional.
- Espaciado y composición: cuatro indicadores, proporción 1.62:1 entre ingresos y turno, tabla de metas, llegadas/restaurante, paquetes y controles en tres columnas reproducen la estructura. La implementación es más alta por el resumen seleccionable de ingresos, roles y avatares en metas, metas del restaurante y nuevo bloque de reclamos solicitados. Conserva el contenedor y navegación globales del frontend. Estas diferencias son intencionales, no equivalencia píxel a píxel.
- Colores: navy, teal, mint, ámbar y coral conservan las funciones de la referencia; superficies y separadores discretos. El oscuro usa variables propias con acentos claros.
- Imágenes e iconos: la referencia utiliza iniciales e iconos de interfaz, sin fotografías ni ilustraciones. Se usan iniciales y Tabler del producto; no hay assets raster faltantes. ApexCharts dibuja las seis barras y sus ejes.
- Contenido: reproduce los indicadores y personal del ejemplo; agrega tres metas del restaurante y reclamos con prioridad, responsable y siguiente paso. La cabecera y el pie identifican los datos ficticios. Los bloques nuevos todavía requieren contrato operativo para conectarse a datos reales.

### Comprobación funcional

Hoy/Ayer actualiza fecha, serie y total; En progreso deja dos metas; cada persona despliega su asignación; un reclamo abre detalle, se resuelve y aparece en Resueltos. El selector cambia a Operación real y regresa al ejemplo. Recargar restablece los datos locales. Se verificaron 1600, 768, 390 y 320 px, tema oscuro y foco de teclado. Cero errores de consola y cero pageerror en la ejecución final. Pruebas de componentes: 19/19 aprobadas.

No quedan hallazgos P0/P1/P2 abiertos para esta vista de ejemplo. La aprobación estética del usuario y la futura conexión de los bloques nuevos al backend son pasos distintos de esta validación.

final result: passed

## 2026-12-09 · Fondos suaves y paginadores

El usuario aprobó el diseño anterior y pidió fondos suaves en los cuatro indicadores y paginadores. Se interpretó la paginación como navegación de las listas, con la suposición comunicada durante el trabajo.

Se revisaron juntas la referencia del tablero 08 y la nueva captura en `C:/Users/devjara16/AppData/Local/Temp/aurastay-dashboard-polish-qa/comparison.png`, con contenido normalizado al mismo ancho. Se abrieron además desktop.png, kpi-backgrounds.png, dark.png y width-320.png. Se conserva la estructura aprobada; los colores y la paginación son cambios explícitos respecto de la referencia. La implementación usa Chromium a 1600 × 1100 y densidad 1, con capturas adicionales en 768, 390 y 320 px.

- Tipografía: tamaños y familia conservados; contadores y botones de página a 12 px, con foco visible.
- Espaciado: paginadores al pie, separados por línea y con rango alineado a la izquierda. Se ajustan al ancho móvil sin ampliar la página.
- Color: menta para ingresos, azul para ocupación, lavanda para llegadas y arena para restaurante; iconos, bordes y textos de apoyo coordinados. En oscuro los fondos se mezclan con la superficie y los acentos se aclaran.
- Assets: se conservan iconos Tabler, iniciales y gráfico Apex; sin assets faltantes ni cambios raster.
- Contenido: mismos totales y ejemplos, distribuidos en páginas reales. No se inventan registros adicionales; paquetes mantiene una sola página con flechas deshabilitadas.

Comprobación funcional aprobada: seis paginadores, avanzar/retroceder en las cinco listas con varias páginas, filtro del equipo desde página 2 que vuelve a 1, y resolución del último reclamo de página 2 que ajusta a 1. Hoy/Ayer, asignación de personal, filtros de reclamos, cambio de vista y foco de teclado conservan su funcionamiento. Consola y pageerror vacíos; sin desbordamiento de página en los tres anchos responsivos. Pruebas existentes 19/19 aprobadas. No se encontraron hallazgos P0/P1/P2 abiertos.

final result: passed

## 2026-12-09 · Tablas homologadas con la solución

Nuevo objetivo solicitado: las tablas del dashboard deben heredar la apariencia de las tablas existentes. La referencia para esta corrección es la tabla autenticada de `/hospitality/bookings`; se conserva la composición aprobada del dashboard y sus fondos suaves.

Hallazgo P2 corregido: las tablas usaban encabezados grises en mayúsculas y estilos propios, así como un paginador exclusivo. Se retiraron esas sobrescrituras; se adoptaron las clases nativas de tablas y los componentes compartidos TablePager, PageSlice y RowActions. Badges, avatar de responsables y barras de avance usan clases del tema. La tabla de estancias de la vista operativa también hereda el estilo nativo. No se modificaron los componentes comunes.

La comprobación inicial de interacción detectó que abrir el detalle desde RowActions necesitaba notificar el render del padre. Se corrigió y la ejecución final abre y resuelve los reclamos correctamente, incluidos los ajustes de página.

Evidencia: `C:/Users/devjara16/AppData/Local/Temp/aurastay-dashboard-tables-qa/`. Se abrieron la referencia, el dashboard, la comparación conjunta `native-table-comparison.png` con recortes 1:1 de encabezados y primeras filas, capturas en 320 px y modo oscuro. Los estilos calculados de encabezados coinciden con Reservas en tamaño, peso, transformación de texto, padding, borde, fondo y color. El JSON de comparación registra 13.6 px, peso 500, padding 16/20 px, sin mayúsculas forzadas y colores idénticos.

Superficies revisadas: tipografía y espaciado heredados del tema; colores y estados nativos en claro/oscuro; iconos y acciones reales del componente compartido; datos y textos conservados. Las diferencias de columnas y altura de fila responden al contenido, no a una apariencia alternativa. Se conserva el desplazamiento interno de tablas en móvil.

Verificación final: 19/19 pruebas de componentes, seis paginadores compartidos, cambio de página y filtros, detalle y resolución de reclamos, retorno a la operación real, gráfico y foco de teclado. Cero errores de consola y pageerror; sin desbordamiento de página en 768, 390 y 320 px. No quedan hallazgos P0/P1/P2 para la homologación solicitada.

final result: passed
