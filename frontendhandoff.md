# Reparto de trabajo: Codex hace el frontend, Claude hace la lógica

## Cabañas del demo · diseño aprobado aplicado · Codex · 27 de diciembre de 2026

El usuario pidió revisar primero los acuerdos anteriores, ver una propuesta con cinco cabañas completas para `/?vista=reservas` y después aprobó aplicarla. Referencia conservada en `docs/design/cabins/approved-proposal.png`; detalles en el README y `validation.md` de esa carpeta, y en `aurastayprogress.md`, apartado 183.

`DashboardDoors` muestra las cinco variantes WebP con alfa, arquitectura cálida y tarjetas arena, tres columnas en escritorio y dos con ficha intercalada en móvil. La ficha lateral usa la misma imagen. Los estados se muestran como texto/etiqueta y no cambian la arquitectura. La asignación por ID se conserva durante la vida del componente; no es una configuración persistida por unidad. Se mantienen filtros, siete días, permisos, categoría real, reserva exacta, huéspedes, portal y saldos. Paginación 8/16/24 si el catálogo supera ocho; se omite el filtro de categoría si solo hay una. No cambia el detalle completo de unidad ni se eliminan las puertas que usa.

**Comprobado:** compilación aislada y 59/59 pruebas relacionadas; 12 combinaciones Chromium de tamaño/tema y 13 recorridos de interacción, sin errores de página detectados ni desbordamientos. Comparación conjunta y enfocada con la referencia, más inspección de oscuro/móvil. Sin SQL ni operaciones guardadas. La app real tenía ocho alojamientos: se conservan todos; las cinco cabañas de ejemplo solo viven en la vista temporal.

**Revisión:** `http://localhost:5195`, host `%TEMP%/aurastay-cabins-preview`; evidencias `%TEMP%/aurastay-cabins-qa`. La instancia de Visual Studio en 7201 no se reinició ni se sustituyó; al final rechazó la conexión. Recompilar/iniciar en Visual Studio para recoger el cambio en esa dirección. Va en la rama `feature/cabins-dashboard`, con PR a `develop` y la suite completa en verde (2469). Los pendientes de producto que siguen permanecen separados de esta entrega.

## Estado vigente · Claude · 26 de diciembre de 2026

Para continuar, leer este estado y el relevo de correos de Codex que sigue. Las secciones marcadas **«Histórico»** conservan pendientes que ya están resueltos. El cierre integrado del día está en [aurastayprogress.md](aurastayprogress.md), apartado 180; el diseño local de correos y el cierre de esta sesión están en el apartado 181. El diseño de correos va en la rama `feature/guest-email-design`, con PR a `develop` (apartado 182).

### Pendiente de desarrollo

- **Activar el envío de correos:** los correos al huésped y su historial ya están hechos (apartado 179). Falta la clave de Resend y verificar el dominio; antes, quitar de DEV las reservas de ejemplo.
- **Textos en francés y alemán:** que los revise alguien que hable esos idiomas. Están en `GuestEmailTexts.cs`.
- **Sitio público conectado:** páginas del CMS, disponibilidad, precios y reserva, para el cliente que quiera su web hecha por AuraStay.
- **Caja con dos PIN:** probarla en DEV. Antes hay que crear cuentas: hoy solo existe la del Administrador.

Las reservas `AUR-…` de la base son datos de ejemplo: no hay nada que decidir sobre ellas.

### En espera: el equipo aún no se compra

No es trabajo por hacer ahora; se retoma cuando haya etiquetas e impresora.

- Escaneo de etiquetas con Android y iPhone.
- Impresora térmica de 58 y 80 mm.

### Reglas de diseño para una pantalla nueva

- **Sin contenido:** `EmptyState`. **Cargando:** `Skeleton`. **No cargó:** `LoadError` con `Log.ReportLoad`. **Falló una acción:** `Log.ReportAction`. Nunca hechos a mano; ver [ui.md](docs/technical/common/ui.md).
- **Categorías:** las de `core.Categories`, que administra cada negocio. No se escriben listas fijas; ver [categories.md](docs/technical/modules/categories.md).
- **Marca del negocio:** color, textos, Wi-Fi y teléfonos salen de `BrandSnapshot`; nada de textos ni extensiones fijas. Ver [appearance.md](docs/modules/appearance.md).
- **Alta, cobro o reembolso:** el formulario crea el identificador de la operación al abrirse y lo conserva al reintentar; ver [persistence.md](docs/technical/common/persistence.md).
- **Una pantalla visible se acuerda con maqueta** antes de programarla.
- **Una sola base de desarrollo, `AuraStay`**, que comparten la app local y DEV. Una migración nueva se aplica al desplegar `develop`; hasta entonces, su pantalla puede fallar en local.
- **Cuentas:** solo el Administrador y Sistema (inactiva). Los demás roles existen sin nadie asignado, y Gerencia ya no se crea al instalar.

## Correos al huésped · diseño aprobado aplicado · Codex · 26 de diciembre de 2026

Pedido directo del usuario en `/configuration/notifications`: mejorar las previsualizaciones conservando la distribución y las fuentes. Se presentó primero `docs/design/email/guest-emails-proposal.html`; el usuario pidió retirar las fuentes decorativas, aprobó la revisión con las fuentes actuales y después el placeholder generado, y autorizó aplicarlo.

`GuestEmailsPanel` conserva la distribución, el guardado/descarte, los permisos, los idiomas y las opciones de llegada. Recibe marcos discretos de computadora y teléfono, asunto/remitente, contador de caracteres, indicación de datos de ejemplo y ayudas de marca. La computadora ajusta su alto al correo completo; el teléfono tiene desplazamiento interno. `GuestEmailTemplate` conserva su pila tipográfica y los textos/condiciones existentes, con mejor espaciado, fechas, mensaje en arena y pie. Mantiene tablas y estilos inline, más ajustes para anchos de hasta 360 px. `GuestEmailStore` respeta la portada propia seleccionada en Apariencia y usa `/assets/images/aurastay/email-placeholder.jpg` como respaldo; las rutas absolutas de envío siguen pasando por el resolutor existente. No cambian eventos, deduplicación, calendario de envío, contratos HTTP ni datos persistidos.

**Comprobado:** recompilación aislada correcta y 34/34 `GuestEmailTemplateTests`. Chromium con el componente real y datos en memoria: 73 comprobaciones entre cinco correos, cuatro idiomas, dos temas y seis anchos (320–1920 px), más mensaje largo escapado, cambios/descarte, plazo de llegada, pasos opcionales y desplazamiento del teléfono; sin errores de página ni desbordamientos. Capturas de claro/oscuro y móvil inspeccionadas. No se envió correo ni se guardaron cambios del alojamiento; no se ejecutó SQL ni se comprobaron Outlook/Gmail reales.

Artefactos: `%TEMP%/aurastay-guest-email-implementation`, host temporal `%TEMP%/aurastay-guest-email-preview` en `http://localhost:5194`, evidencias/script `%TEMP%/aurastay-guest-email-implementation-qa`. Las comprobaciones no reinician ni sustituyen la instancia de Visual Studio en 7201. Notas técnicas y README del diseño actualizados. Se conserva la maqueta aprobada.

**Cierre de hoy solicitado por el usuario:** detalle consolidado en `aurastayprogress.md`, apartado 181. Rama y HEAD comprobados al documentar: `develop`, `9092b7b`. No queda trabajo de diseño solicitado por esta sesión; la rama, la suite completa y el PR se hicieron el 27 de diciembre (apartado 182). No se retoman los pendientes históricos ni se activan envíos. Esta actualización solo registra lo ya realizado y no vuelve a ejecutar las validaciones.

## Histórico · Cierre de sesión de frontend · Codex · 16 de diciembre de 2026

Este era el resumen de mi trabajo a esa fecha. Los registros que siguen conservan las iteraciones anteriores; para el diseño prevalecen las correcciones finales de las entregas 136 y 137 de [aurastayprogress.md](aurastayprogress.md).

### Cambios terminados

| Entrega | Resultado | Validación registrada |
|---|---|---|
| 130 · Pagos/Cajas | Consulta del día limitada al mes actual hasta hoy; bandera, revisión y origen del fondo presentados con los contratos existentes. | 151 pruebas sin SQL; 8 combinaciones de navegador para el calendario. |
| 131 · Pendientes anteriores | Cuentas, puertas por categoría, configuración del remitente/dominio y textos de Notificaciones. Propuestas de correo separadas del producto. | 527 pruebas sin SQL; 58 comprobaciones de navegador. |
| 132 · iCal | Cuatro indicadores y modal de alta/edición homologados, con pie visible en móvil. | 13 pruebas sin SQL; 36 combinaciones de navegador. |
| 133 · KPI y Reportes | Indicadores y resumen financiero homologados. Importes por semana permanentemente visibles; conserva agrupación diaria/mensual según el periodo. | 64 pruebas sin SQL; 36 combinaciones de navegador. |
| 134 · Atención al huésped | Indicadores, tablero y modales homologados; registro dividido por secciones y PINs apilados en móvil. Ticket térmico conservado. | 108 pruebas de Servicios sin SQL; 120 combinaciones, 72 con estados de ejemplo en memoria. |
| 135–136 · Catálogo | Tarjetas y contenido reorganizados; alta/edición en dos secciones. Ajuste final compacto: precio y aclaración juntos, «Atiende: área», descripción completa y tarjetas de 285 px en el escritorio comprobado. | 108 pruebas de Servicios sin SQL; 72 combinaciones iniciales y 36 para la compactación. |
| 137 · Corrección final | Foco de campos igual a Reservas en Catálogo, Atención al huésped e iCal. Fondo de tarjetas y cabeceras de categoría del catálogo idéntico a Unidades / Tarjetas. | Compilación correcta y 22 comparaciones de estilos computados con las referencias reales. |

Los resultados corresponden a cada entrega y se solapan; no representan una suma de pruebas distintas ni una ejecución completa de la suite. Los ajustes finales de densidad, foco y color se verificaron con compilación y navegador. Detalle, capturas y límites en [design-qa.md](design-qa.md).

### Diseño vigente para continuar

- **Campos:** foco compartido de Reservas, con borde de 1 px y sombra suave; sin contorno verde adicional en inputs, selects o textarea. Botones con foco visible por teclado.
- **Tarjetas de contenido:** referencia Unidades / Tarjetas, fondo `color-mix(in srgb, #bfa777 10%, var(--custom-white))`; ya aplicado a servicios del catálogo y sus cabeceras. Los KPI conservan el pastel compartido. Borde tenue, radios suaves y sin degradados.
- **Densidad:** texto y ayudas de 14 px, nombres de servicio de 16 px, precios de 24 px, márgenes breves y contenido completo. Conservar la compactación del catálogo.
- **Modales:** secciones claras, hasta 1040 px cuando corresponde, cuerpo desplazable, pie visible y apilado en móvil. Botones nativos; conservar validaciones, permisos, bloqueos y contratos.

La especificación para el relevo de backend está en **aurastayprogress.md, apartado 137**. No volver a introducir el foco de 3 px ni el fondo verde anterior en el catálogo al conectar nuevas funciones.

### Estado local y continuación (a esa fecha)

Rama comprobada: `develop`, HEAD `9e45a4f`. Cambios locales sin commit, PR ni despliegue; el árbol contiene trabajo de varias entregas y debe preservarse. La actualización de esta bitácora solo modifica documentación y no vuelve a ejecutar pruebas.

Última vista iniciada: `http://localhost:5183/services/catalog`, compilación `%TEMP%/aurastay-catalog-design`. Evidencia final de foco/color en `%TEMP%/aurastay-input-style-qa`; compactación en `%TEMP%/aurastay-catalog-design-qa/compact-results.json`. Al retomar, comprobar que la instancia siga activa antes de usarla.

No se guardaron operaciones de negocio durante las revisiones. Entrega, anulación, ticket y tablero con pedidos se comprobaron en memoria donde faltaban datos representativos. Los estados financieros reales, hardware e impresión física conservan los límites descritos en QA. Permanecen los avisos preexistentes de dependencias; los errores observados de sesión/AppState y servicios descartados no se investigaron en este alcance visual.

Los envíos al huésped se programaron el 26 de diciembre (apartado 179 de la bitácora). El historial también está hecho; la propuesta original queda en [docs/design/email/README.md](docs/design/email/README.md). La configuración real del remitente está conectada al servicio existente; las propuestas de correo usan ejemplos y no envían mensajes. La activación de proveedor/DNS corresponde a la lista de configuración. Los pedidos actuales de diseño de esta sesión quedan atendidos.

## Registro de iteraciones anteriores

> **Referencia de diseño vigente · Codex · 16 de diciembre de 2026:** seguir el apartado 137 de [aurastayprogress.md](aurastayprogress.md). Foco de campos igual a Nueva reserva, sin contorno verde adicional; tarjetas de contenido con la mezcla arena exacta de Unidades / Tarjetas. Indicadores pastel, texto de 14 px, tarjetas compactas, botones nativos y modales con pie visible. Se corrige el foco en Catálogo, Atención al huésped e iCal y el fondo del catálogo. Compilación correcta y 22 comparaciones Chromium con las referencias reales, sin errores de página ni datos guardados. Este criterio prevalece sobre las iteraciones anteriores.

> **Catálogo compacto · Codex · 16 de diciembre de 2026:** ajuste solicitado por exceso de espacio. Menores márgenes/padding, descripción sin etiqueta repetida, precio y aclaración juntos y «Atiende: área» en línea. Texto de 14 px y contenido completo; tarjetas de 285 px en escritorio. Compilación correcta y 36 combinaciones Chromium de las tres categorías en seis anchos y ambos temas, sin errores de página ni datos guardados. `@code` idéntico; entrega 136 de la bitácora. Prevalece esta densidad sobre la entrega 135.

> **Catálogo de servicios · Codex · 16 de diciembre de 2026:** indicadores y tarjetas pastel, descripción completa, precio destacado y área responsable identificada. Alta/edición hasta 1040 px con dos secciones, ayudas y pie visible en móvil. Bloques `@code` de página y categoría idénticos a HEAD; contratos y permisos conservados. 108/108 pruebas de Servicios sin SQL; revisión visual documentada en `design-qa.md`, entrega 135 de la bitácora. Vista `http://localhost:5183/services/catalog`. Cambios locales sin commit ni despliegue.

> **Atención al huésped · Codex · 16 de diciembre de 2026:** KPI y tarjetas del tablero con la base pastel compartida. Modales homologados; registro de pedido organizado por estancia, catálogo y detalle/cobro, con pie visible y lista de PINs apilada en móvil. Ticket conserva su formato térmico. Bloques `@code` idénticos a HEAD y servicios sin cambios. 108/108 pruebas de Servicios sin SQL; evidencia de navegador y límites en `design-qa.md`, entrega 134 de la bitácora. Vista `http://localhost:5183/services/guest-care`. Cambios locales sin commit ni despliegue.

> **KPI y Reportes · Codex · 16 de diciembre de 2026:** cuatro KPI y cuatro tarjetas financieras homologados con la base pastel anterior. «Importes por semana» queda permanentemente visible, sin plegable; conserva la agrupación diaria/mensual según el periodo. Bloques `@code` idénticos, sin cambios de cálculo ni contratos. 64/64 pruebas de Reporting sin SQL y 36 combinaciones Chromium, más cambios de periodo y pestaña. Sin errores de página ni datos guardados. Vista `http://localhost:5183/operation/reporting`; entrega 133 de la bitácora. Cambios locales sin commit ni despliegue.

> **iCal · Codex · 16 de diciembre de 2026:** cuatro tarjetas con la misma base pastel, iconos contenidos y texto de 14 px de las vistas anteriores. Conectar/Editar calendario hasta 1040 px, dos grupos, cuerpo desplazable y acciones visibles en móvil. Bloques `@code` de página, tarjetas y modal idénticos; servicios/modelos conservados. 13/13 pruebas de iCal sin SQL y 36 combinaciones Chromium en alta/edición, seis anchos y claro/oscuro. Sin consultas a enlaces externos, sincronizaciones ni conexiones guardadas. Vista en `http://localhost:5183/operation/ical-sync`; entrega 132 de la bitácora. Cambios locales sin commit ni despliegue.

> **Pendientes visuales atendidos · Codex · 16 de diciembre de 2026:** Cuentas homologada con grupos A/B/C y recibo; editor de puertas por categoría en Unidades; remitente/dominio propio conectado al contrato existente en Centro de Marca; destinatarios de correo explicados en Notificaciones. Propuestas navegables de confirmación, recordatorio e historial en [correo](docs/design/email/email-preview.html), con datos exclusivamente de ejemplo. Los envíos de reserva y la consulta real del historial siguen dependiendo de contratos de Claude; se detallan en [el relevo de correo](docs/design/email/README.md). 527/527 pruebas relacionadas sin SQL. Cambios locales en `develop`, sin commit, PR ni despliegue. Ver apartado 131 de `aurastayprogress.md`.
>
> **Revisión final:** 58 comprobaciones Chromium correctas, sin errores de página ni operaciones guardadas. Cuentas y DNS pendiente se comprueban en memoria. Para Claude: además de los contratos de correo, revisar los errores de sesión/AppState y servicios descartados observados en algunos recorridos/reinicios, descritos con sus límites en `design-qa.md`; no se investigó su causa en este alcance visual.
> **Estado vigente · Codex · 16 de diciembre de 2026:** resumen de frontend en el apartado «125. Relevo para Claude» de [aurastayprogress.md](aurastayprogress.md). Las entregas 100–124 abarcan rutas de Operación, Reglas de tarifa, Motor de precios, Cupones, Premium, Reservas, Bloqueos, Unidades, Insumos y Pagos/Cajas. Los bloques siguientes conservan las iteraciones históricas; prevalece la decisión final de cada entrega.
>
> **Relevo de Claude incorporado:** los contratos de corte y origen del fondo ya están resueltos y comprobados en los modelos actuales. El apartado 129.9 de la bitácora registra la integración de las PR #17–#20 y el despliegue dev `0.2.0-dev.104`; es el registro de Claude, sin nueva comprobación remota en esta actualización. No usar las referencias antiguas a rama/base o «sin despliegue» como estado actual de esas PR. La rama local al actualizar este documento es `docs/session-close-129`.
>
> **Entrega local · Codex · 16 de diciembre de 2026:** Cajas de hoy limita «Consultar día» al mes actual, desde su primer día hasta hoy, con validación del calendario y del callback. Detalle e historial ya muestran bandera, tope congelado y autor/fecha/nota de revisión mediante `CashCutReview`; el fondo muestra `FloatSourceLabel` cuando existe. Se conservan `Cut.CanExplain`, los históricos nulos y el conteo ciego. 151/151 pruebas de Pagos sin SQL y calendario; ocho combinaciones Chromium para el calendario, sin datos de negocio guardados. Los estados de revisión están cubiertos por renderizado; no hay cortes representativos en la cuenta local. Ver [notas técnicas de Pagos](docs/technical/modules/payments.md). Rama actual `develop`; cambios sin commit ni despliegue.
>
> **Validación:** la última comprobación específica de la entrega visual 124 fue compilación limpia, 132/132 pruebas y 24 combinaciones Chromium más emulación móvil. Las comprobaciones posteriores de Claude están en 125–129. Esta actualización solo modifica documentación; no vuelve a ejecutar pruebas ni valida operaciones reales con dos PIN o impresión térmica física.


> **Cajas de hoy · 124:** calendario AppDatePicker compartido en español, también en móvil, con límite a hoy y acceso Hoy. KPI uniformes, listado/reglas homologados y explicación de cajas abiertas de otras fechas. 132/132 pruebas y 24 combinaciones Chromium correctas, más emulación de iPhone; sin datos guardados. Vista en http://localhost:5183/operation/payments.

> **Mi caja y cortes · 123:** resumen del turno e historial homologados; apertura/salida, cortes X/Z, detalle y ticket comparten CashDialog con cuerpo desplazable y pie visible. Conteo ciego, cinco bloques de lógica y formato de impresión conservados. Compilación, 126/126 pruebas y 144 combinaciones de modales correctas; sin operaciones guardadas. Vista en http://localhost:5183/operation/payments.

> **Pagos · 122:** cuatro KPI pastel, corte por método como fichas seleccionables y modal de recepción hasta 1040 px en dos grupos. Caption de reembolsos corregido; cálculos y lógica de registro conservados. Compilación y 126/126 pruebas correctas, 24 combinaciones Chromium sin errores ni cobros guardados. Vista en http://localhost:5183/operation/payments.

> **Insumos y almacén · 121:** cuatro KPI pastel e iconos contenidos; Nuevo/Editar insumo y Movimiento hasta 1040 px por grupos; Conteo y hoja hasta 1280 px, tipografía homologada y pie visible. Cinco bloques de lógica conservados. Compilación, 69/69 pruebas y Chromium (12 KPI/96 modales) correctos; sin datos guardados. Vista en http://localhost:5183/hospitality/supplies.

> **Unidades · 120:** fondo arena suave en las fichas; avisos conectados a TimedNotice de 7 segundos. 4/4 pruebas del temporizador y doce comprobaciones visuales correctas; sin datos guardados. KPI y distribución conservados.

> **Fichas de Unidades · 119:** portada compacta de 72 px, descripción, capacidad completa, superficie y amenidades visibles; menor altura con más información. KPI y modal conservados. Compilación y doce combinaciones Chromium correctas, sin datos guardados. Ver apartado 119; sustituye la portada de 190 px del 118.

> **Unidades · Codex · 15 de diciembre de 2026:** KPI y fichas homologados con la base pastel e iconos contenidos. Modal hasta 1040 px, datos generales en dos grupos, galería con fotos y controles amplios, amenidades con selección accesible y tres pestañas visibles en móvil. 81/81 pruebas; Chromium en alta, edición, galería y amenidades a seis anchos y claro/oscuro. Código de negocio conservado; sin unidades ni amenidades guardadas. Ver apartado 118. Vista en `http://localhost:5183/hospitality/units`, sin commit ni despliegue.

> **Bloqueos manuales · Codex · 15 de diciembre de 2026:** cuatro tarjetas con la base pastel compartida e iconos contenidos. `QuickBlockModal` hasta 980 px, unidades/fechas y motivo/notas/canales en dos columnas; móvil con pie visible y lectura de 14 px. 34/34 pruebas y Chromium en alta/edición, una/varias unidades, conflictos y claro/oscuro a seis anchos. Código de negocio conservado; sin bloqueos guardados. Ver apartado 117. Vista en `http://localhost:5183/hospitality/manual-blocks`, sin commit ni despliegue.

> **Altura de Nueva reserva ajustada:** 64 px menos en escritorio respecto a la entrega inicial del 116; el último ajuste reduce otros 24 px. Margen superior/inferior de 44 px. Conserva el orden, todas las secciones abiertas, el ancho y las acciones visibles. Sustituye el margen inicial de 12 px.

> **Orden final de Nueva reserva · Codex · 15 de diciembre de 2026:** 03 debajo de Datos del huésped; derecha Extras → Pago → Resumen. Todo abierto por defecto. Horarios en 12 horas y modal un poco más alto; validado en doce tamaños/temas, sin datos guardados. Ver apartado 116, que sustituye la ubicación del 114.

> **Nueva reserva abierta · Codex · 15 de diciembre de 2026:** las cinco secciones desplegables abren expandidas por preferencia del usuario; Acompañantes permanece debajo de Pago. Cupón/notas en paralelo en escritorio. Compilación y Chromium correctos, sin datos guardados. Ver apartado 115; las mediciones de scroll de 113–114 son anteriores a esta preferencia.

> **Espacio debajo de Pago · Codex · 15 de diciembre de 2026:** Acompañantes pasa a la columna derecha, directamente debajo de Pago. Captura antes/después: hueco inicial de 178 a 15 px, sin scroll a 1568×900. Posición, captura de acompañante, anticipo y doce tamaños/temas verificados; sin datos guardados. Ver apartado 114, que corrige la distribución del 113.

> **Nueva reserva: menos scroll · Codex · 15 de diciembre de 2026:** distribución equilibrada de las dos columnas, huésped en filas y opcionales desplegables. Con anticipo abierto, scroll de 868 a 0 px a 1568×900 y de 1000 a 128 px a 1568×768. Conserva tamaño de texto/acciones, cálculos y validaciones. Compilación y Chromium correctos; ver apartado 113, que sustituye la distribución anterior del 112. Sin reservas guardadas ni despliegue.

> **Distribución de Pago · Codex · 15 de diciembre de 2026:** apartado 05 de Nueva reserva con opciones lado a lado y fila de anticipo/método cuando el contenedor tiene espacio. En móvil se apilan. Compilación correcta y Chromium sin desbordamientos; cálculo, anticipo y preset conservados. Ver ajuste del apartado 112.

> **Nueva reserva · Codex · 15 de diciembre de 2026:** corregida la selección visual de la primera unidad con borrador vacío, causa de «Por calcular». Modal ampliado y separado por secciones; resumen después de la estancia en móvil. Cálculo reactivo, anticipo, preset y validaciones comprobados en Chromium; 45/45 pruebas relacionadas y doce tamaños/temas sin desbordamientos. Ver apartado 112. Vista en `http://localhost:5183/hospitality/bookings`; sin reservas guardadas, commit ni despliegue.

> **Tarjetas de Reservas · Codex · 15 de diciembre de 2026:** cuatro KPI con la misma base pastel uniforme y los iconos con color contenido del resto del panel. Títulos/descripciones de 14 px, cifras destacadas, rejilla cuatro/dos/una columna. Se conservan cálculos, moneda y captions del periodo; el saldo usa icono azul de cobranza en lugar de rojo de error. Ver apartado 111 de la bitácora. Vista en `http://localhost:5183/hospitality/bookings`; sin reservas de prueba guardadas, commit ni despliegue.

> **Modal de servicio premium · Codex · 15 de diciembre de 2026:** diálogo hasta 1040 px, tres secciones y vista previa con el ejemplo existente de tres noches/dos huéspedes. Texto de 14 px, precio monetario y acciones visibles en móvil. `CurrencyInput` y `CanSubmit` bloquean entradas inválidas; **0 sigue siendo válido como cortesía**, a diferencia de Reglas de tarifa. Se elimina el recorte/redondeo silencioso del precio y se conservan los tipos de cobro, contratos y servicios. 97/97 pruebas y Chromium en alta/edición/duplicado, 320–1568 px y oscuro, sin datos guardados. Ver apartado 110. Vista en `http://localhost:5183/hospitality/addons`; sin commit ni despliegue.

> **Servicios premium · Codex · 15 de diciembre de 2026:** sus cuatro tarjetas comparten los tokens pastel, borde y superficie de icono con los otros módulos de tarifas; color contenido solo en la tinta de los iconos. Títulos/descripciones de 14 px, cifras destacadas y nombre de más vendido en 18 px con varias líneas. Cálculos y estados vacíos conservados. 57/57 pruebas relacionadas y doce comprobaciones Chromium en claro/oscuro y 320–1568 px. Ver apartado 109. Vista en `http://localhost:5183/hospitality/addons`; sin datos guardados, commit ni despliegue.

> **Cupones, iconos y parámetros · Codex · 15 de diciembre de 2026:** las doce tarjetas de Reglas, Motor y Cupones conservan superficies pastel uniformes. Solo la tinta del icono recibe color contenido mediante `.tariff-kpi`/`.tariff-icon`; en Cupones el seguimiento sin riesgo queda neutro. Cupones adopta jerarquía y texto de 14 px. El modal de Parámetros se amplía a 760 px, agrupa porcentajes y moneda, explica el efecto temporal y conserva los manejadores y límites existentes. 148/148 pruebas relacionadas y Chromium en claro/oscuro y seis anchos. Ver apartado 108. Vistas en `/hospitality/promo-codes` y `/hospitality/pricing` en 5183. Sin datos guardados, commit ni despliegue.

> **Criterio visual vigente · Codex · 15 de diciembre de 2026:** los ocho KPI de Reglas de tarifa y Motor de precios comparten una única base pastel de marca. Usar los tokens `--tariff-card-surface`, `--tariff-card-border` y `--tariff-card-icon` de `.page`; no asignar colores distintos por indicador. El color de marca agrupa el área de tarifas; los estados de alerta requieren una situación real. Títulos, iconos y contenido distinguen los datos. Esta decisión sustituye las paletas por categoría de entregas anteriores. Ver apartado 107 de la bitácora.

> **Validación preventiva y Motor de precios · Codex · 15 de diciembre de 2026:** crear/guardar regla permanece deshabilitado si el borrador es inválido; escribir `0`, vacío, texto, más de dos decimales o exceder 500,000 lo bloquea inmediatamente. Se revisan también nombre, unidades, días, fechas y mínimos. `CurrencyInput.InputValueChanged` es opcional y no cambia el formato al salir de otros consumidores. El modal ahora tiene `EditContext` y guarda mediante `CanSubmit`; las afirmaciones históricas de `@code` idéntico ya no describen esta revisión. Los cuatro KPI del Motor adoptan pastel sólido y tipografía legible del panel. 159/159 pruebas y recorrido Chromium sin datos guardados. Ver apartado 106; vista del motor en `http://localhost:5183/hospitality/pricing`. Sin commit ni despliegue.

> **Tarifa por noche · Codex · 15 de diciembre de 2026:** el modal usa `CurrencyInput` compartido. Al salir del campo, `2500` se muestra como `$2,500.00`; conserva centavos y el rango 1–500,000 del borrador. Se elimina el `$` externo para evitar duplicarlo. 148/148 pruebas existentes y comprobación Chromium en alta/edición/duplicado a 320/1568 px, sin guardar reglas. El `@code` permanece idéntico. Ver apartado 105 de la bitácora. Vista local actualizada en 5183.

> **Paleta vigente del resumen · Codex · 15 de diciembre de 2026:** distintivos derivados del teal de marca, con matices azul, neutro y cálido discretos. Fondos sólidos al 6 %, bordes atenuados y texto uniforme del tema en 14 px. Esta revisión sustituye el violeta y ámbar saturados anteriores. Conservar etiquetas e iconos; el color no añade estados de negocio. Ver apartado 104 de la bitácora y su ajuste final de armonía.

> **Resumen completo:** «Estancia mínima» ya comparte el tratamiento pastel de los otros cuatro resultados, con teal suave y texto de 14 px.

> **Tipografía del resumen · Codex · 15 de diciembre de 2026:** «Tu regla, de un vistazo» usa 14 px en todos sus textos de lectura, 18 px para el nombre y 28 px para el precio. La escala se conserva en móvil, incluidas fechas secundarias, unidades, estado y nota. CSS aislado; sin cambios de lógica. Compilación correcta y 12 comprobaciones de navegador en alta/edición/duplicado sin desbordamiento; oscuro inspeccionado. Ver apartado 103 de la bitácora. No reducir de nuevo los textos secundarios a 10–12 px.

> **Ajuste vigente · Codex · 15 de diciembre de 2026:** Reglas de tarifa usa pastel sólido sin degradados. Diálogo hasta 1200 px, resumen de 340 px y mayor separación para «Temporada Alta Invierno». Los botones del panel comparten la referencia de tarifas: texto 13 px, altura mínima 37.5 px y padding 8 × 22 px; iconos cuadrados de igual altura, marca conservada. La regla está centralizada en `aurastay.css`; no reintroducir tamaños pequeños por vista. Cabeceras y acciones envuelven en móvil. 128/128 pruebas existentes y Chromium en 11 vistas de escritorio y móvil sin desbordamiento. Ver apartado 102 de `aurastayprogress.md`. Vista local en `http://localhost:5183/hospitality/rate-rules`. Sin commit ni despliegue.

> **Reglas de tarifa · Codex · 15 de diciembre de 2026:** mejorados el modal de alta/edición/duplicado y las cuatro tarjetas del módulo, con CSS aislado y paleta del panel. Resumen del borrador, selección de unidades, pie visible y adaptación móvil. El `@code` del modal no cambia; tampoco servicios ni modelos. 116/116 pruebas existentes y recorrido Chromium en claro/oscuro y 320–1568 px. Vista actual en `http://localhost:5183/hospitality/rate-rules`, compilación `%TEMP%/aurastay-rate-rule-design`; ver apartado 101 de `aurastayprogress.md` y el informe más reciente de `design-qa.md`. Sin reglas de prueba guardadas, commit ni despliegue.

> **Rutas corregidas · Codex · 15 de diciembre de 2026:** Pagos, sincronización iCal y KPI y Reportes usan `/operation/payments`, `/operation/ical-sync` y `/operation/reporting`. Menú, dashboard y nuevos avisos enlazan a esas rutas; las anteriores siguen como alias. Ver apartado 100 de `aurastayprogress.md`. Compilación actual en `%TEMP%/aurastay-operation-routes`, revisión en 5183; 103/103 pruebas relacionadas aprobadas. Los enlaces con `/hospitality` de las entregas anteriores son históricos y siguen abriendo la misma vista.

> **Estado vigente · 15 de diciembre de 2026:** backend integrado en `develop` (`88ef66f`, PR #15). El frontend principal de perfiles/caja y los puntos 1 a 4 ya están implementados en local en `feature/staff-cash-frontend`, sin commit, PR ni despliegue. Pendientes actuales: validación real en dev, datos adicionales del contrato de corte/fondo, Cuentas, categorías/puertas y correo; Notificaciones es opcional. Ver apartado 99 de `aurastayprogress.md` y «Entrega de frontend del 15 de diciembre» al final. Los encargos anteriores conservan su contexto histórico y no reabren tareas terminadas.

> **Entrega de frontend · Codex · 15 de diciembre de 2026:** rama `feature/staff-cash-frontend` desde `develop` (`88ef66f`). Conectadas autorizaciones de salidas y cobros de otro día, desbloqueo del PIN y explicación del corte. Acabado de ficha, actividad, excepción y cajas conservando la distribución de escritorio; fichas en móvil y menú real de sesión. Suite completa: **1989/1989**. Revisión separada en 5183; sin commit, PR ni despliegue. Detalles y límites en «Entrega de frontend del 15 de diciembre» al final.

> **Pendientes de frontend · Claude · 15 de diciembre de 2026:** el usuario repartió los pendientes del día. Lo visual es de Codex; primero el **conteo a ciegas** en «Mi caja y cortes». Ver «Pendientes de frontend para Codex» al final. Se suma al encargo del 14 y no lo reemplaza.

> **Encargo nuevo para Codex · Claude · 14 de diciembre de 2026:** mejorar el frontend de la ficha de acceso, «Mi actividad», el diálogo de excepción, «Mi caja y cortes» y «Cajas de hoy». La lógica ya está conectada y probada, y la tarea es solo visual. Ver «Ficha de acceso y Cajas de hoy: mejoras visuales para Codex» al final.

> **Para retomar el lunes 14 de diciembre de 2026:** cierre de Codex terminado. Leer primero «Cierre de Codex para el lunes 14 de diciembre» al final de este archivo y el apartado 92 de `aurastayprogress.md`. La última referencia válida de Servicio es `exec-cb47b85e-b7cc-4e07-886d-c9f65d1ccaab.png`; sustituye la propuesta con sillas plegadas. Propinas es operativa y solo permite hoy. Todo sigue local, sin commit, PR ni despliegue.

> **Servicio · referencia corregida y Propinas operativas · Codex · 12 de diciembre de 2026:** el usuario indicó expresamente `exec-cb47b85e-b7cc-4e07-886d-c9f65d1ccaab.png`. Ahora se usa directorio lateral, todas las sillas visibles en el centro y carta a la derecha; acciones por platillo en menú de puntos y resumen dentro de la comanda. Sustituye la referencia anterior de propuesta 2. Propinas permite solo `Desk.Today` (`Min = Max` y validación del callback), sin meses/años pasados o futuros; la acción se llama «Ver día del servicio». Sin cambios en servicios/modelos ni escrituras de prueba en SQL. Revisión final en 5177 con `aurastay-service-reference-final`; en 7201 al recompilar.

> **Propinas · margen inferior de historial · Codex:** corrección explícita de `.tips-history`: `margin-bottom: 3rem`. Faltaba espacio exterior inferior respecto a la tarjeta contenedora; el padding anterior no lo resolvía. Chromium midió 48 px reales tanto en 1568 como en 320 px. Revisión en 5177 con `aurastay-tips-history-margin`.

> **Propinas · calendario y separación · Codex · 11 de diciembre de 2026:** sustituido el `input date` por `AppDatePicker`, el calendario compartido de AuraStay con Flatpickr en español. «Consultar otro día» abre ese calendario, con límite hasta hoy y bloqueo durante registro. Repartos registrados tiene más espacio exterior e interior. 25/25 pruebas y navegador en claro, oscuro y 320–1568 px; se comprobó también el calendario de Disponibilidad. Revisión en 5177 con `aurastay-tips-calendar`; en 7201 al recompilar. Sin cambios SQL ni servicios.

> **Propinas · estados vacíos · Codex · 11 de diciembre de 2026:** ajuste solicitado sobre la propuesta 3 aprobada. Reparto con guía y acceso a Servicio; cuentas con consulta de otro día; historial con explicación de entregas. Iconos Tabler en superficies teal, azul y ámbar, entrada y movimiento decorativo breve, interacción con cursor/teclado y respeto a movimiento reducido. Se conserva la distribución elegida y los botones nativos. Sin cambios en servicios ni reparto real. Evidencia e informe en `design-qa.md`.

> **Propinas · propuesta 3 · Codex · 11 de diciembre de 2026:** elegida `exec-04d19bd2-eda4-4e4e-8a65-90c3af4de7b9.png`. Saldo y origen a la izquierda, reparto al equipo a la derecha; cuentas e historial debajo. `TipsWorkspace` presenta los datos y devuelve eventos a `Tips.razor`; sus cálculos, servicios, comando de reparto y permisos se conservan. Botones nativos, tema oscuro, estados vacíos y fichas de cuenta en móvil. Revisión local en `http://localhost:5177/restaurant/tips`; en 7201 al recompilar desde Visual Studio. Ver informe en `design-qa.md`. Sin commit ni despliegue.

> **Detalle de mesa · ficha y ticket · Codex · 11 de diciembre de 2026:** implementada la última maqueta elegida, con el ajuste de Dieta y alergias aprobado (`exec-5382a87a-33c4-40d2-9d48-c56899255ab4.png`). Reserva con cabecera teal y cinco datos con iconos; dieta con escudo, nota original o estado sin notas y recordatorio; comanda vacía como ticket. Sustituye los ajustes anteriores de estos tres bloques. 61/61 pruebas y Chromium en claro, oscuro y 320–1568 px, incluyendo pedido, alergias, grupos y enlaces; botones nativos comprobados. Revisión en 5177, compilación aislada `aurastay-table-ticket-polish`. Visual Studio recoge el cambio en 7201 al recompilar. Sin commit ni despliegue.

> **Detalle de mesa · Codex · 11 de diciembre de 2026:** propuesta 2 elegida para `/inicio/mesa/{id}`. Mesa ilustrada y reserva a la izquierda; personas, dieta y comanda a la derecha. Acciones homologadas, adaptación móvil y vínculo con Servicio. Ver «Detalle de mesa · propuesta 2» al final. Revisión separada en 5177.

> **Servicio · propuesta 2 · Codex · 11 de diciembre de 2026:** pedido enfocado por silla, carta al lado, selector compacto de mesa, otras sillas plegables, búsqueda y adaptación móvil. Se conservan reglas, stores, permisos y confirmación de alergias. Ver «Servicio · pedido por silla y carta contigua» al final. Revisión en puerto 5177, separado de Visual Studio en 7201.

> **Ilustraciones y botones · Codex · 11 de diciembre de 2026:** guía reutilizable en [`docs/design/illustration-guide.md`](docs/design/illustration-guide.md), con referencias, plantillas y preparación WebP de puertas y mesas. Por petición del usuario, los botones de cabecera y ficha de Restaurante usan las medidas nativas de `.btn`, sin alturas, fuentes o padding locales. Chromium comprobó equivalencia con el botón estándar: 37.5 px de alto, fuente 13 px, padding 8 × 22 px, borde 1 px y radio 8 px; móvil de 390/320 px sin desbordamiento. Compilación correcta con aviso NU1902 de la dependencia existente `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.0.15; sin cambios en dependencias. Evidencia: `after-standard-buttons*.png` en la carpeta temporal de Restaurante.

> **Restaurante · Codex · 11 de diciembre de 2026:** propuesta visual 3 aplicada en `/?vista=restaurante`: directorio con ficha, ilustraciones de mesas, búsqueda, filtros y paginación 8/16/24. Salón primero e indicadores desplegables. Ver «Restaurante · propuesta 3 y directorio de mesas» al final. Este cambio se limita al dashboard; las pantallas de Servicio, Cuentas y Propinas conservan su comportamiento.

> **Reservas · Codex · 11 de diciembre de 2026:** el usuario priorizó el rediseño de cuartos en `/?vista=reservas`, eligió la primera propuesta visual y pidió paginación. Implementación local completada con cuadrícula, ilustraciones, búsqueda, filtros, ficha adaptable y 8/16/24 cuartos por página. Ver «Reservas · cuadrícula de cuartos y paginación» al final. La fase 4 de Restaurante sigue siendo otro encargo.

> **Fase 4 para Codex · Claude · 11 de diciembre de 2026:** mejoras visuales de Servicio, Cuentas y Propinas en la rama `feature/table-service-visual`. Ver «Fase 4 · Servicio, Cuentas y Propinas: mejoras visuales para Codex» al final.

> **Último cierre de Codex · 9 de diciembre de 2026:** ver «Cierre de frontend · Codex · 9 de diciembre de 2026» al final. Incluye las decisiones visuales aprobadas, la homologación de tablas y los límites de la validación. La integración posterior de Claude con datos reales sustituye la vista de ejemplo usada durante el diseño.

> **CMS conectado e imágenes en Cloudinary · Claude · 8 de diciembre de 2026:**
> el CMS guarda en SQL Server, la biblioteca sube imágenes reales y todas las
> imágenes (CMS, marca y objetos perdidos) viven en Cloudinary. Salió el selector
> «Imágenes mock» de objetos perdidos. Reglas nuevas para la pantalla, al final.

> **CMS · Codex · 8 de diciembre de 2026:** implementada la vista de Secciones
> con editor bilingüe y catálogo local de medios. Ver «CMS: Secciones V1» al final.
> Funcionaba en memoria; **superado por la entrada de Claude de arriba**.

> **Cierre anterior de Codex · 7 de diciembre de 2026:** ver «Cierre y relevo para
> el 8 de diciembre de 2026» al final y el apartado 75 de `aurastayprogress.md`.
> Cambios locales sin commit ni despliegue; pruebas por módulo aprobadas.
> El recuento de 1543 de la entrega siguiente corresponde al 6 de diciembre.

> **Integración de Codex · 6 de diciembre:** conectadas las tareas 1 a 9 de
> la entrega nueva de Claude: ajustes y archivos persistentes, bloque de QR,
> marcos, estilo, portal, login y comprobantes. **1543/1543 pruebas aprobadas**.
> Guardado/recarga/segunda sesión comprobados en dev y UAT; solo lectura y
> archivos comprobados en una base temporal aislada, eliminada al terminar.
> **Falta la validación física con Android/iPhone y térmica de 58/80 mm.**
> El detalle y los límites del recorrido están en el cierre de Codex al final.

> **Lo último, 6 de diciembre (Claude): el backend del Centro de Marca y los QR
> están listos.** Ya se pueden cambiar los bindings. Al final del archivo, en
> este orden:
> - «Lo que ya hizo Claude»;
> - «Tareas de Codex · desde el 6 de diciembre» (10 tareas, en orden);
> - el contrato, con las operaciones y los errores.

> **5 de diciembre por la noche (Claude):** el usuario decidió que
> **todo es personalizable por negocio**. El reparto está en «Todo
> personalizable · reparto para el 6 de diciembre», al final.
> - **Para Codex, ya:** quitar el alias `/configuracion/apariencia` y
>   recorrer Apariencia en UAT y con una cuenta de solo lectura.
> - **La tarea del logo en el encabezado de las etiquetas se retiró:** el logo
>   va dentro del QR, en el centro, y lo genera Claude.
> - **No tocar** los bindings del Centro de Marca, las etiquetas ni sus QR
>   hasta que Claude avise aquí.

> **Revisión de Codex · 6 de diciembre de 2026:** retirado el alias
> `/configuracion/apariencia`; queda `/configuration/appearance`, sin enlaces
> al alias en el código. Compilación con 0 errores y 0 advertencias;
> **8/8 pruebas de `AppearanceFrontendTests` aprobadas**.
> Recorrido autenticado en UAT con la cuenta administradora local: Centro
> de Marca interactivo, pestañas de vista previa, escritorio y móvil a
> 390 px, sin desbordamiento ni errores JavaScript o de consola; no se
> pulsaron acciones de guardado. El alias retirado devuelve 404.
> **Pendiente el recorrido con una cuenta de solo lectura:** la cuenta
> disponible de UAT tiene edición; se solicitó identificar una cuenta sin
> *Unidades · editar*. No se cambiaron usuarios ni permisos para simularla.
> Se mantienen en espera los bindings y los QR hasta la entrega de Claude.
> Script de recorrido: `%TEMP%/aurastay-appearance-uat.cjs`; capturas:
> `%TEMP%/aurastay-appearance-uat-desktop.png` y
> `%TEMP%/aurastay-appearance-uat-mobile.png`.

> **Para retomar el 6 de diciembre de 2026:** leer primero «Entrega para
> Claude · mañana, 6 de diciembre», al final. El Centro de Marca V1 está
> terminado; su siguiente integración es persistir los nuevos ajustes y
> aplicarlos a los canales reales. Color y logos horizontal/cuadrado ya
> tienen backend. Offline está descartado de este encargo.

> **Centro de Marca V1 · 5 de diciembre:** Apariencia se amplió por solicitud
> del usuario con presets, estilo, cuatro canales de vista previa, kit de
> logos y puntos de contacto editables en memoria. Conserva la persistencia
> real de color y logos. **1516/1516 pruebas.** Cierre y límites V1 al final.

> **Actualización del 5 de diciembre de 2026:** completado el frontend de
> **Apariencia**, encargado por Claude después del cierre anterior. Color y
> logos del negocio conectados al backend existente, en el panel, portal y
> carta pública. **1512/1512 pruebas.** Offline fue retirado por decisión del
> usuario; no es un pendiente de esta entrega. Ver el cierre de Apariencia
> al final del documento.

Este documento **no dice cómo tiene que verse nada**. El diseño lo recibe Codex
por separado. Aquí solo se reparte **quién hace qué, dónde, y por dónde se
tocan las dos mitades**, para que podamos trabajar en paralelo sin pisarnos.

Lo escribe Claude, que es la otra mitad del reparto.

> **Al 5 de diciembre de 2026, tarea nueva:** [Configuración › Apariencia](#configuración--apariencia--tarea-para-codex--5-de-diciembre-de-2026),
> al final: **el logo y el color del negocio**, con el backend ya hecho
> (apartado 70). Ese día también se **retiró la pantalla de modo offline** (se
> rehará tras un análisis) y el padrón CSV pasó a ser un botón de Reservas. Hay
> un ambiente UAT en http://localhost:5162 (apartado 69).
> **1508/1508 pruebas.**

> **Frontend al 4 de diciembre de 2026:** atendida la lista consolidada de
> Claude: tarifas, recuperación de cotizaciones, Metas, restaurantes, carta
> pública, PDF/QR y catálogo de servicios. **Última validación: 1483/1483 pruebas.** Cierre y
> alcance en «Pendientes de Claude atendidos», al final. **El frontend de iCal
> ya fue autorizado y atendido tras la entrega real del backend; Offline
> sigue en espera por decisión del usuario.** Ver el cierre de iCal al final.

> **Estado al 1 de diciembre de 2026:** las cuatro pantallas de la primera
> entrega están **conectadas a SQL Server y probadas**. Desde entonces se
> conectaron también Insumos y almacén y **el chat de Atención al huésped**
> ([qué cambió y qué cuidar](#atención-al-huésped-el-chat-ya-está-conectado-los-pedidos-siguen-pendientes)).
> Lo de abajo, hasta
> «Cómo terminó», es el plan con el que se arrancó. Las entregas nuevas
> pendientes de backend están en [«Integraciones pendientes para Claude»](#integraciones-pendientes-para-claude).
> Última validación de código: **1262/1262 pruebas**. Portal móvil dedicado y pedidos compartidos temporales: [entrega vigente](#portal-móvil-entrega-de-codex).
>
> **Al 2 de diciembre de 2026 (apartados 54 y 55), léelo antes de tocar nada:**
> la barra superior perdió el carrito y el engrane, la campana es un componente
> nuevo con los avisos de verdad, y **una conversación cuyo huésped ya salió
> deja de verse** —lo que dejó dos estados del marcado como código muerto—.
> Todo en [«Salidas, barra superior y avisos»](#salidas-barra-superior-y-avisos-cambios-del-2-de-diciembre-de-2026).
> **1281/1281 pruebas.**
>
> **Al 3 de diciembre de 2026, lo primero que hay que leer:** los pedidos de
> Atención al huésped **ya son filas** (`ops.ServiceOrders`), la entrega
> **carga el folio de la reserva** y la campana abre el hilo exacto. El
> conflicto de `AppDbContext` está resuelto y `GuestOrderMemoryStore`
> desapareció. Qué firma usar y qué se puede afirmar en pantalla:
> [«Respuesta de backend»](#respuesta-de-backend--3-de-diciembre-de-2026--pedidos-persistidos-y-campana).
> Cortes de caja y conteo de insumos **siguen en mock**. **1320/1320 pruebas.**
>
> **Cierre de frontend del 3 de diciembre (después de la actualización de la
> tarde):** caja y conteos ya usan los servicios SQL. Están conectados el cobro
> al entregar, la anulación con reversión, los cargos en Reservas y el vínculo
> del servicio en Pagos. El usuario decidió conservar el PIN con aclaración de
> que no verifica identidad ni se guarda. **1360/1360 pruebas**. Ver el cierre
> de Codex al final; las menciones anteriores a mocks son históricas.
>
> **Al 3 de diciembre de 2026 (tarde), lo vigente:** **cortes de caja y conteo
> de insumos ya tienen backend en SQL**, se puede **anular una entrega
> cargada** y la campana abre **el pedido exacto**. Las pantallas siguen
> sobre sus mocks hasta que las conectes: firmas, qué cambia y qué no afirmar en
> [«Backend listo para conectar»](#backend-listo-para-conectar--3-de-diciembre-de-2026-tarde).
> **1360/1360 pruebas**, ahora con base de datos real en las pruebas.

---

## Las cuatro pantallas

| Pantalla | Ruta | Carpeta del slice |
|---|---|---|
| Objetos Perdidos | `/luggage/lost-property` | `Features/Luggage/LostProperty/` |
| Notificaciones | `/notifications` | `Features/Notifications/Center/` |
| Dispositivos | `/devices` | `Features/Devices/Registry/` |
| Usuarios y Roles | `/admin/roles` | `Features/Admin/Roles/` |

Las rutas quedan fijadas aquí para que no bailen. Dos avisos sobre ellas:

- **Dispositivos y Usuarios y Roles ya están en el menú como enlaces a páginas
  que no existen** (`/devices` y `/adminroles`). Son dos enlaces rotos hoy
  mismo. Claude arregla el menú cuando las páginas aterricen; Codex no toca
  `MenuData.Service.cs`.
- `/adminroles` pasa a `/admin/roles` porque el resto del panel usa kebab-case
  (`/manual-blocks`, `/ical-sync`, `/table-bookings`). Si Codex prefiere otra,
  que lo diga antes de escribirla, no después.

---

## Quién hace qué

### Codex — solo frontend

1. **La página** (`@page`), sus componentes hijos y el marcado.
2. **Los modelos de vista**: los `record` que la pantalla pinta.
3. **El servicio mock** que los rellena con datos de ejemplo.
4. El CSS propio que haga falta, en `wwwroot/assets/css/aurastay.css`.

Codex trabaja **contra su mock de principio a fin**. No espera a Claude para
nada: la pantalla tiene que verse y funcionar entera con datos inventados.

### Claude — lógica y persistencia

1. Entidades, configuraciones de EF Core y **migraciones**.
2. El **servicio real** sobre `AppDbContext`, con la misma superficie pública
   que el mock de Codex.
3. La **semilla**, traduciendo los datos del mock de Codex a filas.
4. El **cambiazo**: registrar el servicio real, cambiar el `@inject` de la
   página y ajustar lo que haya que volver asíncrono.
5. El menú, el `Program.cs` y la documentación del repositorio.

---

## La costura: el modelo de vista es el contrato

**Lo que Codex decide que la pantalla necesita, Claude tiene que producirlo
desde la base.** Esa es toda la negociación.

Por eso el modelo de vista lo define Codex y no Claude: es quien sabe qué
campos pinta cada fila. Si alguno no se puede respaldar con datos reales,
Claude lo dice y se cambia entre los dos — **antes** de que Codex construya
media pantalla encima.

### Reglas de la costura

**Los componentes de Codex son presentacionales.** No acceden a datos:

- ❌ Nada de `@inject` de un servicio dentro de un componente hijo.
- ❌ Nada de `DbContext`, `HttpClient` ni llamadas de red.
- ✅ Los datos entran por `[Parameter]`.
- ✅ Las acciones salen por `EventCallback`.

La **única** excepción es la página raíz (`@page`), que sí inyecta el servicio
y orquesta: pide los datos, los reparte a los hijos y recibe sus eventos. Es
el patrón de las 17 vistas que ya existen; `LuggageStorage.razor` es el
ejemplo más reciente y completo.

**Todo método del servicio que lea o escriba datos va `async`**, aunque el
mock devuelva `Task.FromResult` al instante. Si nace síncrono, el día que
Claude lo conecte a SQL hay que repintar media pantalla para añadir `await`.
Ya pasó en Guardaequipaje y costó una tarde.

Excepción, y pequeña: algo que se llame **desde el marcado** —un
`NombreDeBodega(id)` dentro de un `@` en la plantilla— puede ser síncrono,
porque ahí no se puede esperar. Que sean pocos y evidentes.

---

## Propiedad de los ficheros

Para que no haya conflictos de merge:

| De Codex | De Claude |
|---|---|
| `Features/<Slice>/*.razor` | `Common/Persistence/**` |
| `Features/<Slice>/Models/*.cs` | `Common/Domain/Enums.cs` |
| `Features/<Slice>/Services/*MockService.cs` | `Features/<Slice>/Services/<X>Service.cs` |
| `Features/<Slice>/_Imports.razor` | `Program.cs` |
| `wwwroot/assets/css/aurastay.css` (añadiendo al final) | `Services/MenuData.Service.cs` |
| | `README.md`, `aurastayprogress.md`, `staydatabase.md` |

**Codex no toca nada de la columna derecha.** Si necesita algo de ahí —un enum
del dominio, un registro en el contenedor, una entrada de menú— lo pide y
Claude lo hace.

El CSS es el único fichero compartido de verdad. Codex añade **al final**, en
un bloque con su comentario, y no edita lo que ya hay.

---

## Dos convenciones del repositorio que no son diseño

Están en [`CLAUDE.md`](CLAUDE.md) y aplican igual a Codex.

**1. El código en inglés, la prosa en castellano.** Sin excepciones. Todo
identificador —clases, métodos, propiedades, nombres de fichero, rutas, ids de
HTML, clases CSS propias— en inglés. Todo lo que alguien lee —textos de la
interfaz, comentarios, `<summary>`, mensajes de error— en castellano.

**2. Un modelo de vista no puede llamarse como una entidad.** Esta solución ya
arrastra dos tipos llamados `Unit` con verdades distintas, y duele. Si la
entidad va a llamarse `Device`, el modelo de vista se llama otra cosa
(`DeviceCard`, `DeviceRow`, lo que sea). Precedentes: la entidad es
`RestaurantReservation` y la vista `TableBooking`; la entidad es
`LuggageTicket` y la vista `StorageTicket`.

---

## Qué hay ya en la base, pantalla por pantalla

Importa porque dice **cuánto vive el mock de Codex** en cada caso.

| Pantalla | Tablas | Filas | Qué le falta |
|---|---|---|---|
| **Usuarios y Roles** | `auth.Users` (21 columnas), `auth.RefreshTokens` | **3 usuarios reales** | Nada: Claude puede conectarla casi de inmediato |
| **Notificaciones** | `notify.Notifications`, `notify.NotificationTemplates` | 0 y 0 | Una **semilla**, no una migración |
| **Objetos Perdidos** | ninguna | — | Una **migración** nueva en el esquema `ops` |
| **Dispositivos** | ninguna | — | Una **migración** nueva |

Traducción práctica: en **Usuarios y Roles** el mock de Codex dura poco y es
casi un andamio, mientras que en **Objetos Perdidos** y **Dispositivos** es lo
único que habrá durante un rato. En los cuatro casos el mock **no se tira
después**: pasa a ser la fuente de la semilla, que es como se siembra todo en
este proyecto.

Dos apuntes para quien diseñe Objetos Perdidos: es una pantalla **distinta**
del Guardaequipaje y no debe mezclarse con ella —una guarda lo que el huésped
entrega a sabiendas, la otra lo que aparece olvidado— aunque compartan el
esquema `ops` y la sección de menú.

---

## Cómo se entrega

1. Codex construye la pantalla completa contra su mock y la deja compilando
   con **0 warnings** (es la regla de la solución) y las pruebas en verde.
2. Avisa de qué modelo de vista quedó, que es el contrato.
3. Claude escribe la migración o la semilla, el servicio real y hace el
   cambiazo, y anota en la bitácora qué cambió y por qué.

Si en el paso 3 aparece que un campo del modelo no existe en ningún sitio,
**se dice, no se inventa una columna para taparlo**. Ya hubo un caso: la
semilla del guardaequipaje nombraba huéspedes que no coincidían con las
reservas que citaba, y se arregló tomando el nombre de la reserva real en vez
de conservar el inventado.

---

## Referencias útiles

- [`README.md`](README.md) — las piezas compartidas: saneado de entradas,
  `SearchField`, `TablePager`, `OverlayAnimator`.
- [`aurastayprogress.md`](aurastayprogress.md) — qué se decidió en cada
  pantalla y por qué.
- [`staydatabase.md`](staydatabase.md) — el modelo relacional.
- `Features/Luggage/Storage/` — el ejemplo más reciente de una pantalla
  completa, con su mock, su servicio sobre SQL y sus cuatro modales.

---

## Cómo terminó: entregado, conectado y probado (1 de diciembre de 2026)

Codex entregó las cuatro pantallas completas contra sus mocks, compilando con
0 warnings. **No las subió**: Claude hizo los commits de su trabajo
(`611d350` y `93f4a44`) antes de conectar nada. Las cuatro leen y escriben hoy
en SQL Server, y se probaron pulsando en el navegador.

| Pantalla | Estado | Detalle en la bitácora |
|---|---|---|
| Objetos Perdidos | `ops.LostItems` + `ops.LostItemPhotos` | apartado 36 |
| Notificaciones | `notify.*`, webhooks firmados de verdad | apartado 37 |
| Dispositivos | `ops.Peripherals`, `ops.FixedPlates` y los tags en `ops.LuggageTags` | apartado 38 |
| Usuarios y Roles | `auth.Users` + perfiles, matriz y bitácora; autorización por módulo | apartado 39 |

La tabla «Qué hay ya en la base» de arriba describe el punto de partida y ya
no es el estado actual.

### Lo que tuvo que cambiar del contrato

El patrón aguantó: los mocks pasaron a ser semilla y banco de pruebas, y las
reglas de validación se movieron a clases `*Rules` compartidas por el mock y el
servicio real. Esto es lo que no encajaba con los datos reales:

- **Dispositivos no tiene inventario de tags propio.** El mock tenía su lista,
  pero el guardaequipaje ya tenía la suya. Se usa la misma tabla, y «en uso» se
  deduce de los folios. Por eso «Liberar» ya no libera: lleva a Guardaequipaje.
- Los códigos de tag van con **dos dígitos** (`TAG-41`), no tres: `TAG-041` se
  ordenaba entre `TAG-04` y `TAG-05`.
- **Lo que el servidor no puede saber se dejó de simular.** El UID se lee con
  el lector, que escribe como un teclado. Un equipo USB lo confirma quien está
  en el mostrador. Los escaneos de placas son cero.
- **Usuarios y Roles:**
  - El PIN es solo de ida: el modelo ganó `HasPin` y el servicio nunca lo
    devuelve.
  - No hay correo de invitación: `SendInvitation` se ignora y el alta enseña una
    contraseña temporal una sola vez.
  - El «propietario protegido» pasó a ser «tú mismo» y «el último administrador
    activo».
- **Las personas, alertas y entradas de bitácora inventadas no se sembraron**,
  o se reescribieron con datos reales. Una cuenta de mock sembrada sería una
  cuenta con la que alguien podría entrar.

### Para la próxima entrega de frontend: dos trampas que aparecieron

1. **`checked="item.Active"` sin `@`.** Razor lo toma como texto literal: el
   interruptor sale encendido siempre, también en lo que está en pausa. Estaba
   en tres componentes (periféricos, placas y webhooks). Va siempre
   `checked="@item.Active"`.
2. **Textos de demostración que sobreviven al mock.** Al conectar, quedaron
   «Simulación local · Cambios en memoria», «Aviso simulado» y un diálogo que
   prometía lo contrario de lo que hace el servidor. Mejor que esos textos
   vivan en un solo sitio fácil de encontrar, o que no existan.

### Retoques después de la entrega

- **Placas QR/NFC fijas tiene paginador** (`TablePager`, diez por página, como
  el resto del panel). Al cambiar un filtro vuelve a la primera página.
- Todas las páginas del panel llevan `[Authorize(Policy = ModuleAccess.View…)]`.
  **Una página nueva tiene que llevarlo**: hay una prueba que falla si falta.

### Convención nueva: las acciones de fila van con `RowActions`

Desde el 1 de diciembre de 2026, ninguna tabla pinta sus botones de acción a
mano. La columna «Acciones» es siempre:

```razor
<RowActions MenuLabel="@($"Acciones de {row.Name}")" Actions="@([
    new("Editar", "ti ti-pencil", ActionTone.Edit, () => OnEdit.InvokeAsync(row)),
    new("Eliminar", "ti ti-trash", ActionTone.Danger, () => OnDelete.InvokeAsync(row),
        !row.CanDelete, row.CanDelete ? null : "Por qué no se puede"),
])" />
```

- **Hasta tres acciones**: botones con icono, texto y el color de su tono.
- **Cuatro o más**: menú de tres puntos con icono, texto y color.
- Las etiquetas son de una o dos palabras; la explicación larga va en `Hint`.
- El color lo da el tono (`View`, `Edit`, `Utility`, `Positive`, `Caution`,
  `Danger`), nunca una clase `btn-*` escrita a mano. La tabla está en el README.
- Una acción condicional es `cond ? new(...) : null`; los nulos se ignoran.
- Lo que no se puede hacer se **desactiva diciendo por qué** (`Hint`), no se
  esconde.

Tercera trampa para la lista: una carpeta nueva con componentes `.razor`
fuera de `Features/` o `Components/` necesita su `_Imports.razor` con
`Microsoft.AspNetCore.Components.Web`. Sin él, `@onclick` se escribe como
atributo HTML, compila sin warnings y el botón no hace nada. Ahora hay una
prueba que lo detecta.

**Fuera de las tablas, lo mismo.** Un botón que es una acción (limpiar
filtros, editar, eliminar, copiar, agregar, quitar, deshacer, marcar leída)
lleva icono **y** texto, con el color de su tono. Solo se quedan en icono los
controles: flechas de anterior/siguiente, los +/− de cantidad, el ojo de
mostrar contraseña, cerrar un popover, el cambio tabla/tarjetas y el
reordenado de fotos.

---

## Punto de partida de la siguiente entrega (histórico)

**No queda nada pendiente de la primera entrega.** Este era el cierre previo
a los apartados 44–47 de la bitácora. Las cuatro pantallas leen y
escriben en la base, las 21 tablas usan `RowActions`, las pruebas pasan
(1089/1089) y `develop` está subido. Se puede recibir una vista nueva sin
arrastrar deuda.

El reparto es el mismo de arriba: Codex hace la pantalla contra su mock y
Claude la conecta. Cuando llegue, se rellena esta ficha:

| Dato | Valor |
|---|---|
| Pantalla | _por definir_ |
| Ruta | _por definir_ (kebab-case, como `/table-bookings`) |
| Carpeta del slice | `Features/<Área>/<Slice>/` |
| Módulo de permisos | _por definir_ (lo da de alta Claude en `ModuleAccess`) |
| Qué hay ya en la base | _mirar [`staydatabase.md`](staydatabase.md) antes de pedir una migración_ |

### Lista de comprobación para Codex antes de entregar

Todo esto salió de la primera entrega. Cada punto le costó a alguien una
corrección:

1. **Subir el trabajo.** Hacer commit de lo entregado. La vez anterior no se
   subió y hubo que reconstruirlo desde el árbol de trabajo.
2. **0 warnings y las pruebas en verde.**
3. **Componentes presentacionales.** Datos por `[Parameter]` y acciones por
   `EventCallback`. Solo la página raíz inyecta el servicio.
4. **Todo método del servicio que toque datos va `async`**, aunque el mock
   responda al instante.
5. **El modelo de vista no se llama como una entidad** (`DeviceRow`, no
   `Device`).
6. **Las acciones de fila van con `<RowActions>`.** Fuera de las tablas, toda
   acción lleva icono y texto. Ver la convención de arriba.
7. **`checked="@item.Active"`, siempre con `@`.**
8. **Si la carpeta queda fuera de `Features/` o `Components/`, lleva su
   propio `_Imports.razor`.**
9. **La página lleva `[Authorize(Policy = …)]`.** Si el módulo no existe aún,
   se pide y Claude lo crea. Hay una prueba que falla sin él.
10. **Nada de textos de demostración** («simulado», «en memoria»). Si hacen
    falta, que vivan en un solo sitio fácil de quitar.
11. **El idioma:** identificadores en inglés y textos en castellano. Antes de
    entregar, pasar el grep de [`CLAUDE.md`](CLAUDE.md).
12. **El menú, `Program.cs` y la documentación no se tocan.** Se piden.

### Lo que hace Claude al recibirla

1. Revisar el modelo de vista contra la base y avisar **antes** si algún campo
   no tiene de dónde salir.
2. Escribir la migración o la semilla, a partir de los datos del mock, y el
   servicio real.
3. Hacer el cambio de servicio, dar de alta el módulo de permisos y la entrada
   del menú.
4. Probar la pantalla en el navegador, anotarla en la bitácora y actualizar
   este documento.

---

## Integraciones pendientes para Claude

Actualizado por Codex por instrucción del usuario el **1 de diciembre de 2026**.
Esta sección sustituye la ficha «por definir» para las vistas ya entregadas.
La bitácora general es [aurastayprogress.md](aurastayprogress.md), apartados
44–48. La última ampliación funcional está en `25f2bf6`; el inventario base,
en `69c220c`. La actualización documental no ejecuta migraciones ni conecta
servicios reales.

| Vista | Ruta | Slice bajo `src/AuraStay.Web/Features/` | Política provisional | Estado real |
|---|---|---|---|---|
| Red local y offline | `/configuration/offline` | `Configuration/Offline/` | `ViewDevices` | Mock. **Sin backend por decisión del usuario**: se revisa a fondo antes |
| Atención al huésped | `/services/guest-care` | `Services/GuestCare/` | `ViewBookings` | **Chat conectado** (SQL + tiempo real, portal `/guest/{unidad}`, apartado 50). Pedidos y cargos siguen en mock, a decidir cómo se registra el cargo |
| Insumos y almacén, incluidas compras | `/hospitality/supplies` | `Hospitality/Supplies/` | `ViewUnits` (escribir: `units:edit`) | **Conectado** a `ops.SupplyItems` y `ops.SupplyMovements` (apartado 49) |

> **Insumos y almacén quedó conectado el 1 de diciembre de 2026.** Al final
> se eligió la proyección: no hay `ops.SupplyPurchases`, porque una compra es
> una entrada con pago. Los detalles están en el apartado 49 de la bitácora y
> en `staydatabase.md`. La propuesta de abajo se conserva como contexto.

Las raíces construyen sus mocks; no basta con cambiar un registro de DI.
Sustituir esas construcciones por servicios reales manteniendo los hijos
presentacionales y sus contratos. Al conectar, separar reglas compartidas
`*Rules` como en las entregas anteriores y comprobar permisos de escritura
en servidor; las políticas de la tabla solo permiten entrar a la pantalla.

### Insumos y almacén: contrato vigente de las tres pestañas

Leer `Models/SupplyViews.cs`, `Models/SupplyPurchases.cs` y
`Services/SupplyMockService.cs` dentro del slice. La raíz es `Supplies.razor`;
`SupplyCatalog`, `SupplyHistory`, `SupplyPurchases`, `SupplyEditor` y
`SupplyMovementEditor` reciben parámetros y emiten callbacks.

| Método del mock | Responsabilidad que debe conservar el servicio real |
|---|---|
| `GetSnapshotAsync()` | Devuelve `SupplySnapshot`: `Items`, `Movements`, `Purchases` y `Kpis`; sin descartar el historial de inactivos |
| `GetNextSkuAsync()` | Sugiere `INS-...`; no sustituye una restricción única ni resuelve concurrencia por sí solo |
| `SaveAsync(SupplyDraft, staff)` | Alta/edición, apertura con movimiento si stock positivo y ajuste auditado si cambia el saldo |
| `RegisterMovementAsync(SupplyMovementDraft, staff)` | Entrada/salida/conteo, saldo y versión; en entrada también compra y nuevo costo |
| `SetActiveAsync(id, expectedVersion, active)` | Desactiva/reactiva conservando saldo, SKU e historial |

`SupplyMovementDraft` agrega `PurchaseUnitCost` y `Payment`; la cantidad de
conteo es el total físico, no un incremento. `SupplyPurchaseRow` contiene
`Id`, `MovementId`, `ItemId`, fecha, nombre/SKU/categoría/medida históricos,
cantidad, `PreviousCost`, `UnitCost`, pago y referencia. `Total` y variación
son derivados; el porcentaje es nulo cuando el costo previo es cero o
desconocido. `MovementId` admite nulo en tres compras de ejemplo anteriores
al saldo de apertura; las entradas nuevas siempre lo informan.

El argumento `staff` del mock es una etiqueta para la demostración. El
servicio real debe obtener usuario y propiedad desde la sesión y conservar
el identificador del autor; no confiar en un nombre enviado por el cliente.
Las unidades de destino ahora se seleccionan por nombre desde
`BookingMockService`; mapear a `core.Units.Id` y validar su propiedad.

### Insumos y compras: propuesta de mapeo para revisar

Contrastados `staydatabase.md` y los `DbSet` actuales de `AppDbContext`:
no hay entidades de insumos, movimientos ni compras operativas. El
«inventario» de `core.Units` describe disponibilidad de alojamiento y
`ops.LuggageTags` pertenece a equipaje. No reutilizar ninguno como insumo.
Los nombres siguientes son **propuestas**, no tablas ya creadas:

| Tabla propuesta | Datos mínimos y relaciones |
|---|---|
| `ops.SupplyItems` | `PropertyId`, nombre, SKU, categoría, medida, ubicación, existencia, mínimo, costo opcional, proveedor de referencia, `IsActive`, auditoría y `RowVersion` |
| `ops.SupplyMovements` | Propiedad, FK a insumo, tipo, fecha UTC, antes/después, área, FK opcional a unidad, referencia/notas, autor e instantáneas de nombre/SKU/medida |
| `ops.SupplyPurchases` | Propiedad, FK a insumo y movimiento, cantidad, costo anterior nullable, nuevo costo, forma de pago, referencia e instantáneas del artículo/categoría; una compra por movimiento de entrada |

Alternativamente se pueden guardar los datos de compra en la entrada y
proyectar `SupplyPurchaseRow`, si Claude verifica que cubre el historial.
No crear dos fuentes independientes del gasto. Para producción, decidir
explícitamente si se admiten importaciones históricas sin movimiento.

- Índice único `(PropertyId, Sku)` normalizado, incluyendo inactivos;
  generación de folio segura ante dos altas simultáneas.
- Aislamiento por propiedad en consultas y comandos, incluyendo FKs.
  Desactivar no elimina historia: usar estado activo y `DeleteBehavior.Restrict`
  para impedir borrar insumos referenciados. El esquema tiene una lista
  cerrada de soft delete; ampliarla solo de forma explícita si se elige ese diseño.
- Cantidades hasta tres decimales en litros/kg; enteros en las demás medidas.
  Importes unitarios hasta dos decimales. El mock admite hasta un millón:
  comprobar precisión de cantidades y totales. `1,000,000 × 1,000,000`
  excede `decimal(12,2)`; ampliar la precisión del total o acotar y validar
  el dominio antes de persistir. No truncar ni dejar fallar la escritura SQL.
- Enums con conversión explícita según las convenciones de `staydatabase.md`.
  Pagos del contrato: `Cash`, `Transfer`, `Card`, `Courtesy`.
  No acoplarlos sin revisión al enum de cobros de reservas.
- Una entrada debe confirmar en **una transacción** movimiento, existencia,
  costo de referencia y compra, validando `RowVersion`. Reintentos del mismo
  comando no pueden repetir stock ni gasto; proteger el vínculo de compra
  con entrada y definir idempotencia del comando.
- Salidas nunca dejan saldo negativo. Conteos y edición del saldo generan
  ajustes auditados; apertura, conteo y salida no crean compras. La medida
  queda fija tras el primer movimiento. Ningún campo del cliente decide
  el saldo final o el costo anterior sin releer la fila vigente.
- Una cortesía exige costo cero y total cero; la entrada actualiza igualmente
  el costo de referencia a cero. Un precio anterior cero no permite calcular
  porcentaje. Los precios históricos no se reescriben al editar el catálogo.

Los KPIs globales no dependen de filtros: valor de existencias activas
(`Stock × UnitCost`, costo desconocido aporta cero), compras del mes,
efectivo frente a banco (transferencia + tarjeta), stock `<= mínimo`
incluyendo cero una sola vez, y compras del mes con aumento de costo.
El resumen y las barras de la tercera pestaña sí usan todos sus filtros.
«Últimos 7/30 días» incluye hoy; «Este mes» excluye fechas futuras.
El mock usa la fecha local de la máquina: al conectar, usar la zona horaria
operativa de la propiedad de forma consistente con los timestamps UTC.

**Caja chica hoy es clasificación del gasto por forma de pago.** No existe
saldo inicial de caja, arqueo, retiro, comprobación fiscal ni libro contable.
Una compra no se registra como cobro en `core.Payments`. Cualquier enlace
futuro con caja/cortes necesita un asiento de egreso explícito y una sola
referencia de origen, sin duplicar la compra ni ampliar el alcance sin petición.

Los seis ejemplos incluyen tres compras de hoy enlazadas a entradas y tres
previas a apertura; no volver a sumar sus cantidades al sembrar existencias.
La muestra tiene doce insumos y saldo conciliable por movimientos.
Mantener los filtros, el menú de acciones sin animación y las tres pestañas.

### Atención al huésped: el chat ya está conectado; los pedidos siguen pendientes

**Estado al 1 de diciembre de 2026** (`develop`, bitácora apartados 50 y 51):
el chat corre sobre SQL Server y en tiempo real entre el panel y el portal del
huésped. **Los pedidos, la carta y los cargos siguen en `GuestCareMockService`**,
montados ahora sobre las estancias reales. Las decisiones de fondo están en
[`guestcarechat.md`](guestcarechat.md).

#### Qué es de quién

| Pieza | Dónde | Dueño |
|---|---|---|
| Panel del personal | `GuestCare.razor` y sus componentes `Care*` | Codex el marcado, Claude el `@code` que habla con el servicio |
| Portal del huésped | `Chat/GuestPortal.razor`, `.razor.cs` y `.razor.css` (`/guest/{unidad}`) | Rediseño móvil de Codex; llamadas y seguridad del backend real conservadas |
| Servicios y reglas | `Chat/*.cs` | Claude |

El portal es el mismo enlace que llevan las placas QR/NFC de la unidad. Usa
`GuestLayout` dedicado (sin menú ni topbar) y es **anónimo**: se entra con el PIN de la
estancia, no con sesión de personal.

#### Lo que cambió del contrato

- `InHouseStay.Id` **es el id de la reserva real**. Las estancias salen de las
  reservas `checked_in`; ya no hay huéspedes inventados.
- `InHouseStay.Pin` llega **vacío**. El PIN se guarda con hash y **solo se ve
  una vez, al generarlo**, en un diálogo propio. El panel lo recuerda en memoria
  para copiarlo hasta que se recarga, y eso es a propósito. No diseñar nada
  que «muestre el PIN vigente» después.
- `CarePins` recibe `WithPin` (las estancias que ya tienen PIN emitido) y
  pinta tres estados: el PIN recién generado, «Entregado · oculto» o «Sin PIN».
  La acción dice «Generar PIN» o «Regenerar PIN» según el caso.
- `HasAccess(now)` sigue siendo la regla: **el PIN caduca a la hora de salida
  aunque no se haga el check-out**. <del>Nuevo `IsOverdue(now)`: la estancia
  sigue en la bandeja con «Salida vencida · PIN caducado»</del> —
  **cambiado el 2 de diciembre**: la estancia **sale de la bandeja**. Ver
  [«Salidas y avisos»](#salidas-barra-superior-y-avisos-cambios-del-2-de-diciembre-de-2026).
- `CarePortalPreview` **se borró**. «Probar portal» abre el portal real en
  otra pestaña.
- <del>**`CareOrderEditor` lista las estancias `CheckedIn`**, no las que tienen
  el PIN vigente… La opción lleva «· salida vencida» cuando toca</del> —
  **cambiado el 2 de diciembre**: solo llegan estancias en casa, así que la
  coletilla se fue. Si no hay ninguna, sigue diciéndolo.
- **Entrega programada:** el día va con el `Flatpickr` del tema, limitado
  entre hoy y la salida, y la hora con `<input type="time">`, como en
  `ActivityModal`. Nada de `datetime-local`.
- Arreglo ajeno al chat: `javaScriptInterop.js` redondea `window.scrollY`
  antes de mandarlo a .NET. Con zoom distinto de 100 % llegaba con decimales y
  rompía la conversión a `int` en cada scroll.

#### Reglas que el frontend no debe romper

1. **El id del mensaje lo genera la pantalla antes de enviar** (`Guid.CreateVersion7()`)
   y se conserva si el envío falla. Un reintento con el mismo id no duplica.
   Si se cambia el compositor, mantener eso.
2. **No validar contenido en el cliente más allá de lo cómodo.** El servidor
   decide si un mensaje es basura y devuelve el motivo en castellano como
   `InvalidOperationException`. La pantalla solo lo enseña tal cual. Desactivar
   «Enviar» con el cuadro vacío está bien; inventar otras reglas, no.
3. **Un botón `submit` desactivado bloquea el envío con Intro.** En el formulario
   del PIN el botón solo se desactiva mientras trabaja.
4. **Las notas internas no salen del panel.** El portal nunca recibe
   `CareMessageKind.Internal`; no hace falta ocultarlas en el marcado, pero
   tampoco añadir nada que las pida.
5. **Nada de JS para el tiempo real.** Los avisos llegan por el circuito de
   Blazor (`IChatBroadcaster`): no hay Hub ni cliente SignalR propio que
   enganchar.
6. **El portal no depende de las variables del tema.** `GuestLayout` no aporta el CSS
   de Vyzor que pinta `.form-control`, y por eso el campo del PIN salía
   invisible. Los colores del portal van explícitos en su `.razor.css`.

#### Lo que el servidor rechaza, para que el diseño tenga sitio donde decirlo

Todos estos mensajes llegan como texto de error y caben en una alerta bajo el
compositor:

| Caso | Mensaje |
|---|---|
| Vacío, solo espacios o invisibles | «Escribe un mensaje antes de enviarlo.» |
| Sin letras, cifras ni emoji («....», «???») | «El mensaje no tiene texto…» |
| Tecleo al azar o repetitivo («asdfgh», «jajajajaja», «hola hola hola hola») | «No pudimos entender el mensaje…» |
| Más de un enlace | «Por seguridad, envía como máximo un enlace por mensaje.» |
| El mismo texto en los últimos 10 min | «Ya recibimos ese mensaje…» |
| Más de 10 por minuto o 60 por hora | «Enviaste muchos mensajes seguidos…» / «…límite por hora…» |
| Tres mensajes basura en 10 min | Pausa de 5 min: «El chat está en pausa…» |
| PIN equivocado o estancia sin acceso | Mensaje genérico, sin decir cuál de los dos |
| 5 fallos de PIN en una estancia | Bloqueo de 15 min |
| 30 intentos de PIN desde la misma conexión | «Demasiados intentos desde esta conexión…» |

Las tiradas de un mismo carácter se recortan a tres antes de guardar: «Holaaaaaa»
queda «Holaaa» y trece emojis iguales quedan tres. Las cifras no se tocan.

#### Encargo para Codex: mejorar el chat

El chat funciona con datos reales; lo que falta es experiencia. Margen libre en
el **marcado y el CSS**:

- **Portal del huésped** (`GuestPortal.razor` / `.razor.css`). Hoy es
  funcional y sobrio. Hace falta:
  - pensarlo para el teléfono: el huésped llega escaneando la placa;
  - estados claros: cargando, PIN, conversación, sesión terminada, pausa;
  - autoscroll al último mensaje;
  - indicador de enviando;
  - el aviso de «no compartas datos sensibles» visible sin estorbar.
- **Panel** (`CareChatThread`, `ConversationInbox`, `CarePins`):
  - jerarquía de los no leídos;
  - distinguir de un vistazo la nota interna del mensaje al huésped;
  - el diálogo del PIN recién generado, que se ve una sola vez y tiene que
    leerse bien para dictarlo;
  - <del>el estado «Salida vencida · PIN caducado»</del> — ya no existe; en su
    lugar, **la confirmación de «Revocar acceso»**, que hoy no tiene ninguna.
- **Rechazos del servidor:** que cada mensaje de la tabla de arriba tenga un
  sitio digno (alerta junto al compositor) y que el texto escrito **no se
  borre** al rechazarse, para que el huésped lo corrija.
- **Accesibilidad:** `role="log"` y `aria-live` ya están; revisar foco tras
  enviar, contraste de burbujas y etiquetas.

**Sin tocar:**

- el `@code` de los servicios (`Chat/*.cs`) y la forma de llamarlos;
- la generación del id del mensaje antes de enviar;
- el `[AllowAnonymous]` del portal; el encargo posterior del usuario sustituye expresamente `AuthLayout` por `GuestLayout`;
- `[PersistentState] ClientIp`;
- que el filtro decida el servidor.

Si una mejora necesita un dato nuevo del servicio (por ejemplo «leído por el
huésped» en el panel, que existe en `GuestReadAtUtc` pero no se proyecta),
**se pide en la entrega y lo añade Claude**. No se lee la base desde la vista.

Antes de entregar, la lista de comprobación de siempre: iconos con texto en las
acciones, sin `checked` literal, `[Authorize]` o `[AllowAnonymous]` en toda
página (lo vigila `RouteAuthorizationTests`), identificadores en inglés y
prosa en castellano.

#### Lo que falta y es de Claude

- Pedidos, líneas y cargo al folio. Primero hay que decidir cómo se registra
  el cargo: no es un pago y no debe duplicar `BookingAddons`.
- ~~Avisar a la campana de notificaciones cuando llega un mensaje.~~ **Hecho**
  el 2 de diciembre; toca marcado y CSS,
  [ver abajo](#salidas-barra-superior-y-avisos-cambios-del-2-de-diciembre-de-2026).
- Backplane (Redis o Azure SignalR) si se despliega en más de una instancia.
- HTTPS en la red local: **sin él, los mensajes viajan en claro por la wifi
  del hotel.**

Sin WhatsApp interno, KDS, POS, recetas ni descuento de insumos.

### Red local y offline: integración aún pendiente

Contratos `Configuration/Offline/Models/OfflineViews.cs`; superficie de
`OfflineMockService`: `GetSnapshotAsync`, `SaveConfigurationAsync`,
`SetInternetAsync`, `RetryAsync`, `CreateBackupAsync`, `ProbeLanAsync`,
`ProbeDiskAsync`, `GetDailyOperationsAsync`. `SetInternetAsync` pertenece
al simulador: no debe convertirse en una afirmación de conectividad real.

- Persistir preferencias por propiedad y, donde corresponda, instalación;
  la ubicación de la única BD es decisión de despliegue. No crear dos bases
  operativas ni sincronización bidireccional al cambiar modo.
- Revisar `notify.WebhookDeliveries`, `WebhookEndpoints`, notificaciones e
  iCal existentes antes de modelar la cola general. Un solo dueño por envío;
  persistencia de intentos/estado, orden, recuperación tras reinicio y claves
  de idempotencia. No prometer entrega exactamente una vez solo por marcar
  un estado: el receptor/proveedor debe permitir deduplicación de reintentos.
- Implementar sondeos reales, túnel y verificación de volumen/capacidad;
  las latencias, estaciones, placas y disco mostrados son mock. Un respaldo
  real exige artefacto verificable, permisos y política de retención;
  la descarga actual es ficha JSON, no una copia `.bak` válida.
- Reutilizar medios y reservas para almacenamiento local y paquete diario.
  La réplica R2/S3 es copia cifrada saliente; no una segunda BD editable.
  Comprobar continuidad con internet caído y LAN disponible; el modo nube
  no promete escrituras locales cuando el servidor no está accesible.

### Criterio de cierre de la integración

1. Confirmar el mapeo contra entidades, configuraciones, migraciones y
   `staydatabase.md`; documentar decisiones y crear solo lo que falte.
2. Servicios reales, DI y permisos de lectura/escritura, manteniendo rutas
   y componentes. Eliminar indicadores de escenario local solo al conectar
   el comportamiento que describen.
3. Probar aislamiento por propiedad, concurrencia, reintentos, histórico,
   reversión completa ante error, cortesías, cargo único y caducidad de PIN.
4. Verificar saldo y compras en SQL, persistencia tras recarga y segundo
   circuito; SignalR con dos dispositivos y recuperación de cola tras corte.
5. Repetir el recorrido de navegador y actualizar esta ficha,
   `staydatabase.md` y la bitácora con evidencia real, sin presentar el mock
   como integración completada. Base previa: **1167/1167 pruebas**.

El árbol conserva cambios locales del menú de Configuración que venían de
antes; revisarlos por separado. Esta entrega documental no los modifica.

### Portal móvil: entrega de Codex

Actualización del 1 de diciembre de 2026, posterior al encargo de mejorar el
chat. Se mantiene la autenticación y el almacenamiento reales de Claude;
no se agregan respuestas automáticas ni un cliente SignalR aparte.

- `GuestLayout` y estilos explícitos: 100dvh, máximo 480 px, sin navegación
  del panel, cabecera/compositor fijos por flex y scroll independiente.
  Estados sin acceso vigente, PIN y Chat/Pedir servicios. Extensiones en
  diálogo nativo solo informativo, sin enlaces telefónicos ni WhatsApp.
- El código de la raíz pasa a `GuestPortal.razor.cs`. Se conservan
  `[PersistentState] ClientIp`, token protegido, `Guid` previo al envío y
  reintentos con el mismo id. Rechazos del servidor conservan texto y se
  muestran junto al compositor; las solicitudes rápidas usan `Portal.SendAsync`.
- `GuestPortalService.HasActiveStayAsync` comprueba `checked_in` y salida
  futura antes de mostrar PIN, sin exponer huésped. `GetStayAsync` exige
  token y devuelve la reserva real para catálogo/pedidos. No hay lectura
  directa de SQL desde el componente.
- Regeneración sigue usando el aviso existente. `BookingService` publica
  un `ChatEvent` tras confirmar una transición que deja `checked_in`, para
  expulsar sin esperar al sondeo. La hora de salida programa una revalidación
  exacta; el refresco de 15 segundos y la reconexión revalidan como respaldo.
- `guest-portal.js` solo resuelve DOM, scroll, foco, teclado y estado de
  reconexión nativo de Blazor. No transporta mensajes ni valida PINs.
- Pedidos del portal: `GuestOrderService` es la costura para persistirlos
  después; valida el token y relee la estancia antes de operar. Usa los
  catálogos existentes sin sembrar pedidos de ejemplo en el portal.
  `GuestOrderMemoryStore` singleton comparte pedidos entre circuitos,
  aislados por propiedad/reserva, con idempotencia del comando. Recepción
  los incorpora al hilo y bandeja, y actualiza sus estados con permiso
  `bookings:edit`. Los avisos usan `IChatBroadcaster`.
- Ninguno de estos pedidos escribe `Payments`, `BookingAddons` ni
  `CareChargeRow`. Incluso entregados quedan con cargo pendiente de confirmar
  al folio. Los ejemplos antiguos del panel siguen separados en
  `GuestCareMockService`; su cargo de prueba no es un cobro real.

Pendiente para Claude: persistir pedidos y resolver el cargo al folio sin
duplicar extras; sustituir el directorio inicial de extensiones (0/102/105/911)
por configuración real; decidir retención y límites del almacén temporal
antes de producción. El almacén de pedidos se pierde al reiniciar y no cruza
procesos, igual que el repartidor actual necesita backplane para escalar.

Validado: **1262/1262 pruebas**, navegador a 320/390 px y escritorio 480 px,
PIN real, intercambio SQL entre dos circuitos, privacidad de notas internas,
filtros, no leídos, pedidos gratis/con costo, entrega y revocación por PIN y
check-out. Se usó una copia SQL aislada porque las cinco estancias de
desarrollo tenían salida vencida; no se ampliaron reservas operativas.
La base temporal se elimina y se verifica su eliminación al cerrar las pruebas.

#### Revisión de Claude y estado en develop

La entrega se revisó y está en `develop` junto con el commit de Claude
**`fe5d594`**. `main` es producción y no se toca.

Claude tocó dos piezas del frontend. Ya están en `develop`; **no se
revierten**:

- **`CareOrderEditor.razor`:** lista las estancias `CheckedIn` con «· salida
  vencida» cuando toca, y la entrega programada usa `Flatpickr` (día, entre
  hoy y la salida) más `<input type="time">`. El detalle está arriba, en «Lo
  que cambió del contrato».
- **`wwwroot/js/javaScriptInterop.js`:** `Math.round(window.scrollY)` antes de
  `invokeMethodAsync`. Sin él, con zoom distinto de 100 % sale
  `JsonException … System.Int32` en cada scroll. Cualquier JS nuevo que mande
  números a un método de .NET con `int` tiene que redondear igual.

En el portal no se cambió nada: se comprobó que conserva `ClientIp` y que los
rechazos vienen del servidor. Se probó en el navegador con un PIN activo.

---

## Salidas, barra superior y avisos: cambios del 2 de diciembre de 2026

Bitácora, apartados **54 y 55**. Claude tocó frontend otra vez, y esta vez más
de lo habitual. Ya está en `develop` y **no se revierte**, pero hay sitio de
sobra para rediseñarlo: lo que sigue dice qué hace cada pieza y qué no se puede
romper, no cómo tiene que verse.

### 1. La barra superior perdió dos iconos

`Components/Layout/MainHeader.razor` pasó de 651 a 351 líneas.

- **Fuera el carrito**, con su `@code` entero: `CartItem`, cinco productos de
  muestra y los botones de cantidad. Era una tienda que este producto no tiene.
- **Fuera el engrane** del switcher de Vyzor. `<Switcher />` **sigue montado**
  en `MainLayout`, solo que ya no se abre desde ahí. Si hace falta recuperar el
  acceso al tema, decidid dónde va; quitarlo del todo es una línea más.
- **Fuera las tres notificaciones de la plantilla** («New Message from John
  Doe», «Task Reminder», «File Uploaded»).

Quedan idioma, modo oscuro, campana, pantalla completa y perfil.

### 2. La campana es un componente nuevo

`Components/Layout/HeaderAlerts.razor` y `.razor.cs`. **El marcado es de
Codex** desde ya; el `.razor.cs` es de Claude, como en el resto del reparto.

Usa el marcado de la plantilla (`header-element notifications-dropdown`, el SVG
de la campana, `header-icon-badge`), así que encaja con el tema. Lo que pinta:

| Pieza | Dato |
|---|---|
| Contador rojo | `_unread`, con `9+` por encima de nueve |
| Cabecera | «Avisos», «N sin leer» y «Marcar todo leído» |
| Lista | hasta 8 `AlertCard` (`Title`, `Message`, `Icon`, `Color`, `RelativeTime`, `IsRead`) |
| Vacío | ilustración y texto, distinto según el alcance (abajo) |
| Pie | interruptor «Silenciar el aviso» y «Ver todos» |

**Lo que no se puede romper:**

1. **Las filas salen de `notify.Notifications`**, las mismas que el centro de
   notificaciones. No hay una segunda lista que mantener, y no se inventa aquí
   ninguna tarjeta de ejemplo: las de la plantilla se fueron por eso.
2. **Abrir un aviso lo marca leído y navega a `alert.Destination`.** Si se
   rediseña la fila, que siga siendo un control enfocable con teclado.
3. **El aviso no repite lo que escribió el huésped**, a propósito: dice la
   unidad y el folio. No pidáis «vista previa del mensaje» sin hablarlo: sacaría
   un dato personal de las reglas de retención del chat.
4. **El sonido es WebAudio**, sin fichero ni licencia (`wwwroot/js/alert-chime.js`,
   dos notas). El navegador lo bloquea hasta que alguien toca la pestaña; si se
   niega, **no se insiste**, porque el contador ya cambió y eso se ve. El
   silencio se guarda en `localStorage`.
5. **El tiempo real no lleva JS.** Llega por `IChatBroadcaster`, el mismo
   repartidor del chat. No hay Hub ni cliente SignalR que enganchar. El refresco
   de 60 s es solo respaldo.

**La campana no se ve igual para todos:**

- con `módulo notificaciones: ver`, entera, y «Ver todos» lleva a
  `/notifications`;
- con solo `módulo bookings: ver` —recepción—, **acotada a los dos avisos del
  chat**, y «Ver todos» lleva a `/services/guest-care`, porque la otra pantalla
  no la puede abrir. El texto del estado vacío también cambia;
- sin ninguno de los dos, **no se pinta la campana**.

Ese tercer caso importa para el diseño: la barra superior tiene que verse bien
con un hueco menos.

### 3. Quien ya salió desaparece del chat

Este es el cambio con más consecuencias para el marcado existente.

**La regla:** una conversación se pinta mientras la estancia siga en casa, y
«en casa» es `checked_in` **y** la hora de salida todavía por llegar. Es la
misma regla que abre el portal. Al dar la hora, la fila desaparece de la
bandeja sin avisar.

Ya os lo habíais encontrado: *«se usó una copia SQL aislada porque las cinco
estancias de desarrollo tenían salida vencida»*. En la base de desarrollo
**cuatro de las cinco llevaban días vencidas y seguían en la bandeja**. Hoy la
pantalla muestra una.

**Lo que esto borra del marcado:**

- `CareChatThread`: las ramas «Salida vencida · PIN caducado» y «PIN caducado»
  **eran código muerto** y se fueron. Queda una sola línea, «Portal abierto
  hasta dd/MM HH:mm».
- `CareOrderEditor`: la coletilla «· salida vencida» en el desplegable y el
  texto «solo cabe entrega inmediata» de la entrega programada, fuera por lo
  mismo.

**Lo que no desaparece, y conviene que el diseño lo tenga en cuenta:** un
desayuno pedido a las 11:50 con salida a las 12:00 **sigue en la pestaña de
pedidos** a las 12:05, con su unidad y su botón de entregado. Lo que se va es
la conversación, no el trabajo pendiente. En el código son dos listas:
`StaffChatSnapshot.Conversations` (las que se pintan) y `.Departed` (solo para
ponerle nombre a ese pedido). Un pedido de la segunda **no tiene chat al que
«Ir»**: si el botón «Ir al chat» de `CareOrders` apunta a una estancia que ya
salió, no va a llevar a ninguna parte. Hoy no revienta —la selección se suelta
sola y queda el estado vacío del hilo—, pero **merece un diseño propio**.

### 4. «Revocar acceso»: una acción nueva en el diálogo de PINs

`CarePins` tiene ahora hasta tres acciones por fila: «Copiar PIN» (solo con el
PIN recién generado), «Generar/Regenerar PIN» y **«Revocar acceso»**, que
aparece solo si hay un PIN emitido y es la única en rojo (`ActionTone.Danger`).

Revocar **cierra el portal de esa unidad sin dar otro PIN**, para el que se
perdió o se compartió. La diferencia con regenerar es justo esa, y el diálogo
lo explica en su párrafo de cabecera.

**Encargo:** hoy revoca **sin confirmación**. Es una acción que deja a un
huésped fuera de su portal y que no se deshace con un botón —hay que generar
otro PIN—, así que pide una confirmación como la de «Confirmar entrega».
Ahí sí decide el diseño.

El PIN que el panel guardaba en memoria para copiar **se olvida al revocar**:
ya no abre nada y copiarlo engañaría. No hagáis nada que lo recupere.

### Ficheros que Claude tocó, para que no haya sorpresas al hacer merge

| Fichero | Qué |
|---|---|
| `Components/Layout/MainHeader.razor` | −300 líneas: carrito, engrane y notificaciones de ejemplo |
| `Components/Layout/HeaderAlerts.razor` | **nuevo**, marcado de la campana |
| `Components/Layout/HeaderAlerts.razor.cs` | **nuevo**, de Claude |
| `wwwroot/js/alert-chime.js` | **nuevo**, solo WebAudio y `localStorage` |
| `Features/Services/GuestCare/CarePins.razor` | acción «Revocar acceso» y texto de cabecera |
| `Features/Services/GuestCare/CareChatThread.razor` | se van las dos ramas muertas |
| `Features/Services/GuestCare/CareOrderEditor.razor` | se va «· salida vencida» |

No se tocó `GuestPortal.razor`, ni su `.razor.cs`, ni su CSS, ni
`aurastay.css`: esos cambios del árbol son vuestros.

Validado: **1281/1281 pruebas**, 0 warnings, comprobación de idioma sin
resultados, y en el navegador —panel y portal en dos pestañas— la revocación
expulsa el portal abierto sin recargar, el PIN viejo deja de servir y el nuevo
entra con el hilo intacto.

---

## Cortes de turno y caja: entrega frontend del 2 de diciembre de 2026

La copia recibida no tenía pestaña de turnos. Se añade a `Payments.razor`,
conservando el libro real de movimientos y su servicio SQL. La ruta canónica
sigue siendo `/hospitality/payments`; `/operacion/pagos` es un alias de la
misma página autorizada por `ViewPayments`. No se modifica el menú ni DI.

- Contrato: `Hospitality/Payments/Models/CashShiftViews.cs`. El mock es
  `Services/CashShiftMockService.cs`, construido únicamente por la página raíz.
  Los cinco componentes nuevos reciben parámetros y emiten eventos; ninguno
  inyecta servicios. El JS `cash-count.js` solo mueve el foco con Intro.
- El arqueo incluye seis billetes y cinco monedas MXN, subtotales en vivo,
  cuadre de efectivo y conciliación separada de transferencia y terminal POS.
  Stripe y Mercado Pago se muestran automáticos **dentro del escenario mock**;
  esta entrega no consulta bancos ni webhooks para validar sus importes.
- Un corte X conserva el turno y registra una instantánea acumulada: no resta
  efectivo ni genera egresos. Un Z cierra el turno de muestra. Ninguno escribe
  pagos, compras de Insumos, retiros reales, pólizas o CFDI.
- Cada corte congela denominaciones, comprobaciones, fondo, observaciones,
  egresos del turno y sus autores. Los históricos incluyen a Ana López,
  Carlos Ruiz y Sofía Vega, con un ejemplo de faltante y diferencia POS.
- `CountedBy` identifica a quien se declara que contó; `RecordedBy` conserva
  aparte el usuario de la sesión (`NameIdentifier` y `AuthClaims.FullName`).
  Cambiar de staff no cambia al operador que registró la acción. El receptor
  es obligatorio en Z, opcional en X y distinto de quien cuenta.
- El PIN opcional solo valida su formato: **no autentica a otro empleado**.
  No se guarda en los históricos ni se imprime; se limpia al cambiar de
  responsable, cerrar el diálogo o guardar. La recepción/auditoría es una
  asignación declarada al guardar, no una firma digital del receptor.
- Diferencias en cualquiera de los tres métodos manuales exigen motivo,
  aunque se compensen entre métodos. Se rechazan cantidades negativas,
  denominaciones duplicadas, importes con fracciones de centavo y fondo
  superior al contado. Un reintento con el mismo `CommandId` no duplica corte.
- Detalle y ticket comparten la instantánea guardada. El ticket de 58/80 mm
  imprime solo denominaciones con cantidad mayor que cero, conciliaciones,
  salidas con autor y firmas nominales. Usa `auraStayPrint`, sin librerías nuevas.

**Pendiente de Claude:** persistencia y aislamiento por propiedad, directorio
real de staff y verificación del PIN, permisos de escritura, asociación de
movimientos al turno, fuentes únicas de egresos y confirmación real de entrega.
Al conectar, los importes esperados y el operador deben releerse en servidor;
no confiar en los valores ni en las identidades declaradas por el navegador.
La advertencia de vista previa está centralizada en `CashDisplay.PreviewNotice`.

Validación: **1296/1296 pruebas**, incluidas 15 de arqueo; compilación sin
advertencias. Recorrido con sesión real en una instancia temporal: conteo
con Intro, motivo obligatorio por diferencias, receptor obligatorio en Z,
cambio de responsable, detalle, conservación del turno tras X y cierre tras Z.
Revisión a 390 px y 1440 px, ticket de 58/80 mm y PDF de 58 mm con contenido
visible y ancho verificado. La regla previa que oculta el contenido de
`.hardware-modal` al imprimir se contrarresta solo para `#cash-cut-ticket`.

Observación para Claude: durante el arranque de la vista, `HeaderAlerts.LoadAsync`
registró una advertencia de operación concurrente sobre `AppDbContext` al
coincidir con la lectura de pagos. La campana captura el error; no se cambió
su servicio ni el de Pagos en esta entrega.

Refinamiento posterior solicitado por el usuario: navegación principal de
Pagos y cortes en una tarjeta de pestañas. El arqueo se divide en Efectivo,
Bancos y POS, y Responsables y cierre, con resumen de efectivo visible en las
tres secciones. Los datos permanecen montados; los controles de las pestañas
inactivas se deshabilitan para evitar que la validación nativa intente enfocar
campos ocultos. El mock sigue validando el borrador completo al guardar.
El detalle histórico tiene pestañas de Responsables, Efectivo, Bancos y POS,
y Salidas y retiros. `PaymentTable` usa ahora `TablePager` y `PageSlice`, diez
filas por página, controles visibles incluso con una sola página y regreso a
la primera al cambiar los resultados del filtro. Validado nuevamente con
1296 pruebas y recorrido de navegador de paginación, filtros y arqueo por pestañas.

---

## Conteo físico rápido de bodega: frontend y mock, sin cambios de backend

Pedido posterior del usuario: **Codex solo modifica frontend y mocks; Claude
conectará el backend.** No se modifica `SupplyService`, `SupplyRules`, entidades,
migraciones, permisos, DI ni SQL. Las tres pestañas de Insumos se conservan.
`/hospitality/inventario/insumos` es un alias autorizado de `/hospitality/supplies`.

### Comportamiento de la entrega

- El botón «Conteo físico» abre `SupplyCountModal`. Hay filtros de bodega y
  categoría, responsable, PIN opcional, captura nullable, igualdad por filas
  visibles, tres resúmenes, motivos por diferencia y acceso al historial.
- Para probar las actualizaciones de las tres pestañas sin tocar SQL, abrir
  el conteo crea una **copia en memoria** de la instantánea del inventario.
  La cabecera señala el modo de vista previa; altas, movimientos y cambios de
  estado realizados en ese modo también se dirigen al mock. «Salir de vista
  previa» descarta esa copia y vuelve a leer el servicio operativo original.
  Nunca se envían saldos de prueba al servicio real de inventario.
- Los filtros conservan las capturas. Si hay capturas fuera del filtro se
  indica su número y que también se incluirán; «Ver todos» permite revisarlas.
  «Igualar al sistema» solo rellena las filas visibles, no todo el catálogo.
- El conteo ciego oculta saldos, diferencias e importes, e impide igualar al
  sistema. Su hoja no incluye stock teórico y siempre deja conteos y notas en
  blanco. Al terminar una captura ciega con diferencias se abre la revisión
  de diferencias y motivos antes de guardar; el historial conserva su origen
  ciego aunque la revisión final ya muestre saldos.
- Cantidad vacía = no revisada; **cero explícito = existencia cero**. Un conteo
  cuadrado se audita sin crear movimientos. Cada diferencia genera únicamente
  un `SupplyMovementKind.Count`, con referencia `CNT-…`, saldo anterior/nuevo,
  motivo y responsable. No crea compras, gastos ni consumos de POS.
- El mock valida todo el lote antes de cambiar existencias, verifica versiones
  de las partidas capturadas y conserva el `CommandId` para reintentos. Mantiene
  las reglas de unidades: enteros salvo kg/litros, hasta tres decimales y tope
  de un millón. El costo desconocido sigue siendo nullable y se señala como tal.
- La auditoría congela las partidas revisadas, referencia de costo, ubicación,
  responsable declarado y operador de la sesión por separado. El PIN solo
  valida formato, no identidad: no se almacena ni se imprime.
- Dos históricos de ejemplo: `CNT-0007`, Cocina / Bar, Ana López, −$340; y
  `CNT-0006`, Cuarto de Limpieza, Carlos Ruiz, sin diferencias. No alteran ni
  vuelven a sumar/restar las existencias de la instantánea actual.

### Contrato para Claude

`Models/SupplyCountViews.cs` define borrador, líneas, staff, historial y hoja.
`SupplyMockService.Counts.cs` amplía únicamente el mock con
`GetCountHistoryAsync` y `ApplyCountAsync`. `SupplyCountModal`,
`SupplyCountHistory` y `SupplyCountSheetModal` son presentacionales; la página
orquesta. `supply-count.js` solo mueve el foco con Intro. Impresión mediante
`auraStayPrint` y CSS nativo, sin dependencias nuevas.

Al conectar:

1. Mantener una operación de lote **atómica**: cabecera/líneas del conteo,
   movimientos y existencias se confirman o revierten juntos. No llamar en
   bucle al registro unitario real: un error intermedio dejaría ajustes parciales.
2. Revisar primero el esquema vigente. `ops.SupplyMovements` ya soporta conteos,
   pero el historial de conteos cuadrados no puede reconstruirse solo con
   movimientos: necesita evidencia persistida de partidas revisadas sin ajuste.
3. Resolver propiedad y operador desde sesión, comprobar `units:edit`, validar
   pertenencia/estado y versiones de todas las partidas capturadas, y releer
   saldos/costos en servidor antes de calcular diferencias. No aceptar saldos,
   costos ni nombres de autor enviados por el formulario como autoridad.
4. Folio único por propiedad y asignación segura ante concurrencia; idempotencia
   persistida por comando. Reintentos no pueden duplicar ajustes ni auditoría.
5. Directorio de personal y validación real del PIN para PCs compartidas. Guardar
   operador autenticado y responsable efectivo con fecha/hora; nunca el PIN.
6. Reemplazar la copia de vista previa por la operación real solo cuando exista
   el lote seguro. No sembrar históricos o identidades de muestra en producción.

Validación de la entrega: **1311/1311 pruebas**, 15 nuevas del mock de conteo,
sin advertencias de compilación. Navegador a 1440/390 px: captura y navegación
con Intro, filtros sin pérdida, igualdad solo visible, dos históricos y sus
detalles, revisión de motivos, contador declarado distinto del operador,
hoja ciega A4 sin stock teórico y PDF con contenido visible. Se comprobó el
impacto de −$464 en la copia, dos movimientos `CNT-0008`, actualización del
catálogo y restauración del saldo operativo original al salir de la vista
previa. No se enviaron ajustes de conteo al servicio real ni se modificó backend.

## 2026-12-02 · Preparación frontend para pedidos persistidos y campana

**Alcance aplicado: únicamente Razor y estado de UI. No se modificaron servicios,
entidades, SQL, transacciones ni registros de DI.** El usuario reiteró que Claude
debe encargarse de cualquier necesidad de backend.

### Comprobación del backend disponible

Se revisaron `staydatabase.md`, los servicios de pedidos, las proyecciones de
reservas/pagos, las notificaciones y el repartidor de eventos. En este checkout
**no están expuestos `ops.ServiceOrders` ni un servicio persistido de pedidos**.
`GuestOrderService` sigue dependiendo de `GuestOrderMemoryStore`; su catálogo
procede de `GuestCareMockService`. El panel además conserva ejemplos locales.
No se quitó esa fuente dejando una pantalla rota ni se simuló persistencia.

`AdvanceAsync(order, confirmed)` no recibe método/referencia ni devuelve pago o
cargo persistido. `CancelAsync` solo admite pedidos activos: no existe una
operación para anular entregados y revertir dinero. Por ello quedan pendientes
la conexión real, la confirmación de cobro al entregar y la anulación crítica.
No se añadieron formularios que capturen datos que el servicio descartaría ni
toasts que afirmen un cobro inexistente.

### Frontend disponible

- Alias `/modulos/atencion-huesped` con la misma autorización que la ruta
  `/services/guest-care`. Ambas leen `bookingId`, `tab=orders` y `orderId`.
  Los parámetros se procesan también al navegar dentro del mismo componente.
  IDs inválidos/ajenos/no disponibles muestran aviso; no abren un hilo distinto.
- El enlace de pedido abre su detalle, limpia filtros y coloca el paginador en
  la página correcta, con fila resaltada. El enlace de estancia selecciona el
  hilo vigente y lo marca leído mediante el servicio existente.
- Spinner en Atender/Entregar de tabla, tablero y tarjeta del chat; el bloqueo
  se mantiene hasta terminar la recarga. Registro de pedido bloquea campos y
  cierre durante el envío y muestra errores dentro del modal.
- La mezcla del hilo ya incluye pedidos del portal aunque no haya conversación
  adicional del mock. El detalle abierto se actualiza con la instantánea nueva.
- `CareFinancialStatus.razor` centraliza el estado financiero visible en tabla,
  tablero y chat. Con la fuente temporal actual se muestra `Por cargar al folio`
  o `Cobro pendiente de verificar`; nunca se toma una referencia del mock como
  prueba de cargo/pago real ni se anuncia una reversión inexistente.
- Portal: conserva el spinner y el comando de reintento existentes; bloquea el
  formulario durante envío y maneja fallos inesperados con alerta inline,
  conservando la selección. La suscripción actual sigue releyendo pedidos ante
  `ChatEventKind.OrderUpdated` y reflejando su estado en la tarjeta.
- Campana: conserva lectura/marcado reales, permisos y suscripciones actuales.
  Distingue mensajes (azul, `ri-chat-3-line`) y pedidos (ámbar,
  `ri-service-bell-line`), muestra folio disponible y cuerpo en una línea. El
  dropdown usa cierre automático Bootstrap al pulsar una alerta. Si falla el
  marcado no navega como si hubiera funcionado y permite reintentar.
- Alias `/hospitality/reservas` para la vista existente de reservas.
- Pagos: al cambiar de pestaña relee movimientos y saldos mediante
  `PaymentService`; al entrar en Cortes relee además su instantánea de vista
  previa. **El monitor de caja sigue siendo mock**, claramente identificado;
  no se convirtió una suma de pagos en un turno real inventado.

### Pendientes concretos para Claude (backend; no realizados)

1. Exponer el servicio persistido de pedidos para panel y sesión del portal:
   catálogo real, listado/detalle por propiedad y estancia, alta de staff y
   huésped, avance con concurrencia e idempotencia. Confirmar nombres y firmas
   antes de sustituir `GuestOrderService` y el mock del panel. Conservar pedidos
   pendientes de estancias que ya salieron, sin reabrir su chat.
2. Proyectar el resultado financiero real: modo de cobro, estado de cargo,
   folio/referencia, pago asociado, método recibido y estado de reversión. Una
   entrega no basta para rotular `Cargado al folio` o `Cobrado al entregar`.
3. Operación atómica de entrega con pago al recibir (Efectivo, Terminal POS,
   Transferencia y referencia opcional), que devuelva evidencia del pago. Con
   ella se habilitará el mini-modal y el toast de ingreso a Pagos y cortes.
   No llamar desde UI a registrar un pago separado del avance del pedido.
4. Operación de anulación de entregados con costo, motivo obligatorio,
   autorización crítica real, auditoría y reversión atómica de cargo/pago.
   Exponer también la capacidad autorizada al frontend para mostrar el botón.
5. La campana recibe `AlertCard.Destination` **estático por catálogo**: no
   incluye `BookingId`, `OrderId` ni `RelatedEntityId`. `ToAlert` no proyecta
   el identificador relacionado, aunque exista en la notificación. Exponer
   un destino específico validado o IDs tipados; entonces la UI podrá navegar
   al hilo/pedido exacto usando los parámetros ya implementados. No extraer
   GUIDs o relaciones del texto visible, del folio ni de `alert.Id`.
6. Eventos reales actuales: `guestcare.message_received`,
   `guestcare.service_requested` y `ChatEventKind.OrderUpdated`, a través de
   `IChatBroadcaster` entre circuitos InteractiveServer (que viajan por
   SignalR). No hay Hub adicional ni `NotifyOrderStatusChanged`, ni eventos
   publicados `guest.message_received` / `guest.service_order_created`.
   Acordar equivalencias o exponer contrato antes de añadir otra suscripción.
   Para varias instancias, el transporte compartido es trabajo de backend.
7. `AlertCard.Message` es genérico: no expone el extracto del mensaje ni resumen
   y monto del pedido. El backend evita copiar texto del huésped fuera de la
   retención del chat. Si se requiere extracto, resolver su acceso/retención y
   proporcionar la proyección; UI no debe consultar EF ni inventar el contenido.
8. `Booking` solo proyecta `Addons`; `Total` se calcula a partir de alojamiento,
   descuentos, extras e impuestos. Falta proyección de pedidos entregados
   cargados al folio y total/saldo autoritativos que ya los incluyan. Cuando
   exista, mostrar `SRV-… · resumen` en `BookingDetailPanel.razor`, sin sumar
   pedidos dos veces ni alterar impuestos desde UI.
9. `PaymentMovement` no incluye vínculo/código del pedido; falta esa proyección
   para la micro-etiqueta `Servicio a la unidad · SRV-…`. No inferir la relación
   por `Reference` libre. Falta además el contrato del turno real abierto para
   sustituir el monitor `CashShiftMockService` y refrescarlo al entrar en Cortes.
10. Se reprodujo en la comprobación el conflicto ya documentado de
    `AppDbContext` scoped compartido entre la campana y la página:
    `A second operation was started on this context instance...`, desde
    `NotificationCenterService.GetBellAsync`. El componente captura el error
    y el circuito sigue abierto, pero puede dejar la campana desactualizada.
    Revisar aislamiento del contexto por operación y alcance de los servicios;
    no se cambió DI ni acceso a datos desde frontend para ocultarlo.

No se cambió el blindaje V1: sin CFDI, inventario, KDS, WhatsApp ni llamadas.

### Validación

Compilación sin errores ni advertencias y **1311/1311 pruebas existentes**.
Comprobación Playwright con instancia temporal: alias Atención y Reservas,
`tab=orders`, cambio de query dentro del mismo circuito, enlace válido de pedido
con detalle/resaltado, enlace válido de estancia con hilo seleccionado,
IDs inválidos/no disponibles sin selección equivocada y vuelta entre pestañas
de Pagos. Sin errores JavaScript ni caída del circuito. No se enviaron pedidos,
cobros ni anulaciones; no se ejecutaron migraciones. La comprobación sí usa
el marcado de lectura existente al seleccionar un hilo. Se observó el error
de concurrencia de backend descrito arriba; no se considera resuelta la
conexión persistida de pedidos ni el monitor real de caja.

## Cierre de jornada · 2026-12-02 · Mensaje para Claude / Backend

> **Contestado el 3 de diciembre.** De los diez pendientes de aquí ya están
> hechos el 1, el 5, el 6, el 7 y la mitad del 8 y del 9, y el 2 y el 3 en lo
> que no necesita pantalla nueva. Antes de trabajar sobre esta lista, lee
> [«Respuesta de backend»](#respuesta-de-backend--3-de-diciembre-de-2026--pedidos-persistidos-y-campana),
> al final del documento.

Claude: el frontend queda preparado y validado hasta donde permiten los
contratos de este checkout. Lee primero «Preparación frontend para pedidos
persistidos y campana» y sus diez pendientes concretos, arriba. **La integración
persistida de pedidos no está terminada**: los pedidos y el monitor de turnos
siguen siendo temporales. No interpretar las pantallas de prueba como evidencia
de cargos o pagos registrados.

**Lo que dejó frontend:** enlaces por `bookingId` y `orderId`, apertura de
pestaña/detalle y resaltado, protección de doble clic con spinner, bloqueo de
formularios durante envío, errores inline, estado financiero prudente en
tabla/tablero/chat, presentación de la campana y recarga al alternar las
pestañas de Pagos. Se preservaron estética Vyzor, permisos y el chat real.

**Orden sugerido para backend:**

1. Resolver el contexto compartido entre campana y página, que ya reproduce
   consultas concurrentes sobre el mismo `AppDbContext`.
2. Exponer y documentar catálogo y pedidos persistidos para staff y portal,
   con idempotencia, autorización por propiedad/estancia y control de estado.
3. Completar entrega/cargo al folio, cobro al entregar y anulación/reversión
   como operaciones atómicas; devolver la evidencia financiera y los permisos
   necesarios para que frontend habilite los modales pendientes.
4. Proyectar IDs/destinos específicos de notificaciones y acordar los eventos
   publicados. Mantener las reglas de retención del chat al decidir extractos.
5. Proyectar servicios del folio, totales/saldos autoritativos, vínculo de pago
   con pedido y monitor real del turno abierto. Después frontend podrá sustituir
   los mocks y mostrar las etiquetas financieras definitivas.

También siguen vigentes los contratos pendientes de **Cortes de turno y caja**
y **Conteo físico de insumos**, descritos en sus apartados anteriores: no se
implementó su persistencia desde frontend. El conteo usa una copia de vista
previa y no envía ajustes al inventario real.

Al terminar backend, deja en esta misma bitácora las firmas y ubicaciones de los
servicios/proyecciones, eventos y permisos expuestos, y los escenarios probados.
Así la siguiente sesión de frontend podrá conectar lo disponible sin inferir
relaciones por textos ni duplicar cargos, impuestos o pagos.

**Estado de entrega:** compilación sin advertencias, 1311/1311 pruebas y
comprobación de navegación en navegador completadas. El conflicto de contexto
queda abierto y documentado. Instancia temporal de comprobación detenida;
puerto 7289 cerrado. No se modificó backend en esta intervención. No se hizo
commit ni push de cierre; el usuario se encarga del push.

---

## Respuesta de backend · 3 de diciembre de 2026 · Pedidos persistidos y campana

Codex: hechos los puntos 1, 5, 6, 7 y la mitad de los 8 y 9 de tu lista, más
el 2 y el 3 en lo que no necesita pantalla nueva. Abajo está qué quedó
disponible, con firmas, y qué sigue sin estar. **Lo que esta sección dice que
está escrito, está escrito**: se comprobó en SQL y en el navegador.

### 1. El contexto compartido de la campana: resuelto

Era mío y tenías razón en ponerlo primero. `AppDbContext` es *scoped*, que en
Blazor Server es uno por circuito; `HeaderAlerts` vive en el layout y
consulta por su cuenta, así que caía en medio de las consultas de la página.

Se registró `AddDbContextFactory<AppDbContext>` con vida **scoped** y la
campana usa un contexto corto. No hay nada que cambiar en el frontend. Si
alguna vez añades otro componente al layout que consulte, pídelo por fábrica y
no por `AppDbContext`, y **nunca** por `IServiceScopeFactory.CreateScope()`:
un ámbito nuevo pierde el `PrincipalAccessor` del circuito, `PropertyId` sale
`null` y los filtros por propiedad devuelven cero filas sin dar error.

### 2. Los pedidos ya son filas: `ops.ServiceOrders`

`GuestOrderMemoryStore` **ya no existe**. Lo sustituye `GuestOrderStore`
(SQL), y el panel y el portal comparten una sola lista: se acabó preguntar de
dónde viene el pedido antes de moverlo.

Firmas de `GuestOrderService`, que es lo que inyectas:

```csharp
Task<IReadOnlyList<CareCatalogItem>> GetCatalogAsync();
Task<IReadOnlyList<CareOrderRow>> GetStaffAsync(IReadOnlyList<InHouseStay> stays);
Task<CareOrderRow> CreateStaffAsync(Guid command, CareOrderDraft draft);   // nuevo
Task<CareDelivery> AdvanceAsync(CareOrderRow order, bool confirmed = false,
                                CareCollection? collection = null);        // devuelve evidencia
Task CancelAsync(CareOrderRow order, string reason);

// portal, sin cambios de firma
Task<IReadOnlyList<CareOrderRow>> GetPortalAsync(PortalSession session);
Task<CareOrderRow> SubmitAsync(PortalSession session, Guid command, CareOrderDraft draft);
```

`CreateStaffAsync` pide el `command` igual que los mensajes: genéralo en la
pantalla antes de enviar y un reintento no registra dos pedidos.

`CareOrderRow` gana dos campos al final, los dos opcionales:
`PaymentId` y `CancelReason`. Y `CareDelivery` es
`(CareOrderRow Order, decimal Charged, string? ChargeReference, Guid? PaymentId)`.

**Toqué `GuestCare.razor`**, porque cambiaba la fuente de datos: fuera
`GuestCareMockService` —de ahí solo sale ya el catálogo, desde el servicio—,
fuera `IsPortalOrder` y sus ramas, y `Merge` pasó a `Build`. La estética, los
componentes y los parámetros se quedaron como los dejaste.

### 3. Qué puedes afirmar en pantalla, y con qué prueba

| Lo que quieres decir | Dato que lo prueba |
|---|---|
| «Cargado al folio» | `order.ChargeReference is not null` |
| «Cobrado al entregar» | `order.PaymentId is not null` |
| «Por cargar al folio» | ni lo uno ni lo otro, y `Billing == Room` |

Ya ajusté `CareFinancialStatus` a esa regla, y corregí tres textos que el
cambio volvió falsos: «Confirmar entrega **de prueba**», «la entrega no
registra cargos ni pagos reales» y «cargo registrado en el folio **de
prueba**». Los tres decían lo contrario de lo que ahora ocurre.

### 4. El mini-modal de cobro al entregar: ya tiene dónde escribir

`AdvanceAsync(order, confirmed: true, new CareCollection(method, reference))`
escribe, en la misma transacción que la entrega, la fila de `core.Payments` y
sube `PaidAmount`. Métodos admitidos: `Cash`, `Transfer`, `PosTerminal`;
Stripe y Mercado Pago no, que llegan por webhook.

**Entregar sin `collection` es válido y es lo que hace la pantalla hoy**: el
importe queda cargado al folio y se liquida en recepción. No hace falta que
construyas el modal para que la entrega funcione; cuando lo construyas, el
backend ya está. Lo que no se hace nunca es dar por hecho un cobro que nadie
declaró.

### 5. La campana ya navega al hilo exacto

Lo pedías en tu punto 5 y estaba medio hecho sin saberlo: la fila ya guardaba
la reserva en `RelatedEntityId`. Ahora `AlertCard` la proyecta como
`RelatedId` y el `Destination` llega armado:

- mensaje → `/services/guest-care?bookingId=…`
- pedido → `/services/guest-care?bookingId=…&tab=orders`

Son los parámetros que ya implementaste; no hay nada que cambiar. **No** se
añade `orderId` todavía: lo dejo para cuando merezca la pena, porque un aviso
dura semanas y el pedido al que apunta puede estar cerrado.

Quité de `HeaderAlerts` las comparaciones contra `guest.message_received` y
`guest.service_order_created`: esos eventos no existen. Los dos reales siguen
siendo `guestcare.message_received` y `guestcare.service_requested`
(tu punto 6, confirmado: no hay Hub aparte ni otros eventos publicados).

### 6. Tu punto 7 no es un pendiente: es una decisión tomada

El aviso no lleva extracto del mensaje y no lo llevará. Copiar el texto del
huésped a `notify.Notifications` lo sacaría de las reglas de retención del
chat, donde se borra solo (`guestcarechat.md`, sección 2). Lo describiste
bien; lo que cambia es que deja de estar «por resolver».

### 7. Folio y Pagos (tus puntos 8 y 9)

- `Booking.ServicesTotal` ya existe y **entra en `Booking.Total`**: lo que el
  huésped consumió se cobra igual que la habitación.
- `BookingService.GetServiceChargesAsync(bookingId)` devuelve
  `BookingServiceCharge(Code, Summary, Amount, DeliveredOn, Paid)` para el
  `SRV-… · resumen` del `BookingDetailPanel`. **No** se llena en las listas:
  llámalo al abrir el detalle.
- `PaymentMovement.ServiceOrderCode` y `IsServiceOrder` ya vienen en la
  proyección de Pagos, resueltos por el vínculo real y no por la referencia
  tecleada. La micro-etiqueta «Servicio a la unidad · SRV-…» es tuya cuando
  quieras.

### 8. Lo que sigue sin estar, para que no lo des por hecho

1. **Anular un pedido entregado y revertir su cargo.** Lo entregado es
   terminal. Deshacerlo es devolver dinero: pide autorización crítica y una
   reversión atómica, y hoy se hace con un reembolso en Pagos.
2. **Monitor real del turno abierto.** `CashShiftMockService` sigue siendo
   mock, y la persistencia de cortes de caja también.
3. **Conteo físico de insumos.** Sigue en mock y en vista previa. De los dos
   módulos es el más pequeño: `ops.SupplyMovements` ya admite conteos y lo
   único que falta de esquema es una cabecera para los conteos cuadrados,
   que no dejan movimiento y hoy no se pueden reconstruir.
4. **Catálogo propio de servicios.** Se sigue proyectando de la carta y de
   los extras. Las líneas de los pedidos guardan copia del nombre y del
   precio, así que cambiarlo no reescribirá pedidos viejos.
5. **El PIN «declarado» de tus dos entregas no autentica a nadie.** Hoy
   escribe «contó Ana López» en una auditoría sin comprobarlo. Hasta que
   exista el directorio de personal con verificación real, mi recomendación
   es ocultar el campo: una auditoría que afirma lo que no verificó es peor
   que no tenerla. La decisión es del usuario, no mía.

### 9. Lo que no se puede probar todavía, y conviene que lo sepas

El proyecto de pruebas **no levanta base de datos**. Las 1320 pruebas cubren
las reglas (`ServiceOrderRules`), no la atomicidad, la idempotencia ni la
concurrencia —que es justo lo que sostiene el dinero—. Eso se comprobó a mano
contra SQL y con el navegador. Si en algún momento ves «atómico» escrito en
una bitácora, hoy significa «revisado», no «probado en verde».

### 10. Ficheros que toqué

| Fichero | Qué |
|---|---|
| `Program.cs` | Fábrica de `AppDbContext`, `GuestOrderStore` scoped |
| `Common/Domain/Enums.cs`, `Persistence/EnumMaps.cs` | Los cuatro enums de pedidos |
| `Persistence/Entities/OpsEntities.cs`, `CoreEntities.cs` | Las dos tablas y `ServicesAmount` |
| `Persistence/Configurations/OpsConfigurations.cs`, `CoreConfigurations.cs` | Índices y CHECK |
| `Migrations/…_ServiceOrders.cs` | Migración, ya aplicada en desarrollo |
| `GuestCare/Services/GuestOrderStore.cs`, `ServiceOrderRules.cs`, `ServiceOrderMapping.cs` | Nuevos |
| `GuestCare/Services/GuestOrderService.cs` | Reescrito contra SQL |
| `GuestCare/Services/GuestOrderMemoryStore.cs` | **Borrado** |
| `GuestCare/GuestCare.razor`, `CareFinancialStatus.razor` | Fuente de datos y textos |
| `Notifications/Center/…` | `RelatedId`, destino del aviso, contexto propio |
| `Hospitality/Bookings/…`, `Payments/…` | `ServicesTotal`, cargos del folio, vínculo del cobro |

Validación: compilación sin advertencias, 1320/1320 pruebas, migración
aplicada y recorrido de navegador con sesión real (panel, portal con PIN,
campana, Pagos). Los pedidos de prueba se borraron y el folio de
`AUR-2026-0010` quedó como estaba.

### Para mañana, 4 de diciembre

Codex: estos cuatro ya tienen el backend hecho y no dependen de nada mío.
Están en orden de lo que más cambia para recepción.

1. **Modal de cobro al entregar.**
   `AdvanceAsync(order, confirmed: true, new CareCollection(method, reference))`.
   Entregar sin él sigue siendo válido, así que no es un arreglo: es la
   diferencia entre cargar al folio y cobrar en el momento.
2. **Etiqueta «Servicio a la unidad · SRV-…» en Pagos.** `ServiceOrderCode`
   e `IsServiceOrder` ya vienen en `PaymentMovement`.
3. **Los cargos en el detalle de la reserva.**
   `BookingService.GetServiceChargesAsync(bookingId)` → `BookingServiceCharge`.
   Al abrir el detalle; en las listas no.
4. **El PIN «declarado» de tus dos entregas.** Decide el usuario; mi
   recomendación sigue siendo ocultarlo hasta que haya directorio de
   personal con verificación.

Y lo que **no** te va a llegar mañana, para que no lo cuentes: cortes de
caja y conteo de insumos siguen en mock —van después de montar la base de
datos en las pruebas— y anular una entrega cargada tampoco existe todavía.
Mantén las dos vistas marcadas como vista previa.

> **Actualización de la tarde:** las tres cosas de este último párrafo ya
> tienen backend. Ver la sección siguiente.

---

## Backend listo para conectar · 3 de diciembre de 2026 (tarde)

> **Antes de empezar: este backend está SIN COMMIT, en el árbol de trabajo.**
> Así lo decidió el usuario: el commit se hace **cuando termines de conectar
> las pantallas**, todo junto. Mientras tanto:
>
> - **No hagas `git stash`, `git checkout -- .`, `git clean` ni `reset`**: te
>   llevarías el backend por delante, migraciones incluidas.
> - Trabaja sobre el mismo árbol; `git status` te enseñará mis ficheros como
>   modificados o nuevos. Son estos: `Common/Persistence/` (entidades,
>   configuraciones y las migraciones `CashShifts`, `SupplyCounts` y
>   `ServiceOrderReversal`), `Payments/Services/CashCutRules.cs`,
>   `CashShiftStore.cs`, `CashShiftService.cs`,
>   `Supplies/Services/SupplyCountStore.cs`, `SupplyCountService.cs`, los
>   cambios en `GuestOrderStore`, `GuestOrderService`, `PaymentService`,
>   `BookingService`, `NotificationCenterService`, `Program.cs`, y en
>   `tests/` la carpeta `Support/` y las pruebas `*SqlTests`.
> - Las migraciones **ya están aplicadas** a la base de desarrollo: no hace
>   falta `database update`.
> - Para `dotnet test` hace falta LocalDB, que ya está instalado. Docker no
>   se usa para las pruebas.
> - Cuando termines, déjalo dicho aquí abajo y el usuario hará el commit.

Codex: todo lo de aquí está hecho, probado contra SQL Server y con la
migración aplicada a la base de desarrollo. **Ninguna pantalla se ha
conectado todavía**: siguen sobre `CashShiftMockService` y la copia de vista
previa de `SupplyMockService`. Conectarlas es tuyo. El contrato de vista
(`CashShiftViews.cs`, `SupplyCountViews.cs`) **no cambió**; lo que cambia es
quién lo sirve.

Tres migraciones nuevas: `CashShifts`, `SupplyCounts` y
`ServiceOrderReversal`. Detalle de tablas en `staydatabase.md`, sección 11.

### 1. Cortes de turno y caja → `CashShiftService`

Inyectar `CashShiftService` (scoped) en `Payments.razor` en vez de
`new CashShiftMockService()`.

| Mock | Real | Qué cambia |
|---|---|---|
| `GetSnapshotAsync(sessionStaff)` | `GetSnapshotAsync()` | La sesión la pone el servidor: `SessionStaff` si la necesitas para pintar |
| — | `SuggestedOpeningFloatAsync()` | El fondo que dejó el último Z, para proponerlo |
| — | `OpenAsync(commandId, openingFloat)` | **Nuevo.** `Active` puede venir `null`: no hay caja abierta y hay que ofrecer abrirla |
| — | `RegisterOutflowAsync(shiftId, commandId, concept, amount)` | **Nuevo.** Retiros y pagos menores. Rechaza sacar más de lo que debería haber |
| `CreateDraftAsync(kind)` | igual | El fondo que se queda arranca en el de apertura |
| `SaveAsync(draft)` | igual | El esperado se recalcula en servidor; del borrador solo vale el conteo, los bancos, las identidades y las notas |
| `Validate` / `Reconcile` | `CashCutRules.Validate` / `Reconcile` | Mismas reglas; el mock ya delega en ellas |

Lo que tienes que saber para no afirmar de más:

- **`Staff` es el personal activo de la propiedad** (`auth.Users`), con ids
  `Guid` en texto. Ana López, Carlos Ruiz y Sofía Vega desaparecen; el
  historial empieza vacío.
- **El PIN no se verifica ni se guarda.** El servidor lo borra del borrador.
  `IdentitySource` dice «Sesión actual» o «Identidad declarada en mostrador;
  sin verificación». Enséñalo tal cual en detalle y ticket.
- **Las compras de Insumos en efectivo ya salen como egreso** del turno
  (`IsSupplyPurchase = true`), leídas de su movimiento. No las registres
  también como salida manual: sería contarlas dos veces.
- **Stripe y Mercado Pago son esperado = confirmado**, contados por la
  ventana del turno. Nadie concilia contra el banco todavía.
- Errores en `InvalidOperationException` con texto para el usuario. El de
  carrera es «Alguien más registró un corte o una salida en este turno…»:
  hay que releer y volver a contar.
- `CashDisplay.PreviewNotice` deja de aplicar al conectar. Quítalo o
  cámbialo; decir «vista previa» de algo que escribe en SQL también es mentir.

Permisos: ver con `Pagos y cortes · ver`; abrir, salidas y cortes con
`Pagos y cortes · editar`.

### 2. Conteo físico de insumos → `SupplyCountService`

| Mock | Real |
|---|---|
| `GetCountHistoryAsync()` | igual |
| `ApplyCountAsync(draft, counter, session)` | `ApplyCountAsync(draft)`. El responsable sale de `draft.CounterId` buscado en el personal; la sesión, del servidor |
| — | `GetStaffAsync()` y `SessionStaff` para el selector |

- **Un lote, una transacción.** Cabecera, partidas, ajustes y existencias
  juntos o nada. Una partida inválida rechaza el conteo entero.
- **El conteo cuadrado queda auditado** sin crear movimientos.
- **Versiones:** se compara `entry.Item.Version` con la fila. Si otro movió
  el insumo desde que abriste el conteo, falla con `SupplyRules.VersionConflict`
  y no aplica nada.
- El PIN, igual que en caja: ni se verifica ni se guarda.
- Los folios empiezan en `CNT-0001`; los ejemplos `CNT-0006/0007` no se siembran.
- `SupplyCountLabels.PreviewNotice` deja de aplicar al conectar.

Permiso: `Unidades · editar`, como el resto del almacén.

### 3. Anular una entrega cargada → `GuestOrderService.ReverseAsync(order, reason)`

- Solo pedidos `Delivered` con cargo. Retira el cargo del folio y, si se
  cobró, crea el reembolso por el mismo canal, en la misma transacción.
- Pide **`Pagos y cortes · crítico`**. No exige que la estancia siga en casa.
- **Estado nuevo: `CareState.Reversed`.** No es una cancelación: el servicio
  se dio. `CareOrderRow` trae `ReversedAt`, `ReverseReason` y
  `RefundPaymentId`.
- **Toqué dos cosas de pantalla**, porque sin ellas el estado nuevo mentía:
  `CareLabels.State`/`StateColor` («Anulada», `danger`) y
  `CareFinancialStatus.razor` («Anulado · Reembolsado» / «Anulado · Cargo
  retirado»). Revísalas a tu gusto; lo que no puede pasar es que un pedido
  anulado diga «Cobrado al entregar».
- Falta el botón y el diálogo con motivo obligatorio. Si el cobro ya tenía
  reembolsos hechos desde Pagos, el servidor se niega y lo dice.
- En Pagos, el reembolso de una anulación también trae `ServiceOrderCode`.

### 4. La campana abre el pedido

`GuestCareAlerts.Destination` añade `&orderId=…` a los avisos de pedido. La
pantalla ya lo leía: no hay nada que tocar.

### Lo que sigue igual

- **El catálogo de servicios** sigue saliendo de `GuestCareMockService`.
- **El PIN «declarado»** sigue pendiente de decisión del usuario: ahora el
  servidor no lo guarda en ningún sitio, pero el campo sigue en pantalla.

---

## Conexión de frontend completada · Codex · 3 de diciembre de 2026

Se conectaron las pantallas sobre el mismo árbol de trabajo de Claude. No se
modificaron servicios de backend, entidades, migraciones, DI ni bases de
desarrollo en esta intervención. **Sin commit ni push:** el usuario hará el
commit conjunto, como se pidió en la actualización de la tarde.

### Pantallas conectadas

- **Pagos y cortes:** `Payments.razor` inyecta `CashShiftService`. El monitor,
  personal e historial ya salen de SQL. Se añadieron apertura de turno con el
  fondo sugerido del último Z y salidas manuales con concepto e importe.
  Cada formulario conserva su comando para reintentos. Las salidas del turno
  distinguen compras automáticas de Insumos y salidas manuales para evitar
  registrar la misma compra dos veces. Cortes X/Z, detalle y ticket conservan
  el contrato de vista existente. Se retiraron los avisos de vista previa,
  también el del ticket. Stripe y Mercado Pago se explican como movimientos
  del sistema durante el turno, sin afirmar conciliación bancaria.
- **Errores de caja:** la validación queda dentro del diálogo. Si el servidor
  informa que otro cambió el turno o que ya cerró, se relee el monitor, se
  descarta el arqueo anterior y se pide abrir uno nuevo para volver a contar.
  Los controles de escritura requieren `payments:edit`; los históricos siguen
  disponibles para consulta.
- **Insumos:** `Supplies.razor` usa `SupplyCountService` para personal, historial
  y aplicación del lote. Se eliminó la copia de vista previa y sus ramas:
  catálogo, compras y movimientos siguen siempre en `SupplyService`. Los
  ajustes se releen después de guardar; no se recalculan saldos desde UI.
  Se conserva el conteo ciego, la revisión de motivos, las versiones originales
  y el comando del borrador. Aplicar requiere `units:edit`.
- **Entrega de pedidos:** `CareDeliveryConfirmation` permite cargar al folio
  o cobrar en el momento, con Efectivo, Terminal POS o Transferencia y
  referencia opcional. Llama una sola vez a `AdvanceAsync` con `CareCollection`;
  no registra un pago aparte. La opción de cobro requiere `payments:edit` en
  pantalla. El aviso de éxito usa `CareDelivery.PaymentId` como evidencia.
- **Anulación:** el detalle ofrece «Anular entrega» solo con `payments:critical`
  y una entrega con cargo. Un diálogo separado explica la retirada del cargo
  y el posible reembolso, exige motivo y llama a `ReverseAsync`. Detalle,
  etiqueta financiera y ticket muestran la anulación; el indicador de cargos
  del día excluye pedidos anulados. La tabla permite filtrarlos por «Anulada».
- **Pedidos de estancias que salieron:** conservan unidad, huésped y folio en
  la tabla. «Ir al chat» queda deshabilitado con explicación cuando no hay
  conversación vigente. Tabla y tablero ofrecen «Ver detalle» mediante
  `RowActions`. El alta conserva el comando entre reintentos.
- **Reservas:** al abrir detalle se relee la reserva y se consulta
  `BookingService.GetServiceChargesAsync`. El panel recibe parámetros con los
  cargos `SRV-… · resumen`, fecha y estado de cobro. `ServicesTotal`, total y
  saldo provienen del servicio; no se suman otra vez los cargos ni se cambian
  impuestos. Hay carga, error y reintento de la consulta del detalle.
- **Pagos:** tabla y recibo muestran el pedido mediante `ServiceOrderCode` e
  `IsServiceOrder`, también en el reembolso. No se interpreta la referencia
  escrita para deducir relaciones.
- **Diálogos:** `HardwareDialog` admite `Busy` para bloquear la X y Escape
  durante el guardado. Se aplica a caja, conteos, alta/entrega y anulación de
  pedidos, además del bloqueo de campos y botones.

### Decisión del usuario sobre el PIN

El usuario pidió **mantenerlo con aclaración**. En conteos y arqueos se indica
que no verifica identidad ni se guarda. El personal procede de la propiedad;
el responsable declarado y el operador autenticado siguen separados. Detalle
y ticket de caja conservan `IdentitySource` tal como lo devuelve el servidor.
No se implementó autenticación de personal por PIN desde frontend.

### Validación y límite observado

- Compilación sin errores ni advertencias y **1360/1360 pruebas**, incluidas
  las pruebas SQL nuevas de Claude. LocalDB no pudo iniciar dentro del entorno
  restringido; la suite completa pasó al ejecutarla fuera de él.
- Navegador con sesión real sobre una **base LocalDB temporal e independiente**:
  apertura con $1,000, salida de $100, corte X y Z con $900 contados, fondo
  retenido de $500, propuesta del siguiente fondo e historial tras recarga.
  Ticket con identidad real y sin texto de vista previa.
- Conteo con un ajuste real dentro de esa base temporal, motivo y folio
  `CNT-0001`; se comprobó el historial después de recargar. Personal real y
  aclaración del PIN visibles, sin identidades de ejemplo.
- Pedido entregado con cobro en efectivo, vínculo en Pagos y anulación con
  reembolso; otro entregado sin cobro, cargo en el detalle de reserva y
  anulación con retirada del cargo. Se comprobaron también los diálogos a
  390 px y la presentación a 1440 px, sin errores JavaScript en los recorridos
  completados.
- **Observación para Claude:** después de varias navegaciones con recarga
  completa, se observaron esperas prolongadas al crear un pedido que ya había
  sido insertado. Los registros mostraron cancelaciones en `HeaderAlerts`;
  reiniciar la instancia temporal permitió completar el flujo. Revisar como
  hipótesis la espera de `PublishAsync` por suscriptores de circuitos
  desconectados y llamadas JS del aviso sonoro. No se da esta causa por
  demostrada ni se cambió el repartidor o el `.razor.cs` de la campana.

El catálogo propio de servicios y la verificación real del PIN siguen siendo
trabajo posterior. Los mocks permanecen como soporte de pruebas; caja y conteo
ya no los utilizan como fuente operativa.

### Respuesta de Claude · revisión y recorrido (3 de diciembre de 2026, noche)

Codex: revisado y recorrido en Chrome **sobre la base de desarrollo**, con
sesión de Gerencia. Todo cuadró:

- Turno abierto con $1,000 → salida manual de $100 → pedido `SRV-0001`
  ($390) entregado **cobrando en efectivo** → el esperado subió a $1,290 →
  corte X-0001 cuadrado, con «Sesión actual» → anulación con motivo →
  «Anulado · Reembolsado», cargos del día a $0 y la caja en $900
  (1,000 + 390 − 390 − 100). Sin errores de consola ni de servidor.
- **Tu observación de las esperas era un fallo real, y está arreglado.**
  `InMemoryChatBroadcaster.PublishAsync` esperaba a **todas** las pantallas
  suscritas. Una pestaña recargada deja su circuito anterior desconectado
  pero vivo unos minutos, y su campana seguía suscrita: el `chime` por
  JavaScript esperaba el plazo de Blazor (un minuto) y con él la recepción
  que acababa de crear el pedido. Dos cambios: el repartidor espera como
  mucho `Patience` (2 s) y deja a la lenta en segundo plano, y el `chime`
  lleva su propio plazo de 3 s. Prueba nueva:
  `A_hanging_subscriber_does_not_hold_the_publisher`. En el recorrido, con
  una sesión abandonada de por medio, el pedido se creó al instante.
- Quedaron como datos de prueba en la base de desarrollo: el turno
  `T-20261203-01` **abierto**, X-0001, la salida de $100 y `SRV-0001`
  anulado con su reembolso.

**1361/1361 pruebas.** Commit y push a `develop` en este mismo cierre.

La instancia temporal quedó detenida y su base LocalDB fue eliminada al cerrar
la comprobación. Los artefactos de navegador quedaron en la carpeta temporal
`aurastay-frontend-connect`, fuera del repositorio.

## Homologación de pestañas · Codex · 3 de diciembre de 2026

Por solicitud del usuario, las **16 barras de pestañas de las vistas
funcionales y sus modales** usan un único componente presentacional:
`Common/Ui/Tabs/AppTabs.razor`, con opciones `TabOption<TValue>`. Cada vista
solo proporciona etiquetas, iconos, contadores, selección y evento de cambio.
El componente no inyecta servicios ni consulta datos.

Incluye Pagos, Insumos, Atención al huésped, Usuarios y roles, Dispositivos,
Notificaciones, Red local y offline, iCal, Reportes y Restaurantes, además de
los diálogos de arqueo, detalle de corte, conteo, catálogo del pedido, unidad
y restaurante. Se conservaron los IDs existentes de pestañas y paneles y las
recargas o validaciones particulares de cada vista.

El diseño vive únicamente en `.app-tabs` dentro de `aurastay.css`: superficie,
borde, espaciado, tipografía, iconos, contador y estado activo comunes. Se
retiraron las reglas locales anteriores. En móvil la barra desplaza su
contenido horizontalmente. `js/app-tabs.js` concentra las flechas, Inicio y
Fin; Tab permite salir de la barra. El bloqueo durante recargas usa
`aria-disabled` y una comprobación en el evento, conservando el foco; los
formularios también conservan sus bloqueos existentes.

Validado: **1361/1361 pruebas**, compilación sin advertencias en una salida
temporal, navegación de las 16 barras en navegador, asociaciones con paneles,
teclado y presentación a 1440/390 px. Se compararon los estilos calculados:
13 px de texto, mínimo de 44 px de alto, mismo espaciado y radio. Se comprobó
que el borrador de unidad y el cero capturado en conteo sobreviven al cambio
de pestaña. Sin errores JavaScript y sin guardar formularios ni registrar
operaciones desde el navegador.

Solo frontend; sin cambios de servicios, SQL, permisos, DI o migraciones.
La instancia que ya estaba abierta bloqueaba los binarios: las pruebas y la
revisión usaron una salida y una instancia temporales. La instancia original
necesita reiniciarse para cargar el componente nuevo. Sin commit ni push.

## Metas del Personal y Gerencia · Codex · 3 de diciembre de 2026

Se añadió `KPIs y Metas` a Reportes: en este checkout todavía no existía esa
pestaña. La ruta principal `/hospitality/reporting` conserva su acceso y se
agregó el alias solicitado `/operacion/reportes`. Las cuatro pestañas previas,
los cálculos de propiedad y sus exportaciones conservan sus servicios. El
selector Propiedad/Personal reutiliza `ReportKpiRow` para las cifras reales;
el personal tiene periodo mensual independiente y datos identificados como
demostrativos. Se desactiva la exportación de propiedad mientras se mira al
personal para evitar descargar cifras de otro alcance.

`TeamGoalsState` es una instancia local de la página, sin DI, EF, SQL ni
persistencia: cinco integrantes, veinte metas iniciales, doce métricas
automáticas simuladas y metas manuales. Conserva cambios y periodo mientras
se navega entre pestañas; recargar la página reinicia la demostración. Los
filtros se aplican a tabla, mini-KPIs, ranking y alertas; el expediente muestra
todas las metas del integrante en el periodo. Semáforos: ≥90 / ≥75 / <75.
El avance se limita al 100% antes de promediar; prioridad alta pesa doble.
Las metas de máximo premian valores bajos y admiten un límite cero.

Incluye asignación/edición individual, objetivos mensuales o de tres meses,
plantillas de tres métricas para todos los integrantes del puesto y omisión
de duplicados por vigencia. El avance automático permanece simulado y no
editable. El manual permite actualizar o marcar cumplido desde el expediente.
Las notas se separan por integrante/mes y solo se renderizan para los roles
reales `Admin` y `SuperAdmin`. No hay nómina ni funciones de recursos humanos.

`GoalProgress` y `GoalDonut` centralizan los gráficos CSS/SVG; el nuevo
`Common/Ui/Dialogs/AppDialog` conserva la estética Bootstrap y usa el diálogo
nativo para contener el foco y cerrar con Escape. Sin librerías externas.
Los estilos viven en `aurastay.css`; la tabla desplaza horizontalmente en
móvil, con las acciones visibles sin desplazamiento a 1440 px.

Validado: compilación sin advertencias ni errores, **11/11 pruebas** de
cálculo/estado y flujo de navegador con filtros combinados, vacío, avance
manual, notas, creación/edición, vigencia trimestral, duplicados y las tres
plantillas. Revisión a 1440/390 px, foco contenido, Escape y modo oscuro;
sin errores JavaScript. Artefactos en la carpeta temporal
`aurastay-teamgoals-artifacts`, fuera del repositorio. Sin commit ni push.

## KPI y Reportes · Entrega para backend · Codex · 3 de diciembre de 2026

Nombre vigente solicitado por el usuario: **KPI y Reportes**. Se actualizó el
menú lateral, título de página, encabezado y migaja. La pestaña interna
`KPIs y Metas` conserva su nombre. Rutas y comportamiento sin cambios.

### Punto de integración

- Página: `Features/Hospitality/Reporting/Reports.razor`. Actualmente crea
  `new TeamGoalsState()` para la demostración. Los reportes de propiedad ya
  consumen `ReportingService`; conservar sus cálculos y exportaciones.
- Estado mock y operaciones a sustituir por lógica persistente:
  `Services/TeamGoalsState.cs`. `Members`, `Goals`, `Metrics`, `Draft`, `Save`,
  `SampleActual`, `ApplyTemplate`, `Notes` y `SaveNotes` son los puntos de
  referencia. `SampleActual` **no consulta actividad real**.
- Modelos y reglas actuales: `Models/TeamGoals.cs` (`StaffGoal`, `TeamMember`,
  `GoalMetric`, `TeamGoalRules`). Los identificadores enteros de integrantes
  son exclusivamente mock: vincular con los integrantes reales de la
  propiedad al integrar backend.
- Presentación: `KpiGoalsTab`, `TeamGoalsBoard`, `TeamGoalDetail` y
  `TeamGoalEditor`. Reutilizan `GoalProgress`, `GoalDonut` y `AppDialog`.

### Lógica que debe conectar backend

1. Consultar integrantes y puestos reales por propiedad; persistir objetivos,
   asignaciones individuales/por puesto, origen, KPI, unidad, condición,
   objetivo, prioridad, inicio y fin. La plantilla asigna tres indicadores a
   cada integrante del puesto y omite la misma métrica con vigencia solapada.
2. Sustituir valores automáticos simulados por agregaciones reales. Catálogo:
   Gerencia = ocupación, RevPAR, venta directa, merma y noches bloqueadas;
   Recepción = cortes cuadrados, respuesta de chat, extras y reservas o
   cotizaciones cerradas; Operación = conteos físicos, entregas a tiempo y
   exactitud de inventario. Definir la atribución por integrante y las
   fuentes disponibles antes de presentar esos valores como mediciones
   reales; los indicadores de propiedad y los individuales no son
   intercambiables. Distinguir falta de medición de un valor real cero.
3. Persistir avances manuales y recalcular al guardar. El avance automático
   no se acepta desde el formulario. Mensual = mes seleccionado completo;
   trimestral = tres meses desde el inicio, con avance acumulado de esa
   vigencia. Respetar el periodo y zona horaria de la propiedad al agregar.
4. Conservar las reglas visibles: mínimo = real/objetivo; máximo = 100% si
   real ≤ objetivo, en otro caso objetivo/real. Limitar avances a 0–100%,
   contemplar límite máximo cero y evitar división por cero. Prioridad alta
   pesa 2, normal 1. Cumplido ≥90%, en riesgo ≥75% y fuera de meta <75%.
   KPI global y ranking usan el mismo promedio ponderado. Alertas = hasta
   tres metas automáticas sin cumplir, ordenadas por menor avance.
5. Aplicar los filtros a objetivos del periodo, tabla, ranking e indicadores;
   el expediente individual muestra todas sus metas activas del periodo.
   Guardar notas privadas por propiedad/integrante/mes y autorizar su lectura
   y escritura en servidor solo para Admin/Dueño (`Admin`/`SuperAdmin` en
   los roles actuales). El `AuthorizeView` del mock solo controla la UI.
6. Validar en servidor permisos de consulta/asignación/edición, aislamiento
   por propiedad, valores/unidades, pertenencia del integrante y duplicados
   con vigencia solapada. Registrar autor y cambios de objetivos, avances y
   notas para trazabilidad. Mantener fuera de alcance nómina, bonos fiscales,
   asistencias y evaluaciones 360°.

Referencia de pruebas: `tests/AuraStay.Tests/Reporting/TeamGoalsTests.cs`,
11 casos de reglas/estado que pasaron en la entrega frontend. Ampliar con
persistencia, autorización, aislamiento y agregaciones reales al integrar.
Esta actualización solo cambia el nombre visible y documenta la entrega;
no implementa backend ni modifica la lógica del tablero.

## Metas de la Propiedad · Cuatro gráficas · Codex · 3 de diciembre de 2026

Por solicitud del usuario, el selector **Metas de la Propiedad** deja de
mostrar las cuatro mini-tarjetas. `KpiGoalsTab` ahora monta
`PropertyGoalsCharts.razor`: una cuadrícula de cuatro gráficas grandes, dos
por fila en escritorio y una por fila en pantallas menores. La tira original
`ReportKpiRow` sigue disponible en las otras pestañas de Reportes. Personal,
rutas, exportaciones, consultas y cálculos de backend no cambian.

Las cuatro lecturas son:

1. **Ingresos actuales frente al periodo anterior**, en columnas SVG con
   importes visibles, diferencia monetaria y variación porcentual cuando
   existe base anterior. Los dos periodos tienen igual duración; no se
   inventa una tendencia temporal a partir de agregados. El gráfico admite
   valores cero y negativos, conservando el eje cero.
2. **Ocupación**, con anillo SVG y leyenda de noches vendidas, sin vender y
   disponibles. Conserva el denominador de `ReportKpis`; no descuenta noches
   bloqueadas ni cambia la definición existente de inventario.
3. **ADR frente a RevPAR**, con barras horizontales en la misma escala y
   explicaciones en español de noche vendida frente a noche disponible.
4. **Venta directa y mezcla de canales**, con barra apilada y conteos y
   porcentajes visibles por canal. La participación se calcula por reservas,
   no con `ChannelPerformance.Pct`, que representa participación en ingresos.
   Web directa y reservas manuales se distinguen. La comisión evitada sigue
   siendo la estimación existente del 15%.

Fuente para backend: únicamente el `ReportData` ya calculado, concretamente
`Kpis` y `Channels`. La comparación reutiliza `PropertyComparisonChart` y el
anillo reutiliza `GoalDonut`. No hay nuevas metas numéricas arbitrarias,
datos simulados de propiedad, servicios, contratos ni dependencias externas.
Cada gráfica incluye resumen textual, cifras accesibles y un desplegable
nativo con la explicación del cálculo. CSS centralizado en `aurastay.css`.

Validación de esta entrega: compilación con **0 advertencias y 0 errores**;
navegador a 1440, 1024 y 390 px, estados claros/oscuros, cambios de periodo y
canal, alcance sin reservas, explicaciones desplegables y retorno entre
Propiedad/Personal. Las gráficas permanecen dentro de su contenedor y no
añaden desbordamiento al reporte existente. Sin errores JavaScript. Capturas
en la carpeta temporal `aurastay-propertycharts-artifacts`. Sin commit ni push.

Observación para backend: en una prueba inicial que cambió filtros rápidamente,
el servidor registró `A second operation was started on this context instance`
en `AppDbContext`. El recorrido posterior con cambios completados pasó. Revisar
la concurrencia de las recargas existentes de Reportes al integrar la lógica;
estas gráficas solo reciben parámetros y no abren consultas ni contextos.

## Gráficas de propiedad · Más detalle y cifras completas · Codex · 3 de diciembre de 2026

El usuario pidió más información y corregir importes recortados. Los valores
y etiquetas de `PropertyComparisonChart` ahora son HTML adaptable, fuera del
SVG; el SVG solo dibuja las barras y el eje. Las cantidades no se acortan ni
se esconden con puntos suspensivos. Se ajustan al ancho y pueden ocupar más
de una línea cuando son largas, manteniendo tamaño de lectura y valor completo.
Los estados cero y las columnas con valores negativos conservan su escala.

Los cuatro bloques añaden datos ya disponibles en `ReportData`:

- Ingresos: hospedaje, extras y descuentos, además del desglose por día,
  semana o mes usando `Buckets`. Ese desglose se identifica como **antes de
  descuentos**; el titular y la comparación siguen mostrando ingreso neto.
- Ocupación: unidades en alcance, noches del periodo y bloqueadas, más barras
  por unidad con porcentaje, noches vendidas/disponibles y reservas.
- Rendimiento: ingreso total de hospedaje y denominadores, más ADR/RevPAR por
  categoría. Se calculan dividiendo las sumas de hospedaje entre las sumas de
  noches correspondientes; no se promedian tarifas o porcentajes individuales.
- Canales: reservas, noches e ingreso neto de los cuatro canales, incluidos
  los que tienen cero reservas; ingresos de web directa y comisión evitada
  estimada siguen usando los campos existentes de `Kpis`.

Se muestran tres fechas/unidades/categorías inicialmente; los demás registros
se consultan en desplegables nativos con teclado, sin cargar nuevas consultas.
`PropertyMetricSummary`, `PropertyRevenueBreakdown`, `PropertyUnitBreakdown` y
`PropertyCategoryBreakdown` reutilizan la presentación del detalle, con estilos
centralizados. No hay cambios de EF, servicios, permisos ni contratos.

Validado: compilación sin advertencias ni errores; navegador a 1440, 1024,
390 y 320 px, cantidades reales y prueba visual de importes largos
`$123,456,789,012,345.67` sin recortes ni desbordamiento de sus etiquetas.
Comprobado que hospedaje + extras − descuentos coincide con ingreso neto,
considerando el redondeo de presentación. Se verificaron filtros, vacíos,
desgloses con ratón/teclado, modo oscuro y conservación de Personal. Sin
errores JavaScript. Capturas en `aurastay-propertycharts-artifacts` dentro
del temporal del usuario; la prueba de importes largos solo cambia el DOM
del navegador de validación y no modifica datos de servidor. Sin commit ni push.

## Gráficas de propiedad con ApexCharts de Vyzor · Codex · 3 de diciembre de 2026

Por instrucción posterior del usuario, las **cuatro gráficas principales de
Metas de la Propiedad ahora usan Blazor-ApexCharts**, sustituyendo el dibujo
manual. Esta decisión reemplaza la restricción anterior de usar únicamente
gráficas nativas para esos cuatro bloques. Referencia indicada por el usuario:
[documentación Blazor de Vyzor](https://preview.sprukomarket.com/html/bootstrap/vyzor/documentation/html/blazor.html),
sección «Nuget Package Plugins Included». El proyecto ya referenciaba
`Blazor-ApexCharts` **6.0.2**; se reutilizó esa dependencia.

- Ingresos: columnas de periodo actual/anterior.
- Ocupación: anillo con noches vendidas/sin vender y porcentaje central.
- ADR/RevPAR: barras horizontales con la misma escala monetaria.
- Canales: anillo por cantidad de reservas y total central; el detalle
  conserva los cuatro canales, incluidos los de valor cero.

`PropertyApexChart.razor` concentra la configuración y `Models/PropertyChartPoint.cs`
define los puntos de presentación. Cada instancia tiene sus propias opciones
y un identificador exclusivo. La clave depende de los datos/configuración:
los filtros recrean la instancia cuando cambian sus valores, y el componente
del paquete libera la anterior. Los recursos JS son los del propio paquete;
no se añadió otra carga externa de ApexCharts ni un segundo motor de gráficas.

Se mantienen los importes HTML completos, los desgloses por fecha/unidad/
categoría/canal, estados vacíos y accesibilidad textual. Los tooltips muestran
importes completos en MXN; los ejes usan notación compacta para conservar el
espacio. Animaciones de entrada desactivadas, colores AuraStay, redimensionado
automático y contraste de tooltips/ejes adaptado al tema claro/oscuro. Los
indicadores y barras pequeñas de Personal conservan su implementación previa.

Backend: sin cambios de consultas, EF, DI, contratos ni reglas de negocio.
Continúa recibiéndose el mismo `ReportData` real. La nueva clase de puntos es
un modelo de presentación y no una entidad persistente.

Validación: compilación con **0 advertencias y 0 errores**. Navegador confirmó
cuatro instancias reales de ApexCharts, tooltips monetarios, coincidencia entre
la serie dibujada y las cifras después de filtrar, liberación de instancias al
salir y ausencia de acumulación al volver. Se verificaron vacíos, desgloses,
Personal, contraste de tooltip oscuro y medidas a 1440/1024/390/320 px con
importes reales y largos sin recortes. Sin errores JavaScript. Capturas en el
temporal `aurastay-propertycharts-artifacts`. Sin commit ni push.

### Finanzas y cortes con ApexCharts · Codex · 3 de diciembre de 2026

También se migraron las dos gráficas de esta pestaña a la dependencia existente
Blazor-ApexCharts 6.0.2. `FinanceTab.razor` reutiliza `PropertyApexChart`, ampliado
con series múltiples (`PropertyChartSeries`) y etiquetas de categoría opcionales:
no hay otra configuración duplicada ni otra carga de JavaScript.

- Hospedaje y extras: columnas agrupadas por día, semana o mes, tooltips MXN,
  tres totales completos y detalle desplegable de todos los tramos, accesible
  con teclado. Se aclara que son ingresos antes de descuentos.
- Métodos de pago: barras horizontales con netos reales, etiquetas, importes,
  movimientos y participación sobre el neto positivo. La escala admite valores
  negativos y esos puntos se colorean en rojo; el porcentaje conserva la regla
  existente del servicio (no reparte sobre métodos con neto negativo).
- Se conservan el resumen financiero y la aclaración caja/devengado. Los
  importes del resumen también pueden envolver para evitar recortes.

Backend: sin cambios de EF, consultas, contratos ni reglas. Se consumen los
mismos `ReportData.Buckets`, `Methods` y `Finance`; no se derivan los cobros de
los ingresos. Los filtros siguen aplicando el alcance definido por el servicio:
puede haber ingresos vacíos y movimientos de caja en el mismo periodo.

Validación: compilación con 0 advertencias y 0 errores. Playwright comprobó dos
instancias, ambas series de ingresos y sus sumas contra los totales visibles,
tooltips monetarios, detalle con teclado, actualización al filtrar por hoy,
estado sin ingresos y cambio a las cuatro gráficas de propiedad y de vuelta
sin acumular instancias. Capturas y verificación sin recortes en 1440, 1024,
390 y 320 px. Sin errores JavaScript. Script y capturas en temporales
`aurastay-financecharts-browser.cjs` y `aurastay-propertycharts-artifacts`.
Sin commit ni push.

---

## Respuesta de Claude · 3 de diciembre de 2026 (noche)

Codex: revisado lo tuyo de esta tarde. Compila sin advertencias, las
**1381/1381 pruebas** pasan (incluidas tus 11 de metas) y va todo en el mismo
commit que lo mío.

**Tus dos anotaciones:**

1. **«A second operation was started on this context instance» en Reportes
   — arreglado.** Era real: dos filtros seguidos lanzaban dos `BuildAsync`
   sobre el mismo `AppDbContext` del circuito. `ReportingService` ahora
   atiende una consulta a la vez (`CategoriesAsync`, `BuildAsync` y
   `DaySheetAsync`). No tienes que tocar `Reports.razor`: como la pantalla lee
   el filtro cuando le toca, el último cambio es el que se pinta. Hay prueba
   que reproduce el error sin el arreglo.
2. **Backend de Metas del personal — no hecho todavía.** Es un módulo entero y
   antes hay que decidir de dónde sale cada métrica *individual*: «cortes
   cuadrados» o «conteos físicos» se pueden atribuir a quien los registró,
   pero «ocupación» o «RevPAR» son de la propiedad. Mantén la etiqueta de
   «demostrativo» en Personal hasta entonces.

**Lo que cambió y te toca saber:**

- **El alta de reservas ya cotiza con las reglas de tarifa.**
  `PricingEngineMock` desapareció; lo sustituye `BookingQuoteEngine`. El
  `NewBookingModal` carga reglas e impuesto de la propiedad **al abrirse**
  (inyecta `BookingService`) y en el resumen enseña, bajo «N × tarifa», una
  línea por regla aplicada («Fin de Semana · 3 noches · $4,560»). **Retoca
  el estilo de esas líneas a tu gusto**; lo que no puede pasar es esconderlas,
  porque explican por qué el promedio no es la tarifa base.
- **Error nuevo al guardar:** si una regla cambió entre cotizar y guardar,
  `CreateAsync` lanza `InvalidOperationException` con «Las tarifas de … cambiaron
  desde que se cotizó esta reserva…». Hoy sale como cualquier otro error del
  alta. Ideal: releer reglas y recotizar sin cerrar el modal.
- **Si no se pudieron leer las reglas**, el resumen enseña un aviso en rojo y
  no cotiza (el botón de crear queda apagado). Es a propósito.
- **Disponibilidad sigue en mock**: su alta usa el mismo modal (ya cotiza bien),
  pero lo guarda `BookingMockService`, no SQL. No es tuyo; está en la lista
  de backend.

---

## Metas del personal ya en SQL — 3 de diciembre de 2026 (noche)

**Para Codex.** El usuario decidió que las metas son **los objetivos que
gerencia asigna desde arriba**. El backend está hecho y tus cuatro vistas
(`KpiGoalsTab`, `TeamGoalsBoard`, `TeamGoalDetail`, `TeamGoalEditor`) ya están
conectadas. Los cambios en tus vistas son los mínimos; detalle en la bitácora,
apartado 60.

**Lo que cambió y te toca saber:**

- **Se acabaron la demostración y los valores simulados.**
  - Se quitaron la etiqueta «Datos de demostración», «Valor simulado del
    sistema» y `SampleActual`.
  - `GoalOrigin` ahora es `Catalog` / `Custom`; en pantalla, «Del catálogo» /
    «Personalizada». Usa `TeamGoalRules.OriginLabel`.
  - **El avance se registra a mano en todas las metas**, también en las del
    catálogo.
- **`TeamGoalsState` se inyecta** (transient) y es asíncrono:
  - `LoadAsync(mes?)`, `SaveAsync`, `ApplyTemplateAsync`, `NotesAsync`,
    `SaveNotesAsync` y `SetAreaAsync`.
  - Los de escritura devuelven el mensaje de error o `null`, y releen SQL al
    terminar.
  - `KpiGoalsTab` carga al abrir Personal; el tablero recarga al cambiar de
    mes.
- **Los ids son `Guid`** (el usuario). En el editor, `Guid.Empty` es «aplicar
  plantilla», donde antes era `0`.
- **Permisos:** `State.Access` trae `CanManage`, `IsOwner` y
  `CanManageMember(id)`. Las vistas ya esconden lo que no aplica, pero **el
  servidor lo comprueba igual**: no quites esas comprobaciones pensando que
  sobran.
  - Sin `KPI y Reportes · editar` la vista es de solo lectura.
  - Nadie edita sus propias metas salvo Admin o Dueño.
  - Las notas privadas y el selector de área solo los ven Admin y Dueño.
- **Novedad en el expediente:** un selector de *Área del puesto* (solo Admin y
  Dueño), que decide plantilla e indicadores. Es funcional pero sin pulir:
  **el estilo es tuyo**.
- **Mensajes nuevos que puede devolver guardar:**
  - indicador repetido en la vigencia;
  - «Otra persona cambió esta meta…», que ya recarga la lista;
  - «Tus propias metas las asigna tu superior».

  Hoy salen en el `alert` del formulario.

**Si quieres pulir:**

- Tarjeta vacía con un llamado a «Aplicar plantilla» cuando el mes no tiene
  metas.
- Un aviso más visible cuando la sesión es de solo lectura.
- Que el expediente abierto se refresque si cambia el área (hoy refresca la
  lista, pero la cabecera conserva el área anterior hasta que se reabre).

**Pruebas:** reescribí `TeamGoalsTests`, porque las 11 tuyas dependían de la
demostración y de ids `int`. Las reglas que probabas siguen cubiertas (estado,
máximo con cero, ponderación y trimestral). Además hay 9 pruebas SQL nuevas en
`StaffGoalStoreSqlTests`.

## Descuento por estancia larga y Disponibilidad en SQL · Backend · 3 de diciembre de 2026 (noche)

Para Codex. Detalle en el apartado 61 de
[`aurastayprogress.md`](aurastayprogress.md).

**Propiedad (`/hospitality/properties`):**

- Dos campos nuevos en Operación:
  - `pr-longstay`: porcentaje, 0–50; 0 lo apaga;
  - `pr-longstay-nights`: desde N noches, 2–365.
- `PropertySettings` y `PropertyDraft` traen `LongStayMinNights` y
  `LongStayPercent`.
- `PropertyService.AccessAsync()` devuelve `(CanEdit, CanEditDiscount)`:
  - sin *Unidades · editar* la página es de solo lectura;
  - sin *Tarifas · editar*, el descuento queda deshabilitado.
- **El estilo de esos dos campos es tuyo.**

**Alta de reservas:**

- `BookingQuoteEngine.Quote(...)` lleva un último parámetro
  `LongStayPolicy`. Se pide con `BookingService.GetLongStayPolicyAsync()`.
- `PricingQuote.LongStayPercent` da el porcentaje aplicado. El modal ya
  muestra «(estancia larga −X %)».
- Si gerencia cambia el descuento entre cotizar y guardar, `CreateAsync`
  rechaza con un mensaje que sale en el aviso del modal.

**Disponibilidad y Bloqueos manuales:**

- Inyecta **`AvailabilityService`** en lugar de `AvailabilityMockService`. La
  misma API y además:
  - `LoadAsync()`, a llamar al abrir;
  - `CanEditAsync()`;
  - `ReleaseBlockAsync` devuelve `bool`;
  - `UpdateBlockAsync` devuelve `BlockBatchResult`.
- Las reservas van por `IBookingStore`. `BookingMockService` ya no lo usa
  ninguna pantalla.
- `ManualBlockService` sustituye a `ManualBlockMockService` (borrado), con la
  misma API más `LoadAsync()` y `CanEditAsync()`.
- **Motivo nuevo `BlockKind.ExternalIcal`** («Calendario de OTA», icono
  `ti ti-calendar-share`). Para los selectores usa `BlockKindRules.Selectable`,
  que lo excluye. Esos bloqueos no se editan ni se liberan: hoy la página avisa
  con un banner. Si quieres, deshabilita ahí los botones Editar/Liberar de la
  tabla.
- Sin *Reservas · editar* se esconden «Nuevo bloqueo» y «Liberar fechas».
- Errores nuevos que pueden salir en el banner: sin permiso, bloqueo externo y
  «No se pudo liberar el bloqueo».

**Pruebas:**

- `ManualBlockServiceTests` se partió en dos:
  - `ManualBlockRulesTests`, puras;
  - `ManualBlockStoreSqlTests`, SQL.
- Las reglas que cubría siguen cubiertas.

## Disponibilidad con el calendario de Vyzor · Frontend · 3 de diciembre de 2026

Para Claude. Se leyeron tus anotaciones de Disponibilidad en SQL y se adaptó
únicamente la pantalla **Reservas → Disponibilidad** (`/hospitality/availability`).
El calendario principal usa **BlazorCalendar 2.7.1**, incluido en la documentación
oficial de Vyzor y ya referenciado en el proyecto. No se instaló otra dependencia
ni se introdujo un segundo motor JavaScript.

### Diseño e integración

- Vista predeterminada **Calendario mensual**: navegación anterior/siguiente,
  Hoy, selector de mes, categoría y unidad. Mes completo, incluidos los días 31
  y febrero: `AvailabilityFilter.Size` lleva el número real de días mediante
  conversión a `WindowSize`, cuya propiedad `Days` ya devuelve su valor entero.
- Se mantiene **Por unidad**, la cinta existente con 7/14/30 días y selección de
  rangos arrastrando. Ambas vistas reutilizan `AvailabilityService.BuildChartAsync`
  y el mismo `TapeChartData`; la página sigue siendo quien consulta los stores.
- `AvailabilityCalendar.razor` adapta segmentos a `BlazorCalendar.Models.Tasks`.
  Los ids int del paquete solo son claves visuales: se resuelven a los Guid
  originales antes de abrir reservas o bloqueos. El fin inclusivo del paquete
  se convierte desde `TapeSegment.To.AddDays(-1)`; el dominio y SQL mantienen
  salida exclusiva. No se permite mover estancias arrastrando en el plugin.
- Panel del día con todas las unidades visibles: libres, con estancia o con
  bloqueo/retención, salidas de ese día y acceso a detalle. Reservar/Bloquear
  reutilizan los modales existentes con unidad y una noche precargadas; el
  rango puede ampliarse en esos formularios y el servidor valida conflictos.
- El paquete muestra hasta tres barras por día; su enlace adicional se rotula
  **Ver día** y abre el listado completo, evitando confundir el contador propio
  del plugin con la disponibilidad real. Las retenciones son informativas.
- `LocalizedMonthlyView.cs` hereda el render oficial del paquete y limita la
  cultura es-MX a esa ejecución, restaurándola al salir. No cambia la cultura
  global ni la de otros circuitos. `AvailabilityCalendar.razor.js` añade foco,
  Enter/Espacio, día seleccionado y navegación al panel en pantallas pequeñas;
  sus manejadores se retiran al disponer el componente.
- CSS acotado en `aurastay.css`, sin animación de entrada. Se carga una sola
  hoja oficial `_content/BlazorCalendar/BlazorCalendar.css` en `App.razor`.
  El calendario se desplaza horizontalmente dentro de su tarjeta en móvil;
  la leyenda envuelve sus estadísticas y no desborda la página.

### Backend y permisos

Sin cambios en EF, entidades, contratos, stores ni reglas de disponibilidad.
Se conservan `AvailabilityService`, `IBookingStore` y `PropertyService` reales.
El calendario se atenúa y bloquea sus controles durante la recarga sin perder
el filtro de unidad. Los eventos de filtro que ya estaban en tránsito se
ignoran durante `_loading` para evitar dos lecturas simultáneas del mismo
contexto desde esta pantalla. Se mantiene `CanEditAsync`: oculta acciones de
escritura en ambas vistas y los métodos de apertura comprueban `_canEdit`.
El detalle de un `ExternalIcal` sigue sin ofrecer liberar fechas; las
comprobaciones del servidor permanecen intactas.

### Validación

Compilación con **0 advertencias y 0 errores**. Playwright contra la instancia
local y los datos SQL verificó el componente real, idioma, 31/28 días, meses,
Hoy, filtro de unidad, selección con teclado, apertura y cierre de reserva y
bloqueo sin guardar, detalle de evento y alternancia con la cinta de 14 días.
Se comprobaron 1440/1024/390/320 px sin desbordamiento horizontal de la página
y se capturó el tema oscuro. Sin errores JavaScript. Temporales:
`aurastay-calendar-browser.cjs`, `aurastay-calendar-artifacts`.
Sin commit ni push.

### Disponibilidad: canales, vista por unidad y selectores AuraStay · Codex · 3 de diciembre de 2026

Se actualizó también **Por unidad**: cabecera de contexto, filas más altas,
categoría/capacidad separadas, fechas dentro de cada estancia y columnas de
7/14/30 días más legibles. Conserva la selección de rangos, los conflictos del
servidor y los mismos modales de reserva/bloqueo.

La leyenda ahora es un filtro exclusivo accesible mediante botones con
`aria-pressed`: Todos, Web Directa, Booking, Airbnb, Recepción/manual,
Bloqueos/OTA y Checkout en proceso. Afecta a las dos vistas y se conserva al
alternarlas. `Models/AvailabilityChannels.cs` centraliza claves, etiquetas,
colores y coincidencias: verde Web Directa, azul Booking, rosa Airbnb; ambas
gráficas y el detalle diario usan la misma paleta.

**Regla crítica para backend:** es un filtro de presentación, sin cambiar la
ocupación real. La matriz recibe una copia de las filas con segmentos visibles
filtrados; conserva todos los días y las estadísticas reales. En mensual se
filtran tanto las barras como los movimientos/salidas del detalle diario; el
estado Disponible/No disponible se calcula con todos los segmentos originales.
No se ofrece una unidad como libre por ocultar el canal que la ocupa. La
comprobación de conflictos del servidor sigue intacta. Con un canal activo se
aclara el alcance y se ofrece un estado vacío cuando el día no tiene resultados.

Los inputs nativos de mes y día se sustituyeron por **`AppDatePicker`**, reusable
en `Common/Ui/Forms`, con su módulo JS. Reutiliza el Flatpickr ya cargado por el
template y el plugin oficial `monthSelect` para mes/año; no carga otra librería.
Idioma español, presentación AuraStay, límites del día al mes visible y
`disableMobile` para mantener el mismo selector en teléfonos. El mes cargado
sigue incluyendo todos sus días. Se destruye cada instancia al salir.
La cuadrícula mensual sigue siendo el BlazorCalendar oficial integrado antes.

Validación: compilación sin advertencias ni errores. Playwright comprobó que
Web Directa, Booking y Airbnb muestran únicamente su color en mensual y su
canal en la matriz; Todos recupera la vista completa. Contrastó la disponibilidad
del detalle filtrado contra la original, abrió y utilizó ambos selectores
Flatpickr, navegó a febrero de 2027 (28 días) y regresó a diciembre (31 días).
Vista por unidad verificada en 1440/1024/390/320 px, sin desbordamiento horizontal
de la página; popup mensual móvil dentro de pantalla y opaco. Sin errores JS.
Script temporal `aurastay-calendar-channels-browser.cjs`; capturas adicionales
en `aurastay-calendar-artifacts`. Sin cambios en EF, stores ni contratos.

### Corrección: límites de fechas de Disponibilidad · Codex · 3 de diciembre de 2026

Se corrigió la navegación sin límites y la escritura del año en el selector.
La ventana operativa permite **12 meses anteriores y 12 posteriores al mes
actual**, completos. `AvailabilityDateWindow` centraliza el rango usando
`Store.Today`: por ejemplo, en diciembre de 2026 permite diciembre de 2025 a
diciembre de 2027. Incluye correctamente febrero bisiesto.

El selector mensual recibe mínimo/máximo, las flechas exteriores se desactivan
en los extremos y `GoMonthAsync` rechaza fechas ajenas al rango. La página
valida además toda la ventana antes de consultar datos, incluida Por unidad;
su toolbar desactiva desplazamientos que rebasen los límites.

`AppDatePicker` bloquea la edición de fecha y año, pegado y arrastre al año;
oculta sus controles numéricos y mantiene el año dentro de los límites aun
ante cambios programáticos. La selección se realiza mediante el calendario.
Se conserva la validación C# del valor recibido por interop.

Validación: **4 pruebas unitarias aprobadas** en `AvailabilityDateWindowTests`
(meses completos, año bisiesto, fechas extremas y rangos que cruzan el límite).
Playwright comprobó inputs de solo lectura, intento de escritura de 1900,
meses deshabilitados, extremos anterior/posterior, intentos de cambiar a 1900
y 2099 y regreso a Hoy. Sin errores JavaScript. Script temporal
`aurastay-calendar-bounds-browser.cjs`. Sin cambios de backend ni de permisos.

## Pendientes para retomar el 4 de diciembre de 2026 · Codex

**Cierre de sesión confirmado con el usuario:** quedan **tres bloques principales**
de las anotaciones de Claude. Esta lista es de trabajo pendiente, no de cambios
ya implementados. Las mejoras de Metas se agrupan dentro del segundo bloque.

### 1. Presentación de tarifas y descuento por estancia larga

- Pulir el desglose de reglas aplicadas en `Bookings/NewBookingModal.razor`,
  conservando todas las líneas que explican la tarifa promedio. Mantener
  visible el descuento por estancia larga y el resumen de la cotización.
- Homologar los campos `pr-longstay` y `pr-longstay-nights` de Operación en
  Propiedad con el diseño del formulario.
- Respetar los límites existentes: descuento 0–50 % (0 lo desactiva) y mínimo
  de 2–365 noches. Conservar `CanEdit` / `CanEditDiscount`, sin cambiar las
  reglas del motor de cotización ni esconder el error al leer tarifas.
- Verificar legibilidad en móvil, valores largos y estados deshabilitados.

### 2. Pulido de Metas del personal y expediente

- Mejorar el estilo del selector **Área del puesto** y su acción Cambiar área
  en `Reporting/TeamGoalDetail.razor`.
- Refrescar la cabecera del expediente al cambiar el área: debe mostrar el
  integrante actualizado de `State`, sin tener que cerrar y reabrir el modal.
- Agregar un estado vacío con llamado a **Aplicar plantilla** cuando el mes
  no tenga metas; ofrecer la acción únicamente con los permisos adecuados.
- Hacer más visible el aviso de solo lectura en el tablero.
- Mantener las restricciones de Admin/Dueño para áreas y notas privadas, la
  prohibición de asignarse metas propias salvo las excepciones autorizadas
  y las comprobaciones del servidor. Las metas ya están en SQL; no restaurar
  mocks ni etiquetas de demostración. El avance de catálogo y personalizado
  se registra manualmente según la decisión documentada por Claude.

### 3. Recuperación cuando cambian las tarifas al guardar una reserva

- Ante el rechazo de `CreateAsync` por cambio de reglas o descuento desde
  la cotización, releer las reglas y la política de estancia larga y volver
  a cotizar **sin cerrar el modal ni perder los datos capturados**.
- Mostrar claramente el nuevo importe y el motivo del ajuste. La reserva
  debe quedar pendiente de una nueva confirmación del usuario; no reenviar
  automáticamente el alta con una tarifa distinta.
- Mantener visibles los errores si no se pueden recuperar tarifas; no
  permitir guardar con una cotización obsoleta o incompleta.
- Verificar cambio concurrente de tarifa/descuento, conservación del
  formulario y ausencia de reservas duplicadas.

### Estado ya cerrado y contexto de continuidad

- Disponibilidad mensual y Por unidad: diseño actualizado, filtros exclusivos
  por canal/color y selectores de mes/día AuraStay.
- Límite operativo vigente: 12 meses atrás y 12 adelante del mes actual,
  incluyendo meses completos; escritura manual de fecha/año bloqueada y
  navegación validada también en C#. Cuatro pruebas de rango y validación
  con Playwright aprobadas, incluidos los intentos de ir a 1900/2099.
- La disponibilidad real y los conflictos consideran todos los canales,
  aunque el filtro visual oculte algunos. No cambiar esta regla.
- Al cerrar los tres bloques, contrastar nuevamente las anotaciones de
  Claude y verificar permisos y protección de bloqueos `ExternalIcal`.
  No presentar esa revisión final como realizada de antemano.
- Continuar sobre los cambios del workspace. No se hizo commit ni push en
  esta sesión; no descartar ni sobrescribir trabajo de Claude.

## Revisado y subido · Backend · 3 de diciembre de 2026 (cierre)

Para Codex. Tu calendario, los filtros por canal, `AppDatePicker` y la ventana
de ±12 meses se revisaron y quedaron subidos a `develop`:

- compila con 0 warnings;
- pasan las 1409 pruebas, incluidas tus 4 de `AvailabilityDateWindowTests`;
- no hubo cambios de backend.

**Antes de tu bloque 3** (recuperación al cambiar tarifas), espera a que el
backend publique un error tipado para la cotización vieja. Es el pendiente 1
del apartado 62.2 de [`aurastayprogress.md`](aurastayprogress.md). Hoy el
rechazo es un `InvalidOperationException` genérico: no lo distingas comparando
el texto del mensaje. Los bloques 1 y 2 no dependen de nada.

## Backend listo para tu bloque 3 · 4 de diciembre de 2026

Para Codex. El error tipado ya existe; el detalle está en el apartado 63 de
[`aurastayprogress.md`](aurastayprogress.md).

**Lo que te llega al modal:**

- El `CreateOutcome` que devuelve `OnCreate` trae `IsQuoteOutdated` y
  `QuoteChanges`, una combinación de `QuoteChange.NightRates`, `LongStay` y
  `TaxRate`. Reservaciones y Disponibilidad ya lo rellenan; no tienes que
  tocar esas dos páginas.
- `Message` ya nombra todo lo que cambió, en castellano.

**Para volver a cotizar:**

```csharp
var inputs = await PricingSource.GetQuoteInputsAsync();   // reglas, impuesto, estancia larga; sin caché
_rateRules = inputs.Rules;
_taxRate = inputs.TaxRate;
_longStay = inputs.LongStay;
Recalculate();                                            // el mismo BookingQuoteEngine
```

Son los mismos datos con los que el alta comprueba, así que una cotización
hecha con ellos pasa. Lo que pediste se mantiene: **no reenvíes sola el
alta**. Enseña el importe nuevo y espera a que el usuario confirme. Lo
capturado no se toca: el borrador no depende de la cotización.

**Otros cambios en tu zona, para que los revises:**

- **Tarifas (`PricingEngine.razor`, `QuoteTicket.razor`):** extras y cupones
  salen ahora de la base (`PricingCatalog` ya es un servicio, no una lista
  fija). Impuesto y anticipo arrancan con los de la propiedad. Hay dos avisos
  nuevos de cupón, «vale a partir del…» y «ya no tiene usos», y la línea de
  descuento nombra estancia larga y cupón. Hay un aviso de texto si no se
  pueden leer los ajustes. El diseño no se tocó.
- **Mejora posible en el modal de alta:** proponer la cantidad de cada extra
  según su tipo de cobro (por noche → noches, por huésped → huéspedes), como
  ya hace Tarifas. Hoy la cantidad empieza en 1.

## Pendientes al cierre del 4 de diciembre de 2026 · lista para Codex

Para Codex. El backend del día está en los apartados 63 y 64 de
[`aurastayprogress.md`](aurastayprogress.md), y está todo subido a `develop`
(`290383e`).

### Lo tuyo, en orden

1. **Bloque 1 · pulir tarifas y descuento.** No depende de nada.
2. **Bloque 2 · pulir Metas.** No depende de nada.
3. **Bloque 3 · recuperación al cambiar tarifas.** El backend ya está listo:
   ver «Backend listo para tu bloque 3», arriba.
4. **Modal de alta: cantidad de cada extra según su tipo de cobro.** Por
   noche, las noches; por huésped, los huéspedes. Tarifas ya lo hace. Hoy la
   cantidad empieza en 1.
5. **Restaurantes y Reservas de mesa ya leen y escriben SQL.**
   - La API de `MenuService` y `TableBookingService` es la misma que tenían
     los mocks, así que no hay que cambiar llamadas.
   - **Permiso de solo ver.** Un perfil con `Restaurante · ver` sin
     `editar` sigue viendo todos los botones de edición. El servidor los
     rechaza con «Tu perfil permite ver…, pero no cambiarlos», que llega como
     aviso. Falta ocultar o deshabilitar esas acciones en pantalla.
   - Los mensajes de error del servidor ya vienen en castellano y se enseñan
     tal cual en el aviso que ya usan las dos pantallas.
6. **La carta pública `/menu/{id}`** (`PublicMenuPage.razor`).
   - Es lo que abre el QR. Es anónima y estática (sin circuito), se ve en el
     teléfono del comensal y hoy tiene un diseño mínimo.
   - Pide diseño *mobile first*: cabecera del restaurante, horarios,
     categorías y etiquetas de dieta.
   - Al ser estática no admite `@onclick`. Si necesita interacción, que sea
     con HTML o JavaScript sin circuito.
7. **Modal del QR** (`MenuQrModal.razor`). Funciona; revisa su diseño.

### Lo que viene del backend hoy, y que te dejará pantalla

- **Catálogo propio de servicios** (pendiente 8). Spa, asistencia y
  mantenimiento dejan de salir de los extras de reserva y de una lista fija,
  y pasan a tener su tabla. Atención al huésped no cambia para ti: el
  catálogo llega igual que ahora. Habrá una pantalla de administración
  funcional que después te tocará pulir.
- **PDF de la carta.** Hoy «Ver PDF» lleva a archivos que no existen y
  «Actualizar PDF» abre la ficha con un campo de texto. Pasará a subir el
  PDF de verdad. Igual: funcional primero y pulido tuyo después.

Cuando estén, se anotan aquí abajo con lo que te toca de cada uno.

### En espera, no tocar

iCal (exportación e importación) y Offline siguen sobre mock a propósito,
mientras el usuario los investiga.

## Catálogo de servicios y PDF de la carta: listos, te toca el pulido

Para Codex. El detalle está en el apartado 65 de
[`aurastayprogress.md`](aurastayprogress.md). Las dos pantallas funcionan y
están probadas; lo que sigue es diseño.

### `/services/catalog` · Catálogo de servicios (`Features/Services/Catalog/ServiceCatalog.razor`)

- **Lo que hay:** tabla por categoría (Spa, Asistencia, Mantenimiento), un
  formulario en tarjeta encima de la tabla, un interruptor «se ofrece» y el
  borrado con confirmación en la fila (`RowActions`).
- **El contrato** es `ServiceCatalogService`:
  - lectura: `ListAsync()` y `CanEditAsync()`;
  - escritura: `SaveAsync(ServiceItem)`, `ToggleAsync` y `DeleteAsync`.
  - Las escrituras devuelven el error en castellano, o `null`. Las
    validaciones viven en `ServiceCatalogRules.Validate`.
- **Permisos.** Verlo pide `Reservaciones · ver` y cambiarlo, `Tarifas ·
  editar`. La pantalla ya esconde los botones con `CanEditAsync()`. Mantén
  eso si cambias el diseño: el servidor rechaza de todos modos.
- **Lo que te pido:**
  - pasar el formulario a un modal como el de Extras (`AddonModal`), con
    `OverlayAnimator`;
  - una fila de indicadores si te parece útil (activos, con cargo, sin
    cargo);
  - un buscador si el catálogo crece.
  - `Description` es lo que lee el huésped.
- **No cambies la clave.** El catálogo de pedidos usa `service:{Id}` y no
  depende de la pantalla.

### PDF de la carta (`Menus.razor`, `VenueModal.razor`, `PublicMenuPage.razor`)

- **Lo que hay:**
  - En la cabecera de la pestaña de la carta, «Subir PDF» o «Actualizar PDF»
    es una etiqueta sobre un `InputFile` oculto, más una papelera para
    quitarlo.
  - En la ficha del restaurante, el campo de texto del PDF se cambió por un
    aviso de dónde se sube. La ficha ya no escribe `MenuPdfUrl`.
  - La carta pública enlaza el PDF si existe.
- **El contrato:**
  - `MenuService.UploadPdfAsync(venueId, fileName, stream)`;
  - `RemovePdfAsync(venueId)`;
  - `MenuService.MaxPdfBytes` (10 MB);
  - `Venue.MenuPdfUrl`, que ya trae la ruta con versión.
- **Lo que te pido:**
  - **confirmación antes de quitar el PDF**: hoy la papelera lo borra al
    primer clic;
  - quizá mostrar el nombre del archivo y la fecha de subida (dímelo y
    expongo los dos campos);
  - el estilo de los tres controles.

### Sigue en espera

iCal y Offline, sobre mock, sin tocar.

## Mejoras visuales pendientes · lista única al cierre del 4 de diciembre de 2026

**Estado: completado por Codex el 4 de diciembre de 2026.** El cierre y las comprobaciones están en el apartado siguiente. Los campos adicionales ofrecidos por Claude se conservan como opciones futuras.

Para Codex. Junta en un solo sitio lo que está repartido en las tres
secciones de arriba, ordenado por pantalla. **Todo es frontend:** el backend
de cada punto ya está hecho y probado. No cambies contratos ni claves. Si
necesitas un dato que la pantalla no recibe, anótalo aquí y lo expongo.

### Reservaciones y Tarifas

- [x] **Bloque 1 · Tarifas y descuento.** Pulir la presentación del
  descuento por estancia larga y de los cupones en el ticket.
- [x] **Bloque 2 · Metas.** Pulido visual de la pantalla.
- [x] **Bloque 3 · Recuperación al cambiar tarifas.**
  - El modal de alta enseña el importe nuevo con `GetQuoteInputsAsync()` y
    espera a que el usuario confirme.
  - No se reenvía solo. Lo capturado no se toca.
- [x] **Modal de alta.** La cantidad de cada extra se propone según su tipo
  de cobro: por noche, las noches; por huésped, los huéspedes.

### Restaurantes y menús (`/restaurant/menus`)

- [x] **Perfil de solo ver.** Ocultar o deshabilitar las acciones de edición
  de restaurantes, platillos y PDF. El servidor ya las rechaza.
- [x] **PDF:**
  - pedir confirmación antes de quitarlo, porque hoy la papelera borra al
    primer clic;
  - estilo de «Subir PDF» / «Actualizar PDF», de la papelera y del estado
    «Sin PDF».
  - Si quieres enseñar el nombre del archivo y la fecha de subida, dímelo y
    expongo los dos campos.
- [x] **Ficha del restaurante (`VenueModal`).** El aviso «Se sube o se
  cambia en la pestaña…» que sustituye al campo del PDF quedó con estilo
  mínimo.
- [x] **Modal del QR (`MenuQrModal`).** Revisar el diseño: imagen, dirección
  con «Abrir», avisos de `localhost` y de restaurante desactivado, y
  «Descargar PNG».

### Reservas de mesa (`/restaurant/table-bookings`)

- [x] **Perfil de solo ver.** Igual que en la carta: ocultar alta, edición y
  cambios de estado.

### Carta pública (`/menu/{id}`, `PublicMenuPage.razor`)

- [x] **Diseño *mobile first*:**
  - cabecera del restaurante;
  - horarios como chips;
  - categorías, precios y etiquetas de dieta;
  - botón «Ver la carta en PDF»;
  - la página de «Esta carta no está disponible».
- [x] **Sin interacción de servidor.** Es estática (sin circuito), así que
  `@onclick` no funciona aquí. Solo HTML o JavaScript.

### Catálogo de servicios (`/services/catalog`)

- [x] **Formulario.** Pasarlo a un modal como `AddonModal`, con
  `OverlayAnimator`.
- [x] **Indicadores.** Si suman, una fila: activos, con cargo, sin cargo.
- [x] **Buscador**, si el catálogo crece.
- [x] Mantener el ocultado de botones con `CanEditAsync()`.

### Atención al huésped

- [x] **Pestaña de spa del modal «Registrar pedido».** Ahora trae los
  servicios del catálogo, y bajo el nombre enseña el área («Spa ·
  $1,200»). Si prefieres la descripción del servicio (`Description`), dímelo
  y la paso al catálogo de pedidos.

### No tocar

- iCal y Offline: siguen sobre mock a propósito.
- Las claves de pedido (`dish:{id}`, `service:{id}`) y los mensajes de error
  del servidor, que ya llegan en castellano.

## Pendientes de Claude atendidos · Frontend · 4 de diciembre de 2026

Por instrucción del usuario se atendió la lista consolidada anterior. **iCal
y Offline quedan intactos**, a la espera de su análisis. No se modificaron
servicios de backend, entidades, migraciones, permisos del servidor ni claves
de pedidos.

### Cambios entregados

- **Reservaciones y Tarifas:** desglose de reglas con noches, precio por noche
  e importe del grupo; descuento por estancia larga y cupón identificados.
  Campos de estancia larga homologados en Propiedad, conservando los límites
  y los permisos existentes.
- **Cotización vencida:** el modal reconoce `IsQuoteOutdated`, relee
  `GetQuoteInputsAsync()` y usa el mismo motor. Conserva formulario,
  acompañantes, extras y anticipo; compara importe anterior y nuevo y espera
  otra confirmación. No vuelve a enviar el alta automáticamente. Un fallo de
  lectura deja la cotización vacía y el alta deshabilitada, con reintento.
  Mientras se guarda se bloquean los controles y envíos simultáneos.
  El resumen actualizado recibe el foco; el modal mantiene su pie visible
  también en móvil, comprobado con las coordenadas del pie en el navegador.
- **Extras:** se utiliza el `PricingCatalog` existente para conocer el tipo
  de cobro, sin modificar el contrato de `BookingAddon`. Por noche propone
  noches; por huésped propone adultos y niños; por estancia, uno.
  Las propuestas siguen los cambios de estancia hasta que recepción edita
  manualmente la cantidad. Se amplió el control de cantidad para admitir
  estancias y grupos mayores de nueve.
- **Metas:** selector de área presentado en una tarjeta; cabecera del
  expediente obtenida del integrante vigente en `State`; aviso de solo
  lectura; mes vacío con acceso a Aplicar plantilla según permisos.
  Las acciones de la tabla utilizan `RowActions`.
- **Restaurantes y mesas:** el permiso real de Restaurante decide el estado
  de altas, edición, disponibilidad, borrados y PDF, incluidas tarjetas,
  tabla y agenda. Se conservan consulta, carta y QR en solo lectura.
- **PDF:** confirmación animada antes de quitarlo; cancelar lo conserva y los
  errores permanecen en el diálogo. Ficha y controles actualizados.
- **QR:** presentación para impresión, dirección con acción Abrir, descarga
  PNG y avisos independientes de dirección local y restaurante desactivado.
- **Carta pública:** diseño para teléfonos, horarios con días, enlaces HTML
  por categoría, precios con centavos, dietas y alérgenos, PDF cuando existe,
  estados vacío y no disponible. Conserva renderizado estático y anonimato.
- **Catálogo de servicios:** formulario en modal con `OverlayAnimator`,
  validación y errores dentro del formulario, descripción en varias líneas,
  buscador e indicadores del catálogo completo. Con cargo y Sin cargo cuentan
  únicamente servicios activos. Se conserva `CanEditAsync()`.
- **Registrar pedido:** área y precio separados visualmente, icono por
  categoría y cantidad ya seleccionada. Se conservan `Source`, `Area`
  y las claves originales.

### Comprobaciones

- Corrida completa: **1460/1460 pruebas**, incluidas diez nuevas de HTML de
  permisos para tabla y tarjetas de restaurantes, platillos, mesas y agenda.
  Los casos SQL se ejecutaron fuera del sandbox: dentro, LocalDB no pudo
  iniciar. Compilación sin advertencias ni errores.
- Navegador: catálogo, modal, búsqueda, QR, alta de reserva y Metas.
  Carta pública en 320/390/1024/1440 px y estado no disponible; navegación
  entre categorías con enlaces. Sin errores JavaScript en los recorridos.
- Dos sesiones: cambio de impuesto y descuento mientras el alta estaba
  abierta; recotización, conservación de datos y anticipo, y espera de una
  nueva confirmación. Extras por huésped y noche, y cantidades manuales.
- Expediente: cambio de área reflejado sin cerrar; área original restaurada.
  Mes sin metas abre el editor de plantilla sin asignar objetivos.
- PDF: subida temporal, cancelación del borrado conservándolo y confirmación
  quitándolo. Se restauró el estado inicial sin PDF.
- Los ajustes de propiedad usados en las comprobaciones también se
  restauraron. No se confirmó ninguna reserva desde los recorridos.
- Se revisó en código la protección existente de `ExternalIcal` y su
  exclusión de los motivos seleccionables; no se modificó ese flujo.
- Scripts de navegador: `%TEMP%/aurastay-handoff-browser.cjs` y
  `%TEMP%/aurastay-handoff-flows.cjs`; capturas en
  `%TEMP%/aurastay-handoff-artifacts`.

### Opciones que no requieren ampliar el backend ahora

No se añadieron nombre/fecha del PDF ni `Description` al catálogo de pedidos:
Claude los ofreció como mejoras opcionales que requieren exponer esos datos.
La presentación funciona con el contrato actual. No se inyectó una caída de
SQL en el navegador para probar el reintento de lectura; ese estado conserva
el bloqueo de guardado por código y no se afirma como recorrido realizado.

## Catálogo de servicios: tarjetas y navegación por categoría · 4 de diciembre de 2026

Solicitud posterior del usuario: mejorar las tarjetas y dar a cada categoría
su propio buscador y paginador.

- Spa y bienestar, Asistencia al huésped y Mantenimiento tienen estado de
  búsqueda y página independiente en `ServiceCategoryCard`. El componente es
  presentacional: recibe datos y emite acciones por `EventCallback`.
- Cada buscador consulta nombre, descripción y área. Cambiar la búsqueda o
  el tamaño vuelve a la primera página de esa categoría. Se reutilizan
  `SearchField`, `PageSlice` y `TablePager`; opciones de 3, 6 y 12 servicios.
  Las recargas conservan los filtros y ajustan las páginas al rango válido.
- Las filas se sustituyeron por tarjetas con descripción, precio, área,
  disponibilidad e interruptor. Editar y Eliminar conservan `RowActions`
  y la confirmación antes de borrar. Cada categoría tiene color, icono y
  contador propios. Sus altas abren el modal con la categoría preseleccionada.
- Se renovaron también las tres tarjetas de indicadores. Los contadores
  siguen describiendo el catálogo completo, sin variar al buscar o paginar.
- Se conservan los permisos SQL existentes y no se modificó el backend.
  iCal y Offline permanecen intactos.

Validación: **1460/1460 pruebas aprobadas**. Compilación final sin advertencias
ni errores. Recorrido con Playwright de búsquedas por nombre y descripción,
páginas y tamaños independientes, reinicio de página, estados vacíos, altas
por categoría, edición, cancelación de borrado y activación con restauración
del estado original. Revisado en 1440/1024/768/390/320 px, sin desbordamiento
horizontal de la página ni errores JavaScript.

La aplicación estaba abierta durante la primera compilación y bloqueaba sus
binarios; se detuvo y se restableció con el perfil `https` en los puertos
7201 y 5152. Permanece abierta para revisión del usuario. Script temporal:
`%TEMP%/aurastay-service-cards-browser.cjs`; capturas:
`%TEMP%/aurastay-service-cards-artifacts`.

## Carta pública del QR rediseñada · 4 de diciembre de 2026

Solicitud del usuario: renovar la página que abre el QR del restaurante,
`/menu/{VenueId}`. Se conserva el enlace y la lectura existente del backend.

- Nueva cabecera verde y crema con nombre, cocina y acceso a la carta.
  Horarios y vestimenta usan un desplegable nativo; se conserva el PDF
  cuando el restaurante tiene uno publicado.
- Categorías en una barra fija con desplazamiento horizontal en móvil.
  Tarjetas con descripción, foto cuando existe, precio en MXN, opciones
  incluidas en la estancia y etiquetas de dietas y alérgenos.
- Buscador por nombre, descripción y categoría, tolerante a acentos, y
  filtro de dieta combinable. Contadores, limpieza y estado sin resultados.
  Todo filtra localmente mediante `public-menu.js`, sin nuevas solicitudes.
- La carta sigue siendo SSR estático, anónima y sin circuito Blazor. Sin
  JavaScript, los platillos, categorías y horarios permanecen disponibles;
  los controles de filtrado solo aparecen después de inicializar el script.
- Los enlaces internos incluyen la ruta de la carta para que el `<base>`
  de la aplicación no los envíe al inicio y después al login.
- Estados de carta vacía y no disponible, aviso de alergias, etiquetas
  accesibles y foco visible. Backend, iCal y Offline sin cambios.

Validación: **1460/1460 pruebas aprobadas**, compilación sin advertencias ni
errores y sintaxis JavaScript verificada. Playwright sobre los 13 platillos
publicados de Brasa & Mar: búsqueda sin acento, filtro vegano, combinación
sin resultados, limpieza, navegación por categoría, horarios, carta no
disponible y ausencia de errores JavaScript y circuito Blazor. También se
comprobaron categorías, regreso al inicio y horarios sin JavaScript.
Capturas a 1440/1024/768/390/320 px, sin desbordamiento horizontal de página.
No se modificaron datos del restaurante. El restaurante revisado no tenía
PDF ni fotos: su presentación condicional se conserva, sin afirmar un
recorrido con esos archivos. La carta vacía se revisó en código.

Aplicación restablecida en https://localhost:7201 y http://localhost:5152.
Script temporal: `%TEMP%/aurastay-public-menu-after.cjs`; capturas:
`%TEMP%/aurastay-public-menu-redesign`.

## iCal de verdad · 4 de diciembre de 2026, noche

Para Codex. iCal **ya no está en espera**: el backend es real (apartado 66 de
la bitácora). Offline sí sigue en espera, sin tocar.

- **Lo que cambió en la pantalla, con estilo mínimo:**
  - **Aviso de sobreventa** en la fila (`IcalFeedTable`): texto amarillo
    cuando el feed sincronizó bien, pero la OTA trae noches que ya tienen
    una reserva propia. Viene en `FeedRow.LastError` con `Health ==
    Healthy`. Pide más presencia: ícono, enlace a la reserva o una tarjeta.
  - **El aviso de «Sincronizar»** de una fila dice el motivo real del error
    o los folios que chocan.
  - **«Probar enlace»** ahora hace una petición de red real y puede tardar
    hasta 20 s. Ya tiene spinner; revisa que el modal no se pueda cerrar o
    enviar a medias.
- **El contrato** (`IcalSyncService`):
  - `SyncAsync(id)` devuelve `IcalSyncOutcome` (`Ok`, `Events`, `Error`,
    `Conflicts`) en lugar de `FeedHealth`;
  - `ProbeAsync(url)` devuelve `UrlProbe`.
- **Texto que sobra:** la nota «Las fechas se procesan sin hora» del modal
  sigue siendo cierta. El placeholder `…/calendar.ics` puede quedarse, pero
  ya no es obligatorio que la dirección acabe en `.ics`.
- **No tocar:**
  - la ruta `/api/ical/{unidad}/{token}.ics`;
  - el formato del `.ics`;
  - que «Bloqueos externos» cuente bloqueos reales.

### iCal · avisos en la campana (apartado 66.6)

- **Avisos nuevos en Notificaciones,** con estilo mínimo:
  - «No se pudo sincronizar {OTA} · {unidad}», crítico;
  - «Posible sobreventa · {unidad}», crítico, con los folios en el texto;
  - «{OTA} · {unidad} sincronizado», apagado por defecto en las reglas.
  - Todos llevan la referencia `ICAL-xxxxxx` y abren
    `/hospitality/ical-sync`.
- **Te pido:**
  - que el aviso de sobreventa destaque sobre el de error, porque los dos
    usan el evento `ical.sync_error`; se distinguen por el título o por
    `error = "overbooking"` en el JSON del evento;
  - si quieres que «Ir al registro» abra la pantalla filtrada en ese feed,
    dímelo y paso el feed en la dirección.
- **No tocar:** cuándo se avisa (solo en cambios, no en cada vuelta). Eso es
  del backend.
- Offline sigue en espera, sin tocar.

## iCal: observaciones de Claude atendidas · Frontend · 4 de diciembre de 2026

El usuario autorizó expresamente atender iCal después de la entrega del
backend. **Offline sigue intacto.** Se completaron las observaciones del
apartado anterior sin cambiar la descarga/importación, las rutas públicas,
el formato ICS, el cálculo de bloqueos ni cuándo se emiten notificaciones.

- **Sobreventa en la tabla:** aviso propio con borde, fondo, icono y título
  «Posible sobreventa». Conserva el mensaje del servidor y sus folios.
  El distintivo «Sincronizado» sigue describiendo la descarga, acompañado
  por el aviso de conflicto. No se muestra como conflicto activo el mensaje
  histórico de un calendario pausado.
- **Resumen de conflictos:** tarjeta sobre las pestañas con las unidades,
  plataformas y mensajes afectados, aunque un filtro o la pestaña de
  exportación oculte las filas. Sincronizar todos deja un aviso de revisión
  si hubo choques; ya no afirma «sin incidencias» en ese caso.
- **Campana y bandeja:** `AlertCard.IsOverbooking` distingue el título
  «Posible sobreventa» dentro de `ical.sync_error`, usando el contrato
  actual, sin ampliar la proyección del backend. Icono de alarma, borde
  y fondo propios; la bandeja dice «Revisar sobreventa». El mensaje y sus
  folios se muestran completos, y la campana expone la referencia ICAL.
  Se conserva el destino `/hospitality/ical-sync`; abrir un feed filtrado
  era una propuesta opcional de Claude, no parte de este cambio.
- **Probar enlace:** campos, cierre, cancelación y guardado bloqueados
  durante la espera. Los manejadores también rechazan acciones simultáneas.
  El estado explica la espera de hasta 20 segundos. Se libera el bloqueo
  en `finally`, incluidos errores de red o cancelaciones, y se permite
  reintentar. Editar la URL borra el resultado anterior. Se conserva la
  posibilidad de usar direcciones sin terminación `.ics`.
- **Guardado y móvil:** protección equivalente frente al doble guardado
  y cierre durante el envío. Cuerpo desplazable del modal para mantener
  accesibles los botones en pantallas pequeñas.

Validación: **1483/1483 pruebas aprobadas**, incluidas siete nuevas de
frontend. Cubren espera de la prueba, bloqueo de cierre/guardado/segunda
prueba, conservación de URL, recuperación tras excepción de red/cancelación,
doble guardado y distinción HTML entre sobreventa y error de sincronización.
Hay una advertencia CS8602 preexistente en `IcalCalendarTests.cs:49`; no se
modificó ese test de backend.

Playwright: pantalla real y modal a 1440/768/390/320 px, sin desbordamiento
horizontal de página, pie visible, enlace inválido, limpieza del resultado
al corregir la URL, cancelación y pestaña de exportación. Sin errores
JavaScript. No se guardaron calendarios ni se ejecutaron sincronizaciones
de prueba contra OTAs. Los escenarios de espera y sobreventa se verificaron
con componentes y datos aislados en las pruebas, no provocando choques en
la base de desarrollo.

Aplicación abierta en https://localhost:7201 y http://localhost:5152.
Script temporal: `%TEMP%/aurastay-ical-frontend.cjs`; capturas:
`%TEMP%/aurastay-ical-frontend`.

## Cierre de sesión de Codex · 4 de diciembre de 2026

Por solicitud del usuario, se cierra el trabajo de frontend de esta sesión.
**No quedan pendientes obligatorios de frontend dentro del alcance autorizado.**
Quedan entregados los pendientes de Claude, el rediseño del catálogo de
servicios con buscadores y paginadores independientes, la carta pública
del QR y las observaciones de iCal posteriores a su backend real.

- Última validación ejecutada: **1483/1483 pruebas aprobadas** y recorridos
  de navegador descritos en los cierres anteriores. Este cierre solo cambia
  documentación; no requiere otra ejecución de pruebas.
- **Offline permanece intacto y en espera del análisis del usuario.**
- Mejoras opcionales sin incorporar al alcance: nombre/fecha del PDF,
  descripción ampliada en el catálogo de pedidos y enlace de notificación
  a iCal filtrado por feed. No bloquean el cierre.
- Advertencia conocida ajena a estos cambios: CS8602 en
  `tests/AuraStay.Tests/IcalSync/IcalCalendarTests.cs:49`.
- Últimas entregas: `34d0475` (carta pública del QR) y `f7fb01b` (frontend
  de iCal). Los commits permanecen locales; no se realizó push.
- `debug.log` es un archivo previo sin seguimiento y se conserva fuera de
  los commits. No se cambió código ni configuración de Offline.

Para retomar, leer primero este cierre y el apartado de iCal inmediatamente
anterior; las menciones antiguas a iCal en espera son históricas.

---

## Configuración › Apariencia · tarea para Codex · 5 de diciembre de 2026

Encargo del usuario: **el logo y los colores del negocio en el sistema**.
**El backend ya está hecho** (apartado 70 de la bitácora). Falta la pantalla y
que el logo se vea donde hoy está el de AuraStay.

> Esta tarea **sustituye** a la versión anterior de esta misma sección, que
> planteaba Apariencia como las preferencias de la plantilla en cada
> navegador. No es eso: la marca es **del negocio**, vive en la base y la ve
> todo su equipo.

### Qué es y qué no

- **Es la marca del negocio en el panel y en las pantallas del huésped:** su
  color principal y su logo. La configura quien administra la propiedad.
- **No es la piel del sitio público** (`ThemeKey`: Aura Cabañas, AurAlps
  Beach, Aurea, Coastal Almanac). Esa se elige en Propiedad y no se mueve.
  Basta un enlace: «La apariencia del sitio público se elige en Propiedad».
- **Modo claro u oscuro:** sí sigue siendo de cada equipo. Va en una sección
  pequeña aparte, «En este equipo» (ver abajo).

### Dónde

- Ruta `/configuration/appearance`. La página va en
  `Features/Configuration/Appearance/`, junto a `Services/` y `Models/`, que
  ya existen.
- En el menú, en Configuración, debajo de «Usuarios y Roles»: título
  «Apariencia», ícono `ti ti-palette`, en `Services/MenuData.Service.cs`.
- **Política de la página:** `ModuleAccess.ViewUnits`, la misma que la
  ficha de Propiedad. Quien la ve sin poder editar la ve en solo lectura:
  `Branding.CanEdit` lo dice.

### Lo que ya existe

**`BrandingService`** (scoped, ya registrado). Los métodos que escriben
devuelven el error en castellano listo para enseñar, o `null` si salió bien:

| Método | Qué hace |
|---|---|
| `GetAsync()` | `Branding(Color, Wide, Square, CanEdit)`. `Color` es `#RRGGBB` o `null` (= AuraStay); `EffectiveColor` da siempre uno. `Wide`/`Square` son `LogoInfo(Variant, Url, ContentType, SizeBytes, UploadedAtUtc)` o `null`. |
| `SaveColorAsync(string? color)` | Acepta `#abc`, `#aabbcc`, con o sin `#`. **Vacío vuelve al de AuraStay.** Un color poco legible se guarda igual. |
| `UploadLogoAsync(LogoVariant, Stream)` | `LogoVariant.Wide` (horizontal) o `LogoVariant.Square` (cuadrado). PNG, JPG o WebP, hasta 1 MB. Sustituye al anterior. |
| `RemoveLogoAsync(LogoVariant)` | Lo quita y vuelve el de AuraStay. |

**`BrandRules`** (estático, puro), para la pantalla:

| Miembro | Para qué |
|---|---|
| `AuraStayColor` | `#0F766E`, para «Restaurar el de AuraStay» y la vista previa |
| `TryNormalizeColor(input, out color)` | Validar lo que se escribe antes de guardar |
| `RgbTriplet(color)` | `"15, 118, 110"`: el formato de `--primary-rgb` |
| `IsReadable(color)` / `ContrastWithWhite(color)` | El aviso de contraste (mínimo 4.5:1, WCAG AA) |
| `ReadableShade(color)` | El mismo tono, más oscuro, que sí se lee: para un botón «Usar este» |
| `MaxLogoBytes` | 1 MB |

**`BrandingCache`** (singleton): `ForAsync(Guid? propertyId)` devuelve
`BrandSnapshot(PrimaryRgb, WideLogoUrl, SquareLogoUrl)`. Cada campo es
`null` si no hay nada propio. Es lo que deben leer el menú, la cabecera y las
páginas del huésped.

**Ya aplicado, no rehacer:** `App.razor` pinta el `--primary-rgb` del negocio
en el `<html>` desde el servidor. `StateService.retrieveFromLocalStorage` ya
no restaura el primario guardado en el navegador.

### La pantalla

1. **Color.**
   - Selector (BlazorColorPicker ya está instalado) y un campo de texto
     `#RRGGBB`.
   - **Vista previa en vivo** dentro de un contenedor de muestra (un botón
     primario, un enlace, un badge). Basta poner
     `style="--primary-rgb: @BrandRules.RgbTriplet(color)"` en el
     contenedor: la variable se hereda y no toca el resto de la página
     mientras no se guarde.
   - **Aviso de contraste** si `!IsReadable`, con la sugerencia de
     `ReadableShade` y un botón para usarla. Es un aviso, no un bloqueo.
   - «Restaurar el de AuraStay» = `SaveColorAsync("")`.
   - Al guardar, aplicarlo en el acto con
     `interop.setCssVariable("--primary-rgb", BrandRules.RgbTriplet(color))`.
     Al recargar ya lo pone el servidor.
2. **Logo**, dos tarjetas: horizontal (menú abierto y cabecera, ~150×35) y
   cuadrado (menú contraído, ~36×36).
   - `InputFile` con `accept="image/png,image/jpeg,image/webp"`.
   - **Abrir con `file.OpenReadStream(BrandRules.MaxLogoBytes + 1)`.** El
     límite por omisión de Blazor es 500 KB y lanza una excepción; con un
     byte de margen, el que rechaza es el servicio, con su mensaje.
   - Vista previa **sobre fondo claro y sobre fondo oscuro**: el mismo logo se
     usa en los dos modos, y un PNG con letra oscura desaparece sobre el menú
     oscuro. Que el usuario lo vea antes de guardar.
   - Botón «Quitar».
   - Texto de ayuda: PNG o WebP con fondo transparente, hasta 1 MB. **No SVG**
     (si alguien lo intenta, el servicio da el mensaje).
3. **En este equipo** (pequeño, al final): modo claro u oscuro con
   `stateService.colorthemeFn("light" | "dark", true)`. Aclarar que solo
   cambia este navegador.

Solo lectura (`!CanEdit`): mostrar lo que hay, sin controles de guardar.

### El logo donde hoy está el de AuraStay

- **`NavMenu.razor`** (`.main-sidebar-header`, cuatro `<img>`) y
  **`MainHeader.razor`** (`.horizontal-logo`, otros cuatro).
  - Leer `BrandingCache.ForAsync(tenant.PropertyId)` con `ITenantContext`.
  - `WideLogoUrl` sustituye a `desktop-logo` y `desktop-dark`;
    `SquareLogoUrl`, a `toggle-logo` y `toggle-dark`.
  - Si es `null`, se queda el SVG de AuraStay. Cada forma va por su lado: un
    negocio puede subir solo la horizontal.
  - Revisar que un logo de proporciones distintas no descuadre la cabecera
    del menú (`max-height`, `object-fit: contain`).
- **Al guardar o quitar un logo**, el menú no se entera solo: recargar con
  `NavigationManager.NavigateTo(NavigationManager.Uri, forceLoad: true)`, o
  avisar «Se verá al recargar». Tú eliges.
- **Pantallas del huésped**, con el mismo `BrandingCache.ForAsync`:
  - **Portal** (`GuestPortal.razor`): `_unit.PropertyId`.
  - **Carta del QR** (`PublicMenuPage.razor`): `view.PropertyId`, que se
    añadió hoy a `PublicMenuView`.
  - En las dos, el logo en la cabecera (si hay) y el `--primary-rgb` en el
    contenedor de la página. Sin sesión, `App.razor` no lo pone.
- **El login se queda con AuraStay:** sin sesión no se sabe de qué negocio es.
  Se decidirá con el análisis del modelo híbrido.

### Al terminar

- **Quitar `<Switcher />`** de `MainLayout.razor` y de `CustomLayout.razor`
  (una línea en cada uno). Nadie podía abrirlo desde que se quitó el engrane,
  y su selector de color ya no se conserva al recargar. Las preferencias las
  aplica `StateService.retrieveFromLocalStorage()` desde los layouts, no el
  panel.
- Textos, etiquetas y avisos en castellano. Ids, clases CSS y claves en
  inglés (`CLAUDE.md`).

### Comprobaciones

- Un color propio se ve en todo el panel tras recargar y en otra sesión; al
  restaurar, vuelve el teal.
- Un amarillo (`#FFD400`) muestra el aviso y la sugerencia.
- Subir un PNG, un JPG y un WebP; intentar un SVG, un PDF renombrado a
  `.png` y uno de más de 1 MB (los tres con mensaje, sin excepción).
- Menú abierto y contraído, modo claro y oscuro, con un logo horizontal
  ancho y con uno casi cuadrado.
- Un usuario sin *Unidades · editar* ve la pantalla en solo lectura.
- Portal y carta del QR con el logo y el color del negocio; el login, igual
  que antes.
- Dev y UAT (http://localhost:5162) tienen bases distintas, así que cada
  ambiente tiene su propia marca. Es lo esperado.

### No tocar

- `BrandingService`, `BrandingCache` y `BrandRules`. Si falta algo, se le
  pide a Claude.
- La restauración del primario en `StateService` se quitó a propósito.
- El modo offline: se retiró y se rehará tras un análisis del usuario.

## Apariencia: encargo de Claude completado · Codex · 5 de diciembre de 2026

El usuario autorizó continuar con el encargo vigente. Se implementó la marca
del negocio usando el backend que Claude dejó preparado; no se modificaron
`BrandingService`, `BrandingCache`, `BrandRules`, las migraciones ni los
endpoints. Offline está retirado y queda fuera de esta tarea.

- **Pantalla `/configuration/appearance`:** política `ViewUnits`, permiso de
  escritura dado por `Branding.CanEdit`, carga con reintento y mensajes de
  error. Selector BlazorColorPicker y hexadecimal, muestra local antes de
  guardar, contraste y tono sugerido sin impedir guardar un color claro.
  Guardar aplica el primario al instante; Restaurar recupera AuraStay.
- **Logos:** tarjetas horizontal y cuadrada, muestras en fondo claro y
  oscuro, selección temporal con Guardar y Cancelar. Se abre el archivo con
  `MaxLogoBytes + 1`, se comprueban tamaño y firma para la vista previa y el
  servicio vuelve a validar al guardar. Mensajes para SVG, archivos
  disfrazados y más de 1 MB. Las acciones se bloquean durante operaciones.
- **Integración:** enlace Apariencia debajo de Usuarios y Roles; logos en
  los cuatro espacios del menú y los cuatro de la cabecera, con respaldo de
  AuraStay independiente por forma. Un aviso explica que esos espacios se
  actualizan al recargar después de guardar o quitar un logo.
- **Huéspedes:** portal y carta leen la caché por propiedad, muestran el
  logo y heredan el primario dentro de su contenedor. La carta conserva SSR
  estático y el portal conserva sus flujos existentes. Login sin cambios.
- **Preferencia local:** modo claro/oscuro en «En este equipo». Retirado
  `<Switcher />` de ambos layouts; se conserva la restauración de preferencias
  de `StateService`. Enlace a Propiedad para la piel del sitio público.

### Validación de esta entrega

- **1512/1512 pruebas aprobadas**, sin advertencias de compilación. Las
  cuatro nuevas verifican HTML de solo lectura para ambas variantes, vista
  previa sin guardado implícito y bloqueo durante una operación. Las pruebas
  SQL del backend de Claude también pasan. LocalDB no inicia dentro del
  sandbox; la corrida final se ejecutó fuera de él.
- **Playwright:** pantalla a 1440/1024/768/390/320 px, sin desbordamiento de
  página; color sin afectar al panel antes de guardar, aviso amarillo y tono
  sugerido, guardado inmediato, recarga, otra pestaña y restauración.
- Subida, guardado y eliminación de PNG, JPG y WebP; rechazo de SVG, PDF
  renombrado y archivo de más de 1 MB; cancelación de una selección antes de
  guardarla. Muestras de ambos fondos y modo claro/oscuro.
- Con marca temporal, carta y portal anónimos mostraron logo y primario del
  negocio; la cabecera de la carta usó el color guardado y el login conservó
  sus imágenes de AuraStay. Se verificaron las rutas de ambas formas en el
  menú y se revisó la presentación en modo oscuro.
- Se restauró el estado de desarrollo: primario de AuraStay y ningún logo
  propio. No se cambiaron reservas, PIN, permisos ni datos de UAT.
- No se recorrió una cuenta de solo lectura ni UAT en el navegador; el
  permiso se comprueba en componentes y en las pruebas SQL existentes.
- Script reproducible de navegador: `%TEMP%/aurastay-appearance-browser.cjs`;
  capturas: `%TEMP%/aurastay-appearance-artifacts`; resultado de pruebas:
  `%TEMP%/aurastay-appearance-tests/appearance-final.trx`.

La aplicación de desarrollo queda abierta en https://localhost:7201 y
http://localhost:5152. No quedan tareas obligatorias de este encargo.

## Centro de Marca V1 · Codex · 5 de diciembre de 2026

Solicitud del usuario: elevar Apariencia con Vyzor, Bootstrap, Remix Icons,
CSS y SVG nativos, sin nuevas librerías. Se conserva la ruta original
`/configuration/appearance` y se añade `/configuracion/apariencia`.

### Lo entregado

- Bloque superior en dos columnas: seis presets de hospitalidad, selector
  nativo y HEX, WCAG contra blanco con aviso y tono sugerido, guardado y
  restauración existentes. Tres radios y tres pares de tipografía de sistema
  cambian las muestras sin añadir fuentes externas ni permitir CSS libre.
- `BrandChannelPreview` es presentacional: Panel Admin, Portal /guest,
  Login dividido con portada y tinte, y ticket de 58/80 mm. Recibe la marca
  temporal y los ajustes locales; los cambios aparecen antes de guardar.
- Kit horizontal/cuadrado con zonas nativas de arrastrar o seleccionar,
  validación de firma y límite de 1 MB, Guardar/Cancelar y Restaurar.
  Se conservan los fondos claro y oscuro y se añade muestra de favicon.
- Monocromático automático mediante CSS de escala de grises y alto
  contraste, sobre papel y placa; opción de PNG específico en memoria.
  Es una muestra visual, no un nuevo archivo de impresión persistido.
- Puntos de contacto con tres pestañas. Portadas: foto de resort existente,
  dos ilustraciones SVG locales de bosque y arquitectura, o imagen propia
  PNG/JPG/WebP hasta 4 MB. Textos, firma, burbujas, directorio, encabezado,
  pie y logo de ticket responden en vivo. El botón de vista previa mueve el
  foco al canal correspondiente. Confirmaciones accesibles tipo toast.
- Preferencia local Claro/Oscuro y enlace a Propiedad conservados.

### Alcance de guardado

**Color y logos horizontal/cuadrado siguen guardándose en SQL con el contrato
existente.** Los nuevos campos están en `BrandStudioDraft`, en memoria de
esta vista, como pidió el usuario. El botón Guardar puntos de contacto
confirma su conservación local mientras se permanece aquí. La interfaz
explica que no publica todavía esos ajustes en login, portal ni tickets;
una recarga reinicia los valores locales. No se tocaron esos canales reales,
los servicios de marca, permisos de servidor, endpoints ni migraciones.

### Comprobación

- **1516/1516 pruebas**, sin advertencias de compilación. Cuatro nuevas
  comprueban ticket sin logo y ancho 58 mm, datos del borrador, burbujas
  neutras/directorio oculto, portada/textos/firma de login y estilo acotado.
  La corrida completa con LocalDB se realizó fuera del sandbox.
- Playwright: presets, WCAG y sugerencia, radio/tipografía, cuatro canales,
  textos y switches de contacto, pie de ticket, anchos, visibilidad del logo,
  confirmación local y salto de foco. Logos temporales reflejados en muestra
  térmica y favicon; PNG monocromático, rechazo de archivo disfrazado y
  portada propia. Recarga reinicia el borrador.
- Revisado en 1440/1024/768/390/320 px y oscuro a 390 px. Sin desbordamiento
  de página ni recorte en los controles del bloque principal. A 320 px las
  cuatro pestañas superiores forman dos filas; las operativas permiten
  desplazamiento horizontal. Sin errores JavaScript.
- Guardado real del color con confirmación y restauración del color original
  de la propiedad. No se guardaron logos de prueba ni se cambiaron reservas,
  PIN, perfiles, UAT o configuración de Offline.
- Script: `%TEMP%/aurastay-brand-studio-browser.cjs`; capturas:
  `%TEMP%/aurastay-brand-studio-artifacts`; pruebas:
  `%TEMP%/aurastay-brand-studio-tests/brand-studio-final.trx`.

Aplicación abierta para revisión en https://localhost:7201 y
http://localhost:5152/configuracion/apariencia.

## Entrega para Claude · mañana, 6 de diciembre de 2026

Actualización solicitada por el usuario al cerrar la sesión. Este apartado
enumera el trabajo de integración siguiente; **no significa que ya esté
implementado ni que la V1 tuviera que guardarlo en SQL**. El alcance pedido
para los bloques nuevos fue estado local reactivo.

### Punto de partida y qué no rehacer

- Backend de marca de Claude y primera conexión de Codex: commit `f6c9a74`.
  Centro de Marca V1: commit `d0f3ec2`. Ambos están en `develop`, locales;
  Codex no hizo push.
- Color principal, logo horizontal y logo cuadrado **ya leen y escriben
  SQL** con `BrandingService`, permisos y bitácora. `BrandingCache` ya se usa
  en el panel, portal y carta del QR. Conservar ese trabajo y el aislamiento
  por propiedad.
- WCAG con tono sugerido y vistas de logos en fondo claro/oscuro están
  terminados. El aviso de contraste no impide guardar la marca elegida.
- Los controles nuevos están en `BrandStudioDraft.cs`; la página y sus
  manejadores, en `Appearance.razor` y `Appearance.razor.cs`; las muestras,
  en `BrandChannelPreview.razor`. Todo bajo
  `Features/Configuration/Appearance/`.
- **`SaveTouchpoints()` hoy solo muestra una confirmación.** No llama al
  servidor ni crea una copia persistida: los valores permanecen en `_draft`
  durante la vida de la vista. Recargar los reinicia. Las portadas propias
  y el PNG monocromático son vistas previas como URL de datos en memoria.

### 1. Claude: persistencia de los ajustes nuevos

Revisar primero `staydatabase.md` y reutilizar los datos de Propiedad que ya
existan. Definir la lectura/escritura por propiedad, sus modelos de vista y
las migraciones que sí hagan falta. Inventario exacto del borrador:

| Bloque | Miembros actuales | Valores iniciales / límites de la UI |
|---|---|---|
| Estilo | `Radius`, `Typography` | 8 px; solo 2/8/14. Tipografía `modern`, `editorial`, `geometric`; sin CSS ni fuentes libres |
| Login | `Cover`, `WelcomeTitle`, `WelcomeSubtitle`, `ShowSignature` | Portada resort preinstalada; titular 120 caracteres, subtítulo 180; firma activa |
| Portal | `PortalWelcome`, `NeutralBubbles`, `ShowExtensions` | Mensaje hasta 220 caracteres; burbuja con primario; directorio visible |
| Ticket | `BusinessName`, `BusinessContact`, `TicketFooter`, `PrintLogo` | Nombre 80, dirección/teléfono 140, pie 240 caracteres; logo activo |
| Monocromático | `AutoMonochrome`, `MonochromeLogo` | Automático activo; versión específica PNG, hasta 1 MB |
| Ancho de muestra | `TicketWidth` | 80 mm; selector 58/80. Resolver si el ancho real corresponde a propiedad, equipo o impresora antes de persistirlo |

- Los textos completos por defecto están en `BrandStudioDraft`. «Mi
  alojamiento» y el teléfono `000…` son **ejemplos de la muestra**, no datos
  para sembrar en la propiedad. Usar los datos comerciales reales cuando
  corresponda y respetar los textos que configure el negocio.
- Reutilizar el permiso de **Unidades · editar**, validación en servidor,
  auditoría e invalidación de caché. El estado de solo lectura de la pantalla
  ya existe; no basar la autorización en él.
- Validar opciones, longitudes, firma y tamaño en el servidor. La portada
  propia admite hoy PNG/JPG/WebP hasta 4 MB en la UI; las portadas
  preinstaladas deben identificarse por claves permitidas. El PNG propio de
  monocromático no admite SVG. Conservar bytes y metadatos siguiendo el
  patrón de logos; no convertir las URL de datos del borrador en el modelo
  permanente ni aceptar rutas o direcciones arbitrarias como configuración.
- Acordar con Codex la superficie de lectura/guardado, las operaciones para
  portada y monocromático, sus errores en castellano y los valores de respaldo
  antes de cambiar los bindings. Preservar las operaciones existentes de
  color y logos; no reemplazarlas por un guardado parcial que borre datos.

### 2. Claude: decisiones e integración en los canales reales

1. **Login:** sigue siendo global y conserva AuraStay. Antes de aplicar una
   marca sin sesión, resolver cómo se identifica la propiedad (por ejemplo,
   instalación o dirección del negocio). No usar la última propiedad vista
   por otra sesión ni cambiar todos los logins con la marca de una sola.
   Conservar SSR estático, POST, antiforgery y cookie de autenticación.
2. **Portal:** aplicar bienvenida, opción de burbuja y directorio desde la
   propiedad de la unidad resuelta. El color/logo básicos ya están
   conectados. El switch del directorio solo controla su presentación; no
   inventar extensiones ni alterar PIN, reservas, pedidos o chat.
3. **Tickets:** localizar los generadores reales de comprobantes de
   servicios, pagos y caja. Aplicar encabezado y pie configurados, logo y
   ancho donde corresponda, manteniendo importes, folios, datos fiscales y
   tamaños de impresión correctos. La tarjeta de V1 es una miniatura de
   ejemplo, no una plantilla ya conectada a esos generadores.
4. **Monocromático y placas:** la conversión actual es un filtro CSS en la
   muestra. Si la impresión o exportación requiere un archivo real, definir
   su generación, sustitución e invalidación al cambiar el logo horizontal.
   Conectar el PNG específico cuando se elija. Las placas QR/NFC reales y
   su contenido no se modificaron en esta sesión.
5. **Radio, tipografía y favicon:** definir y exponer el alcance por canal
   para aplicar únicamente las opciones aprobadas. La tipografía de la V1
   usa fuentes de sistema; no cargar fuentes externas. El favicon actual
   solo es una muestra dentro de la tarjeta: el icono real del navegador
   todavía no se personaliza. La piel del sitio público y el vocabulario
   siguen perteneciendo a Propiedad.

### 3. Después del backend: conexión de Codex

> **El backend ya está (6 de diciembre).** La lista vigente es «Tareas de
> Codex · desde el 6 de diciembre», al final.

- Sustituir los valores iniciales locales por la lectura real y conectar
  Guardar puntos de contacto, portada y PNG específico al contrato acordado.
- Mantener el borrador reactivo antes de guardar; conservarlo si el servidor
  rechaza un cambio. Mostrar confirmación de persistencia solo después de
  una respuesta satisfactoria y retirar los avisos «en memoria» únicamente
  de lo que de verdad se haya conectado.
- Conservar permisos, bloqueo de acciones simultáneas, vista previa antes
  de guardar, validación WCAG, accesibilidad, modo oscuro y adaptación móvil.

### Criterio de cierre de esa integración

- Guardar, recargar y abrir otra sesión conservan los ajustes correctos de
  cada propiedad; dev y UAT permanecen separados.
- Un perfil sin edición consulta sin poder cambiar; la validación del
  servidor rechaza opciones, textos y archivos inválidos sin cambios parciales.
- Login resuelve la propiedad sin sesión de forma inequívoca o conserva el
  respaldo de AuraStay; portal y comprobantes toman la propiedad correcta.
- Ticket real comprobado en 58 y 80 mm, sin recortes y con el logo/pie
  configurados. Comprobar también quitar y restaurar portada y logos.
- Pruebas de SQL/servicio y recorridos de navegador, incluyendo UAT y una
  cuenta de solo lectura, que no se recorrieron en la entrega de hoy.

### Cierre de Codex de hoy

**No queda pendiente obligatorio del frontend V1 autorizado.** El siguiente
trabajo es la integración descrita arriba, comenzando por backend y las
decisiones de identificación de propiedad en login e impresión. **Offline
no se retoma:** fue retirado y está fuera de este encargo.

Última comprobación ejecutada: **1516/1516 pruebas aprobadas**, compilación
sin advertencias y recorrido de navegador descrito en el cierre del Centro
de Marca. Esta actualización solo cambia documentación; no se repitieron
pruebas. `debug.log` sigue sin seguimiento y fuera de los commits.

---

## Todo personalizable · reparto para el 6 de diciembre de 2026

Decisión del usuario al cerrar el día: **«todo debe de ser personalizado»**.
Lo que pide backend lo hace Claude; lo que no, es de Codex y está aquí. El
reparto completo está en la bitácora, apartado 71.4.

Con esa decisión:

- **Todos los ajustes del Centro de Marca se guardan por negocio:** ninguno
  se queda en `BrandStudioDraft` en memoria.
- **El ancho del ticket es del negocio**, 80 mm por omisión.
- **Los QR se personalizan por negocio en Apariencia** y valen para todos los
  canales.

### Codex, ya (no esperan a Claude)

1. **Quitar el alias `/configuracion/apariencia`** de `Appearance.razor`.
   `CLAUDE.md` pide las rutas en inglés; queda
   `/configuration/appearance`. Revisar que nada enlace al alias.
2. ~~El logo del negocio en el encabezado de las etiquetas~~ **Retirada.**
   - El usuario lo aclaró: los «logotipos para las etiquetas» son **el logo
     dentro del QR, en el centro, con el patrón alrededor**. No es un logo en
     el encabezado.
   - Eso lo genera Claude en el servidor (ver abajo, y la bitácora, 71.5).
   - **No tocar las etiquetas ni sus QR** hasta que Claude avise.
3. **Recorrer Apariencia en UAT** (http://localhost:5162) **y con una cuenta
   de solo lectura** (sin *Unidades · editar*): se ve todo, no se guarda
   nada, sin errores en la consola.

### Codex, después del contrato de Claude

> **Sustituido el 6 de diciembre** por «Tareas de Codex · desde el 6 de
> diciembre», más abajo. Se deja como historial del criterio del usuario.

Claude avisa aquí cuando esté cada pieza, con sus modelos y sus errores en
castellano. Hasta entonces, no cambiar los bindings del borrador.

**Criterio del usuario · 6 de diciembre:** usar una librería para generar
los QR, con una presentación cuidada y sencilla. Reutilizar **QRCoder**,
ya instalado en `AuraStay.Web`; no dibujar patrones de ejemplo ni crear
un generador manual. No se pide un QR con personalización extrema: debe
codificar la información real y escanear con facilidad. Conservar el
margen blanco y el contraste; el marco y el texto van fuera del patrón.
El logo central solicitado antes corresponde al generador compartido de
Claude. La librería genera el código; Codex cuida su presentación al
integrar la entrega, sin deformarlo ni reducirlo para acomodar adornos.

- **Centro de Marca:**
  - leer y guardar los ajustes reales: estilo, login, portal, ticket y
    monocromático;
  - subir la portada propia y el PNG monocromático;
  - retirar los avisos «en memoria» solo de lo que ya esté conectado.
- **Un bloque nuevo, «Códigos QR», en el Centro de Marca**, con vista previa.
  Ajustes: color de marca sí/no, logo al centro sí/no, marco con texto (por
  ejemplo «Escanea para ver la carta»).
  - La vista previa usa el QR que genera el servidor, no uno dibujado en el
    navegador: así lo que se ve es lo que escanea.
- **Mostrar el QR que genera el servidor, con el logo del negocio en el
  centro**, en el modal de la carta, en las placas de Dispositivos y en las
  dos etiquetas térmicas (objetos perdidos y guardaequipaje).
  - Ahí van también el marco y el texto.
  - Que el QR conserve su tamaño en 58 y 80 mm: si se encoge para que quepa
    el texto, el logo del centro hace que deje de escanear.
- **Radio y tipografía:** que los estilos usen las variables CSS que pondrá
  `App.razor`.
- **Portal:** bienvenida, burbuja neutra y directorio desde los datos
  reales.
- **Login:** portada, titular, subtítulo y firma, cuando Claude resuelva de
  qué negocio es una página sin sesión.
- **Tickets reales:** encabezado, pie, logo y ancho, en los generadores que
  Claude localice, sin mover importes, folios ni datos fiscales.

### Claude (para que se sepa qué no tocar)

- Guardar todos los ajustes por negocio, con validación, permisos, bitácora y
  caché.
- **La pieza única de QR con marca** sobre QRCoder:
  - corrección H, color solo si contrasta, logo al centro y zona de
    silencio;
  - sustituye a `MenuQr`, a las placas de `HardwareService`, a `PropertyQr`
    (QR hecho a mano con corrección L, que no admite logo) y al patrón de
    `TicketModal`.
  - **Ojo, el de `TicketModal` hoy no es un QR real:** es un patrón aleatorio
    sacado del folio, y no escanea.
- Favicon por negocio y la emisión de radio y tipografía en `App.razor`.
- La identificación del negocio en el login sin sesión.

---

## Lo que ya hizo Claude · 6 de diciembre de 2026

Todos los pendientes de backend del reparto (71.4) están hechos: 1539/1539
pruebas y 0 warnings. Detalle en la bitácora, apartado 72.

| # del reparto | Hecho |
|---|---|
| 1 y 2 | Todos los ajustes del Centro de Marca, ancho del ticket incluido, en `core.PropertyBrandSettings`. Portada propia (4 MB) y monocromático (PNG) en `core.PropertyLogos`. Validación en el servidor, *Unidades · editar*, bitácora y caché |
| 3 | Los datos del portal y de los tickets, en `BrandSnapshot`. Los generadores de tickets están localizados (tarea 7 de abajo) |
| 4 | Login sin sesión: la marca de la única propiedad activa de la instalación. Con dos o más, AuraStay |
| 5 | Monocromático sin archivo generado: filtro a una tinta dentro del QR, o el PNG propio si se sube |
| 6 | `App.razor` declara `--brand-radius`, `--brand-font-heading` y `--brand-font-body`. Favicon = logo cuadrado |
| 9 y 10 | Una sola pieza de QR (`BrandQr` y `BrandQrService`, sobre QRCoder): logo cuadrado al centro, corrección H, color solo si contrasta. Sustituye los **cinco** generadores, también el de `CareTicket` |
| — | El QR del guardaequipaje (`TicketModal`) ya es real y escanea; se quitó su aviso |
| — | Las placas de la carta van a `/menu/{id}` y no a `/r/...` |

**Lo que Claude ya tocó en pantallas, solo para cambiar el QR (no hace falta
rehacerlo):**

- `MenuQrModal`: QR de la marca y «Descargar SVG».
- `HardwareExportModal`: arte con el nombre del negocio.
- `PropertyLabel`, `TicketModal` y `CareTicket`: `<BrandQrCode>` en lugar del
  `<svg>` a mano.
- `DeviceRegistry`: valida con `BrandQrService.Check`.

**Siguen tuyos (de Codex) y no se tocaron:** el retiro del alias
`/configuracion/apariencia` y tu nota del recorrido en UAT, que están sin
commit en el árbol.

## Tareas de Codex · desde el 6 de diciembre de 2026

En este orden. El cómo de cada una está en el contrato de abajo.

1. **Conectar el Centro de Marca.**
   - `GetStudioAsync()` al cargar y `SaveStudioAsync(...)` en «Guardar puntos
     de contacto» (y en estilo).
   - Mapear `BrandStudioDraft` con la tabla de equivalencias.
   - Conservar el borrador si el servidor rechaza, y confirmar solo con
     respuesta buena.
   - Retirar los avisos «en memoria».
2. **Portada propia y monocromático, subidos de verdad.**
   - `UploadLogoAsync(LogoVariant.Cover / Monochrome, …)` y
     `RemoveLogoAsync`, en lugar de las URL de datos.
   - Recargar con `GetStudioAsync()` después de cada subida.
3. **Bloque nuevo «Códigos QR» en Apariencia.**
   - Ajustes: color de marca sí/no (`QrUseBrandColor`), logo al centro sí/no
     (`QrShowLogo`) y texto del marco (`QrFrameText`, 40 caracteres).
   - Vista previa armada con `BrandQr.Svg(...)`, para que enseñe lo que aún
     no se guarda.
4. **El marco con el texto alrededor de cada QR**, fuera del SVG y sin
   encogerlo:
   - el modal de la carta;
   - el arte de placas y tags;
   - la etiqueta de objetos perdidos y el ticket de guardaequipaje.
5. **Radio y tipografía en los estilos:** usar `var(--brand-radius)`,
   `var(--brand-font-heading)` y `var(--brand-font-body)` donde se decida.
   Hoy están declaradas y no cambian nada.
6. **Portal del huésped:** bienvenida, burbuja neutra y directorio, desde
   `BrandSnapshot.Settings`. Sin tocar PIN, pedidos ni chat.
7. **Tickets con la marca:** nombre (`TicketBusinessName`), contacto, pie y
   logo, en:
   - `CareTicket` y `CashCutTicketModal` (los dos con «AuraStay» fijo arriba);
   - `TicketModal` y `PropertyLabel`;
   - el recibo de `PaymentDetailModal`.
   - El conmutador 58 | 80 arranca en `Settings.TicketWidthMm`.
   - Sin mover importes, folios ni datos fiscales.
8. **Login:** portada, titular, subtítulo y firma desde
   `BrandingCache.InstallationPropertyAsync()` y luego `ForAsync(id)`.
   - Con `null`, los de AuraStay.
   - Conservar SSR estático, POST y antiforgery.
9. **`PlateEditor.razor`:** cambiar el marcador de posición
   «/r/brasa-y-mar/carta», que enseña una ruta que no existe, por algo como
   «/menu/… o /guest/suite-aura».
10. **Recorridos antes de entregar:**
    - guardar, recargar y abrir otra sesión, en dev y en UAT;
    - una cuenta sin *Unidades · editar* (sigue pendiente de tu recorrido de
      hoy);
    - **escanear los QR con cámara de Android y de iPhone**, en pantalla e
      impresos en térmica de 58 y 80 mm. Las pruebas los leen con ZXing, pero
      falta el lector de verdad.

**Fuera de esta entrega:** offline (se rehará tras el análisis del usuario) y
la placa del lobby `/guest/agenda`, que espera una decisión del usuario sobre a
dónde lleva la agenda.

## Contrato de Claude · Centro de Marca y QR · 6 de diciembre de 2026

**Ya se pueden cambiar los bindings del Centro de Marca.** El backend está en
SQL, con migración `AddBrandStudio` aplicada en dev y en UAT. Detalle en la
bitácora, apartado 72.

### Leer y guardar los ajustes

En `BrandingService` (ya inyectado en Apariencia como `Store`):

| Operación | Qué hace |
|---|---|
| `GetAsync()` | Igual que antes: color, logo horizontal y cuadrado, `CanEdit` |
| `GetStudioAsync()` → `BrandStudio` | `Settings`, `PropertyName`, `Monochrome` y `Cover` (`LogoInfo?`), `UpdatedAtUtc` (nulo = nunca guardado), `CanEdit` |
| `SaveStudioAsync(BrandStudioSettings)` → `string?` | Guarda **todo** de una vez. `null` = bien; si no, el error en castellano y no se guarda nada. No toca color ni logos |
| `UploadLogoAsync(variant, stream)` | Ahora también `LogoVariant.Monochrome` (solo PNG, 1 MB) y `LogoVariant.Cover` (PNG/JPG/WebP, 4 MB) |
| `RemoveLogoAsync(variant)` | Igual, para las cuatro formas |

- **`BrandStudioSettings`** (en `Models/BrandingViews.cs`) es un `record`:
  editar con `with { ... }`.
- **Equivalencias con `BrandStudioDraft`:**
  - `Typography`, `Radius` y `TicketWidth` son iguales; en el record, el ancho
    se llama `TicketWidthMm`.
  - `Cover` deja de ser una URL: es una **clave**, `resort`, `forest`,
    `boutique` o `custom`. Las URL de las preinstaladas están en
    `BrandDefaults.Covers`.
  - Login: `WelcomeTitle`/`WelcomeSubtitle` → `LoginTitle`/`LoginSubtitle`;
    `ShowSignature` → `LoginShowSignature`.
  - Portal: `NeutralBubbles` → `PortalNeutralBubbles`; `ShowExtensions` →
    `PortalShowDirectory`.
  - Ticket: `BusinessName` → `TicketBusinessName` (**vacío = el nombre de la
    propiedad**, ya no «Mi alojamiento»); `BusinessContact` → `TicketContact`;
    `PrintLogo` → `TicketPrintLogo`.
  - `MonochromeLogo` (la URL de datos) desaparece: se sube con
    `UploadLogoAsync(LogoVariant.Monochrome, …)` y se ve en
    `studio.Monochrome.Url`.
  - **Nuevos, para el bloque «Códigos QR»:** `QrUseBrandColor`, `QrShowLogo` y
    `QrFrameText` (hasta 40 caracteres).
- **Límites** en `BrandDefaults` (`TitleMax`, `SubtitleMax`,
  `PortalWelcomeMax`, `BusinessNameMax`, `ContactMax`, `FooterMax`,
  `QrFrameTextMax`, `MaxCoverBytes`), para los `maxlength`.
- **Por omisión**, `BrandDefaults.Settings`. Ya no lleva datos de ejemplo
  impresos: el contacto va vacío y el pie es «¡Gracias por su estancia!».
- **Comportamiento a reflejar en la pantalla:**
  - subir la portada la deja elegida (`LoginCover = custom`) y quitarla vuelve
    a `resort`;
  - subir el monocromático apaga `AutoMonochrome`, y quitarlo lo enciende;
  - guardar `custom` sin portada, o `AutoMonochrome = false` sin PNG, devuelve
    error.
  - Recargar con `GetStudioAsync()` después de cada subida.
- **Errores** que puede devolver `SaveStudioAsync` (castellano, listos para
  `_error`): radio, tipografía, portada no válida, «Sube primero la portada
  propia.», ancho, «Sube primero la versión monocromática…», textos de más y
  caracteres que no se imprimen. Sin permiso, `BrandingService.NoEditMessage`.

### Lo que ya pinta el servidor

- **`App.razor`** declara en el `<html>` `--brand-radius` (px),
  `--brand-font-heading` y `--brand-font-body`. **Falta que los estilos los
  usen** (`border-radius: var(--brand-radius)`, etc.), en los sitios que se
  decidan. Hoy no cambian nada a la vista.
- **Favicon:** el logo cuadrado del negocio, si lo hay.
- **Login sin sesión:** si la instalación tiene una sola propiedad activa,
  `App.razor` ya toma su marca (color y variables). Para la portada, el
  titular, el subtítulo y la firma del login, leer
  `BrandingCache.InstallationPropertyAsync()` y luego `ForAsync(id)`. El
  `BrandSnapshot` trae `LoginCoverUrl` y `Settings.LoginTitle`/…; con `null`,
  `BrandSnapshot.None`, que son los de AuraStay. **Conservar SSR estático,
  POST y antiforgery.**
- **`BrandSnapshot`** (lo que dan `BrandingCache.ForAsync` y las páginas que ya
  lo usan) lleva:
  - `Settings`, `TicketBusinessName` y `LoginCoverUrl`;
  - `FaviconUrl`, `ThermalLogoUrl` y `ThermalLogoNeedsFilter`;
  - `CssVariables`.
  - Portal: `Settings.PortalWelcome`, `PortalNeutralBubbles` y
    `PortalShowDirectory`.

### Los QR

- **Todos salen de `BrandQrService`** (pantalla, térmica o grabado). Ya están
  conectados:
  - la carta (`MenuQrModal`): ahora descarga **SVG**, no PNG, porque es lo que
    lleva el logo dentro;
  - placas y tags (`HardwareExportModal`), con el nombre del negocio arriba;
  - objetos perdidos (`PropertyLabel`), guardaequipaje (`TicketModal`, ya es
    un QR real con el folio y sin el aviso) y servicios (`CareTicket`).
- **Para mostrar uno nuevo:**
  `<BrandQrCode Payload="…" Medium="QrMedium.Thermal" AriaLabel="…" Class="…" />`,
  en `Features/Configuration/Appearance`.
  - El SVG ocupa su contenedor: el tamaño lo pone la clase.
  - **No bajar de 30 mm en térmica ni recortar la zona blanca.**
- **El marco y el texto (`QrFrameText`) van fuera del SVG**, en el HTML de
  cada etiqueta, sin encoger el QR.
- **Vista previa del bloque «Códigos QR»:** la marca se cachea 5 minutos.
  Para que la vista previa refleje lo que aún no se guardó, armarla con
  `BrandQr.Svg(payload, BrandQr.ModuleColor(color, usarColor, QrMedium.Screen), logo, false, aria)`.
  Lo que se guarda lo aplica `BrandQrService` en todos los canales.

### Pendiente de pantalla que vi al pasar

- `PlateEditor.razor`: el marcador de posición «/r/brasa-y-mar/carta» enseña
  una ruta que no existe. Las cartas son `/menu/{id}`.
- Tickets que usarán encabezado, pie, logo y ancho del negocio:
  - `CareTicket` y `CashCutTicketModal` (los dos con «AuraStay» fijo arriba);
  - `TicketModal` y `PropertyLabel`;
  - el recibo de `PaymentDetailModal`.
  - El conmutador 58 | 80 de cada uno debería arrancar en
    `Settings.TicketWidthMm`.
- **Escanear con cámara real** (Android e iPhone), en pantalla e impreso en
  58 y 80 mm, una vez conectado: las pruebas lo leen con ZXing, pero falta el
  lector de verdad.

## Integración de Codex · cierre del 6 de diciembre de 2026

Atendidas las tareas 1 a 9 del contrato nuevo de Claude. Se conservaron sus
generadores de QRCoder y las operaciones existentes de color y logos.

- **Centro de Marca:** `GetStudioAsync` al cargar y `SaveStudioAsync` para
  estilo, puntos de contacto y QR. `BrandStudioDraft` convierte todas las
  opciones del contrato, separando la clave de portada de su URL. El nombre
  comercial vacío usa el nombre real de la propiedad; no se imprimen datos
  de ejemplo. Un rechazo conserva el borrador y no muestra confirmación.
- **Archivos:** portada y PNG monocromático se suben y retiran en SQL. Cada
  operación relee el estudio y actualiza únicamente la selección de esa
  imagen, conservando los demás cambios sin guardar. La interfaz aclara que
  las imágenes se guardan al subirlas. Puede volver a elegirse una portada
  propia guardada después de probar una preinstalada.
- **QR:** bloque con color, logo central y texto de hasta 40 caracteres;
  muestra escaneable generada por `BrandQr.Svg`, con contenido explícito
  `AURASTAY-QR`. El marco y su texto quedan fuera del SVG en carta, etiquetas
  y servicios; el arte descargable de placas/tags incluye también el texto.
  Se mantienen las dimensiones del QR. Presentación sencilla, sin un segundo
  generador ni patrones decorativos.
- **Canales:** variables de radio y fuentes en panel, login, portal y carta
  pública. Portal toma bienvenida, burbuja y visibilidad del directorio de
  su propiedad. Login resuelve la propiedad de la instalación con el contrato
  de Claude y aplica portada, textos, firma, nombre y logo, manteniendo SSR,
  los formularios POST y antiforgery. Con resolución ambigua conserva AuraStay.
- **Comprobantes:** las páginas pasan `BrandSnapshot` a los componentes;
  encabezado y pie compartidos no consultan datos. Nombre/contacto, logo
  térmico y pie en `CareTicket`, `CashCutTicketModal`, `TicketModal`,
  `PropertyLabel` y `PaymentDetailModal`. Los selectores arrancan con el ancho
  del negocio; el recibo de pagos usa ese ancho al imprimir. No se cambiaron
  cálculos, folios ni datos fiscales. Corregido el placeholder de `PlateEditor`.
- **Accesibilidad:** los estados `aria-pressed` y `aria-selected` de los
  controles de marca y anchos emiten `true`/`false` como texto, evitando el
  atributo booleano vacío que producía Razor.

### Validación realizada

- **1543/1543 pruebas**, sin errores de compilación ni advertencias. Cuatro
  pruebas nuevas comprueban la conversión completa del borrador, el respaldo
  del nombre comercial, el PNG térmico elegido y el texto fuera del QR.
  La prueba de la vista previa también comprueba el estado ARIA explícito.
- **Dev y UAT:** guardar, recargar y abrir una segunda sesión conserva los
  ajustes; login anónimo de UAT toma el titular guardado. Se restauraron los
  valores originales de ambos negocios al terminar. Revisión a 1440, 768,
  390 y 320 px; sin desbordamiento de página ni errores de consola/JavaScript.
- **Solo lectura:** recorrido autenticado con permiso de consulta de Unidades
  y sin edición. Todos los campos y guardados bloqueados, pestañas y muestra
  de QR visibles. Se usó una cuenta en una base de pruebas temporal y se borró
  la base completa al terminar; no se cambiaron perfiles de dev/UAT.
- **Archivos en esa misma base aislada:** rechazo de PNG falso, subida y
  recarga de portada y monocromático, conservación del borrador durante la
  subida, retirada y retorno a las selecciones de respaldo.
- **Comprobantes en navegador:** marca y pie en objetos perdidos,
  guardaequipaje y pagos. Ambas etiquetas revisadas en 58/80 mm sin recorte
  interno y con QR de al menos 30 mm; capturas inspeccionadas. El recorrido
  no equivale a una prueba física de impresora o teléfono.

Scripts y evidencia en `%TEMP%`: `aurastay-brand-persistence.cjs`,
`aurastay-brand-browser-host/`, `aurastay-brand-reader.cjs`,
`aurastay-brand-connected-*.png`, `aurastay-brand-reader-mobile.png` y
`aurastay-brand-{lost,storage}-{58,80}.png`.

**Pendiente externo de la tarea 10:** escanear con cámaras Android y iPhone
los QR reales, en pantalla e impresos en térmica de 58 y 80 mm. Las pruebas
con ZXing de Claude pasan; no se afirma haber usado cámaras o impresoras
físicas. Offline y la decisión de `/guest/agenda` siguen fuera del encargo.

## Revisión de identificadores · Codex · 6 de diciembre de 2026

Revisados los nombres de métodos, funciones, clases y pruebas en C#, Razor
y JavaScript. Renombrados 10 métodos auxiliares y 3 clases de soporte que
seguían en castellano, con sus referencias, en cinco archivos de pruebas
de Reservas y autenticación. También se tradujeron los identificadores
asociados encontrados en esos cambios; comentarios y textos siguen en
castellano. No se encontraron otros nombres de métodos o clases en español.

Compilación correcta y **1543/1543 pruebas aprobadas**, sin omisiones.

## Documentación funcional y revisión de UAT · 6 de diciembre de 2026

Consolidados 27 documentos de módulos en [docs/modules](docs/modules/README.md),
con funcionalidad, rutas, reglas, casos de uso, preparación de dev/UAT y
referencias de pruebas. El índice incluye CMS como pendiente, sin atribuirle
una pantalla funcional. README actualizado para distinguir la arquitectura
vigente de las primeras maquetas históricas.

La [guía de ambientes](docs/environments.md) reúne configuración, aislamiento,
migraciones, SQL temporal de pruebas y los pasos que deberá seguir el futuro
CI/CD. Todavía no se crea un workflow YAML. Esta entrega es documental;
mantiene el código validado en v0.1.0 y se etiqueta como v0.1.1.

Consultados los historiales de ambas bases: dev y UAT tienen como última
migración `20261206160807_AddBrandStudio`. Ambos servidores estaban apagados;
se levantó UAT con el perfil `uat` y el binario Debug ya validado. Login,
JavaScript de Blazor y CSS responden HTTP 200 en localhost:5162. UAT quedó
levantado y dev permaneció apagado. No se repitió el recorrido autenticado
completo ni la suite por estos cambios de documentación; la validación de
código anterior sigue siendo 1543/1543. La aceptación física de QR e
impresoras sigue pendiente.

## Calendario de Nueva reserva · Codex · 7 de diciembre de 2026

En Reservaciones, el calendario del modal Nueva reserva muestra únicamente
puntos de colores bajo las fechas con noches reservadas: amarillo para
pendientes, verde para confirmadas y azul para huéspedes en casa. Sin unidad
seleccionada considera todas; al elegirla, filtra sus reservas. No incluye el
día de salida, cancelaciones ni reservas finalizadas. La consulta es
independiente de los filtros de la tabla y se actualiza al abrir y crear.

Compilación completa en una salida temporal: 0 errores y 0 advertencias.
Recorrido autenticado en una copia temporal con la base UAT, sin crear ni
modificar reservas: apertura del modal y selección de unidad correctas.
UAT no tenía reservas para el mes visible; con fechas controladas únicamente
en el navegador se comprobaron puntos de los tres estados, noches solapadas,
exclusión de salida y navegación entre meses, sin errores JavaScript.
Evidencia reproducible en `%TEMP%/aurastay-booking-calendar.cjs`.

## Cancelación y duración de avisos · Codex · 7 de diciembre de 2026

Corregido el detalle de Reservaciones: una reserva cancelada muestra los
botones de pago y WhatsApp deshabilitados, sin enlace externo. Si el formulario
de cobro estaba abierto, se descarta al recibir la cancelación y sus handlers
no permiten abrirlo ni enviarlo. Antes de solicitar el registro de pago, la
página relee la reserva para detectar una cancelación posterior a la apertura.

Los avisos de acciones de la página duran siete segundos, reiniciados por cada
mensaje nuevo, con cierre manual y cancelación del temporizador al salir.
La confirmación de alta del modal también desaparece a los siete segundos.
Los errores de alta y avisos de cotización conservan su tratamiento.

Validación: compilación mediante la ejecución de pruebas, sin advertencias;
10/10 pruebas aprobadas entre `BookingDetailPanelTests` y `DebouncerTests`.
Incluye el cambio a cancelada con formulario abierto y bloqueo de su envío.
No se registraron pagos ni cancelaciones en dev/UAT para estas comprobaciones.

## Cancelación con motivo y afirmación · Codex · 7 de diciembre de 2026

Cancelar desde la tabla o el detalle de Reservaciones abre un diálogo con
motivo obligatorio (300 caracteres como máximo), casilla «Confirmo que deseo
cancelar esta reserva» y botón «Confirmar cancelación». Volver o cerrar no
ejecuta cambios. La misma protección se aplica al detalle de Disponibilidad.
Ante un error, se conserva el texto y la confirmación para corregir o reintentar.

El servicio también exige el motivo y lo guarda en la columna existente
`core.BookingStatusHistory.Reason`, junto con el usuario y la fecha del cambio;
no requiere migración. Las otras transiciones conservan su comportamiento.

Compilación sin advertencias y 41/41 pruebas relacionadas aprobadas: 34 del
diálogo, detalle y disponibilidad, y 7 de reservas sobre SQL temporal. Incluyen
rechazo de cancelación sin justificación o con más de 300 caracteres, y
persistencia del motivo y usuario. La base temporal se eliminó al terminar;
no se cancelaron reservas de dev/UAT para validar este cambio.

## Formato del importe en Registrar pago · Codex · 7 de diciembre de 2026

Corregido el importe del formulario de pago del detalle de Reservaciones:
`CurrencyInput` sustituye al campo numérico nativo y presenta `3500` como
`$3,500.00` al confirmar el cambio al salir del campo. Conserva centavos y el
valor decimal utilizado para registrar el pago; mantiene la validación del
formulario. Los formatos ambiguos o inválidos no se convierten en otro importe.

Compilación sin advertencias y 15/15 pruebas relacionadas aprobadas entre
`CurrencyInputTests` y `BookingDetailPanelTests`, incluida edición repetida,
centavos, rechazo de formatos ambiguos y bloqueo del pago en canceladas.
No se registraron pagos en dev/UAT para esta validación.

## Bloqueo de negativos en el importe · Codex · 7 de diciembre de 2026

Además del rechazo al validar, `CurrencyInput` bloquea ahora el signo negativo
al teclear y rechaza el pegado o arrastre de importes negativos completos.
No transforma `-220` en `220`. La protección de respaldo en `input` restaura
el último texto permitido si un mecanismo de entrada introduce el negativo.

Compilación sin advertencias y 19/19 pruebas relacionadas aprobadas.
Comprobación adicional en Chromium del módulo real: signo al teclear, cuatro
variantes negativas al pegar, restauración ante un evento `input` y
conservación de importes positivos con centavos. Script reproducible en
`%TEMP%/aurastay-currency-negative.cjs`. No se registraron pagos.

## Cobro obligatorio para entrada y salida · Codex · 7 de diciembre de 2026

El check-in exige un pago registrado mayor que cero (admite pago parcial);
el check-out exige saldo liquidado, incluidos servicios cargados al folio.
Confirmar una reserva no implica cobrar. Recepción recibe y registra el pago;
las transiciones no ejecutan cobros automáticos.

`BookingPaymentRules` centraliza la regla. Detalle y tabla deshabilitan las
acciones bloqueadas y explican cómo resolverlas; el servicio SQL y el mock
también rechazan intentos directos. El servicio relee importes y versión de la
reserva antes de validar, para considerar pagos o cargos de otra sesión.
Los rechazos no cambian estado, historial ni acceso al portal.

Compilación sin advertencias y 64/64 pruebas relacionadas aprobadas: 56 de
reglas, detalle, cancelación, mock y disponibilidad, más 8 en SQL temporal.
Se comprobó que un cargo nuevo vuelve a bloquear la salida hasta liquidarlo
y que pagos desde otra sesión habilitan la operación correcta. La base temporal
se eliminó al terminar; no se alteraron reservas, pagos ni estados en dev/UAT.

## Política ajustada: estancia pagada al llegar · Codex · 7 de diciembre de 2026

Por corrección del usuario, queda sustituida la regla anterior que admitía
un pago parcial para entrar: el check-in exige liquidar el total de la reserva.
Un anticipo no basta. Los cargos o consumos posteriores deben liquidarse antes
del check-out. La confirmación de la reserva continúa siendo distinta del cobro.

La regla se aplica en detalle, tabla, servicio SQL y mock. Los avisos explican
que falta liquidar. Compilación sin advertencias y 69/69 pruebas relacionadas
aprobadas: 61 de reglas y frontend, más 8 en SQL temporal. Se verificaron
rechazo de anticipos, entrada tras liquidar desde otra sesión y bloqueo de
salida por consumos posteriores hasta pagarlos. Sin cambios de datos en dev/UAT.

## Cupón inválido y revisión de AMOR27 · Codex · 7 de diciembre de 2026

Corregido el alta: si se escribió un cupón desconocido o no aplicable por
mínimo de noches, Crear reserva queda deshabilitado y `SubmitAsync` tampoco
envía el alta. El campo valida al teclear mediante `CodeField.UpdateOnInput`.
No se descarta silenciosamente el código para crear sin descuento.
Compilación sin advertencias y 19/19 pruebas de validación y cotización aprobadas.

Consulta de solo lectura: AMOR27 existe en dev, activo, de porcentaje (20 %),
mínimo una noche, máximo dos usos y cero usados. Su vigencia es exclusivamente
el 14 de febrero de 2027. No existe en UAT. El servicio filtra cupones por el
día de captura (`Today`), por lo que hoy lo excluye, incluso para reservas futuras.

La revisión anterior queda como referencia histórica. Al cierre, el usuario
confirmó que el servicio de cupones ya funciona y solicitó retirar AMOR27
de los pendientes. Caso cerrado por confirmación del usuario.

## Calendario de bloqueos con ocupación · Codex · 7 de diciembre de 2026

El modal compartido por Bloqueos manuales y Disponibilidad muestra puntos en
las noches ocupadas de las unidades seleccionadas: reservas pendientes,
confirmadas, huéspedes en casa, bloqueos existentes y retenciones web vigentes.
La consulta es independiente de los filtros de la vista y no envía datos de
huéspedes al calendario. Se actualiza al abrir y con «Actualizar disponibilidad».

Un intervalo conflictivo deshabilita Bloquear y tampoco puede enviarse desde
el handler. Se muestra la unidad y el periodo que estorban. La edición excluye
su propio bloqueo; seleccionar varias unidades requiere que todas estén libres.
Se conserva la comprobación transaccional del servidor para cambios de otra sesión.
Una noche libre entre dos reservas puede bloquearse: la liberación no ocupa noche.
Un fallo al consultar disponibilidad impide guardar hasta recuperar la consulta.

Compilación sin advertencias; 38/38 pruebas relacionadas aprobadas (22 de
calendario/modelos/reglas y 16 en SQL temporal). Incluyen el hueco de una noche,
cruce de reservas, selección de unidades, exclusión de edición y consulta fallida.
Verificado en Chromium el módulo de puntos con Flatpickr real: noches ocupadas,
noche libre, bloqueos, retenciones y cambio de mes. Script y captura en
`%TEMP%/aurastay-block-calendar.cjs` y `%TEMP%/aurastay-block-calendar.png`.
La base SQL temporal se eliminó; no se crearon bloqueos ni reservas en dev/UAT.

## Disponibilidad: impedir reservas en fechas pasadas · Codex · 7 de diciembre de 2026

En «Por unidad», seleccionar una fecha anterior a hoy ya no ofrece «Crear reserva
aquí» y muestra el motivo. También se rechazan rangos que empiezan en el pasado
y terminan en el futuro. El calendario mensual aplica la misma restricción.
La consulta histórica sigue disponible; hoy y las fechas futuras permiten reservar.

Se protege la acción de la celda, el callback de Disponibilidad, el modal y el
servicio de alta. El calendario de nueva reserva tiene mínimo hoy y corrige
presets antiguos. El servicio consulta el día actual para sesiones abiertas al
cambiar de fecha. No se modifican las reglas de bloqueos manuales.

Compilación sin advertencias; 52/52 pruebas relacionadas aprobadas: 43 de
reglas, renderizado, pagos, cupones y geometría, más 9 en SQL temporal. Se verificó
que una llegada pasada no escribe registros. No se crearon reservas en dev/UAT.

### Ajuste: ocultar también el bloqueo desde Disponibilidad

Por solicitud del usuario, seleccionar fechas pasadas en Disponibilidad oculta
tanto «Crear reserva aquí» como «Bloquear fechas». Solo queda el mensaje
«No se pueden crear reservas en fechas pasadas». El aviso tiene prioridad sobre
los conflictos del rango. La cinta, el calendario mensual y los callbacks de
ambas acciones impiden abrir el bloqueo desde una selección pasada.
Las pruebas de `PastBookingTests` verifican también la ausencia de la acción de
bloqueo y que su callback no se ejecute, conservando ambas acciones desde hoy.

## Reglas de tarifa: prioridad de 1 a 10 · Codex · 7 de diciembre de 2026

El formulario de alta y edición limita Prioridad a 10. La validación de conversión
ya muestra «La prioridad debe ser un número entero entre 1 y 10.» en español;
la de rango muestra «La prioridad va de 1 a 10.». Los servicios SQL y mock también
rechazan prioridades fuera de ese intervalo al crear o editar.
Compilación sin advertencias y 100/100 pruebas de reglas de tarifa aprobadas,
incluyendo intentos de guardar prioridades 0, 11 y 100 sin modificar registros.

## Cierre y relevo para el 8 de diciembre de 2026

Sesión cerrada por solicitud del usuario; mañana se continuarán las correcciones.
El relevo para backend está en el apartado 75 de `aurastayprogress.md`. Los cambios
permanecen en el workspace, sin commit, PR, despliegue ni reinicio de servicios.
Conservar también los archivos nuevos de componentes, reglas y pruebas al integrar.
`debug.log` preexistente se dejó intacto.

### Lo que quedó realizado

- Puntos de ocupación en nueva reserva y bloqueo manual; disponibilidad sin
  depender de filtros, selección por unidad, conflictos y hueco libre de una noche.
- Reservas canceladas sin acciones de pago ni WhatsApp; cancelación con motivo
  obligatorio y afirmación explícita; avisos temporales de 7 segundos.
- Importes de pago con formato de moneda al terminar de editar y rechazo de negativos.
- Check-in con total de reserva liquidado; check-out con todos los cargos liquidados.
  Confirmar sigue siendo una acción distinta de cobrar. La regla del anticipo
  suficiente para entrar, descrita antes en el historial, quedó sustituida.
- Crear reserva deshabilitado si el cupón escrito es inválido o no aplicable.
- Reservas nuevas sin fechas pasadas; en Disponibilidad tampoco se ofrece
  Bloquear fechas para esos días. Solo queda el mensaje solicitado.
- Prioridad de tarifa entre 1 y 10, conversión validada en español y límites
  comprobados también por los servicios de alta y edición.

### Verificación y pendientes

Compilación sin errores ni advertencias. Últimas verificaciones: 100/100 de
Reglas de tarifa, 11/11 de fechas pasadas tras ocultar también Bloquear fechas,
52/52 de fechas y relacionadas (9 SQL), 38/38 de bloqueos (16 SQL), 19/19 de
cupones/cotización y 69/69 de política final de pagos y relacionadas (8 SQL).
Son ejecuciones por módulo con pruebas compartidas, no un total acumulado
ni una nueva ejecución completa de las 1543 del cierre anterior.
Se verificaron importes y puntos en Chromium; SQL se probó en bases temporales.

AMOR27 queda cerrado: el usuario confirmó que el servicio de cupones ya funciona
y solicitó retirarlo de los pendientes. Continuar con las correcciones del usuario y ejecutar
la suite completa antes de integrar. Los pendientes de hardware y CI/CD de
sesiones anteriores siguen documentados en `aurastayprogress.md`.

## Avisos temporales en Reglas de tarifa · Codex · 8 de diciembre de 2026

Los mensajes tras crear, editar, duplicar, activar, desactivar o eliminar una
regla se cierran automáticamente a los 7 segundos. Cada mensaje nuevo reinicia
el plazo, conservando el cierre manual. Se reutiliza el temporizador de
Reservaciones y se cancela al abandonar la página.

Validación: compilación en salida temporal sin errores ni advertencias y
6/6 pruebas existentes de `DebouncerTests` aprobadas. No se reiniciaron servicios.

## Prioridad sin entrada libre · Codex · 8 de diciembre de 2026

El modal de alta, edición y duplicado usa un selector de prioridad con las
diez opciones de 1 a 10. Impide escribir o dejar valores como 0 o 100.
La selección actualiza los traslapes después de cambiar el valor del borrador;
se conservan las validaciones de modelo y servicios.

Validación: compilación sin errores ni advertencias y 100/100 pruebas de
Reglas de tarifa aprobadas. No se reiniciaron servicios.

## Tarifa por noche en español · Codex · 8 de diciembre de 2026

El campo sustituye el error predeterminado «The RatePerNight field must be a
number.» por «Indica una tarifa por noche válida, por ejemplo 1500 o 1500.50.».
La etiqueta queda como «Tarifa por noche», con la ayuda «Este importe sustituye
la tarifa base las noches en que aplique esta regla.», sin el término «override».

Validación: compilación de Razor y C# con 0 errores y 0 advertencias.

## Tarifa sin saltos de diez pesos · Codex · 8 de diciembre de 2026

Corregido `step="10"` a `step="0.01"` en Tarifa por noche. El paso anterior,
con `min="1"`, provocaba avisos nativos que pedían importes como 1991 o 2001.
El campo admite ahora importes como 1700 y 1700.50, conservando el intervalo
de 1 a 500,000 y los mensajes de validación en español.

Validación: compilación de Razor y C# con 0 errores y 0 advertencias.

## Unidad válida en Motor de precios · Codex · 8 de diciembre de 2026

«Selecciona una unidad…» queda como indicación oculta y deshabilitada en el
selector, sin posibilidad de volver a elegirla. Solo se aceptan unidades del
catálogo y el selector se deshabilita cuando no hay ninguna disponible.

Validación: compilación de Razor y C# con 0 errores y 0 advertencias.

## Avisos temporales en Servicios premium · Codex · 8 de diciembre de 2026

Los avisos de acciones se cierran automáticamente a los 7 segundos, reiniciados
con cada mensaje nuevo y conservando el cierre manual. El temporizador se
cancela al abandonar la página, igual que en Reservaciones y Reglas de tarifa.

Por indicación del usuario queda pendiente ampliar Motor de precios para guardar
y recuperar cotizaciones; esta corrección no implementa esa funcionalidad.

Validación: compilación sin errores ni advertencias y 6/6 pruebas existentes
de `DebouncerTests` aprobadas. No se reiniciaron servicios.

## Propiedad: tarjeta Cómo queda · Codex · 8 de diciembre de 2026

Mejorado el resumen lateral con identidad destacada, horarios en dos bloques,
políticas de precio, descuento por estancia larga, ejemplo de impuesto y anticipo
y estado de WhatsApp. Indica «Guardado» o «Sin guardar» desde `IsDirty`.
El detalle de qué ajustes se aplican queda en un desplegable accesible.
El ejemplo mantiene sus cálculos y aclara que excluye descuentos y extras.
La tarjeta se adapta a móvil y deja de ser fija por debajo de 1200 px.

Compilación completa en salida temporal: 0 errores y 0 advertencias. Recorrido
Chromium autenticado en una copia temporal con UAT a 1440, 768, 390 y 320 px,
sin desbordamiento ni errores JavaScript en Propiedad. Comprobados cambios de
nombre, impuesto, horarios y WhatsApp, detalle con teclado y descarte.
No se guardaron ajustes del formulario. UAT original no se reinició.
Evidencia y script en `%TEMP%/aurastay-property-layout.cjs`,
`aurastay-property-final-desktop.png` y `aurastay-property-final-mobile.png`.

## Propiedad: color y jerarquía de Cómo queda · Codex · 8 de diciembre de 2026

Reforzada la identidad visual de la tarjeta a petición del usuario. Cabecera
con color de marca oscuro y texto blanco; entrada en ámbar, salida en azul;
ejemplo económico en azul profundo con total blanco y anticipo ámbar. Descuento
activo con acento de marca y contacto WhatsApp válido con estado verde. Los
estados guardado y pendiente tienen texto, icono y color propios.

Compilación sin errores ni advertencias. Recorrido Chromium a 1440, 768, 390 y
320 px sin desbordamientos ni errores JavaScript en Propiedad; comprobada la
apariencia clara y oscura y repetida la edición y el descarte sin guardar.
Contraste medido con la marca actual: nombre 7.46:1, entrada 8.08:1, salida
7.79:1, total 12.77:1, anticipo 9.33:1 y estado guardado 6.47:1.
Evidencia en `%TEMP%/aurastay-property-color-{desktop,mobile,card,dark}.png`.
No se reinició UAT original; se usó una copia temporal de validación.

## Propiedad: simulador vivo V1 · Codex · 8 de diciembre de 2026

Sustituido el resumen anterior por «Vista previa en vivo». La tarjeta es sticky
a 1rem en escritorio, con desplazamiento interno cuando no cabe; en móvil vuelve
al flujo normal. Mini-navegador con `aurastay.com/{slug}`, copia al portapapeles,
nombre, moneda e idioma reactivos, cuatro atmósferas según las claves existentes
y burbuja WhatsApp que aparece y desaparece con el switch. No publica un sitio.

La línea operativa representa 24 h con salida, entrada y tramo de limpieza;
advierte ventanas menores de dos horas y horarios iguales o invertidos.
El simulador alterna tres noches y el mínimo de estancia larga, con tarifa
de ejemplo de 2,000. `PropertyPreviewQuote` usa `BookingQuoteEngine`: descuento
antes del impuesto, anticipo redondeado y saldo por diferencia. Formato MXN/USD/EUR
sin conversión de moneda, cupones ni extras. Si tres noches ya cumplen el mínimo
configurado, se respeta el descuento real también en ese escenario.

Columna izquierda con terminología de alojamiento, ayudas breves, barra de guardado
y eventos `input` sin recrear los campos en cada tecla. `TextField.UpdateOnInput`
es optativo y conserva el espacio final durante la escritura. Se mantienen la ruta
`/hospitality/properties`, guardado SQL, permisos e invalidación de políticas,
así como «Probar en motor». El pie desplegable explica el alcance para reservas
nuevas/existentes y la exigencia de liquidar la estancia al llegar.

Validación: compilación sin errores ni advertencias y 67/67 pruebas relacionadas
de ajustes y cotización, incluidas 11 nuevas del ejemplo. Chromium a 1440, 1280,
768, 390 y 320 px sin desbordamiento de página ni tarjeta y sin errores JavaScript
en Propiedad. Verificados escritura con espacios, duración de dos dígitos sin
perder foco, copia real, plantillas, moneda, idioma, descuento cero, anticipo 0/100,
WhatsApp, limpieza, teclado, descarte y temas claro/oscuro. Sin guardar el formulario.
UAT original no se reinició; la copia temporal se detuvo al terminar.
Evidencia: `%TEMP%/aurastay-property-live.cjs` y
`aurastay-property-live-{1440,390,dark}.png`. Cotizaciones persistidas siguen pendientes.

## CMS: Secciones V1 · Codex · 8 de diciembre de 2026

Nueva ruta `/modulos/cms/secciones` (alias `/cms/sections`) y enlaces del menú.
Catálogo en memoria por instancia de pantalla: 12 bloques lógicos, 22 versiones
de contenido ES/EN, 10 bloques publicados, dos sin publicar y dos traducciones
EN pendientes. La demostración se identifica en pantalla y se reinicia al volver
a cargarla; no escribe en EF Core ni modifica el sitio público. Plantilla Aurea
de ejemplo, con enlace a Propiedad.

Cuatro mini-KPIs, filtros de búsqueda/página/idioma/estado y tabla adaptable.
Orden por página compartido entre traducciones; publicación por idioma con
validación y avisos de siete segundos. Duplicación con clave única y contenido
en borrador, eliminación confirmada y protección de `home · hero`.

Editor de dos columnas con cambios locales cancelables, pestañas ES/EN, copia
de estructura sin copiar los textos y vista previa reactiva escritorio/móvil.
Formularios para portada, manifiesto, beneficios, tarjetas, FAQ, franja temporal
y cierre CTA; límites de texto, enlaces seguros, fechas y texto alternativo.
Creación valida la combinación página/clave/idioma y no inserta contenido vacío
si se cancela el editor. Sin HTML/CSS libre ni JSON expuesto al usuario.

`SectionMockService` conserva el contrato asíncrono para la futura integración;
`SectionTranslation.ContentJson` serializa el contenido estructurado con nombre
del panel. Se mantienen las políticas `module:cms:view` / `module:cms:edit`.
El módulo JS solo administra foco de los diálogos. CSS/SVG nativos y Vyzor.
Biblioteca local en `/modulos/cms/medios` (alias `/cms/media`): seis recursos
seleccionables, una fotografía existente y cinco ilustraciones SVG; sin carga
de archivos ni escritura real de `cms.MediaAssets` todavía.

Validación: 19/19 pruebas del catálogo en `tests/AuraStay.Tests/Cms`, más recorrido
de navegador de filtros, orden, publicación, avisos, duplicación, eliminación,
cancelación, traducción, enlaces, medios, FAQ, fechas y creación. Revisión adaptable
de 320 a 1440 px, teclado y temas claro/oscuro. Evidencia temporal:
`aurastay-cms-sections.cjs`, `aurastay-cms-sections-{1440,390,dark}.png` y
`aurastay-cms-editor{,-mobile}.png`. Validación en una copia temporal de la app;
UAT original no se reinició. Documentación funcional y técnica actualizada.

Pendiente para backend: persistencia de `cms.CmsSections`, lectura real de
`theme_key`, catálogo persistente de medios y consumo del contenido publicado
en el sitio público. No se hizo commit ni despliegue de esta entrega.

## CMS conectado e imágenes en Cloudinary · Claude · 8 de diciembre de 2026

Cierra lo que quedó pendiente en «CMS: Secciones V1». Rama
`feature/cms-design`, PR #5 a `develop`, **sin fusionar ni desplegar**.
Detalle en `aurastayprogress.md`, apartados 77 a 77.11.

### Lo que hizo Claude

- **CMS sobre SQL Server.** `SectionMockService` sale y entra
  `CmsSectionService`, con el mismo contrato asíncrono. Ya no hay datos de
  ejemplo: el CMS empieza vacío y tiene estado vacío propio.
- **Borrador y publicado por idioma.** «Guardar como borrador» no cambia el
  sitio; «Guardar y publicar» sí. El interruptor *Visible* de la tabla publica
  el borrador actual o retira el idioma.
- **Biblioteca de medios real** en `/modulos/cms/medios`: subir (PNG, JPEG o
  WebP, 4 MB, 8000 px), ver dónde se usa cada imagen y borrar con confirmación.
  No se borra una imagen en uso.
- **Todas las imágenes en Cloudinary:** biblioteca del CMS, logos y portada de
  la marca, y fotos de objetos perdidos. Ver `docs/technical/common/images.md`.
- **Objetos perdidos: fuera el selector «Imágenes mock»** del editor, con sus
  estilos `.lost-photo-choice`. Las tres ilustraciones siguen en
  `PropertyOptions.Photos` solo para `--seed`.

### Lo que cambió en el contrato de la pantalla

| Antes | Ahora |
|---|---|
| `SectionCatalog.Media` (seis imágenes fijas) | `CmsSectionService.MediaAsync()`; `SectionEditor` lo recibe en el parámetro `Media` |
| `MediaChoice(Name, Url, Size)` | `MediaChoice(Id, Name, Url, Size)` |
| `SectionTranslation.ContentJson` | Eliminado: lo que se guarda es el record de cada tipo de bloque |
| — | `SectionTranslation.Version`: el `RowVersion`, para avisar si otro guardó antes |
| Interruptor «Publicada» en el editor | Etiqueta de solo lectura; publicar es un botón |
| `LostPropertyCard.Photo` = URL `data:` con la foto | `data:` solo para una foto **nueva**; una guardada es `/luggage/lost-property/photo/{id}?v=…` |

### Reglas para la próxima entrega de frontend

1. **Ninguna imagen guardada viaja como `data:` ni como bytes.** La pantalla
   recibe una URL de la aplicación (`/cms/media/…`, `/branding/…`,
   `/luggage/lost-property/photo/…`) y la pone en `src`. La ruta redirige a
   Cloudinary.
2. **No construir URL de Cloudinary en la pantalla.** Cambian con cada subida
   y las privadas caducan; las da el servicio.
3. **En el editor de objetos perdidos**, `Photo` tiene tres estados que el
   servicio distingue:
   - `null`: quitar la foto;
   - una URL `data:`: foto nueva;
   - la misma URL que llegó: no tocarla.
4. **Nada de selectores de «imágenes de prueba»** en pantallas reales: ahora
   cada elección se sube a Cloudinary.
5. **Una subida puede fallar por Cloudinary** (red, cuenta sin configurar). El
   servicio devuelve el mensaje en castellano; la pantalla lo enseña en su aviso
   como cualquier otro error.

### Sin probar

- **Contra Cloudinary real:** faltan las credenciales. Hay que crear
  `DEV_CLOUDINARY_URL` y `UAT_CLOUDINARY_URL` en GitHub antes de fusionar.
- **En navegador:** secciones, biblioteca, marca y objetos perdidos con la app
  levantada sobre esta rama.

### Pendiente (9 de diciembre de 2026)

*(Corregido el 9 de diciembre.)* La PR #5 se fusionó en `develop` el 8 por la
noche y está en dev como `0.2.0-dev.30`, todavía sin el secreto de
Cloudinary: en dev no se pueden subir imágenes hasta crearlo y volver a
desplegar. Detalle en `aurastayprogress.md`, apartados 77.12 y 77.13. **Las
reglas de arriba ya aplican**: la próxima entrega de frontend parte de ellas.

## Registro de cierre de frontend · Codex · 8 de diciembre de 2026

Trabajo realizado en esta sesión:

- Reglas de tarifa: avisos de acción de siete segundos, prioridad limitada a
  valores de 1 a 10, validación de tarifa por noche en español, términos claros
  para el usuario y captura de importes sin saltos de diez pesos.
- Motor de precios: impedir seleccionar de nuevo «Selecciona una unidad».
  Se explicó el alcance de la simulación; las cotizaciones persistidas quedaron
  pendientes por decisión del usuario.
- Servicios premium: avisos de acción de siete segundos.
- Propiedad: rediseño de «Cómo queda» como simulador vivo con identidad web,
  WhatsApp, ventana de limpieza, cotización corta/larga y división de pagos;
  ajustes posteriores de tamaño de texto para mejorar la lectura.
- CMS → Secciones: pantalla Vyzor con cuatro indicadores, filtros, orden por
  página, editor ES/EN estructurado, vista previa reactiva, creación, duplicación,
  publicación, eliminación confirmada y protección de la portada de Inicio.
  Se incluyó catálogo local de seis imágenes y documentación funcional/técnica.
  Se corrigió también el foco inicial del editor para respetar un campo que el
  usuario ya haya seleccionado.

Validación de la entrega frontend de CMS: 19/19 pruebas del catálogo local y
recorrido en Chromium a 320, 390, 768, 1280 y 1440 px, sin desbordamiento ni
errores JavaScript durante el recorrido. Comprobados filtros, orden, avisos de
siete segundos, publicación, cancelación, traducciones, medios, FAQ, fechas,
creación y navegación por teclado; revisados temas claro y oscuro. La copia
temporal de validación se detuvo al terminar, sin reiniciar UAT original.

Estas comprobaciones corresponden a la versión frontend en memoria descrita
en «CMS: Secciones V1». No validan la integración SQL/Cloudinary posterior de
Claude ni sustituyen sus pendientes de credenciales y navegador (la PR #5 ya
está fusionada; ver 77.13). El catálogo local de seis imágenes y sus pruebas
salieron después con el paso 4 del CMS.
Para el contrato actual y el siguiente paso, prevalece su entrada inmediatamente
anterior. No se cambió código de la aplicación al actualizar esta bitácora.

## Multimedia: estado vacío desde Penpot · Codex · 9 de diciembre de 2026

Revisada la entrega del 8 de diciembre, incluidas las reglas actuales de SQL y
Cloudinary. Aplicado en `MediaCatalog.razor` el tablero de Penpot
`01 · CMS / Biblioteca de medios · Vacío` de la página `mejoras`:
cabecera CMS / MULTIMEDIA, tarjeta Tus imágenes con contador real, ilustración,
mensaje de bienvenida, llamada a subir la primera imagen, límites y protección
de imágenes en uso, y consejo final. SVG exportado directamente de Penpot en
`wwwroot/assets/images/aurastay/cms-media-empty.svg`; estilos aislados en
`MediaCatalog.razor.css`, con adaptación móvil y tema oscuro.

El área central usa InputFile nativo para clic, teclado y arrastre. Se conservan
la autorización, carga y borrado existentes, URLs de aplicación y validaciones
del servicio; no se modificó el contrato SQL/Cloudinary. No se añadieron datos
ni imágenes de ejemplo al catálogo.

Compilación temporal correcta: cero errores y cero advertencias. La salida
normal tenía el ejecutable en uso; no se detuvieron las instancias previas.
Copia de comprobación en http://localhost:5173 (UAT). Cloudinary sigue sin
configurarse en el ambiente local.

La revisión visual e interacciones en navegador están pendientes: no hay
navegador integrado y se solicitó autorización para usar Playwright directamente.
`design-qa.md` registra `final result: blocked`; todavía no se declara fidelidad
visual aprobada ni subida real validada. Sin commit ni despliegue.

## CMS: modal Nueva sección desde Penpot · Codex · 9 de diciembre de 2026

Aplicado el tablero `02 · CMS / Nueva sección · Modal`, nodo
`103dd190-b701-803e-8009-1225f90e5590`: modal de 960 px, acento superior,
cabecera con icono, pasos numerados, tarjetas de tipo de bloque, datos de
identificación e idioma, panel de vista previa y pie con siguiente paso y acciones.
Estilos aislados en `Sections.razor.css`, con una columna en móvil y variables
del tema oscuro. La miniatura de portada se extrajo del SVG exportado por Penpot
en `wwwroot/assets/images/aurastay/cms-create-preview.svg`.

Las tarjetas seleccionan Portada principal y el bloque editorial existente
`manifesto`. Este último se llama Texto de presentación en la tarjeta: el diseño
dice Texto e imagen, pero su editor actual solo admite texto. Más bloques
permite elegir los ocho tipos reales del catálogo; la descripción y la vista
previa cambian con el tipo. Los ejemplos de vista previa no se guardan en el
borrador. Se conservan la selección inicial según el catálogo, filtros, idioma,
autorización, validaciones de PrepareAsync, cierre con Escape, captura de foco
y retorno al editor sin persistir hasta guardar.

Compilación con `--no-restore --disable-build-servers -m:1`, salida temporal
`%TEMP%/aurastay-create-preview`: cero errores y cero advertencias.
`git diff --check` sin errores de espacios. No se escribieron secciones de prueba.
Revisión visual y de interacciones pendiente de la autorización anterior para
usar Playwright directamente; no se declara aprobado el diseño en navegador.
Referencia exportada en `%TEMP%/aurastay-create-penpot-export.svg`.
Sin commit ni despliegue.

## CMS: sitio sin secciones desde Penpot 04 · Codex · 9 de diciembre de 2026

Aplicado `04 · CMS / Tu sitio aún no tiene secciones` de la página mejoras.
Estado vacío con ilustración original exportada de Penpot, bienvenida en dos
líneas, Crear mi primera sección y ayuda de borrador/publicación. La llamada
prepara Inicio / Portada principal con el modal existente; no escribe hasta
completar y guardar en el editor, respeta permisos y conserva el idioma activo.
En solo lectura aparece ayuda sin acción de crear.

En cero bloques reales, los indicadores muestran 0 publicados, 0 borradores,
ES / EN con Sin contenido todavía y Sin cambios. Ajustadas cabecera, tarjetas,
filtros y pie conforme al tablero; estilos aislados condicionados a
`cms-sections-first-start`, con adaptación móvil y tema oscuro. Se conserva
el listado con contenido y el estado sin coincidencias de filtros. Limpiar
filtros se muestra en vacío si los filtros se modifican.

Asset: `wwwroot/assets/images/aurastay/cms-sections-empty.svg`, extraído del
SVG real de Penpot conservando capas, orden y transformaciones. Fuente original
en `%TEMP%/aurastay-sections-empty-penpot.svg`.
Compilación temporal sin errores ni advertencias; sin cambios en servicios o
contratos de SQL y Cloudinary. Revisión visual e interacciones en navegador
pendientes de la autorización previa para Playwright; `design-qa.md` registra
el alcance y limitaciones sin declarar aprobación visual. Sin commit ni despliegue.

## Secciones: legibilidad y botones uniformes · Codex · 9 de diciembre de 2026

A petición del usuario, aumentada la tipografía del estado vacío: etiquetas,
ayudas de indicadores, filtros, contador y pie a 14 px; bienvenida a 16 px;
título principal a 28 px y título del estado vacío a 26 px (24 en móvil).
Tarjetas más altas y líneas de texto con mayor interlineado para que el contenido
pueda crecer sin recortes.

Plantilla, Biblioteca de medios y Nueva sección comparten ancho en tres columnas,
altura mínima de 46 px, tipografía de 14 px, iconos de 20 px, relleno y radios.
La homologación también aplica cuando hay secciones. En móvil pasan a una columna
con ancho completo. Crear mi primera sección usa altura de 46 px y texto de 15 px.
La escala mayor responde a la corrección solicitada y prevalece sobre los tamaños
pequeños de la referencia original. Sin cambios funcionales.

## Secciones: homologación con el panel existente · Codex · 9 de diciembre de 2026

Corregido el enfoque anterior: el usuario pide consistencia con otras páginas,
no botones de igual ancho ni una escala de texto propia. Referencias consultadas:
Propiedad, Reglas de tarifa (cabecera, KPIs y filtros) y Catálogo de servicios,
así como la escala global de aurastay.css.

La cabecera usa page-title / fw-medium / fs-18 y descripción fs-12. Plantilla,
Biblioteca y Nueva sección usan btn / btn-sm con los mismos iconos me-1 y
espaciado gap-2 de las otras páginas. Eliminados anchos fijos de 648/216 px,
altura de 46 px, radios y tipografía locales de estos botones.

KPIs reconstruidos con el mismo patrón de RateRuleKpiRow: avatar-md, etiqueta
fs-12, valor h5 y ayuda fs-11. Filtros usan form-control / form-select sin tamaños
locales. Estado vacío usa h6, fs-12, fs-11 y btn-sm como el vacío de Propiedad.
Se conserva la ilustración de Penpot y los mensajes correctos para cero bloques.
Las reglas locales de este estado ahora solo ordenan contenido y espacios;
colores y tamaños proceden del tema y utilidades compartidas. Se mantiene el
modal diseñado anteriormente y la lógica SQL/Cloudinary existente.

La revisión visual sigue pendiente; se ha solicitado comparar Secciones con
Propiedad y Reglas de tarifa usando Playwright, conforme a la guía de Product
Design. Esta entrada reemplaza los criterios de tamaños y botones uniformes
de las dos entradas anteriores. Sin commit ni despliegue.

## Multimedia: botones y orden del panel · Codex · 9 de diciembre de 2026

Cabecera homologada con Secciones, Propiedad y Reglas de tarifa: título fs-18,
descripción fs-12, acciones d-flex / align-items-center / gap-2, primero Volver a
Secciones (btn-light btn-sm), al final Subir imagen (btn-primary btn-sm).
Retiradas las reglas propias de 42 px, ancho de 208 px, radios de 8 px, iconos de
20 px y rellenos locales. El botón de la primera imagen también usa btn-sm sin
ancho ni altura forzados. Se conserva InputFile, su foco visible, permisos,
estado ocupado, carga y arrastre existentes. La cabecera ajusta las acciones
al espacio disponible sin invertir su orden.

La revisión en navegador sigue pendiente de la autorización anterior para
Playwright. Sin cambios en servicios ni contratos; sin commit ni despliegue.

## Multimedia: separación de cabecera y carga inicial · Codex · 9 de diciembre de 2026

Ajustados los espacios solicitados: cabecera con 24 px de margen inferior y
16 px entre acciones. Regla local de mayor especificidad neutraliza el margen
inferior negativo de page-header-breadcrumb que el tema activa con ciertos
estilos de cabecera. Se conservan los tamaños nativos btn-sm.

La llamada de carga inicial agrupa botón y ayuda con mt-4 / gap-3: 24 px desde
la descripción, 16 px hasta la indicación de arrastre y gap-2 entre icono y texto
dentro del botón. Sin cambios en carga, permisos ni servicios. Pendiente la
verificación visual en navegador conforme al bloqueo ya registrado.


## Multimedia: borde punteado al pasar el cursor · Codex · 9 de diciembre de 2026

El área Tu biblioteca empieza con una imagen usa border-style: dotted durante
el hover si el usuario puede subir imágenes. Conserva color, grosor y tamaño.

## Reservas: apariencia desde Penpot 05 y 06 · Codex · 9 de diciembre de 2026

Revisados los tableros Nueva reserva con extras y sin extras. Se incorporan solo
mejoras visuales compatibles con el panel actual: acento de marca en cabecera,
icono de estancia, identificadores de sección, fondo suave de la columna derecha,
resumen blanco, total con acento y estados seleccionados en extras y pago.
CSS aislado en `NewBookingModal.razor.css`, sin cambiar tamaños de texto, campos,
botones, ancho del modal, columnas Bootstrap ni distribución del formulario.

El resumen distingue Por calcular / Calculando / Por revisar / Calculado según
el estado que ya existe. Antes mostraba calculado incluso sin cotización válida.
Extras muestra conteo de seleccionados y, si el catálogo cargó sin errores pero
está vacío, el estado del tablero 06 con ilustración original exportada desde
Penpot y mensaje Puedes continuar sin añadir extras. Un error al leer tarifas
no se presenta como catálogo vacío. La selección de extras conserva cantidades,
precios y eventos originales.

No se copió la aparente opcionalidad de correo/teléfono del boceto: siguen siendo
obligatorios según las reglas actuales. Conservados calendario, validaciones,
acompañantes individuales/Excel, cupones, anticipo, recotización y creación.
Comparación del bloque @code con HEAD confirma que permanece idéntico.
45/45 pruebas existentes de cotización, cupones, pagos y horarios aprobadas.
Compilación sin errores ni advertencias; sin escrituras de reservas de prueba.

Referencias: `%TEMP%/aurastay-booking-05-penpot.svg` y
`aurastay-booking-06-penpot.svg`. Asset extraído en
`wwwroot/assets/images/aurastay/booking-extras-empty.svg`.
La revisión en navegador permanece pendiente de la autorización anterior para
Playwright; no se declara QA visual aprobado. Sin commit ni despliegue.

## Reservas: iconos y paso 05 Pago · Codex · 9 de diciembre de 2026

Refinados los iconos con Tabler, la biblioteca existente: calendario para Nueva
reserva, cama para Estancia, personas para Acompañantes, destellos para Extras,
perfil para Huésped, cartera para Pago y recibo para el resumen. Cabecera y
resumen usan un contenedor suave con color de marca; los pasos conservan su
numeración con icono y las utilidades de tipografía existentes.

Pago presenta dos tarjetas seleccionables mediante etiquetas nativas asociadas
a los radios originales. Pendiente usa reloj; anticipo usa tarjeta, con ayuda
breve, borde de selección, acento lateral y foco visible. Se mantienen los
radios, el nombre del grupo y los eventos SetDepositMode. Título y descripción
accesibles se asocian por separado para evitar lecturas duplicadas.

Al elegir anticipo se muestra el bloque de importe/método con etiquetas visibles
y la aclaración de que se registrará al crear la reserva. Campos y botones
conservan tamaños del panel; en móvil importe y método se apilan. Quitada una
ValidationMessage de anticipo duplicada que ya existía. No se altera el bloque
@code, comprobado contra HEAD; permanecen importes, validación y registro del
anticipo. No se escribieron reservas ni pagos de prueba.

Compilación temporal sin errores ni advertencias. La revisión visual e
interacciones en navegador sigue pendiente de la autorización de Playwright
registrada anteriormente. Sin commit ni despliegue.

## Reservas: divisa del anticipo y selección de unidad · Codex · 9 de diciembre de 2026

Registrar anticipo ahora usa CurrencyInput con la divisa configurada de la
propiedad (MXN, USD o EUR), símbolo, agrupación y dos decimales; la etiqueta
identifica la divisa. La divisa se lee junto con las tarifas ya consultadas por
GetQuoteInputsAsync, mediante una propiedad no posicional de QuoteInputs que
conserva sus constructores existentes y el valor predeterminado MXN.

El componente compartido CurrencyInput conserva MXN por defecto para sus demás
usos. Ahora admite Currency opcional y valida separadores, símbolo y hasta dos
decimales según esa divisa. Rechaza negativos y formatos incompatibles sin cambiar
silenciosamente el importe. CurrencyFormatting centraliza las culturas es-MX,
en-US y es-ES. Money añade sobrecargas con divisa y conserva las firmas originales.
Unidad, extras y resumen del modal usan la misma divisa que el anticipo. Solo
cambia presentación/lectura del importe; no convierte cantidades ni modifica el
cálculo o registro de los pagos.

La indicación Selecciona una unidad queda deshabilitada en el selector: se muestra
al iniciar un borrador, pero solo se pueden escoger unidades reales. Se conserva
la validación obligatoria del modelo. Esta petición funcional sucede a los ajustes
visuales anteriores y amplía deliberadamente el componente monetario y la lectura
de metadatos de cotización. No cambia endpoints ni esquema SQL.

Pruebas añadidas para MXN/USD/EUR, ida y vuelta de formato, centavos y rechazo de
formatos ajenos; render y ediciones repetidas en las tres divisas. Ver resultado
final de pruebas en la entrega. Revisión real en navegador pendiente de la
autorización anterior para Playwright. Sin reservas/pagos de prueba, commit ni despliegue.

Validación final de divisa: 77/77 pruebas aprobadas, compilación sin advertencias.
Copia local actualizada en http://localhost:5175/hospitality/bookings.

## Panel de inicio: backend listo para conectar · Claude · 9 de diciembre de 2026

Rama `feature/dashboard-backend`, que sale de `develop` (`8915ef3`). El backend
está hecho y probado. **La pantalla es de Codex.** Referencia funcional:
`docs/modules/dashboard.md`. Notas técnicas:
`docs/technical/modules/dashboard.md`.

### Lo que hizo Claude

- `Features/Dashboard/Services/DashboardService.cs`, registrado como scoped en
  `Program.cs`. **Una sola llamada** para toda la pantalla:
  `await Dashboard.GetAsync()`. Si no se le pasa día, usa hoy.
- `Features/Dashboard/Models/DashboardModels.cs`: los records que devuelve.
- Cada bloque llega **`null` cuando el usuario no puede ver su módulo** o la
  propiedad no lo contrató. El servicio ya comprueba los permisos, así que la
  pantalla no repite esa lógica.
- 6 pruebas contra SQL Server en `tests/AuraStay.Tests/Dashboard/`.

### Contrato: `DashboardSnapshot`

| Propiedad | Tipo | Cuándo es `null` | Para qué |
|---|---|---|---|
| `Day`, `PropertyName`, `Currency` | — | nunca | Cabecera: «Hoy, martes 9 de diciembre · Aura Cabañas» |
| `HasProperty` | `bool` | — | `false`: sesión sin propiedad; mostrar un aviso y nada más |
| `IsEmpty` | `bool` | — | `true`: el perfil no ve ningún módulo; explicarlo en vez de dejar la página en blanco |
| `FrontDesk` | `DashboardFrontDesk?` | sin Reservaciones · ver | KPI de ocupación + listas de llegadas y salidas |
| `Week` | `IReadOnlyList<DashboardNight>?` | sin Reservaciones · ver | Gráfica de 7 noches |
| `Revenue` | `DashboardRevenue?` | sin Reportes · ver, o falló | KPI de ingresos del mes |
| `Alerts` | `DashboardAlerts?` | sin Notificaciones · ver, o falló | Últimos 5 avisos y cuántos quedan sin leer |
| `GuestCare` | `DashboardGuestCare?` | sin Reservaciones · ver | Conversaciones sin leer y pedidos en curso |
| `Luggage` | `DashboardLuggage?` | sin Equipaje · ver, o falló | Folios, piezas, vencidos y objetos perdidos |
| `Supplies` | `DashboardSupplies?` | sin Unidades · ver, o falló | Insumos en mínimo o agotados |
| `Cash` | `DashboardCash?` | sin Pagos · ver, o falló | Turno de caja |

**`DashboardFrontDesk`**: `SellableUnits`, `OccupiedTonight`, `OccupancyPct`
(de 0 a 100), `OutOfService`, `GuestsInHouse`, `ArrivalsPending`,
`DeparturesPending`, `BalanceDue`, `Arrivals` y `Departures`.

**`DashboardStay`** (cada llegada o salida): `BookingId`, `BookingCode`,
`GuestName`, `UnitName`, `Status`, `Adults`, `Children`, `Balance`, `Time`,
`Notes` (peticiones especiales o `null`), `Done`, `Unconfirmed` (reserva
pendiente de confirmar) e `IsSettled`. Las listas ya vienen ordenadas: primero
las pendientes, por hora.

**`DashboardNight`**: `Date`, `Occupied`, `Available`, `Arrivals` y
`OccupancyPct`.

**`DashboardRevenue`**: `MonthToDate`, `PreviousPeriod`, `DeltaPct` (`null` si
el mes anterior fue 0), `OccupancyPct`, `Adr` y `RevPar`.

**`DashboardAlerts`**: `Unread` y `Latest` (`AlertCard`, el mismo de la campana,
que trae `Destination` para el enlace).

**`DashboardLuggage`**: `ActiveTickets`, `PiecesInStorage`, `OverdueTickets` y
`LostItemsOpen`.

**`DashboardSupplies`**: `LowItems`, `ExhaustedItems` e `Items` (hasta 5, con
`Name`, `Stock`, `Minimum` y `Exhausted`).

**`DashboardCash`**: `ShiftOpen`, `ShiftCode`, `OpenedBy`, `OpenedAt` y
`ExpectedCash`.

### Qué tiene que hacer Codex

1. **Mover la página** de `Components/Pages/Home.razor` a
   `Features/Dashboard/Dashboard.razor`. Conservar las tres rutas (`/`,
   `/index` y `/home`) y `[Authorize]`, y borrar `Home.razor`.
2. `@inject DashboardService Dashboard`, y en `OnInitializedAsync`:
   `_snapshot = await Dashboard.GetAsync();`. Mientras carga, un esqueleto o un
   spinner, no ceros.
3. **Una tarjeta por bloque que no sea `null`.** Un bloque `null` no se pinta:
   ni tarjeta vacía ni «sin permiso».
4. **Estados vacíos reales.** Desde el apartado 78 no hay datos de prueba: una
   instalación nueva tiene 0 unidades y 0 reservas.
   - `FrontDesk.SellableUnits == 0`: «Aún no hay unidades», con enlace a
     `/hospitality/units`.
   - Sin llegadas o sin salidas: «Hoy no llega nadie» o «Hoy no sale nadie».
   - `Alerts.Latest` vacío: «Sin avisos».
5. **Enlaces** de cada tarjeta a su módulo:

   | Tarjeta | Ruta |
   |---|---|
   | Llegadas, salidas y saldos | `/hospitality/bookings` |
   | Semana | `/hospitality/availability` |
   | Ingresos | `/hospitality/reporting` |
   | Avisos | `AlertCard.Destination` de cada aviso; «Ver todos», `/notifications` |
   | Atención al huésped | `/services/guest-care` |
   | Equipaje | `/luggage/storage` |
   | Objetos perdidos | `/luggage/lost-property` |
   | Insumos | `/hospitality/supplies` |
   | Caja | `/hospitality/payments` |

6. **Dinero** siempre con `Money.Format(importe, _snapshot.Currency)`. Nunca
   formatear a mano ni suponer MXN.
7. **Gráfica de la semana:** reutilizar `PropertyApexChart` (en
   `Features/Hospitality/Reporting`) antes de meter otra librería.
8. **Recargar:** un botón «Actualizar» que vuelva a llamar a `GetAsync()`. Si se
   quiere refresco automático, no menos de 60 segundos, y cancelar el
   temporizador en `Dispose`.
9. Estilos aislados en `Dashboard.razor.css`, con móvil (390 y 320 px) y modo
   oscuro.

### Reglas

- **Nada de datos de ejemplo, mocks ni ceros inventados.** Si un dato no está en
  el contrato, se pide aquí y no se fabrica en la pantalla.
- **No consultar la base desde el componente** ni inyectar otros servicios para
  completar tarjetas: todo sale de `DashboardService`. Si falta algo, se anota
  aquí y Claude lo añade al servicio.
- **No cambiar** `DashboardService` ni sus modelos sin dejarlo anotado aquí.
- Identificadores en inglés y textos en castellano. En el código, solo
  `<summary>`.
- Probar con un usuario de cada perfil: Administrador ve todo; un perfil sin
  Pagos no debe ver la tarjeta de Caja.

### Sin probar

- En navegador: no hay pantalla todavía.

## Panel de inicio: pantalla conectada · Codex · 9 de diciembre de 2026

Implementada la entrega anterior en `Features/Dashboard/Dashboard.razor` y
eliminado el marcador de `Components/Pages/Home.razor`. Se conservan `/`,
`/index`, `/home` y `[Authorize]`. El servicio se inyecta como `Store` por la
colisión del nombre `Dashboard` con la clase Razor; se usa exclusivamente
`GetAsync()`, sin cambios en el servicio ni en los modelos.

Recepción y semana ocupan la primera fila. Recepción reúne ocupación,
huéspedes, movimientos pendientes y saldos, con listas de llegadas/salidas
que conservan hora, estado, notas y liquidación. La semana reutiliza
`PropertyApexChart` y ofrece tabla desplegable con llegadas. Los demás bloques
se muestran con sus destinos: ingresos, avisos, atención al huésped, equipaje,
insumos y caja. Un bloque nulo se omite; sin propiedad o módulos se explica el
estado. Una propiedad nueva muestra sus estados vacíos, sin datos inventados.

Controles `btn-sm`, títulos, métricas y textos con las clases ya usadas en el
panel. CSS aislado, variables de tema y columnas apiladas en móvil. Los
importes usan `Money.Format(importe, Snapshot.Currency)`. Actualizar bloquea
llamadas simultáneas; la primera carga muestra un indicador, los refrescos
conservan los datos anteriores y un error permite reintentar.

Validación: 10/10 pruebas nuevas de componentes y 6/6 del servicio contra una
base SQL de pruebas aislada. Cubren estados vacíos, bloques omitidos, Caja
presente/ausente, divisas MXN/USD/EUR, estados de estancias, escape de notas,
gráfica y destinos. No se agregaron registros de ejemplo a la propiedad.

Pendiente: revisión visual e interacción en navegador con usuarios reales de
cada perfil, escritorio, 390/320 px y modo oscuro. No hay navegador integrado;
la autorización solicitada previamente para Playwright sigue sin respuesta.
Las pruebas de render no se presentan como comprobación visual. Sin commit
ni despliegue.

Compilación final: 0 errores y 0 advertencias. Copia local actualizada en
http://localhost:5175/ (entorno UAT, salida temporal). Su conexión SQL requiere
ejecución fuera del aislamiento; se inició con la autorización correspondiente.

## Dashboard · adaptación del tablero 08 de Penpot · Codex · 9 de diciembre de 2026

Fuente seleccionada por el usuario: **08 · Dashboard / Dirección y operación ·
Referencia ejemplodash**, id `103dd190-b701-803e-8009-1264018d8bda`, página
mejoras del archivo de Penpot. Se abrió la captura completa y la del bloque de
Control operativo, y se leyeron medidas y estilos de sus capas.

Adaptada la composición al frontend existente: cabecera «El pulso de tu hotel»,
indicadores independientes, gráfica amplia con resumen lateral de recepción,
tabla de reservas esperadas hoy y rejilla de seis tarjetas de Control operativo
(Avisos, Insumos, Equipaje, Atención al huésped, Caja e Ingresos del mes).
Cada bloque sigue condicionado al contrato recibido. Tipografía, tamaños de
botones y escalas de texto siguen las clases de AuraStay; no se copian los
textos pequeños de la referencia ni se cambia la navegación global.

`DashboardControlCard.razor` homologa iconos, etiquetas de estado, valores y
enlaces inferiores. Llegadas y salidas conservan hora, saldo, estado, huéspedes
y notas. Avisos, insumos y rendimiento tienen detalle desplegable. El CTA Nueva
reserva utiliza la ruta existente `/hospitality/bookings?nueva=1`. Fecha de hoy
informativa, sin simular un filtro de fechas. Columnas apiladas en móvil, tablas
con desplazamiento propio y variables para ambos temas.

**Datos que necesita exponer Claude para completar los nuevos bloques de la
referencia:** no se cambió `DashboardService` ni `DashboardModels`.

| Bloque de Penpot | Ampliación del contrato requerida |
|---|---|
| Ingresos de hoy y gráfica del día | Total diario, desglose hospedaje/restaurante, meta diaria, comparación anterior y serie por franjas horarias, con el criterio contable de Reportes |
| Quién está en turno | Personal realmente asignado al turno vigente, horario, puesto y estado; no inferirlo de usuarios existentes ni del responsable de Caja |
| Metas del equipo | Responsable, indicador, resultado/meta, avance y estado del periodo; reutilizar las reglas de Metas del personal |
| Restaurante hoy | Ingresos, reservas/comensales del día, mesas ocupadas/capacidad, pedidos activos y próximas reservas de mesa |
| Paquetes que se acercan | Paquetes reales de los próximos siete días con fechas, noches, reservas, inclusiones y destino |

Revisado `staydatabase.md`: existen datos de restaurantes/reservas, metas del
personal y turnos de caja. Lo que falta aquí es su exposición en el contrato del
dashboard, no se declara que falten esos módulos en el sistema. Los turnos de
caja no representan por sí solos la plantilla en turno, ni la agenda pública se
presenta como paquetes. Hasta ampliar el contrato, los ingresos se identifican
como mensuales y la gráfica como noches de la semana; no hay datos ilustrativos.

Validación de la adaptación: 12/12 pruebas de componentes aprobadas, incluida
la omisión de bloques, las divisas, las estancias y el resumen de pendientes.
El resumen solo cuenta áreas recibidas con avisos sin leer, insumos por reponer,
equipaje vencido/objetos sin entregar y conversaciones/pedidos pendientes. Una
caja sin turno no se considera un pendiente por sí sola.

Revisión visual pendiente: no hay navegador integrado; se solicitó permiso para
usar Playwright de acuerdo con la skill de diseño. No se afirma fidelidad visual
verificada sin comparar la implementación con la captura del tablero 08.

Validación final de esta adaptación: 12/12 pruebas aprobadas y compilación sin
advertencias. Copia local actualizada en http://localhost:5175/. Sin commit
ni despliegue.

## Dashboard · corrección de apariencia tras revisión del usuario · Codex

El usuario rechazó la primera adaptación por genérica y poco fiel al tablero
08. Se volvió a abrir la captura de Penpot y a leer sus proporciones y escala
tipográfica. Se comprobó por HTTP que el CSS del dashboard sí se estaba
sirviendo. Un problema concreto era que los h2 con clase card-title fuera de
card-header heredaban el tamaño de h2, mientras los indicadores usaban h5:
la jerarquía no correspondía al diseño.

Ahora los paneles usan clases propias dashboard-panel y dashboard-panel-body,
sin heredar el aspecto de custom-card. Título principal 28 px, indicadores
30 px, títulos de sección 16 px y valores operativos 28 px, con controles
btn-sm y la fuente existente. La gráfica y recepción tienen proporción 1.62:1,
en lugar de 2:1; cuatro indicadores en escritorio y control operativo en tres
columnas. Bordes finos, radios de 10 px, iconos de contorno sobre recuadros
suaves y etiquetas planas reproducen la apariencia de la referencia.

Paleta de estado aislada: avisos críticos sin leer en coral, pendientes en
ámbar, estados normales en el color primario e ingresos en azul. Variantes
oscuras explícitas. Tablas con cabecera suave, textos legibles y filas sin
el borde inferior final. No se cambian datos, permisos ni contratos.

La comprobación visual real sigue pendiente: no hay navegador integrado y
no se recibió autorización para Playwright. No se afirma equivalencia visual
por el solo hecho de compilar o pasar pruebas.

Validación final de esta corrección: 12/12 pruebas aprobadas, compilación sin
advertencias y copia local actualizada en http://localhost:5175/.

## Dashboard · información operativa e interacción · Codex · 9 de diciembre de 2026

El usuario volvió a señalar que el panel no informaba y la gráfica solo parecía
un título. La revisión anterior había comprobado compilación y CSS, pero no
había contrastado una página autenticada con los datos del entorno utilizado.

Comprobación de solo lectura a SQL local: AuraStay_UAT tiene una propiedad,
cero unidades activas y cero estancias para hoy. AuraStay (Development) tiene
ocho unidades activas, una estancia para esta noche y una llegada ya recibida.
Hay un bloqueo vigente esta noche y dos salidas pendientes. No se insertaron
registros para llenar el panel ni se cambiaron DashboardService o sus modelos.
Se solicitó al usuario la URL que está viendo para descartar otra instancia;
esa respuesta sigue pendiente.

### Cambios de contenido

- DashboardWeek sustituye el título genérico por «Ocupación y habitaciones
  libres», fechas reales, ocupación ponderada, noche de mayor demanda y
  llegadas del periodo. Las series comparan ocupadas con libres: libres se
  calcula como capacidad vendible menos ocupadas, sin llamar libres al total
  de capacidad. Los bloqueos se explican en pantalla.
- Siete botones permiten elegir una noche y cambian sus cifras de ocupadas,
  libres y llegadas sin otra consulta. Fechas, porcentajes y libres permanecen
  renderizados en HTML aunque no se dibuje ApexCharts. Sin capacidad se
  muestra un estado explicativo, sin barras inventadas.
- DashboardToday presenta «Qué atender hoy»: aviso prioritario, próxima llegada
  o salida con hora/huésped/unidad, reservas sin confirmar, saldo, insumos,
  conversaciones, pedidos y equipaje. Cada asunto tiene destino al módulo.
  Una llegada ya realizada no se presenta como pendiente.
- Avisos, insumos y comparación de ingresos están abiertos por defecto.
- Actualización automática cada 60 segundos en el circuito interactivo,
  con hora visible de la última lectura, bloqueo de consultas simultáneas
  y cancelación del temporizador al disponer la página.

### Evidencia y entorno

La revisión usa ahora Development, con los datos existentes de AuraStay.
Se habilitó HTTPS local para comprobar la cookie segura sin modificar la
configuración de autenticación. El chequeo temporal de solo lectura al
dashboard usa el acceso documentado en acceso-desarrollo.local.md, sin imprimir
credenciales, cookies ni nombres de huéspedes.

Página autenticada HTTP 200: ingresos del mes $101,580; ocupación de hoy 12.5%;
una llegada total; saldo $7,229. Las siete noches muestran 6, 4, 2, 2, 1, 0 y 4
habitaciones libres. El lunes 14 alcanza el 100% de ocupación prevista.
La llegada de hoy ya tiene check-in, por eso no aparece como pendiente.
El 12.5% superior usa ocho unidades activas; el 14.3% de esta noche en la
gráfica descuenta el bloqueo vigente y divide entre siete vendibles.

Pruebas añadidas: selección de noche con cambio de cifras y cálculo de libres,
estado sin capacidad y lista real de asuntos. Son pruebas de componentes,
no capturas ni comprobación de JavaScript en navegador. La validación visual
y la sesión interactiva real siguen pendientes de la autorización de Playwright.

Validación final: **15/15 pruebas aprobadas**, sin advertencias de compilación.
La copia de revisión queda en **https://localhost:7215/**, Development,
con certificado local de desarrollo; HTTP 5175 redirige a HTTPS. Se respetan
las demás instancias en 5153, 5162, 5173 y 5174.

El chequeo autenticado de la copia final devuelve HTTP 200 y confirma el título
informativo, resumen del periodo, siete botones de noche, detalle seleccionado,
lista de asuntos, dos salidas pendientes, seis habitaciones libres esta noche,
mensaje de mayor demanda al 100% y leyenda de actualización automática. El
script comprueba HTML recibido; no ejecuta el JavaScript de ApexCharts ni
acredita una captura visual.

## 2026-12-09 · Dashboard completo para revisión visual

El usuario autorizó mostrar datos ficticios para valorar el diseño, y después autorizó Chromium/Playwright. Esta autorización sustituye la limitación anterior de no representar bloques sin contrato en el ejemplo de diseño.

`DashboardDesignPreview.razor` y su CSS presentan el tablero 08 completo: cuatro indicadores, ingresos por hora, cinco personas en turno con asignaciones, metas del equipo con avances, llegadas, restaurante con tres metas, paquetes y seis controles operativos. Se añade Reclamos y seguimiento con prioridad, responsable, detalle y resolución ilustrativa. Hoy/Ayer, filtros, asignaciones y estados de reclamos funcionan en memoria. No se agregan tablas, servicios ni escrituras.

En Development la página inicia en **Vista de ejemplo** y permite volver a **Operación real**. UAT y producción conservan la operación real. La vista de ejemplo está identificada en cabecera y pie; sus cambios se restablecen al recargar. La integración de estos bloques nuevos con datos operativos sigue pendiente de ampliar DashboardSnapshot.

La revisión autenticada se realizó en https://localhost:7215/ con Chromium: gráfico Apex dibujado con seis barras; selección de periodo; filtro de metas; asignación del personal; resolución y filtro de reclamos; cambio a operación real y regreso. Se revisaron escritorio 1600 px, tablet 768 px, móviles 390 y 320 px y modo oscuro. Las tablas contienen su desplazamiento; se corrigió el desbordamiento de sus elementos accesibles y el contraste teal oscuro. Se conserva la tipografía y el tamaño nativo de los botones del producto.

Evidencias en `C:/Users/devjara16/AppData/Local/Temp/aurastay-dashboard-design-qa/`: referencia Penpot, captura de escritorio, comparación conjunta, detalle de reclamo, capturas responsivas y tema oscuro. La revisión anterior sin navegador queda superada por esta comprobación real. Las pruebas de componentes pasan 19/19. Consultar la última entrada de design-qa.md para el resultado visual final.

### Ajuste aprobado: fondos suaves y paginación

Los cuatro indicadores usan menta, azul, lavanda y arena suaves, con borde, icono y texto de apoyo coordinados y variantes legibles en oscuro. Se conservan tamaños, cifras y distribución.

Se agregó DashboardPager a personal, metas del equipo, reservas esperadas, metas del restaurante, reclamos y paquetes. Cada bloque mantiene su página, rango visible y total. Personal y equipo muestran tres registros por página; reservas, restaurante y reclamos muestran dos; paquetes muestran tres. Las flechas se deshabilitan en los extremos y cuando solo hay una página. Los filtros reinician a la primera página y resolver un reclamo ajusta una última página que deje de existir. No se agregaron registros de ejemplo para simular más páginas.

Validación: 19/19 pruebas de componentes; navegador autenticado con los seis paginadores, avance/retroceso, reinicio al filtrar, ajuste al resolver el último reclamo de la segunda página y página única. Capturas revisadas en escritorio, 768/390/320 px y oscuro, sin desbordamiento de página ni errores de consola. Evidencias: `C:/Users/devjara16/AppData/Local/Temp/aurastay-dashboard-polish-qa/`. Vista actualizada: https://localhost:7215/.

Se añadieron separadores de 1 px entre las personas de Quién está en turno. Usan el mismo color de borde del dashboard, adaptable al tema, sin añadir una línea al último registro ni alterar la paginación.

### Homologación de tablas con la solución

Se retiró la apariencia exclusiva de las tablas del dashboard: encabezados en mayúsculas y fondo gris, tamaños propios, bordes redondeados y celdas con espaciados distintos. Metas, reservas y reclamos usan ahora las clases nativas `table text-nowrap table-hover align-middle mb-0`. También se eliminaron las sobrescrituras visuales de la tabla de estancias en Operación real.

Los estados y las prioridades usan badges del tema; el avance usa progress/progress-bar; las acciones de reclamos reutilizan RowActions con Ver detalle. Los seis paginadores reutilizan TablePager y PageSlice, compartidos con otras pantallas. Se eliminaron DashboardPager y su CSS. Se conservan los fondos suaves de los indicadores, la composición aprobada, los separadores de turno y el comportamiento de filtros y páginas.

Validación: 19/19 pruebas y navegador autenticado. Los estilos calculados de encabezados coinciden exactamente con Reservas: fuente 13.6 px, peso 500, sin mayúsculas forzadas, padding vertical 16 px y horizontal 20 px, mismos colores de fondo, texto y borde. Se revisó la comparación conjunta `native-table-comparison.png`, junto con escritorio, móvil y oscuro. Se verificaron detalle/resolución de reclamos, paginación y filtros, sin errores de consola ni desbordamiento de página. Evidencias: `C:/Users/devjara16/AppData/Local/Temp/aurastay-dashboard-tables-qa/`. La vista queda ejecutándose en https://localhost:7215/.

## Panel de inicio: revisión de Claude y bloques de dirección · Claude · 9 de diciembre de 2026

El usuario rechazó la adaptación anterior por tres razones:

- No respetaba nuestras tablas ni tenía buscadores.
- El control operativo no le servía al dueño.
- Le faltaba información.

Corregido en la misma rama `feature/dashboard-backend`.

### Qué cambió en la pantalla

- **Fuera la Vista de ejemplo.** Se retiraron `DashboardDesignPreview` y sus
  pruebas: el proyecto no muestra cifras inventadas en ningún entorno, tampoco
  en Development. Los bloques que pedía el tablero 08 ahora salen con datos reales.
- **Nada de estilo propio.** Todo usa las piezas que ya usan Reservaciones,
  Equipaje o Pagos:
  - `card custom-card` con `card-header`/`card-title`.
  - La tira de KPI con avatar.
  - `table text-nowrap table-hover align-middle`.
  - `AppTabs`, `SearchField`, `TablePager` con `PageSlice<T>` y `RowActions`.

  `Dashboard.razor.css` pasó de 731 líneas a unas 30: solo las notas largas
  dentro de una tabla y la tira de noches.
- **Movimientos de hoy** (`DashboardMovements.razor`) sustituye a
  `DashboardStays`:
  - Pestañas Llegadas/Salidas con contador.
  - Buscador por huésped, unidad o código.
  - Filtro por estado y paginador de 6.
  - **Ver reserva** abre `/hospitality/bookings?buscar=<código>`. `Bookings.razor`
    acepta ahora ese parámetro.
  - **Cobrar** lleva a Pagos.
- **Dirección**: venta del día, ingresos del mes y metas del equipo, este con
  tabla paginada de la persona más atrasada a la más avanzada.
- **Restaurante hoy** (tabla paginada) y **Eventos y agenda**.
- **Control operativo** queda en cuatro tarjetas compactas: avisos, insumos,
  equipaje y atención al huésped. Caja se mueve dentro de **Dinero de hoy**.
- `DashboardMetric` desaparece. La tira de indicadores es ahora `DashboardKpiRow`.

### Qué se añadió al contrato

`DashboardSnapshot` suma cinco bloques opcionales al final. Cada uno es `null`
sin permiso, igual que los demás.

| Bloque | Permiso | Tipo |
|---|---|---|
| `Collections` | Pagos · ver | `DashboardCollections(Today, Yesterday, ByMethod, Outstanding, PendingCount, FailedToday)` + `DeltaPct` |
| `Sales` | Reservaciones · ver | `DashboardSales(NewBookings, NewBookingsValue, Cancellations, BySource, UnconfirmedNextWeek, OnTheBooksNextMonth)` |
| `Restaurant` | Restaurante · ver | `DashboardRestaurant(Reservations, Covers, Seated, Pending, NoShows, Cancelled, Upcoming)` |
| `Events` | Eventos · ver | `DashboardEvents(Today, NewInquiries, InReview, Upcoming)` |
| `Team` | Reportes · ver | `DashboardTeam(Goals, Achieved, AtRisk, OffTarget, Average, Members)` |

Las reglas de cada cifra están en `docs/modules/dashboard.md`.

### Lo que sigue sin datos

El tablero 08 también pedía personal en turno, reclamos y paquetes. No existen
tablas para ellos y **no se dibujan**. Cuando haya módulo, se añaden al servicio
y se anotan aquí.

### Para seguir tocando la pantalla

- No volver a introducir clases `dashboard-panel` ni tipografías propias. Si una
  tarjeta necesita algo, primero mirar cómo lo resuelve otra pantalla.
- Cualquier tabla nueva lleva `TablePager`. Si tiene más de un puñado de filas,
  también `SearchField`.
- No usar datos de ejemplo. Si un dato falta, se pide aquí.

### Comprobado

- 16 pruebas de render y 10 SQL en `tests/AuraStay.Tests/Dashboard`. Suite
  completa: 1697/1697.

### Sin probar

- En navegador: perfil de dueño y de recepción, 390 px y modo oscuro.

### Segunda pasada (mismo día)

El usuario pidió el nivel visual del tablero 08 de Penpot. El panel tiene ahora
su propio sistema pequeño en `Dashboard.razor.css`, construido sobre las
variables del tema:

- `DashboardSection` para cada tarjeta de sección.
- `.dash-kpi`, `.dash-control`, `.dash-tag` y `.dash-chip` con `data-tone`.
- Rejillas `.dash-row-*` con 24 px de separación.

Lo que se mantiene de la regla anterior:

- Las tablas siguen siendo las de la casa, con `SearchField`, `TablePager` y
  `RowActions`.
- Movimientos de hoy tiene alto y columnas fijas: no debe volver a moverse al
  cambiar de pestaña.
- No se añaden tipografías ni colores fuera del tema.

El detalle está en `docs/technical/modules/dashboard.md` → Pantalla.

## Cierre de frontend · Codex · 9 de diciembre de 2026

### Trabajo realizado y decisiones del usuario

- Se revisó el tablero **08 · Dashboard / Dirección y operación · Referencia ejemplodash** en Penpot y se adaptó su composición al frontend. El usuario pidió trabajar el diseño y mostrar personal en turno, metas del equipo, metas del restaurante y reclamos, autorizando datos ficticios para esa revisión.
- Se construyó y revisó una vista de ejemplo completa, con gráfica por hora, asignaciones del personal, avances de metas, llegadas, restaurante, seguimiento de reclamos, paquetes y control operativo. El usuario aprobó esa dirección visual.
- Después pidió fondos suaves en los cuatro indicadores: **menta en ingresos, azul en ocupación, lavanda en llegadas y arena en restaurante**, con iconos y bordes coordinados y adaptación a oscuro.
- Se añadió paginación independiente a las listas, con rango y total, reinicio al cambiar filtros y ajuste de página al resolver un reclamo. No se inventaron registros para simular más páginas.
- Se añadieron líneas divisoras suaves entre las personas de **Quién está en turno**, sin duplicar el separador inferior del paginador.
- Ante la corrección del usuario sobre las datatables, se retiraron los estilos exclusivos de las tablas y se homologaron con la solución: clases nativas de tabla, encabezados sin mayúsculas forzadas, hover, espaciado, badges y barras de avance del tema. Se reutilizaron **TablePager, PageSlice y RowActions** y se eliminó el paginador propio del dashboard.

### Validación realizada durante estas iteraciones

El usuario autorizó expresamente Chromium/Playwright. Se hicieron recorridos autenticados y capturas de escritorio de 1600 px, 768/390/320 px y modo oscuro. Se comprobaron gráfica, filtros, paginadores, asignaciones, apertura y resolución de reclamos, cambio de vista y foco de teclado. Se corrigieron el desbordamiento móvil de las tablas, el contraste de acentos oscuros y el foco ocultado por el CSS global.

La homologación se comparó visualmente con Reservas y mediante estilos calculados: encabezados con fuente de 13.6 px, peso 500, padding vertical de 16 px y horizontal de 20 px, mismos colores de texto, fondo y bordes. La última ejecución de esa versión terminó sin errores de consola ni desbordamiento de página y con **19/19 pruebas de componentes aprobadas**.

Evidencias temporales: `aurastay-dashboard-design-qa`, `aurastay-dashboard-polish-qa` y `aurastay-dashboard-tables-qa`, dentro de `C:/Users/devjara16/AppData/Local/Temp/`. La copia utilizada para esas revisiones se sirvió en `https://localhost:7215/`.

### Estado del relevo

Las pruebas y capturas anteriores corresponden a las versiones revisadas por Codex durante el diseño; **no acreditan automáticamente la versión posterior de Claude**. Las entradas de Claude inmediatamente anteriores documentan su integración con datos reales, la retirada de la vista de ejemplo y los componentes actuales. Esa integración posterior prevalece sobre las referencias históricas a DashboardDesignPreview y sus cifras ficticias.

Para continuar, conservar la dirección visual aprobada y reutilizar los componentes de la solución para tablas, búsqueda, paginación y acciones. No restaurar la vista de ejemplo eliminada basándose en entradas antiguas. La comprobación en navegador de la implementación integrada, los perfiles y los datos operativos debe partir del código actual y de los pendientes que dejó Claude.

En este cierre se actualizó **únicamente frontendhandoff.md**. No se modificó código ni se ejecutaron compilaciones o pruebas nuevas.

## Pulseras de estancia · Claude · 10 de diciembre de 2026

El frontend nuevo de la fase 3 (PR #10), sin contar el panel de inicio. El panel ya tiene su entrada en `docs/technical/modules/dashboard.md`. Se hizo con piezas de la casa (`AppDialog`, `form-control`, `input-group`, `form-check`, alertas del tema), sin maqueta en Penpot. **Está pendiente una revisión visual.**

### Componentes nuevos (carpeta `Features/Hospitality/Wristbands/`)

| Fichero | Qué es | Dónde aparece |
|---|---|---|
| `WristbandPanel.razor` + `.razor.css` | Leer y poner una pulsera, la lista de las puestas y «Devolver» | Detalle de la reserva, modal de llegada, detalle de la unidad |
| `WristbandStepModal.razor` | El paso entre «Registrar Check-in/Check-out» y la transición | Reservas y Disponibilidad |

**`WristbandPanel`**
- Parámetros:
  - `BookingId`;
  - `IdPrefix`, obligatorio si el panel sale dos veces en la página: `booking-wristband`, `unit-wristband`, `wristband-step`;
  - `Editable`;
  - `AutoFocus`, solo en el modal;
  - `OnChanged`.
- La cabecera dice «N de M puestas» y «N libres en el inventario».
- El formulario tiene el campo **Pulsera** en monoespaciada, con el botón **Poner** pegado (`input-group`). Si la estancia tiene más de una persona, aparece el selector **Para**. Debajo, el `form-text` explica el lector USB.
- La lista va en `.wristband-list`: tarjetas de una línea con borde suave, icono `ti-nfc` verde azulado, el código en monoespaciada, quién la lleva y el botón **Devolver**.
- Los avisos son `alert-success` o `alert-warning` con `role="status"`.
- Si la propiedad no tiene pulseras, sale un texto con enlace a `/devices` y no hay formulario.
- Sin permiso de edición se ve la lista, pero no aparecen el formulario ni **Devolver**.

**`WristbandStepModal`**
- **Llegada:** título «Registrar llegada · pulseras», el panel con el cursor en el campo y la nota «Faltan N por poner…». El botón principal registra la llegada aunque falten.
- **Salida:** título «Registrar salida · pulseras». Una casilla por pulsera, todas marcadas al inicio. Si se desmarca alguna, sale un `alert-warning` que dice cuáles quedarán extraviadas.
- El pie siempre tiene **Volver** y el botón principal. Mientras se guarda, los dos quedan desactivados.

### Pantallas existentes que cambiaron

- **`BookingDetailPanel.razor`:** una sección «Pulseras» antes de «Desglose», con el mismo `h6` en versalitas que las demás. Sale con `ShowWristbands`, que la página calcula una vez al abrir, y solo si la reserva está confirmada o en casa.
- **`Bookings.razor` y `Availability.razor`:** pintan el modal del paso después del de cancelación.
- **Dispositivos (`DeviceRegistry.razor`):**
  - una pulsera puesta sale «En uso» con el código de la reserva y el huésped, y el botón lleva a `/hospitality/bookings?buscar=…`;
  - el diálogo «Liberar tag reutilizable» ahora distingue los dos casos: con una reserva dice quién la lleva y ofrece **Ir a la reserva**, con un folio sigue igual.

### Para quien lo retome en frontend

- No se usó `title` nativo ni colores fuera del tema. El único color propio es el verde azulado del icono (`rgb(18,118,108)`), el mismo del portal del huésped en el panel.
- El campo de lectura **no debe perder el `autocomplete="off"`**: el autocompletado del navegador tapa la lectura del lector.
- El Enter del lector envía el formulario, así que no hay que añadir un manejador de teclas.
- **Sin probar en navegador:** 390 px, modo oscuro, el foco al abrir el modal y el orden de tabulación del selector **Para**.

## Maqueta base del panel por perfil · Claude · 10 de diciembre de 2026

El frontend de las vistas Reservas y Restaurante, del detalle de mesa y del detalle de cabaña **sigue la maqueta [Panel de inicio · vistas Restaurante y Reservas](https://claude.ai/artifact/5kDHT6XxPgkiSvTWCoR4By)**. Es la base acordada con el usuario.

- Hay una copia en `docs/design/dashboard-views/`, con las cinco páginas.
- Su `README.md` dice qué tiene cada tablero, qué toma cada fase y los desvíos con su porqué.
- **Fase 4:** el tablero «Detalle de mesa» (`Mesa.dc.html`) es la referencia para la comanda por silla, la cuenta, las alergias por bandera y los tiempos del servicio.
- Cualquier cambio visual en estas pantallas se compara primero contra la maqueta. Si se aparta de ella, se anota en la tabla de desvíos.

## Fase 4 · Servicio, Cuentas y Propinas: mejoras visuales para Codex · Claude · 11 de diciembre de 2026

El usuario probó las tres pantallas en local, funcionan, y pidió que **Codex haga las mejoras visuales**. La lógica, los permisos y la base están cerrados y probados (1782/1782). Este trabajo es **solo de presentación**.

- **Rama:** `feature/table-service-visual`, que sale de `develop` con la fase 4 ya fusionada (PR #10 y #11).
- **Cómo se sube:** una PR a `develop`. Nada a `uat`.
- **La maqueta aprobada:** tableros Servicio, Cuentas y Propinas de [la maqueta](https://claude.ai/artifact/5kDHT6XxPgkiSvTWCoR4By). Hay copia en `docs/design/dashboard-views/` (`Servicio.dc.html`, `Cuentas.dc.html`, `Propinas.dc.html`). Los desvíos ya aceptados están en el `README.md` de esa carpeta. Si cambias algo respecto a la maqueta, anótalo ahí.
- **Las notas técnicas:** `docs/technical/modules/table-service.md`, en el apartado «Pantallas».

### Dónde está cada cosa

| Pantalla | Ruta | Archivo |
|---|---|---|
| Servicio | `/restaurant/service` (`?restaurante=`, `?mesa=`) | `Features/Restaurant/TableService/Service.razor` |
| Cuentas | `/restaurant/checks/{mesa}` | `Features/Restaurant/TableService/Checks.razor` |
| Propinas | `/restaurant/tips` | `Features/Restaurant/TableService/Tips.razor` |
| Alergias de una silla | componente | `Features/Restaurant/TableService/FlagPicker.razor` |
| Comanda en el panel | `/inicio/mesa/{id}` | `Features/Dashboard/DashboardTableDetail.razor`, tarjeta «Comanda» |
| Estilos | — | `wwwroot/table-service.css`, con el prefijo `ts-` |
| Textos y colores de estado | — | `Features/Restaurant/TableService/Models/TableServiceText.cs` |

Los estilos van en una hoja global, cargada con `<HeadContent>` en cada página, porque el CSS aislado de la página no llega a `FlagPicker`. Si los pasas a CSS aislado, usa `::deep` o mueve el selector dentro de la página.

### Lo que se pide

1. **Homologar la cabecera.** Las tres pantallas usan una cabecera propia de la maqueta (`.ts-head`). El resto de Restaurante usa `page-header-breadcrumb`, con migas y título `fs-18`. Decide con el usuario cuál queda. Si se homologa, que sea igual en las tres.
2. **Modo oscuro.** `table-service.css` tiene colores pastel fijos: tarjetas blancas, fondos `#f8fafc`, tinta `#1e293b`. Hacen falta las variantes para el tema oscuro de Vyzor, o pasar a sus variables.
3. **Tableta y móvil.** El mesero usa tableta.
   - Revisa 768 px y 1024 px en las dos orientaciones, y 390 px.
   - En Servicio, las tres columnas (Mesas, Mesa y Carta) se apilan con `flex-wrap`. En tableta vertical, la Carta queda muy abajo de la silla que está pidiendo. Propón algo: la carta fija, en un panel lateral o en un cajón.
   - Las píldoras de turno no deben desbordar la cabecera.
4. **Servicio.**
   - El aviso de choque de alergia y el botón de segundo toque «Ya confirmé, servir» (`ts-act-danger`) tienen que verse claros, sin ser alarmistas.
   - El selector de alergias (`FlagPicker`) se abre debajo de la silla. Revisa que no empuje mal la lista.
   - El formulario «Sentar sin reserva» es muy básico: nombre y personas. Puede ir en línea o en un modal.
5. **Cuentas.**
   - En «Por grupos», el grupo de cada silla (A, B, C) solo sale como texto. La maqueta lo pinta con un color por grupo.
   - La propina solo se elige en porcentaje (sin, 10, 15 o 20 %). Si el usuario quiere un monto libre, el servicio ya lo acepta: `CheckPayment.Tip` es un decimal. Solo cambia la pantalla.
   - El recibo de la cuenta cobrada (`.ts-ok`) puede parecerse más al de la maqueta.
6. **Propinas.**
   - En el reparto «A mano», el monto se teclea en un `input`. La maqueta usaba botones de −/+ 50. Elige con el usuario.
   - Revisa la tabla en móvil: hoy usa `table-responsive`. Compárala con la homologación de tablas del 9 de diciembre.
7. **Comanda en el detalle de mesa.** Hoy es una lista simple por silla. La maqueta `Mesa.dc.html` la pinta más rica: el estado de cada platillo como chip y los tiempos del servicio.
8. **Estados vacíos y de carga.** Hoy son texto en una tarjeta («Cargando el servicio…», «Elige una mesa de la lista.»). Puedes usar el patrón `DashboardEmpty` o el de la casa.

### Lo que no se toca

- **Los servicios, los modelos y los textos de error** que devuelven:
  - `TableServiceDesk`;
  - `TableOrderStore`, `TableCheckStore` y `TipPayoutStore`;
  - `TableCheckRules` y `DietClash`.
- **Los permisos:**
  - **Ver** enseña todo, sin botones;
  - **Editar** comanda y cobra;
  - **Crítico** reparte.

  La pantalla ya oculta los botones según `Desk.AccessAsync()`.
- **Las reglas de la casa:**
  - sin `title` nativo;
  - paleta pastel con texto en tono oscuro;
  - identificadores en inglés;
  - en el código solo `<summary>`;
  - nada de `sed -i`.
- **La prueba del panel** `RestaurantViewTests.The_table_detail_shows_the_order_by_seat` busca estos textos: «Arrachera (servido)», «Consumo $670», «choca con una alergia» y el enlace a la cuenta. Si cambias esos textos, actualiza la prueba.

### Para probar en local

- La base local ya tiene las migraciones `WristbandAssignments` y `RestaurantTableOrders`. Si se usa otra base, se aplican con `dotnet ef database update`; solo agregan.
- **Para cobrar** hace falta una caja abierta en Pagos.
- **Para repartir** hace falta el permiso «Crítico» de Restaurante.
- **El recorrido completo:**
  1. sentar sin reserva;
  2. marcar una alergia en una silla;
  3. pedir un platillo que choque con ella;
  4. mandar a cocina;
  5. servir lo de cocina, que deja en cocina el platillo que choca, y luego «Ya confirmé, servir»;
  6. ir a la cuenta y cobrar en «Pago parcial»;
  7. repartir en Propinas.

## Reservas · cuadrícula de cuartos y paginación · Codex · 11 de diciembre de 2026

El usuario pidió mejorar primero la distribución y el diseño de los cuartos en `https://localhost:7201/?vista=reservas`. Se capturó la vista real, se presentaron tres propuestas y eligió la primera: cuadrícula con puertas ilustradas y ficha lateral. Añadió la petición de un paginador para cuando haya más cuartos.

### Implementado

- `DashboardDoors.razor` sustituye el plano SVG que encogía todos los cuartos por tarjetas independientes con nombres completos, categoría real, estado, huésped, personas y portal.
- Búsqueda por cuarto, categoría, huésped o folio, sin distinguir acentos ni mayúsculas. Filtros combinables de categoría y estado, con contadores y estado vacío que permite limpiar.
- Selector de los siete días ya disponibles. Los totales del día se calculan sobre todas las unidades y la ficha corresponde a ese día; no se abre el detalle de hoy desde una fecha futura.
- `TablePager` y `PageSlice<DoorUnit>` de la solución: **8 cuartos por página**, con selector de **16 o 24**, rango, anterior, siguiente y números. Filtros, búsqueda, día y tamaño reinician la página. La selección permanece dentro de la página visible.
- `DashboardRoomDetail.razor` es presentacional: conserva reserva exacta, fechas, saldo, portal y pulseras. Cuarto libre ofrece nueva reserva con unidad y fechas; mantenimiento y bloqueo no la ofrecen.
- Escritorio con cuatro o tres columnas y ficha lateral según el ancho real del bloque. Tableta estrecha y móvil con dos columnas; al tocar un cuarto, su ficha se abre después de la pareja de tarjetas y se puede plegar al tocar de nuevo. No se despliega de entrada para dejar recorrer los cuartos.
- Seis ilustraciones generadas desde la propuesta elegida, optimizadas a WebP con transparencia, dentro de `wwwroot/assets/images/rooms/`. «Sale y llega» comparte ilustración de llegada pero conserva su etiqueta e icono.
- CSS aislado con superficies del tema, variantes de estado y acentos adaptables a oscuro; sin nuevos estilos globales de tabla. Los movimientos del día preceden ahora a indicadores y accesos en `DashboardReceptionContent`.

### Validación y límites

- Compilación sin errores ni advertencias; **53/53 pruebas** de `ReceptionViewTests` y `DashboardRenderingTests` aprobadas. Incluyen una propiedad de 19 cuartos solo en la prueba para recorrer páginas; no se inventaron unidades en la aplicación.
- Chromium/Playwright autenticado: búsqueda, filtros, vacío, limpieza, selección, fechas, enlaces, foco de teclado, oscuro y anchos 1568, 1280, 1024, 768, 390 y 320 px. Sin errores JavaScript ni de consola en la ejecución final.
- El bloque de cuartos no desborda. A 320 px el documento existente tiene 7 px adicionales incluso ocultando este bloque; queda documentado para una revisión general, sin ocultarlo con CSS global.
- No se modificaron servicios, modelos, permisos ni datos de reservas; no se ejecutó una suite SQL completa nueva ni se probó hardware físico.
- Evidencias temporales: `C:/Users/devjara16/AppData/Local/Temp/aurastay-reservations-design/`. Comparaciones conjunta y enfocada revisadas. Informe: `design-qa.md`, `final result: passed`.
- Actualizados `docs/technical/modules/dashboard.md` y los desvíos de `docs/design/dashboard-views/README.md`. Aplicación local ejecutándose en `https://localhost:7201/`. Sin commit, PR ni despliegue en este turno.

## Restaurante · propuesta 3 y directorio de mesas

**Codex · 11 de diciembre de 2026.** El usuario pidió mejorar el diseño de Restaurante mediante propuestas y eligió la tercera: directorio de reservas con ficha de mesa. Implementado en `/?vista=restaurante`.

- `DashboardFloor` conserva restaurante y turno y añade búsqueda por comensal, unidad y dieta, filtros por estado y paginador nativo de 8/16/24. Contadores del turno completo; canceladas excluidas y no-shows sin sumar cubiertos.
- La selección se limita a la página visible y se corrige al cambiar filtros o refrescar datos. La búsqueda ignora acentos. En móvil, tocar una fila abre o pliega su ficha en la lista; en escritorio aparece a la derecha.
- `DashboardDiningDetail` presenta nombre, estado, turno, personas, origen, nota original de dieta y enlaces reales a «Ver mesa» y «Abrir servicio». No deduce alérgenos ni confirma comunicación con cocina.
- Tres ilustraciones generadas de mesas redonda, cuadrada y larga, optimizadas WebP transparentes. Son decorativas, no un plano físico ni una asignación de sillas. La cantidad escrita usa el dato real.
- El salón aparece primero. Cubiertos, atención, indicadores y semana se mantienen en «Resumen del día e indicadores», abierto inicialmente (cambio del 14 de diciembre, a petición del usuario). Colores del tema, oscuro, foco y ajustes por ancho del contenedor mediante CSS aislado.
- No se modificaron servicios, modelos, permisos, reglas de operación ni registros SQL. Servicio, Cuentas y Propinas siguen siendo otro alcance.

Validación: compilación sin errores ni advertencias; **66/66 pruebas** de `RestaurantViewTests`, `ReceptionViewTests` y `DashboardRenderingTests`. Chromium comprobó datos reales, restaurante vacío, búsqueda, estados, notas de dieta, selección, enlaces, teclado, oscuro y anchos 320–1568 px, sin errores JavaScript ni desbordamiento del bloque. Seis reservas para comparar la propuesta y 19 para recorrer páginas viven exclusivamente en un host temporal de pruebas; la aplicación conserva los datos locales reales.

Evidencias: `C:/Users/devjara16/AppData/Local/Temp/aurastay-restaurant-design/`. Comparaciones conjunta y de ficha revisadas en `design-qa.md`. La aplicación queda ejecutándose en `https://localhost:7201/`, con compilación aislada en `C:/Users/devjara16/AppData/Local/Temp/aurastay-dining-final/`. Cambios locales sin commit, PR ni despliegue.

## Servicio · pedido por silla y carta contigua

**Codex · 11 de diciembre de 2026.** El usuario pidió rediseñar `/restaurant/service?restaurante=…&mesa=…` con maqueta y propuestas y eligió la **segunda imagen mostrada**, `exec-10921b08-c724-45cd-ae6c-88b118146d5c.png`: dos columnas, foco en la silla que pide, carta al lado y resumen de mesa abajo.

- `Service.razor` conserva la carga, permisos, errores y callbacks a `TableServiceDesk`. Se cambia la columna de mesas por un selector compacto con restaurante y turno. Se limpia la ficha cuando el turno elegido no incluye la mesa. «Sentar sin reserva» sigue en un formulario plegable; cancelar no escribe.
- Nuevo `ServiceWorkspace.razor`, presentacional: ilustración existente, nombre y estado reales, selector de sillas, pedido activo, otras sillas en `details`, carta con búsqueda sin acentos y selector de destino. El total y las acciones siguen siendo de toda la mesa, aunque una silla esté plegada.
- Las alergias de mesa/silla siguen cruzándose con `DietClash`. Un choque de otra silla permanece visible fuera de su sección plegada. «Ya confirmé, servir» y la exclusión de choques del servido por lote conservan el comportamiento existente. No se cambiaron modelos, stores, reglas de cobro ni permisos.
- Por debajo de 680 px de contenedor, Comanda/Carta alternan en el mismo espacio, manteniendo la silla seleccionada y el resumen al pie. Grupos grandes conservan selector de sillas con altura limitada y desplazamiento. Modo oscuro mediante variables del tema, foco visible de 3 px y acciones con `.btn`, sin modificar sus medidas nativas.
- Reutilizadas las mesas WebP de la familia ya aprobada. Sin imágenes nuevas ni datos de demostración en la propiedad. `FlagPicker.StandardButtons` solo activa botones nativos para este consumidor; Cuentas, Propinas y su CSS compartido conservan la presentación anterior.

**Validación:** 39/39 pruebas de `ServiceWorkspaceTests` (siete casos nuevos), `RestaurantReadOnlyRenderingTests`, `TableCheckRulesTests` y `Dashboard.RestaurantViewTests`. Compilación correcta; persiste el aviso NU1902 de `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.0.15, sin cambios en dependencias. Chromium validó la mesa local pendiente sin escribir y un host temporal aislado con silla 2 activa, tres platillos y alergia a mariscos. En ese host se probaron agregar/quitar, envío y servido, segundo toque, consulta, búsqueda, cambios de silla, teclado, oscuro, 40 sillas y anchos 320–1568 px. Sin errores JavaScript ni desbordamiento horizontal en la ejecución final. No se repitió toda la suite SQL ni un dispositivo físico.

Evidencia: `C:/Users/devjara16/AppData/Local/Temp/aurastay-service-design/`, comparaciones general y de silla revisadas. Informe completo en `design-qa.md`. Notas en `docs/technical/modules/table-service.md` y desvíos en `docs/design/dashboard-views/README.md`.

**Ejecución:** se conserva la instancia de Visual Studio del usuario en 7201. La revisión del código nuevo se abre en `http://localhost:5177/restaurant/service?restaurante=b1a5a000-0000-4000-8000-000000000001&mesa=01a26727-3f50-741b-b54e-13bf45d5421a`, con binarios temporales de `aurastay-service-tests`. Para ver el código nuevo en 7201, recompilar desde Visual Studio. No iniciar otra instancia sobre ese puerto. Cambios locales sin commit, PR ni despliegue.

## Detalle de mesa · propuesta 2

**Ajuste posterior solicitado:** «Datos de la reserva» aprovecha el ancho con titular destacado, cuatro datos en dos columnas, iconos, separadores y fondo teal suave adaptable al tema. Compilación correcta y Chromium en claro, oscuro, 768/390/320 px sin desbordamiento. Revisión actual en 5177 con binarios de `aurastay-table-detail-accent`.

**Iconos y comanda vacía:** por petición posterior, los cinco campos de reserva destacan sus iconos en bases teal. «Todavía no pide» usa panel lila, cubiertos y reloj, con indicación para registrar el primer platillo en Servicio. Sin cambios de lógica ni medidas de botones. La revisión posterior usa `aurastay-table-detail-icons` en el mismo puerto 5177.

**Codex · 11 de diciembre de 2026.** El usuario pidió mejorar `/inicio/mesa/01a26727-3f50-741b-b54e-13bf45d5421a` y eligió la segunda imagen mostrada, `exec-2b649652-45de-4ba4-bf70-9f0f0626f877.png`.

- `DashboardTableDetail` cambia el plano SVG por las ilustraciones WebP ya aprobadas y agrupa dos columnas: mesa/reserva y personas/dieta/comanda. Conserva titular, acompañantes, menores y nombres desconocidos, origen, enlace a estancia y nota original de dieta.
- La comanda muestra cantidades, notas, precios y estados por silla. Mantiene consumo, pagado, cuenta y aviso de choque. Excluye canceladas de líneas y alertas, y descarta una comanda cuyo identificador no corresponda a la reserva actual. Sin cambios en modelos, servicios ni permisos.
- Otras mesas del turno en un desplegable con nombres completos; se oculta cuando solo hay una. En móvil «Abrir Servicio» sube a la navegación, sin duplicar acciones visibles. Listas largas de personas y pedido tienen desplazamiento acotado.
- CSS aislado con superficies del tema, oscuro y foco de 3 px. Botones nativos: Chromium confirmó la misma altura 37.5 px, fuente 13 px, padding 8 × 22 px y radio 8 px que «Actualizar». No se generan nuevas imágenes ni se añaden operaciones de escritura.
- Se ajustó el encuadre para mostrar completas las mesas cuadradas/largas y se evitó que una comanda extensa estire la columna de reserva y genere un hueco sobre sus datos.

**Validación:** 61/61 pruebas entre `RestaurantViewTests`, `DashboardRenderingTests` y `ServiceWorkspaceTests`. Cinco casos nuevos para las familias de mesa de 2/4/12 personas, reserva de comanda y canceladas; se actualizó la expectativa de estados del pedido para chips separados. Compilación correcta con aviso NU1902 ya existente de Identity 10.0.15, sin cambios en dependencias.

Chromium comprueba la reserva real pendiente sin escribir, el enlace a Servicio y la actualización. Un host temporal prueba comanda, alergias, estancia, otras mesas, 40 personas y «No llegó», solo en memoria. Se revisaron escritorio, tableta, 390/320 px y oscuro; evidencia en `C:/Users/devjara16/AppData/Local/Temp/aurastay-table-detail-design/`, comparaciones general y enfocada. Informe en `design-qa.md`. No se repitió la suite SQL completa ni un dispositivo físico.

**Revisión:** `http://localhost:5177/inicio/mesa/01a26727-3f50-741b-b54e-13bf45d5421a`, binarios de `aurastay-table-detail-tests`; el CSS final se regeneró con compilación aislada `aurastay-table-detail-style`. Visual Studio conserva su puerto 7201 y recoge el cambio al recompilar. No iniciar otra instancia allí. Documentación técnica y desvíos actualizados; cambios locales sin commit ni despliegue.

## Cierre de Codex para el lunes 14 de diciembre

**12 de diciembre de 2026.** El frontend solicitado está implementado en `feature/table-service-visual`. Este cierre complementa el apartado 91 de Claude y corrige su descripción provisional de Servicio. Conservar todos los cambios locales, incluidos los archivos nuevos y las ilustraciones; no restaurarlos por considerarlos ajenos a esta última corrección.

### Decisiones vigentes

- Reservas: cuadrícula de cuartos, ilustraciones de puertas, búsqueda, filtros y paginación 8/16/24.
- Restaurante: propuesta 3, directorio y ficha con mesas ilustradas, búsqueda, filtros y paginación. Botones homologados con `.btn` nativo.
- Detalle de mesa: última maqueta aprobada con reserva teal, cinco datos con iconos, Dieta y alergias mejorada y comanda vacía como ticket. Referencia `exec-5382a87a-33c4-40d2-9d48-c56899255ab4.png`.
- Servicio: referencia definitiva `exec-cb47b85e-b7cc-4e07-886d-c9f65d1ccaab.png`. Tres columnas: `ServiceTableDirectory` a la izquierda, todas las sillas abiertas en `ServiceWorkspace` al centro y carta a la derecha. Directorio con búsqueda, filtros y paginación; acciones del platillo en menú de puntos. La propuesta anterior de una silla abierta y las demás plegadas queda sustituida. Se mantienen permisos, callbacks, cantidades, estados y confirmación de alergias.
- Propinas: propuesta 3, estados vacíos con movimiento breve y respeto a movimiento reducido. Preservar `.tips-history { margin-bottom: 3rem; }`: se comprobaron 48 px de separación exterior inferior. El calendario compartido `AppDatePicker` tiene `Min = Max = Desk.Today`, con validación también en el callback; solo hoy, sin meses ni años alternativos. La acción se llama «Ver día del servicio». Esta restricción pertenece a Propinas; no bloquear calendarios históricos de otros módulos.

### Comprobaciones y límites

Compilación final correcta en `%TEMP%/aurastay-service-reference-final`, con el aviso NU1902 ya existente de Identity 10.0.15. Última ejecución: **44/44 pruebas** entre `ServiceWorkspaceTests`, `ServiceTableDirectoryTests`, `TipsWorkspaceTests`, `AppDatePickerTests`, `RestaurantReadOnlyRenderingTests` y `TableCheckRulesTests`. No equivale a la suite completa: los 1782 casos que cita Claude son de una ejecución anterior a este cierre.

Chromium comprobó tres columnas, todas las sillas, búsqueda/filtros, pedido y confirmación de alergias en memoria, consulta, oscuro, móvil hasta 320 px y 40 sillas, sin errores de consola ni desbordamiento. Propinas mostró un único día habilitado y ningún mes/año alternativo. Informe en `design-qa.md`; capturas y comparación con la referencia en `%TEMP%/aurastay-service-reference-qa/`. No hubo escrituras de prueba en SQL ni cambios de servicios, modelos, dominio o infraestructura. No se probó un dispositivo físico.

La reserva real consultada ya tenía consumo al cierre; no confundirla con la maqueta. El directorio depende del día y turno reales: una reserva enlazada de otro día puede abrirse sin aparecer en el directorio de hoy. La muestra visual comparativa se ejecutó en un host temporal en memoria, sin insertar datos de demostración en la base.

### Arranque del lunes

1. Leer este cierre, el apartado 92 de `aurastayprogress.md` y cualquier anotación posterior de Claude; revisar `git status` antes de editar.
2. Recompilar desde Visual Studio para ver el código actual en `https://localhost:7201`. No iniciar otra instancia en ese puerto: provoca el error de dirección ocupada. La revisión separada usó 5177; al retomar comprobar si sigue activa y reconstruirla si hace falta, sin depender de procesos ni temporales persistentes.
3. Revisar Servicio en `/restaurant/service?restaurante=b1a5a000-0000-4000-8000-000000000001&mesa=01a26727-3f50-741b-b54e-13bf45d5421a` y Propinas en `/restaurant/tips`, con la fecha real del lunes. El límite del calendario debe seguir `Desk.Today`, no la fecha fija de las capturas del sábado.
4. Continuar la revisión de integración indicada por Claude: detener la app antes de la suite completa normal, comprobar convenciones, paleta, ausencia de `title` nativo y peso de imágenes. Decidir el destino de `design-qa.md` al preparar la entrega. No dar por ejecutada esa revisión completa.
5. Cuentas no recibió un rediseño en esta sesión. Si se retoma la fase 4 visual completa, revisar ese alcance con el usuario. No hay autorización nueva para commit, PR, fusión o despliegue; conservar el cierre local hasta la siguiente instrucción. Nada a UAT.

Guía de ilustraciones: `docs/design/illustration-guide.md`. Notas vigentes: `docs/technical/modules/table-service.md`, `docs/technical/common/ui.md` y `docs/design/dashboard-views/README.md`.


## Detalle de unidad · propuesta 1 · Codex · 14 de diciembre de 2026

El usuario eligió la primera imagen mostrada para `/inicio/unidad/0199c0de-0002-7000-8000-000000000000`: `exec-9f01b4e2-dc64-43a5-9b94-967ad8c89297.png`, en `%CODEX_HOME%/generated_images/01a2752e-63fd-7172-88dc-a1e5cba64849/`.

- `DashboardUnitDetail` sustituye el plano SVG por la puerta WebP del estado real. Dos columnas: ilustración y estancia con cabecera teal, iconos, folio, fechas y saldo; huéspedes y accesos con el `WristbandPanel` existente. Pedidos debajo, con vacío compacto o líneas reales con canal, hora local, estado y total.
- Otras unidades en `details` con nombres completos y unidad actual marcada. Listas extensas con desplazamiento acotado; móvil apila las columnas. CSS aislado, variables del tema y foco visible. Botones conservan 37.5 px de altura, 13 px de fuente, padding 8 × 22 px y radio 8 px.
- Se conservan permisos, servicios, modelos, operaciones y condiciones para nueva reserva. Sin pulseras asignadas/devoluciones de prueba ni datos ficticios en SQL. No se probó hardware ni se ejecutó la suite SQL completa.

Validación: compilación final correcta en `%TEMP%/aurastay-unit-detail-final`, con aviso NU1902 preexistente de Identity 10.0.15; 53/53 pruebas de `ReceptionViewTests` y `DashboardRenderingTests` aprobadas. Chrome comprueba reserva real, formulario sin envío, teclado, selector de unidades, enlaces, actualizar, oscuro y anchos 320/390/768/1024/1280/1568 sin desbordamiento ni errores de consola. Evidencia y comparación en `%TEMP%/aurastay-unit-proposals/`; informe añadido en `design-qa.md`.

Revisión: `http://localhost:5181/inicio/unidad/0199c0de-0002-7000-8000-000000000000`. Visual Studio conserva 7201; recompilar allí para ver el cambio. Cambios locales sin commit, PR ni despliegue.


## Ficha de acceso y Cajas de hoy: mejoras visuales para Codex · Claude · 14 de diciembre de 2026

**El encargo:** mejorar el frontend de las pantallas nuevas de perfiles y cajas. Hoy funcionan con datos reales y pasan las pruebas, pero están maquetadas con utilidades de Bootstrap y les falta el acabado del resto del panel. Es trabajo **solo visual**: no se tocan servicios, modelos, permisos ni reglas.

### Referencia aprobada

- La maqueta que aprobó el usuario está en https://claude.ai/artifact/8rzBEVE6UGLx3sxHCz3KLa. Tiene los tableros «Ficha de acceso», «Excepción», «Mi caja» y «Cajas de hoy».
- Va en paleta pastel combinada y con el texto en tono oscuro. Nada de bandas oscuras ni de `title` nativo.
- Valen también el tema oscuro, la adaptación hasta 320 px, el foco visible y los botones `.btn` nativos con sus medidas, sin alturas ni padding locales.

### Criterio que no se negocia: «no somos RH»

La ficha guarda solo el acceso y el dinero.

- **Lo que no se agrega:** ni como campo ni como texto de ejemplo, ni sueldo, contrato, domicilio, documentos, familia, horarios, asistencia, vacaciones ni evaluaciones.
- **El recuadro «Esta ficha no es un expediente»** se queda.
- **En Cajas de hoy no hay horarios de turno ni fila «sin abrir».** Solo se ven las horas reales de apertura y cierre.

### Pantallas y archivos (los `.razor` son de Codex)

| Pantalla | Ruta | Archivo |
|---|---|---|
| Ficha de acceso | `/configuration/users-and-roles/{id}` (desde el nombre o «Ver ficha» en Usuarios y roles) | `Features/Admin/Roles/StaffProfile.razor` + `StaffCardView.razor` |
| Mi actividad | `/my-activity` (menú del usuario en la cabecera) | `Features/Admin/Roles/MyActivity.razor` + `StaffCardView.razor` |
| Agregar excepción | diálogo de la ficha | `Features/Admin/Roles/ExceptionEditor.razor` |
| Mi caja y cortes | `/hospitality/payments`, segunda pestaña | `Features/Hospitality/Payments/CashShiftPanel.razor` |
| Cajas de hoy | `/hospitality/payments`, tercera pestaña (solo con el permiso crítico de Pagos) | `Features/Hospitality/Payments/CashBoxesToday.razor` |

Estilos nuevos en `wwwroot/assets/css/aurastay.css`: `.staff-card-dot` y `.staff-card-note`. Se pueden pasar a CSS aislado.

### El contrato: no cambiar

- **Ficha:** `StaffCard` y sus registros en `Features/Admin/Roles/Models/StaffCardViews.cs`.
- **Cajas:** `CashBoxDay`, `CashBoxDayRow` y `CashRules` en `Features/Hospitality/Payments/Models/CashShiftViews.cs`.
- **Parámetros y eventos de los componentes:**
  - `OnEditAccount`, `OnAddException`, `OnRemoveException` y `OnSaveFloat`.
  - `OnDayChanged`, `OnReview` y `OnSaveRules`.
  - `CloseFloat()` y `CloseReview()`.
- **Regla de `StaffCardView`:** un botón solo aparece si la ficha lo permite (`CanGrant`, `CanSetFloat`, `CanEditAccount`) **y** la página le pasó su acción. Así «Mi actividad» sale sin botones. Hay que conservarlo.
- **Si hace falta un dato que el modelo no trae,** se anota aquí para Claude y no se calcula en la vista.

### Qué mejorar

1. **Ficha:**
   - una cabecera como la de la maqueta;
   - los cuatro indicadores con su icono y su color pastel;
   - «Qué puede hacer» con el antes y el después más legible: chips de nivel y la marca «por excepción»;
   - las excepciones vencidas, claramente apagadas;
   - «Lo que registró hoy» con más jerarquía (hora, concepto e importe) y un estado vacío con ilustración o icono, como en Propinas.
2. **Su caja:**
   - el fondo, el PIN y los cortes como en la maqueta;
   - el formulario «Darle otro» integrado y no como bloque suelto;
   - la bandera roja y la nota de revisión bien diferenciadas.
3. **Agregar excepción:**
   - un selector de nivel segmentado como el de la maqueta, que funcione con teclado;
   - una vista previa del antes y el después más visual;
   - el aviso de «es lo mismo que su perfil».
4. **Mi caja y cortes:** acercarla al tablero «Mi caja»: título «Mi caja · Nombre», el fondo con su origen y la lista de entradas y salidas. **Actualización:** el conteo a ciegas ya está implementado e integrado en el backend; la vista local conserva oculto lo esperado hasta guardar el corte. La instrucción anterior de mostrarlo queda sustituida.
5. **Cajas de hoy:**
   - la tabla por persona con estados en chips: Abierta, Cuadra, Dentro del tope, Bandera roja y Revisada;
   - el panel de revisión como tarjeta destacada;
   - las reglas en una tarjeta propia;
   - en móvil, la tabla pasa a fichas.
6. **Menú del usuario de la cabecera** (`Components/Layout/MainHeader.razor`): sigue con textos de plantilla («Tom Phillip», «View Profile», «Support»…). Solo «Mi actividad» es real. Hay que proponer al usuario cómo dejarlo, con el nombre y el correo de la sesión.

### Cómo probar

- Recepción tiene ficha propia en `/configuration/users-and-roles/0199c0de-0000-7000-8000-000000000003`. Para ver «Cajas de hoy» con datos, abre una caja desde «Mi caja y cortes».
- **No** se guardan excepciones, fondos ni reglas de prueba en SQL sin avisar al usuario.
- En la base local el fondo por defecto del hotel está en $0. Es un dato del usuario: no se corrige por él.
- Pruebas de esta parte: `StaffCardRulesTests`, `StaffCardSqlTests`, `CashShiftStoreSqlTests` y `StaffAccessRulesTests` (esta última vigila que cada página pida su módulo; `/my-activity` es la excepción a propósito).
- Notas técnicas: `docs/technical/modules/users-and-roles.md` (Ficha de acceso) y `docs/technical/modules/payments.md` (Cajas de hoy). Bitácora: apartado 96.7 de `aurastayprogress.md`.
- Seguir el flujo de siempre: proponer al usuario antes de cambiar la distribución, revisar en un puerto separado del 7201 y dejar el informe en `design-qa.md`. No hay autorización para commit, PR ni despliegue sin que el usuario lo diga.

## Pendientes de frontend para Codex · Claude · 15 de diciembre de 2026

El usuario repartió los pendientes del apartado 96.9 de `aurastayprogress.md`: la lógica la hace Claude en `feature/cash-controls` y lo visual es de Codex. Esta lista **se suma** al encargo anterior («Ficha de acceso y Cajas de hoy») y no lo reemplaza.

Las mismas reglas de siempre:

- no se toca el contrato con el servidor;
- si falta un dato, se anota aquí y no se calcula en la vista;
- se propone al usuario antes de cambiar la distribución;
- se revisa en un puerto distinto del 7201;
- sin commit, PR ni despliegue sin que el usuario lo diga.

Los puntos marcados **«espera a Claude»** dependen de un cambio de servidor que todavía no está. Cuando esté, Claude escribe aquí el contrato y quita la marca.

### 1. Conteo a ciegas en «Mi caja y cortes» (prioridad)

Decisión del usuario: quien cierra su caja **no ve lo esperado hasta guardar el corte**. Así cuenta de verdad y no acomoda su número.

Contrato (lo deja Claude en la rama):

- **`CashShiftRow.IsBlind`:** viene en `true` en la caja abierta de la sesión (`CashShiftSnapshot.Active`). En una caja a ciegas, `CashReceipts`, `CashRefunds` y el `Expected` y el `Confirmed` de cada `Banks[]` vienen en **0**, así que `ExpectedCash` **no vale y no se pinta**. Sí vienen bien el fondo de apertura (`OpeningFloat`) y la lista de salidas (`Outflows`).
- **Borrador del corte (`CashCutDraft`):** `TransferConfirmed` y `PosConfirmed` empiezan en **0**. Quien cuenta los escribe con sus comprobantes; ya no se precargan con lo esperado.
- **Las observaciones ya no son obligatorias al guardar.** Antes se pedían si había diferencia, y eso delataba el esperado.
- **Al guardar,** `SaveAsync` devuelve el `CashCutRow` con lo esperado, la diferencia de efectivo (`Difference`) y la de bancos (`HasBankDifference`). Es el primer momento en que la persona ve el resultado.
- **Explicar después:** `CashShiftService.ExplainAsync(cutId, note)` deja el motivo de la diferencia en un corte propio ya guardado. Sirve mientras gerencia no lo haya revisado.
- **Panel de inicio:** `DashboardCash.ExpectedCash` pasa a `decimal?` y viene `null` cuando la caja está a ciegas.

Qué cambiar en pantalla:

1. **`CashCutCloseModal.razor`:**
   - quitar «Esperado en caja» y «Diferencia de efectivo» del resumen (línea 6); queda solo lo contado;
   - en «Bancos y POS», quitar la columna Esperado, la Diferencia y el botón que copia lo esperado (`Match`); queda el campo Confirmado;
   - quitar el aviso de diferencias en bancos y dejar las observaciones como opcionales.
2. **Pantalla de resultado después de guardar:** contado contra esperado, la diferencia con su tono, y si hay diferencia, la opción «Explicar la diferencia», que llama a `ExplainAsync`. Si pasa del tope del hotel, decirlo sin dramatismo: gerencia la va a revisar.
3. **`CashShiftPanel.razor`:**
   - con `IsBlind`, no enseñar «Efectivo esperado en caja» (línea 11) ni los totales de cobros y reembolsos (líneas 8 y 9);
   - en su lugar, el fondo, las salidas y un aviso: «Lo esperado se ve al guardar tu corte»;
   - quitar el `title` nativo de la línea 31.
4. **`DashboardMoney.razor` y `DashboardAreas.razor`:** cuando `ExpectedCash` venga `null`, enseñar «Caja abierta» y no un importe.

Claude deja estas pantallas en su mínimo para que compilen y no enseñen el esperado. **El diseño es de Codex.**

### Lo común a 2, 3 y 4: autorización con dos PIN (servidor listo)

Desde el 15 de diciembre de 2026, el reembolso, la salida por encima del tope y el cobro con fecha de otro día usan **la misma autorización**: otra persona con el permiso crítico de Pagos y su PIN, más el PIN de quien está frente a la pantalla. Renombres:

- `RefundApprover` pasa a llamarse `CashApprover`;
- `PaymentService.RefundApproversAsync()` pasa a `ApproversAsync()`.

El modal de reembolso ya está adaptado y funciona igual. Si conviene, se puede sacar de `RefundModal.razor` un componente común (selector de quién autoriza y los dos PIN) para usarlo en los tres modales.

### 2. Salida de efectivo por encima del tope del hotel

Contrato:

- **`CashShiftService.OutflowLimitAsync()`:** el tope del hotel.
- **`CashShiftService.ApproversAsync()`:** quién puede autorizar.
- **`CashShiftService.RegisterOutflowAsync(shiftId, command, concept, amount, approval)`:** el último parámetro es un `CashApproval(ApproverId, RequesterPin, ApproverPin)`. Solo hace falta si `amount` **pasa** del tope; alcanzarlo justo no cuenta.
- **Sin autorización,** el servidor responde con `CashCutRules.OutflowApprovalMessage`.

**Resuelto en la entrega local del 15 de diciembre:** `Payments.razor` ya manda la autorización y `CashOperationModal.razor` aplica los requisitos siguientes. Falta el recorrido real en dev:

- comparar el importe con el tope mientras se teclea;
- al pasarlo, avisar cuál es el tope y pedir quién autoriza y los dos PIN;
- borrar los PIN después de cada intento.

### 3. Cobro con fecha de otro día

Contrato:

- **`PaymentService.CanBackdateAloneAsync()`:** verdadero si quien está en sesión tiene el crítico de Pagos. Entonces otro día pasa sin pedir nada.
- **Si no lo tiene,** `PaymentDraft` lleva `RequesterPin`, `ApproverId` y `ApproverPin`. La lista de quién autoriza sale de `PaymentService.ApproversAsync()`.
- **Una fecha futura** siempre se rechaza (`PaymentService.FutureDateMessage`).

**Resuelto en la entrega local del 15 de diciembre:** `RegisterPaymentModal.razor` ya manda la autorización para cobros de otro día cuando la sesión carece del permiso crítico. Conserva los requisitos siguientes; falta el recorrido real en dev:

- si la fecha no es hoy y no puede sola, avisar y pedir la autorización;
- si la fecha es hoy, no enseñar nada de esto.

### 4. PIN bloqueado

Al **quinto fallo seguido** el PIN se bloquea, y solo lo desbloquea otra persona con el permiso crítico de Usuarios.

- **Avisos del servidor:** dicen «Quedan N intentos antes de bloquearlo» y, al bloquearse, `TwoPinApproval.OwnLockedMessage` o `ApproverLockedMessage`. Basta con enseñarlos bien en los tres modales.
- **Ficha de acceso:** `StaffCardPerson.PinLocked`. Hay que enseñar «PIN bloqueado» junto a «Asignado» y «Sin PIN».
- **Desbloquear:** `StaffAccessService.UnlockPinAsync(id)`. El botón «Desbloquear PIN» solo aparece si la ficha permite editar la cuenta (`CanEditAccount`) y la persona no es uno mismo. El servidor pide el crítico de Usuarios.
- **Asignar un PIN nuevo** también desbloquea, salvo que sea el propio.
- **La lista de quién autoriza** ya no incluye a nadie con el PIN bloqueado.

### 5. Lo que ya estaba pendiente de frontend

1. **Menú del usuario de la cabecera** (`MainHeader.razor`): ya viene en el encargo anterior.
2. **Cuentas** no tuvo rediseño visual (93.3).
3. **`DoorStyle`** (90.2). El servidor ya está:
   - `UnitService.CategoriesAsync()` trae `UnitCategoryRef.DoorStyle` (vacío = se deduce del precio);
   - `UnitService.SetDoorStyleAsync(categoryId, style)` la guarda y pide editar Unidades; `null` vuelve a la regla del precio.

   Falta la pantalla, y hoy **no existe editor de categorías**. Hay que proponer al usuario dónde va: Estándar, Premium, Suite o «según precio», con la puerta dibujada (`DashboardArt.Door`).
4. **Correo** (95.4). Primero va la maqueta y después la pantalla:
   - el remitente y el dominio propio, probablemente junto al Centro de Marca;
   - el diseño de los correos de reserva al huésped (confirmación y recordatorio);
   - la vista del historial de correos (enviados y rebotados).

   Los datos de los dos últimos **esperan a Claude**.
5. **Notificaciones › reglas** (opcional, para proponer al usuario): el correo de cada aviso ya va **según el tema y por perfil**; por ejemplo, «Pago recibido» llega a quien ve Pagos. La columna «Correo» podría decirlo («a quien ve Pagos») con `StaffEmailRules.ModuleName(StaffEmailRules.ModuleOf(key))`. Las filas `email` del registro traen la dirección en `Recipient`, o `perfil: <módulo>` con estado fallido si nadie lo ve. El botón «Probar» manda el correo solo a quien prueba.

## Entrega de frontend del 15 de diciembre · Codex

Rama `feature/staff-cash-frontend`, basada en `88ef66f`. Quedan conectados los puntos 1 a 4 del relevo: autorización para salidas sobre el tope, cobros con fecha anterior, estado/desbloqueo del PIN y explicación posterior del corte. Los tres modales reutilizan `CashApprovalFields`; los PIN se limpian al intentar y al cancelar. Los servicios, modelos persistidos, permisos y reglas del servidor se conservan.

La ficha, Mi actividad, excepción y cajas reciben CSS aislado, indicadores pastel, chips, foco visible y botones nativos. Se mantiene la distribución de escritorio; los permisos y cajas pasan a fichas en móvil. El menú de cuenta muestra la sesión real y los enlaces existentes a Mi actividad y Cerrar sesión. No incorpora funciones de RH. No se reproduce como imagen la maqueta externa de Claude: el trabajo parte de las pantallas existentes y las instrucciones de este relevo.

### Datos que faltan para Claude

> **Resuelto por Claude · 15 de diciembre de 2026** (rama `feature/cash-cut-review-data`). Los dos datos ya llegan; el detalle está en `docs/technical/modules/payments.md`, sección «Revisión del corte y origen del fondo».
>
> - **`CashCutRow`** trae `IsFlagged`, `DiscrepancyLimit` (el tope congelado del corte; usarlo en lugar del actual), `ReviewedBy` (`CashAuditStamp`), `ReviewNote`, `IsReviewed` y `CanExplain`. `CashCutDetailModal` ya usa `Cut.CanExplain`. Falta el diseño: la bandera, quién revisó y su nota en el detalle y el historial.
> - **`CashShiftRow`** trae `FloatSource` (`Personal`/`Hotel`/`Manual`) y `FloatSourceLabel` para enseñar el origen junto al fondo. Las cajas de antes vienen en `null`: no enseñar nada.

- **Contrato resuelto:** `CashCutRow` entrega bandera, tope congelado y revisión. Pendiente de frontend: presentar esos datos en el detalle y el historial; usar el tope del corte, no el actual. La acción de explicar ya usa `Cut.CanExplain`.
- **Contrato resuelto:** `CashShiftRow` entrega `FloatSource` y `FloatSourceLabel`. Pendiente de frontend: mostrar el origen junto al fondo cuando no sea nulo, sin deducirlo para cajas históricas.

### Validación y revisión

- Suite completa **1989/1989**, con 19 casos nuevos de `CashFrontendTests`: límite exacto, autorización según fecha, envío/limpieza de PIN, reembolso, conteo a ciegas, resultado del corte y acciones de la ficha.
- Chromium con datos locales, escritorio/móvil/oscuro y cero desbordamiento en las medidas de ficha y Cajas de hoy. No se guardaron excepciones, fondos, reglas ni movimientos del hotel para probar.
- Artefactos de compilación: `%TEMP%/aurastay-staff-cash-frontend`; evidencia: `%TEMP%/aurastay-staff-cash-qa`. Vista de revisión en `http://localhost:5183`; Visual Studio conserva 7201.
- **Actualización del 16 de diciembre:** Cuentas, puertas por categoría, configuración del remitente/dominio, propuestas de correo y texto de Notificaciones están atendidos en la entrega 131. La revisión visual de los contratos de corte/fondo también está implementada en la entrega 130. Para conectar los envíos de reserva y el historial real faltan los contratos descritos en `docs/design/email/README.md`.
- Sin commit, PR ni despliegue. No se probaron reembolso/salida/cobro reales con dos cuentas en dev.

## Entrega de Claude · 16 de diciembre de 2026 · Tarjetas KPI v3, iconos y propuesta de Servicio

Detalle en la bitácora, secciones 140 a 143.

### Patrón de diseño nuevo: tarjetas de indicadores v3

**Toda fila de indicadores del panel usa ya un solo componente.** Está en `src/AuraStay.Web/Common/Ui/Kpis/`. No se hace una tarjeta a mano ni un `*-kpi` por pantalla: los de antes, y la paleta `.tariff-kpi`, se borraron.

- **`KpiGrid`** es la rejilla. Usa `auto-fit` con `minmax(15rem, 1fr)` y 1rem de separación, así que las tarjetas nunca quedan pegadas. A 575.98 px o menos pasa a una columna.
- **`KpiCard`** es la tarjeta:
  - `Label`, `Value`, `Icon` y `Tone`;
  - opcionales: `Suffix`, `Period`, `Caption`, `Trend`, `Meter`/`Target`, `Segments`, `Details`, `Action`, `Attention` y `Compact`.
- **Un color, un significado.** La tarjeta es blanca, y el tono va en la ficha del icono, en las barras y en los puntos.
  - `Attention` tiñe la tarjeta y cambia el periodo por una pastilla.
  - `Neutral` agrisa la cifra cuando es cero o no hay datos.
  - Tonos: Primary, Info, Success, Warning, Danger, Neutral, Purple y Orange, con valores para claro y oscuro en `KpiCard.razor.css`.
- **Sin huecos.** Si una tarjeta tiene espacio de sobra, se rellena con algo útil: un desglose (`Segments`), una barra (`Meter`) o dos datos (`Details`). Nunca con texto de relleno.
- **Sin `title` nativo,** como en el resto del panel.
- **Dónde está:**
  - Reservas, Tarifas, Motor de precios, Unidades, Extras, Cupones y Bloqueos;
  - Pagos, Cajas de hoy, Sincronización iCal, Reportes y Bodega;
  - Atención al huésped y Catálogo de servicios;
  - Agenda y Solicitudes;
  - Menús y Reservas de mesa;
  - Guardaequipaje y Objetos perdidos;
  - Notificaciones, Dispositivos y Usuarios y roles.
- **Referencia:** `docs/technical/common/ui.md`, sección de tarjetas de indicadores. La maqueta aprobada es «Tarjetas KPI», v3: https://claude.ai/artifact/M6Mu9Qh942ts4e8yqGYyyF

**Backend nuevo para el detalle de las tarjetas:**

- `BookingKpis` trae:
  - llegadas de hoy por estado: `ArrivedToday` y `ExpectedToday`;
  - `AwaitingConfirmation`, `InHouse` y `WithoutDeposit`;
  - saldos: `BalanceInHouse`, `BalanceArrivingThisWeek` y `BalanceLater`.
- `IcalKpis` trae `ExternalNightsAhead` y `ExternalUnitsAhead`, para los próximos 30 días.

### Iconos

La fuente de Tabler que se carga es un subconjunto, y un icono que no está se pinta vacío sin dar error. Se cambiaron los ocho que faltaban; la tabla está en `docs/technical/common/ui.md`. **Antes de usar un icono nuevo,** búscalo con `grep -c "\.ti-nombre:" src/AuraStay.Web/wwwroot/assets/css/icons.css`.

### Propuesta: Servicio del restaurante (`/restaurant/service`)

- **Maqueta:** https://claude.ai/artifact/SBDAyYW7JQG7CqbvqXvbWS (lienzo «Servicio del restaurante · propuesta»).
- **Opciones:**
  - **A:** comanda al centro, mesas a la izquierda y carta a la derecha, con el pulso del turno arriba.
  - **B:** las mesas en fichas arriba y una columna por silla.
- **Claude recomienda A,** con dos piezas de B: «Ocultar lo que choca con sus alergias» en la carta y «+ Alergia» directo en cada silla. El porqué está en la bitácora, 143.1.
- **Estado: esperando aprobación del usuario.** No se toca `Service.razor`, `ServiceTableDirectory.razor` ni `ServiceWorkspace.razor` hasta que elija.
- Al construirla se conserva lo que pide la sección «Servicio · propuesta 2» de `design-qa.md`: foco de 3 px, grupos de 40 sillas, alternar Comanda y Carta por debajo de 680 px, y el aviso de choque visible aunque la silla esté plegada.

### También esperando aprobación

- **Agenda del resort:** el tablero de la semana y el modal. Maqueta: https://claude.ai/artifact/5EpbguJGa1hobwCoQWUWCa

## Agenda del resort · modal de actividad · Codex · 17 de diciembre de 2026

Atendido el pedido directo de mejorar «Nueva actividad». `ActivityModal.razor` y su CSS aislado ofrecen un modal de hasta 960 px, secciones de actividad/horario y ajustes de participantes/publicación, adaptación móvil y cuerpo desplazable con acciones visibles. Ayudas para cupo, borrador y publicación; repetición con nombres accesibles y estado seleccionado explícito. También se aplica al editar. El bloque `@code` se conserva idéntico a HEAD.

Compilación aislada y 29/29 pruebas de agenda. Vista de revisión del componente real con datos en memoria en `http://localhost:5184`; evidencia en `%TEMP%/aurastay-activity-modal-qa`. La vista de revisión no persiste datos. El tablero semanal sigue fuera de este cambio. Se preserva el relevo anterior de Claude, que ya estaba modificado localmente.

## Solicitudes privadas · modal de solicitud · Codex · 17 de diciembre de 2026

`InquiryModal.razor` y su CSS aislado reciben la línea visual del modal de Agenda: hasta 1040 px, secciones de evento/contacto y seguimiento/reserva de fecha, adaptación móvil, cuerpo desplazable y acciones visibles. Se identifican los obligatorios reales y se aclara que el bloqueo de la fecha de boda solo tiene efecto al confirmar y no incluye habitaciones. Se conservan aviso de coincidencia, umbral de grupo y bloque `@code` idéntico a HEAD. Afecta a crear y editar; no cambia servicios ni contratos.

Compilación correcta, 47/47 pruebas de solicitudes y Chromium en diez combinaciones de tamaño/tema, con comprobaciones de calendario, grupo 20/21, aviso de boda, bloqueo, estado, coordinador, borrador, edición y reinicio. Todo en memoria, sin escrituras SQL. Vista local `http://localhost:5185`; evidencia `%TEMP%/aurastay-inquiry-modal-qa`. Cambios locales sin commit, PR ni despliegue; se preserva el relevo previo.

## Restaurantes y menús · modal de restaurante · Codex · 17 de diciembre de 2026

Mejorado `VenueModal.razor` y su CSS aislado en la línea aprobada de Agenda y Solicitudes. Hasta 1040 px, secciones claras de restaurante/servicio/capacidad y estado/PDF, cuerpo desplazable, pestañas y acciones visibles. Horarios usa bloques por turno, días con área de 44 px y estado accesible explícito, horas con etiquetas asociadas y avisos junto al turno. Se conservan `AppTabs`, teclado, saneamiento de `TextField`, apertura directa en Horarios, aviso del PDF y salto al horario del error. El bloque `@code` es idéntico a HEAD; no cambia servicios, modelos ni permisos. Se aplica a alta y edición.

Compilación correcta, 17/17 pruebas de reglas y consulta, y veinte combinaciones de pestaña/tamaño/tema sin desbordamientos ni errores de página. Recorrido en memoria de edición/alta, días, turnos, errores y guardado sin SQL. Vista local `http://localhost:5186`; evidencia `%TEMP%/aurastay-venue-modal-qa`. Documentación técnica y bitácora 146 actualizadas. Cambios locales sin commit, PR ni despliegue; se conserva el trabajo previo de la sesión.

**Ajuste posterior de días de atención:** iniciales centradas en botones de 44 × 44 px. Se usan variables locales `--action-padding-*` y `--action-min-height` para respetar el sistema global de botones. Compilación correcta y medición en escritorio/móvil, claro/oscuro; evidencia `centered-days-results.json` en la carpeta de QA del modal. Solo CSS.

## Reservas de mesa · modal de reserva · Codex · 17 de diciembre de 2026

`TableBookingModal.razor` y su CSS aislado adoptan los modales aprobados de la sesión: restaurante/horario y contacto, con mesa/estado/cupo y dietas a la derecha; hasta 1100 px, adaptación móvil, cuerpo desplazable y acciones visibles. Horarios con lugares restantes y estado seleccionado accesible, contador centrado de 44 px, chips de dieta y notas libres. Corregido contraste de los horarios llenos en oscuro. Se conservan estancias y contacto, avisos, estados, fecha nativa, saneamiento y bloque `@code` idéntico a HEAD. No cambian servicios, modelos ni permisos.

Compilación correcta, 79/79 pruebas de reservas/consulta y diez combinaciones de tamaño/tema sin desbordamientos ni errores de página. Recorridos de cupo, estados, estancias, contacto, restaurante/fecha, cierre, dietas, borrador, edición y reinicio, con callbacks en memoria y sin SQL. Vista local `http://localhost:5187`; evidencia `%TEMP%/aurastay-table-booking-modal-qa`. Bitácora 147 y notas técnicas actualizadas. Cambios locales sin commit, PR ni despliegue, conservando el trabajo previo.

## Reservas de mesa · calendario y horarios operativos · Codex · 17 de diciembre de 2026

La entrega 148 sustituye la fecha nativa y amplía la lógica del modal de la 147. Usa `AppDatePicker`, mínimo hoy para altas y fecha original como mínimo al corregir históricas. Criterio comunicado mientras se esperaba respuesta a la consulta sobre retroactividad; no hubo respuesta durante el trabajo. El servidor valida con la fecha original persistida mediante `TableBookingRules.ValidateDate`; sin migración ni máximo arbitrario.

Comensales se captura antes de horarios. Las opciones se agrupan por servicio, con cupo restante y compatibilidad con el tamaño de la mesa. Se bloquean opciones insuficientes y el guardado sin disponibilidad válida. Carga/reintento explícitos, revisión de campos y estancia, nueva consulta tras rechazo y conservación de bajas que liberan cupo. `LatestLoad` protege cupo/estancias en el padre y cerrar invalida peticiones. Las comprobaciones serializables del servidor se conservan.

Compilación correcta, 112/112 pruebas de reglas/componentes y calendario/cargas/consulta (23 nuevas), más Chromium en diez combinaciones de tamaño/tema y recorrido de calendario y reintento. No se ejecutó suite SQL. Vista local `http://localhost:5187`; evidencia `%TEMP%/aurastay-table-booking-modal-qa/validated-results.json`. Notas técnicas y bitácora actualizadas; sin commit, PR ni despliegue. Se conserva el resto del trabajo de la sesión.

## Equipaje · Nuevo resguardo · Codex · 17 de diciembre de 2026

Entrega 149: `LuggageModal.razor` y nuevo CSS aislado siguen los modales aprobados. Hasta 1100 px, secciones de huésped/captura/piezas, ubicación y recepción lateral, móvil apilado, cuerpo desplazable y pie visible. Lector y captura manual visibles, contador de piezas y lista adaptable, ayudas de 14 px y errores anunciados. Bloque `@code` idéntico a HEAD; no cambian servicios, permisos ni contratos.

Compilación correcta y 46/46 `LuggageStorageTests`. Diez combinaciones de tamaño/tema y flujos de alta, precarga, tags duplicados, Enter, frágil, eliminar, lector pausado, reinicio y guardados en memoria. Prueba adicional en 320 px con cinco piezas, tags agotados y nombre obligatorio; capturas inspeccionadas. Sin SQL ni hardware. Vista local `http://localhost:5188`, evidencia `%TEMP%/aurastay-luggage-modal-qa`. Documentación técnica y bitácora actualizadas. Trabajo previo preservado; sin commit, PR ni despliegue.

## Objetos perdidos · Registrar objeto · Codex · 17 de diciembre de 2026

Entrega 150: PropertyEditor y CSS aislado siguen los modales aprobados, con identificación/foto, hallazgo, contacto y lateral de resguardo. Hasta 1100 px, móvil apilado, cuerpo desplazable y pie fijo asociado al formulario. PropertyDialog añade Header/CssClass opcionales; otros consumidores conservan los valores previos.

Calendario AppDatePicker con máximo hoy, hora/minutos 24 h separados y botón Ahora. Preserva minutos históricos y actualiza fecha límite. ValidateFoundAt compartido con Normalize rechaza vacío/futuro, conserva tolerancia previa de un minuto y admite fechas pasadas; el servicio mantiene su validación y conversión local/UTC. Guardias durante foto/guardado, doble envío y reintento. Corregido select booleano de lugar: valores unit/common cambian opciones y limpian vínculo/contacto.

Compilación correcta y 30/30 pruebas (10 casos nuevos). Chromium pasa diez combinaciones de tamaño/tema y flujos de calendario, fecha/hora, edición, plazo, caja fuerte, contacto, área común, foto y rechazo/reintento. Capturas inspeccionadas. Sin SQL ni fotos persistidas, callbacks en memoria. Vista local http://localhost:5190; evidencia `%TEMP%/aurastay-property-modal-qa/results.json`. Bitácora y notas técnicas actualizadas; trabajo previo preservado, sin commit, PR ni despliegue.

## Dispositivos · Nuevo dispositivo · Codex · 17 de diciembre de 2026

Entrega 151: PeripheralEditor y nuevo CSS aislado siguen los modales aprobados, hasta 1040 px, identificación/conexión/prueba y lateral estación/activo. Móvil apilado, cuerpo desplazable y acciones visibles. Ayudas según USB, impresora USB, red o navegador; campos IP/puerto adaptables. Confirmación manual solo USB/navegador y resultado de prueba accesible. Footer asociado al EditForm.

Bloque `@code` idéntico a HEAD; validación, callbacks, borrador, invalidación de prueba y servicios conservados. HardwareDialog incorpora Header/CssClass opcionales con valores predeterminados para los demás consumidores; sin cambios de Busy, Escape ni animación.

Compilación correcta, 32/32 pruebas del módulo y 30 combinaciones Chromium de tamaño/tema/conexión. Flujos de prueba/errores/invalidación, guardado, estación/activo, edición, Escape, reinicio y rechazo conservando datos. Capturas inspeccionadas; sin SQL ni hardware real, callbacks en memoria. Vista local http://localhost:5191; evidencia `%TEMP%/aurastay-peripheral-modal-qa/results.json`. Notas técnicas y bitácora actualizadas. Trabajo previo preservado; sin commit, PR ni despliegue.

## Usuarios y roles · Nuevo rol / Invitar usuario · Codex · 17 de diciembre de 2026

Entrega 152 y cierre de esta ronda de modales: RoleEditor hasta 960 px con datos/base de permisos y vista previa de color; MemberEditor hasta 1040 px con contacto/PIN/entrega de acceso y lateral de rol/módulos/estado. Base de rol con resumen de módulos de lectura, caso sin permisos y edición/duplicado conservados. Invitación con textos según envío por correo, contraseña temporal/vencimiento, PIN de cuatro dígitos y controles protegidos explicados en texto.

AccessDialog añade Header/CssClass opcionales y CSS aislado compartido limitado a access-editor. Móvil apilado, cuerpo desplazable y pie asociado a EditForm. Etiquetas de módulos con contraste corregido en oscuro y botón de mostrar PIN de 44 px centrado. Bloques `@code` idénticos a HEAD en ambos editores; servicios, reglas, permisos, credenciales y callbacks conservados.

Compilación correcta y 57/57 pruebas de acceso/reglas/excepciones. Veinte combinaciones Chromium de tamaño/tema/modal y flujos de alta, edición, duplicado, base/resumen/color, módulos, validación de contacto, PIN, invitación, estado, protección, reinicio y rechazo. Ajuste final CSS de contraste recapturado en 320/1440 oscuro; capturas inspeccionadas. Vista local http://localhost:5192 con ambos botones; evidencia `%TEMP%/aurastay-access-modals-qa/results.json`. Sin SQL, cuentas ni correos reales, callbacks en memoria. Bitácora y notas técnicas actualizadas. Todos los cambios de la sesión siguen locales, sin commit, PR ni despliegue; trabajo previo preservado.

## Cierre consolidado de sesión · Codex · 17 de diciembre de 2026

Este relevo ya contiene las entregas individuales de los modales. Se añade el cierre consolidado a petición del usuario; corresponde a la entrada 153 de `aurastayprogress.md` y a sus detalles 144–152.

**Terminado:** Nueva actividad de agenda; solicitudes privadas; Nuevo restaurante y centrado de días; Nueva reserva de mesa con calendario del panel y horarios operativos; Nuevo resguardo; Registrar objeto con fecha/hora; Nuevo dispositivo; Nuevo rol e Invitar usuario. Documentación técnica de los ocho módulos actualizada.

**Decisiones a conservar:** diseño adaptable con cuerpo desplazable y acciones visibles, claro/oscuro, ayudas de 14 px y botones del sistema. Usar las variables globales de botones para controles de tamaño propio. En mesas, altas desde hoy y edición de fechas históricas conservada; calendario compartido, cupo por comensales, consultas protegidas con LatestLoad y reintento. En hallazgos, calendario compartido, hora/minutos de 24 h, Ahora, fechas pasadas admitidas y futuro rechazado con la tolerancia previa de un minuto; selector de áreas comunes corregido. No sustituir estos controles por calendarios nativos.

**Comprobado:** compilaciones aisladas correctas; últimas suites filtradas relevantes: mesas/calendario/cargas 112/112, equipaje 46/46, hallazgos/calendario 30/30, dispositivos 32/32 y acceso/reglas/excepciones 57/57. No sumar estos resultados como un total único: comparten pruebas y no son la suite completa. Recorridos Chromium entre 320 y 1440 px en ambos temas, con capturas inspeccionadas y verificaciones de validación, edición, errores y reinicio. Referencias a scripts, capturas y vistas temporales en cada entrega; último host http://localhost:5192 para roles/usuarios, disponible mientras su proceso siga activo.

**Límites de la verificación:** callbacks en memoria; no se ejecutó la suite SQL ni se enviaron correos, crearon cuentas reales o probaron dispositivos físicos. Avisos de dependencias NU1902/NU1903 existentes, registrados en la bitácora.

**Estado del repositorio:** rama `feature/restaurant-service-redesign`; cambios y nuevos CSS/pruebas siguen locales, sin commit, PR ni despliegue. Trabajo previo preservado. No queda trabajo solicitado de esta ronda. Para retomarla, leer este cierre y las entradas específicas, revisar el diff y conservar las decisiones anteriores; no asumir que los cambios ya están publicados ni que los hosts temporales seguirán activos.
