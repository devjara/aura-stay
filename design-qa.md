# Foco de Reservas y fondo de Unidades · 16 de diciembre de 2026

Se corrige el contorno verde grueso: una regla local de `:focus-visible` añadía 3 px de outline y 3 px de separación al borde/sombra nativos. Se limita esa regla a botones en Catálogo, Atención al huésped e iCal. Los campos heredan el foco de Reservas. Tarjetas y cabeceras de categoría del catálogo usan la mezcla exacta de `.uc-card`: `color-mix(in srgb, #bfa777 10%, var(--custom-white))`, conservando su densidad. Indicadores sin cambios.

**Verificación:** compilación correcta, NU1902 preexistente. 22 comprobaciones Chromium: cuatro campos del catálogo a 390/1568 px en claro/oscuro; fondos de las siete tarjetas visibles en ambos temas; notas de Atención al huésped y URL de iCal en ambos temas. Estilos de foco computados idénticos al nombre del huésped de Nueva reserva: outline 0 px, borde 1 px y sombra compartida. Fondos idénticos a Unidades / Tarjetas en ambos temas. Cero errores de página, sin datos guardados. Capturas de escritorio claro, móvil oscuro y tarjetas arena inspeccionadas. No se repite la suite de negocio por ser un cambio exclusivo de CSS.

El criterio de diseño para frontend/backend queda detallado en `aurastayprogress.md`, apartado 137. Evidencia en `%TEMP%/aurastay-input-style-qa/before.json`, `results.json`, `focus-*` y `cards-*`. Vista `http://localhost:5183/services/catalog`; sin commit, PR ni despliegue.

# Catálogo: tarjetas por categoría más compactas · 16 de diciembre de 2026

Por corrección del usuario se reduce el espacio de cabecera, barra, rejilla y tarjetas. Menor padding y márgenes; se retira «Para el huésped», el precio de 24 px y su aclaración comparten línea, y «Atiende: área» ocupa una línea. Se conserva texto de 14 px, descripción completa, estados, switch y acciones nativas. No hay altura fija ni truncamiento; el bloque `@code` permanece idéntico a HEAD. Esta revisión sustituye las medidas de la entrega 135 descrita abajo.

**Validación:** compilación correcta con NU1902 preexistente; 36 combinaciones Chromium de las tres categorías a 320/390/768/1024/1280/1568 px, claro/oscuro. Sin desbordamiento de componentes ni errores de página. Las siete tarjetas visibles miden 285 px de alto a 1568 px; nombres, precios e indicadores coinciden con la captura previa. Capturas de escritorio claro y móvil oscuro inspeccionadas. Sin operaciones guardadas. No se repite la suite de negocio para este ajuste de presentación; la entrega anterior registra 108/108 pruebas.

Evidencia: `%TEMP%/aurastay-catalog-design-qa/compact-results.json` y `compact-*`. Vista `http://localhost:5183/services/catalog`; compilación `%TEMP%/aurastay-catalog-design`. Cambios locales sin commit ni despliegue.

# Catálogo de servicios: tarjetas, contenido y modal · 16 de diciembre de 2026

**Resultado:** los tres indicadores y las cabeceras de Spa/Asistencia/Mantenimiento comparten la base pastel anterior, sin degradados. Tarjetas con nombre de 16 px, descripción completa y saltos de línea, precio de 26 px, área responsable identificada y lectura de 14 px. Se conservan los estados, el switch, la confirmación de eliminación, búsquedas y paginación. Se sustituye el icono inexistente de área por `ri-group-line`, incluido en la fuente instalada.

**Modal:** alta y edición hasta 1040 px, con Información del servicio y Precio y atención. Descripción más amplia, ejemplos de entrada y ayudas enlazadas para precio cero, descripción y disponibilidad. Dos columnas en escritorio, secciones apiladas en móvil, cuerpo desplazable y pie visible. `@code` de página y categoría idéntico a HEAD; mismas validaciones, permisos, contratos y protección durante guardado.

**Validación:** compilación final correcta y 108/108 pruebas de Servicios sin SQL. Avisos NU1902/NU1903 de dependencias preexistentes. Chromium completa 72 combinaciones de indicadores, tres categorías, alta y edición a 320/390/768/1024/1280/1568 px en claro/oscuro. Sin desbordamientos en los componentes; pies de modal dentro del viewport de 844 px. Selección de categoría, captura de nombre/área/precio/descripción y cambio de disponibilidad solo en el borrador; cancelación sin guardar. Edición con datos originales, búsqueda sin coincidencias, limpieza y tamaño de página comprobados. Tras recargar, nombres, precios e indicadores coinciden con los capturados antes: 9 activos, 4 con cargo y 5 sin cargo. Cero errores de página en la ejecución final.

**Evidencia y límites:** `%TEMP%/aurastay-catalog-design-qa/results.json`, `before-*`, `kpis-*`, `Spa-*`, `Assistance-*`, `Maintenance-*`, `new-modal-*` y `edit-modal-*`. Inspeccionados antes/después de categoría, tarjetas móvil oscuro, alta escritorio claro/móvil oscuro y edición escritorio oscuro. No se guardan, eliminan ni activan/desactivan servicios persistidos; tampoco se crean pedidos. Los estados en pausa y permisos se conservan en el markup, sin generar datos para probarlos. Los avisos anteriores de AppState/sesión siguen fuera de este alcance; no se declara limpio todo el log del servidor.

Vista `http://localhost:5183/services/catalog`; compilación `%TEMP%/aurastay-catalog-design`. Bitácora y relevo actualizados. Cambios locales sin commit, PR ni despliegue.

# Atención al huésped: tarjetas y modales · 16 de diciembre de 2026

**Resultado:** cuatro KPI con superficie pastel compartida, iconos contenidos, títulos y captions de 14 px y cifras completas. Cuatro/dos/una columna; señal de advertencia conservada en mensajes pendientes. Las columnas y tarjetas del tablero usan la misma base, con estados diferenciados por sus etiquetas e importes destacados.

**Modales:** registro hasta 1040 px, organizado en estancia/canal, catálogo y detalle/cobro, con secciones apiladas en móvil. Entrega con resumen e importe destacado. PINs activos, detalle, anulación, PIN emitido y ticket con cabecera pastel, lectura de 14 px, cuerpo desplazable y acciones visibles. La lista de PINs apila sus datos y acciones por estancia en móvil. Se conserva el formato de impresión del ticket. Estilos aislados al módulo, sin modificar `HardwareDialog` compartido; bloques `@code` idénticos a HEAD.

**Verificación:** compilación final correcta y 108/108 pruebas de Servicios sin SQL. Chromium completa 120 combinaciones a 320/390/768/1024/1280/1568 px, claro/oscuro: 48 de KPI, registro, PINs y tablero en la vista real; 72 de entrega, detalle, anulación, PIN emitido, ticket y tablero con pedidos en memoria. Sin desbordamientos en los componentes; pies de modal dentro del viewport de 844 px. Selección y retirada de asistencia en borrador, habilitación de registro, autorización de entrega con transferencia/referencia, motivos obligatorios de cancelación/anulación y cambio a ticket de 58 mm comprobados sin confirmar acciones. Valores reales de KPI conservados: 0, 0, 0 min, $0. Cero errores de página en ambas ejecuciones finales.

**Límites y evidencia:** no hay pedidos en la cuenta local; los estados financieros y el tablero poblado se renderizan con los componentes reales en un host temporal que omite inicialización y consultas, con datos de ejemplo en memoria. No se guardan pedidos, entregas, cobros, anulaciones, cancelaciones ni PINs; tampoco se copia un PIN o se imprime. El host requirió completar el servicio de QR para revisar el ticket; no se atribuyen sus fallos iniciales de montaje al producto. Avisos NU1902/NU1903 preexistentes; NU1900 del origen de vulnerabilidades no disponible al compilar el host temporal. No se declara limpio todo el log del servidor.

Resultados y capturas en `%TEMP%/aurastay-guest-care-design-qa/results.json`, `fixture-results.json`, `before-*`, `kpis-*`, `order-*`, `pins-*`, `delivery-*`, `detail-*`, `reverse-*`, `fresh-*`, `ticket-*` y `populated-board-*`. Inspeccionados registro en escritorio claro/móvil oscuro, PINs móvil, entrega, detalle, anulación, PIN emitido, ticket móvil y tablero poblado. Vista `http://localhost:5183/services/guest-care`; compilación `%TEMP%/aurastay-guest-care-design`. Cambios locales sin commit, PR ni despliegue.

# KPI y Reportes: tarjetas e importes visibles · 16 de diciembre de 2026

Los cuatro KPI y las cuatro tarjetas del resumen financiero siguen el patrón pastel compartido: superficie uniforme, iconos contenidos, texto de 14 px y cifras destacadas sin truncar. Los KPI se distribuyen en cuatro/dos/una columna; la barra de acciones puede envolver sus controles en móvil. Se conservan las variaciones y señales del contrato.

El desglose «Importes por semana» queda permanentemente visible: se sustituye `details/summary` por una sección con encabezado. Al cambiar de periodo mantiene la agrupación existente por día, semana o mes. Se conserva la rama sin datos y no se altera ningún cálculo. Los bloques `@code` de página, KPI y Finanzas son idénticos a HEAD.

**Validación:** 64/64 pruebas de Reporting sin SQL y compilación correcta. Solo avisos de dependencias preexistentes. Chromium comprueba 36 combinaciones de KPI/resumen/importes a 320/390/768/1024/1280/1568 px, en claro/oscuro: sin desbordamientos en los componentes. Comprueba también el cambio a agrupación mensual y regreso a semanal, y la vuelta desde Ocupación a Finanzas, con el desglose visible y sin plegable. Valores de los cuatro KPI iguales a los capturados antes del cambio; cero errores de página y ninguna operación guardada.

**Evidencia:** `%TEMP%/aurastay-report-cards-qa/results.json` y capturas `before-*`, `kpis-*`, `finance-*`, `amounts-*`. Inspección visual de escritorio claro, KPI móvil oscuro y desglose semanal. Vista `http://localhost:5183/operation/reporting`; compilación `%TEMP%/aurastay-report-cards`. Cambios locales, sin commit, PR ni despliegue.

# iCal: tarjetas y modal de conexión · 16 de diciembre de 2026

**Referencia:** patrón aprobado de tarjetas de Pagos/Unidades y modales del panel. `IcalKpiRow` usa superficie, borde e icono pastel compartidos; lectura de 14 px y cifras destacadas. La señal de error de salud se conserva sin cambiar el fondo de la tarjeta. Cuatro/dos/una columna y captions alineados. No se modifica ningún cálculo.

**Modal:** hasta 1040 px; dos grupos de unidad/plataforma y enlace/sincronización, con iconos y ayudas. El enlace ocupa toda la línea; Probar enlace queda debajo. Misma presentación para alta y edición, texto de 14 px, botones nativos, cuerpo desplazable y pie visible. En móvil se apilan grupos y, a 320 px, las acciones se distribuyen en dos filas. Se conservan los bloqueos de comprobación/guardado, sus mensajes y el estado del borrador; los tres bloques `@code` siguen idénticos a HEAD. La barra superior envuelve sus acciones en móvil.

**Verificación:** compilación final de Web correcta; 13/13 pruebas existentes de iCal sin SQL. Solo avisos preexistentes NU1902/NU1903 de dependencias. Chromium revisa 36 combinaciones de tarjetas/alta/edición a 320/390/768/1024/1280/1568 px y claro/oscuro: cero desbordamientos en componentes, texto de 14 px y pie dentro del viewport de 844 px. Superficie uniforme sin degradados. Formulario inicialmente deshabilitado para guardar, selección de unidad/Airbnb y URL de ejemplo habilitan la acción; cancelación sin guardar. La URL de edición permanece al cambiar ancho/tema. No se pulsa Probar enlace ni se guardan o sincronizan conexiones.

**Evidencia:** `%TEMP%/aurastay-ical-design-qa/results.json`, `before-*`, `kpis-*`, `new-modal-*` y `edit-modal-*`. Se abrieron e inspeccionaron antes/después de escritorio, alta en escritorio claro y móvil oscuro y tarjetas en oscuro. Datos locales conservados: 5 activas, cobertura 5/8, 0 saludables/5 fallidas, 0 bloqueos; los errores previos no se reintentan. Sin errores de página. Vista `http://localhost:5183/operation/ical-sync`; compilación `%TEMP%/aurastay-ical-design`. Sin commit, PR ni despliegue.

# Pendientes visuales: Cuentas, puertas y correo · 16 de diciembre de 2026

**Resultado:** Cuentas conserva la estructura de `docs/design/dashboard-views/Cuentas.dc.html` y sus cálculos, ahora con superficies del tema, letra de 14 px, grupos A/B/C distinguibles por texto y color, botones nativos y recibo con icono. La copia local de la maqueta no incluye el motor de Claude, por lo que se usó como referencia estructural, sin atribuirle una comparación visual exacta. Se corrigió durante la revisión el ancho del avatar de silla, que heredaba una base flex vertical y se estrechaba.

**Unidades:** Puertas por categoría es plegable y queda después de los filtros. Selección explícita Según precio/Estándar/Premium/Suite, con las puertas existentes de `DashboardArt` y guardado separado. Móvil de 320 px ajustado para mostrar completo «Según precio» y mantener Guardar puerta en una línea. Consulta sin acciones de escritura; no se guardó ninguna selección en el hotel.

**Centro de Marca:** acceso al panel Correo del alojamiento desde la cabecera. Nombre/remitente/respuesta, dirección local y dominio, con estado efectivo y de verificación. DNS pendiente y cadenas TXT largas comprobados en memoria. El alojamiento local aparece como Envío real pendiente: la conexión/comprobación de dominio permanece deshabilitada y no se inventa un estado de envío. Validaciones del remitente y confirmación de retirada; no se guardó configuración ni se llamó al proveedor.

**Propuestas:** `docs/design/email/email-preview.html` permite revisar confirmación, recordatorio e historial en claro/oscuro y móvil, con filtros locales y estados diferenciados. Los datos son de ejemplo y están fuera de las rutas del producto. La dependencia de contratos está en su README; no se activaron correos de reserva ni consulta real del historial.

**Validación:** 527/527 pruebas relacionadas sin SQL, incluidas 14 nuevas de configuración; compilación final de Web correcta con NU1902 preexistente. Chromium completó 58 comprobaciones: 40 combinaciones de cuatro superficies (puertas, remitente, Cuentas y DNS; 320/390/768/1024/1568 px y claro/oscuro), más 18 de las tres propuestas a 320/768/1568 px y ambos temas. Selección/restablecimiento de puerta sin guardar, bloqueo por remitente inválido, propina en terminal, consulta sin acciones y filtros de historial comprobados. Sin errores de página ni operaciones guardadas. El navegador espera la respuesta de Blazor antes de comprobar cambios de estado. Se añadieron ocho capturas de componentes completos para complementar las capturas de página, cuyo desplazamiento suave podía dejar el objetivo fuera del encuadre.

**Límites:** Cuentas y el dominio pendiente se revisaron con datos en memoria porque no hay mesas representativas en el turno local. No hubo cobros, envíos, alta de dominios ni hardware. En sesiones de revisión se observaron errores de AppState al establecer sesión después de empezar la respuesta y avisos de servicios descartados al navegar/reiniciar; no se investigó su causa y se dejan para backend. La última ejecución de Chromium no tuvo errores JavaScript; esto no equivale a un log del servidor completamente limpio.

Evidencia: `%TEMP%/aurastay-pending-frontend-qa/verified.json`, `component-doors-*`, `component-sender-*`, `checks-*`, `dns-*` y `proposal-*`. Capturas de puertas móvil, remitente escritorio oscuro, Cuentas oscuro y propuestas móvil/escritorio abiertas e inspeccionadas. Compilación `%TEMP%/aurastay-pending-frontend`. Revisión real en `http://localhost:5183`; sin commit, PR ni despliegue.

# Cajas de hoy: diseño y calendario compartido · 15 de diciembre de 2026

Cajas de hoy integra AppDatePicker, el selector compartido usado en disponibilidad y propinas. Sustituye input type=date, muestra el calendario en español y mantiene disableMobile=true: también con agente de iPhone abre el calendario de AuraStay. Max conserva el límite hasta hoy y el campo de año permanece de solo lectura. Botón Hoy para volver a la fecha actual; fecha consultada y tope visibles en una franja contextual. Las fechas futuras se atenúan solo en este panel mediante un selector global limitado a body:has(.cash-boxes-today). No se modificó el componente compartido.

Cuatro KPI con superficie pastel uniforme e iconos con color contenido, títulos/pies de 14 px y cifras de 1.85 rem. Rejilla de cuatro/dos/una columna. El estado sin banderas usa icono neutro. Las cajas abiertas incluyen fecha y hora de apertura en el caption. Tabla por persona con encabezado, cantidad de cajas, estado vacío y fichas apiladas en móvil; reglas con ayudas para cada importe y campos alineados. La nota del listado explica que el servicio incluye todas las cajas abiertas aunque se iniciaran en otra fecha, conservando el importe esperado oculto hasta cerrar. No se alteraron consultas, datos ni cálculos.

ChangeDayAsync recibe DateOnly desde AppDatePicker, ignora el mismo día, futuras y solicitudes durante una consulta/operación pendiente. La carga temporal deshabilita el calendario, Hoy y los formularios y muestra Consultando cajas. Conserva la retirada de la revisión al cambiar de fecha. Reglas y revisión deshabilitan sus fieldsets y la selección de revisión mientras están ocupadas. El selector compartido sincroniza el día visible con Day después de cada render; el valor no depende de analizar una fecha con formato local. No se guardan reglas ni revisiones por cambiar de día.

Compilación sin errores ni advertencias. 132/132 pruebas: 126 de Pagos sin SqlTests y seis AppDatePickerTests sobre límites, fecha inválida y estado deshabilitado. Chromium: 24 combinaciones de hoy/fecha anterior a 320/390/768/1024/1280/1568 px y claro/oscuro, sin desbordamientos ni errores de página. Se conserva el resumen 1/0/$0.00/0, los importes/reglas y la fila de caja abierta del 03/12/2026, cuyo esperado sigue como al cerrar. Selección del día 3 desde el calendario y regreso mediante Hoy comprobados; no quedan inputs type=date. Calendario con locale español, año de solo lectura, max 15/12/2026 y futuras deshabilitadas/atenuadas. Emulación móvil de iPhone con touch y viewport 390×844 confirma isMobile=false en Flatpickr, ausencia de input flatpickr-mobile y popup dentro del ancho. Capturas de escritorio/móvil inspeccionadas. No se guardaron reglas, revisiones ni operaciones de caja. Los estados de revisión y listado vacío no tenían registros representativos en esta sesión de navegador. Evidencia: %TEMP%/aurastay-staff-cash-qa/cash-boxes-before.json, cash-boxes-results.json y cash-boxes-*.png; script %TEMP%/aurastay-boxes-design-qa.cjs. Vista http://localhost:5183/operation/payments, pestaña Cajas de hoy; sin commit, PR ni despliegue.

final result: passed

## Cajas: consulta del mes y revisión de cortes · 16 de diciembre de 2026

«Consultar día» usa el calendario compartido con mínimo en el primer día del mes actual y máximo en hoy, además del rechazo de fechas fuera de rango en el callback. El encabezado indica «mes actual». Chromium verifica el rango 2026-12-01–2026-12-16 y el bloqueo del mes anterior, selección del primer día y regreso mediante Hoy. Ocho combinaciones: 320/390/768/1568 px, claro y oscuro. Capturas `calendar-320-light.png` y `calendar-1568-dark.png` abiertas e inspeccionadas: calendario dentro del ancho móvil, fechas fuera de rango apagadas, sin flechas para navegar a otros meses. Sin errores de página ni operaciones de negocio guardadas.

Detalle e historial usan `CashCutReview` con texto de 14 px, superficies del tema, bandera persistente y revisión diferenciada; las notas permiten saltos de línea y ajuste del texto. Tope congelado, autor/fecha/nota y origen del fondo vienen del contrato existente. 151/151 pruebas de Pagos sin SQL y calendario, incluidos siete casos nuevos que cubren límites y callback, bandera después de revisión, explicación bloqueada, históricos nulos y origen en caja ciega. La cuenta local no tiene cortes con revisión: esos estados se validan por renderizado, sin prueba visual con datos reales. No se probaron hardware ni movimientos reales de dos PIN.

Compilación correcta, avisos NU1902/NU1903 preexistentes. Evidencias en `%TEMP%/aurastay-cash-month-evidence/results.json` y capturas de calendario e historial; vista en `http://localhost:5183/operation/payments`. Sin commit ni despliegue.

# Mi caja y cortes: panel y modales · 15 de diciembre de 2026

Mi caja y cortes presenta el fondo de apertura, las salidas y el resumen del turno como fichas con iconos contenidos, lectura de 14 px y cifras de 26 px. Superficies arena/pastel uniformes, encabezados e historial con bordes y espacios homologados. La caja cerrada conserva la acción de apertura y el historial vacío explica dónde aparecerán los cortes. Se corrige el singular de registro. El modo ciego mantiene ocultos cobros, reembolsos y efectivo esperado en la caja activa.

CashDialog envuelve HardwareDialog para compartir exclusivamente entre apertura/salida, corte X/Z, detalle y ticket una superficie pastel, encabezado de 18 px, cuerpo desplazable, pie visible y dimensiones adaptables. Operación y ticket hasta 760 px; arqueo y detalle hasta 1160 px. El contenido de apertura/salida se separa en explicación y datos, con importe destacado y autorización existente. Arqueo con resumen de contado/conteo ciego, billetes y monedas de 14 px, iconos uniformes, subtotales destacados y responsables/fondo-entrega en dos grupos. En móvil las pestañas quedan completas, sin desplazamiento horizontal; las tablas conservan su desplazamiento cuando lo necesitan. Ver detalle destaca contado/esperado/diferencia y mantiene las cuatro pestañas de responsables, efectivo, bancos y salidas. Explicar diferencias abre expandido cuando está permitido; pestañas deshabilitadas mientras guarda. Ticket conserva el contenido, ambos anchos y CSS de impresión: los nuevos estilos se limitan a pantalla. Los cinco bloques @code de los componentes existentes se verificaron sin cambios; no se modificaron servicios ni reglas de autorización, corte o identidad.

Compilación final con 0 errores y 0 advertencias; 126/126 pruebas de Pagos excluyendo SqlTests, incluidas apertura, salida, autorización con dos PIN y ocultación de importes en caja ciega. Chromium: doce combinaciones de panel y 144 de modales, a 320/390/768/1024/1280/1568 px y claro/oscuro. Sin desbordamientos del cuerpo, pestañas fuera del contenedor ni errores de página; acciones visibles. Se verifica salida superior al tope bloqueada en el estado actual sin otra persona con PIN, dos billetes de $1,000 que suman $2,000, Intro para pasar a la siguiente denominación, captura de banco/POS, fondo de $500 y retiro previsto de $1,500, conservación al cambiar pestañas, receptor opcional en X y requerido en Z, cuatro pestañas de detalle, apertura del ticket desde detalle y anchos reales de impresión de 58/80 mm mediante emulación. No se pulsó la confirmación de X/Z ni se abrieron cajas, registraron salidas o guardaron explicaciones. Se comprobó que el texto y las cifras del panel quedan iguales al cancelar. La apertura se cubrió por pruebas de renderizado; no se abrió una caja real para probarla en navegador. No se ejecutaron pruebas SQL ni la suite completa. Evidencia: %TEMP%/aurastay-staff-cash-qa/cash-design-results.json y cash-*.png; script %TEMP%/aurastay-cash-design-qa.cjs. Vista http://localhost:5183/operation/payments, pestaña Mi caja y cortes; sin commit, PR ni despliegue.

final result: passed

# Pagos: tarjetas, corte y modal de recepción · 15 de diciembre de 2026

Pagos y cortes homologa sus cuatro KPI con la superficie pastel compartida, iconos con tinta contenida, títulos/pies de 14 px y cifras destacadas sin truncar el reparto pasarela/recepción. Se mantiene el color de seguimiento únicamente en los iconos y estados reales. Se corrige el caption del cuarto KPI: si hay reembolsos y no hay fallidos/pendientes, describe los reembolsos en lugar de decir que no existen. No cambian sus importes ni cálculos.

Corte por método de pago usa cinco tarjetas seleccionables con fondo arena tenue, icono, importe neto de 24 px y cantidad de movimientos. Borde, indicador y texto Filtrado comunican la selección; se puede quitar con clic o teclado. Conserva aria-pressed, las cinco opciones, sus totales independientes del filtro de método y el callback original. Las fichas son botones nativos sin la clase de acción compacta btn para dejar espacio a su contenido. Rejilla de cinco/tres/dos/una columna. Registrar pago en recepción llega hasta 1040 px, con Reserva y saldo a la izquierda y Datos del pago a la derecha; total/pagado y saldo destacado, textos de 14 px, pie visible y botones de 37.5 px en los anchos comprobados. Liquidar saldo evita repetir el importe en su etiqueta y lo conserva en el título. Se corrigen dos nombres de icono que no existen en la fuente instalada. Reserva deshabilitada mientras se guarda. Los bloques @code de RegisterPaymentModal y PaymentMethodStrip se comprobaron intactos; selección, importe numérico, normalización, fechas, dos PIN y contrato no cambian. No se modificaron los otros paneles de caja en esta entrega.

Compilación final sin errores ni advertencias. 126/126 pruebas de AuraStay.Tests.Payments, excluyendo SqlTests; incluyen dos casos nuevos de PaymentKpiRenderingTests para distinguir reembolsos de un periodo sin reembolsos, y las pruebas existentes de autorización por fecha. Chromium en doce combinaciones de tarjetas/corte y doce de modal: 320/390/768/1024/1280/1568 px y claro/oscuro. Sin desbordamientos ni errores de página; footer visible, iconos existentes y botones homologados. Se comprueban filtro de efectivo y retirada con teclado, conservación de totales del corte, validación de reserva vacía, total/pagado/saldo, Liquidar saldo, límite de importe al saldo, transferencia/anticipo/referencia, cambio de reserva y reinicio del borrador al reabrir. KPI originales conservados: $74,593; $1,034,060; 8% Pasarela · 92% Recepción; $390. Cortes originales: $3,389; $2,684; $22,039; $10,835; $35,646. Capturas de escritorio y móvil inspeccionadas. No se registraron pagos ni se ejecutaron pruebas SQL o la suite completa. Evidencia: %TEMP%/aurastay-staff-cash-qa/payments-design-before.json, payments-design-results.json, payments-cards-*.png y register-payment-*.png; script %TEMP%/aurastay-payments-design-qa.cjs. Vista http://localhost:5183/operation/payments, sin commit, PR ni despliegue.

final result: passed

# Insumos y almacén: tarjetas y modales · 15 de diciembre de 2026

Insumos y almacén adopta cuatro KPI con la superficie pastel compartida, iconos con tinta contenida, cifras de 1.85 rem y títulos/pies de 14 px. Los pies arrancan alineados y la rejilla pasa de cuatro a dos y una columna. Se conserva cada cálculo y caption. El resumen de compras también usa la base pastel; las barras de gasto comparten un tono de marca y las categorías del catálogo se presentan de manera uniforme. Los estados reales de stock y variación siguen comunicándose con su color.

Nuevo/Editar insumo se organiza en Ficha, Almacén/existencias y Costo/proveedor. Registrar movimiento pasa de 500 a un máximo de 1040 px y separa Insumo/cantidad/resultado de Referencia/costos/notas; selector de tipo con selección pastel. Conteo y hoja de impresión llegan hasta 1280 px, filtros y resúmenes con lectura de 14 px y resumen de una columna en móvil. Pie visible, cuerpo desplazable y tabla de conteo sin un segundo scroll vertical interno. En móvil la tabla conserva desplazamiento horizontal; la acción larga de confirmar puede crecer para leerse completa. Hoja con tabla desplazable solo en pantalla y diseño de impresión conservado. Los modales quedan dentro de supply-page para limitar los estilos mediante Supplies.razor.css y ::deep, sin alterar HardwareDialog ni otras vistas. Alta/edición y movimiento reciben Busy, deshabilitan su fieldset y cancelación mientras se guardan. Los cinco bloques @code de la página y sus cuatro modales se verificaron sin cambios.

Compilación final: 0 errores y 0 advertencias. 69/69 pruebas de SupplyTests, SupplyRulesTests, SupplyPurchaseTests y SupplyCountTests; filtro FullyQualifiedName~AuraStay.Tests.Hospitality.Supply&FullyQualifiedName!~SqlTests. No se ejecutaron pruebas SQL ni la suite completa. Chromium: doce combinaciones de KPI y 96 de modales a 320/390/768/1024/1280/1568 px, claro/oscuro; sin desbordamientos del cuerpo ni errores de página, con acciones dentro de pantalla. Se verifican edición del primer insumo, unidad de medida bloqueada por historial, fracciones, total de compra $20.00, cortesía a cero y readonly, bloqueo de salida negativa, ajuste a cero con motivo, modo ciego sin saldos y sin Igualar al sistema, pestaña de historial y hoja con doce filas. Emulación de impresión conserva la tabla visible sin overflow horizontal de pantalla. KPI sin cambios: $13,816.00, $832.00, 5 y 3. Capturas de escritorio y móvil inspeccionadas. No se guardaron insumos, compras, movimientos ni conteos. Evidencia: %TEMP%/aurastay-staff-cash-qa/supplies-results.json, supplies-*.png y supply-*.png; script %TEMP%/aurastay-supplies-qa.cjs. Vista http://localhost:5183/hospitality/supplies; sin commit, PR ni despliegue.

final result: passed

# Unidades: fondo y avisos · 15 de diciembre de 2026

Las fichas de la vista Tarjetas de Unidades usan un fondo arena muy suave: mezcla de #bfa777 al 10 % con --custom-white, adaptable a claro/oscuro. Conserva distribución, tamaños e iconos; los cuatro KPI no cambian. Units conecta todos sus avisos Banner al TimedNotice compartido de 7 segundos. Un aviso nuevo reinicia el plazo, el cierre manual sigue funcionando y Dispose cancela el temporizador al salir. No cambian las operaciones de persistencia.

Verificación: compilación de Web y pruebas correcta; 4/4 TimedNoticeTests (caducidad, reinicio, cierre manual y descarte al salir). Chromium en doce combinaciones de ancho/tema, sin desbordamientos ni errores de página, con capturas claras/oscuras inspeccionadas. No se guardaron unidades para provocar avisos en SQL: la temporización se comprobó mediante las pruebas del componente compartido y la conexión de la página se revisó en código. El catálogo cambió externamente a siete amenidades en la primera ficha; el verificador ahora compara el contador restante con el total actual. Evidencia: %TEMP%/aurastay-staff-cash-qa/unit-cards-rich-results.json y unit-cards-rich-*.png. Vista local en http://localhost:5183/hospitality/units; sin commit ni despliegue.

final result: passed

# Fichas de Unidades: vista Tarjetas · 15 de diciembre de 2026

La vista Tarjetas de Unidades sustituye la portada de 190 px por una miniatura de 72 × 72 px junto a categoría, nombre e identificador. Las fichas muestran descripción (hasta dos líneas), estado, fotos, capacidad total y desglose de adultos/menores, superficie y tres amenidades con contador de las restantes. Conservan la tarifa monetaria, los estados, los iconos del catálogo y las acciones Editar/Galería. Fondo pastel uniforme, nombres de 18 px, lectura de 14 px y botones de 37.5 px. No se modificaron los cuatro KPI ni el modal en este ajuste. Sin cambios en servicios, datos o contratos; el bloque @code de UnitCards permanece igual.

Compilación: 0 errores y 0 advertencias. Chromium: doce combinaciones de 320/390/768/1024/1280/1568 px en claro/oscuro, sin desbordamientos; ocho fichas y KPI originales conservados. Capacidad, amenidades y moneda comprobadas; Editar abre la unidad correcta y Galería conserva sus tres fotos. Altura de las fichas de escritorio: 500 px a 1568 × 1004, frente a unos 520 px anteriores, con más información visible. Capturas de escritorio y móvil inspeccionadas. Sin errores de página ni unidades guardadas. Las 81/81 pruebas del apartado 118 son la verificación anterior; no se repitieron por este cambio de presentación. Evidencia: %TEMP%/aurastay-staff-cash-qa/unit-cards-rich-results.json y unit-cards-rich-*.png; comando node %TEMP%/aurastay-staff-cash-qa.cjs unit-cards-rich. Vista local en http://localhost:5183/hospitality/units; sin commit ni despliegue.

final result: passed

# Unidades: tarjetas y modal · 15 de diciembre de 2026

El usuario pidió mejorar Unidades en Inventario. Los cuatro KPI adoptan el fondo pastel sólido compartido, borde e iconos con tinta contenida. Lectura de 14 px, cifras destacadas y rejilla de cuatro/dos/una columna; los pies comienzan a la misma altura. El KPI sin unidades fuera de servicio conserva icono neutro. Se reemplaza el icono inexistente `ti-users-group` por `ti-users`. La vista Tarjetas también se renueva: portada de 190 px, estado, categoría, nombre de 18 px sin truncar, identificador, capacidad/área, precio de 26 px, fotos/amenidades y acciones homologadas. Rejilla de tres/dos/una columna, sin bajar la opacidad de toda una ficha por estado. Portada de respaldo, precio, contadores, estados y callbacks conservados.

`UnitModal` hasta 1040 px, con cuerpo desplazable y pie visible. Datos generales se divide en Ficha de la unidad y Tarifa/capacidad, conservando todos los campos y sus manejadores. Galería con fotos de 180 px, portada, orden, eliminación y descripción alternativa; controles que se acomodan en móvil. Amenidades como opciones pastel con `aria-pressed` explícito, foco de teclado y estado seleccionado. Crear una amenidad sigue siendo una acción que se guarda al momento, y su aviso permanece visible. Las tres pestañas quedan completas en móvil; no hace falta desplazarlas horizontalmente. Campos y ayudas de 14 px, títulos de 15/18 px y acciones de 37.5 px. Cuerpo inerte, pestañas y cierre deshabilitados al guardar o crear una amenidad. No se cambiaron los bloques `@code` de `UnitModal` y `UnitCards`: comprobados contra copias previas. Contratos, servicios, normalizaciones de números e identificador y reglas de publicación permanecen iguales.

Compilación con 0 errores y 0 advertencias; **81/81 pruebas** de Unidades aprobadas. Chromium conserva los KPI anteriores: 8/8, 0, 29 huéspedes y $3,144. Doce combinaciones claro/oscuro a 320/390/768/1024/1280/1568 px para tarjetas; 36 combinaciones para las tres pestañas. Comprueba tipografía, fondos uniformes sin degradados, iconos existentes, falta de desbordamiento, botones dentro de pantalla y pestañas completamente visibles. Verifica identificador automático/manual, precio y ocupación, estado de mantenimiento, alta de fotos en borrador, cambio de portada, orden, eliminación con respaldo de portada, texto alternativo, amenidades por clic/teclado y conservación al cambiar pestañas. Edición e inicio directo en Galería desde una ficha comprobados. Capturas de escritorio y móvil oscuro inspeccionadas. Sin errores de página; no se guardaron unidades ni se crearon amenidades. No se repitió la suite completa ni pruebas SQL.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/units-before.json`, `units-results.json`, `units-cards-*.png` y `unit-modal-*.png`. Comando `node %TEMP%/aurastay-staff-cash-qa.cjs units-final`. Vista en `http://localhost:5183/hospitality/units`; artefactos `%TEMP%/aurastay-rate-rule-design`. Sin commit, PR ni despliegue.

final result: passed

# Bloqueos manuales: tarjetas y modal · 15 de diciembre de 2026

El usuario pidió homologar las tarjetas y «Nuevo bloqueo». Las cuatro tarjetas de Bloqueos manuales adoptan los mismos tokens pastel sólidos, borde, superficie de icono y jerarquía de Reservas/Servicios premium. Títulos y captions de 14 px, cifras destacadas y rejilla de cuatro/dos/una columna. Solo la tinta del icono tiene color contenido: seguimiento cálido, planificación azul e inventario de marca; bloqueo no se presenta como error rojo. Se conservan cifras, captions y mes.

`QuickBlockModal`, compartido por Bloqueos manuales y Disponibilidad, pasa de 500 a un máximo de 980 px. Distribuye unidades/periodo a la izquierda y motivo/notas más canales a la derecha; en móvil se apila con pie visible. Seis motivos como opciones de selección con foco de teclado y estado visual claro, alcance de una/varias unidades, lista de unidades con altura limitada, notas opcionales y texto de 14 px. Botones con altura compartida de 37.5 px. El texto de iCal aclara que los canales reflejan el bloqueo cuando sincronizan. Cabecera y Cancelar deshabilitados y cuerpo inerte al guardar. La edición mantiene unidad fija y oculta el alcance. No se cambió el bloque `@code`: se verificó igualdad exacta con la copia anterior; contratos, reglas, consultas y envío permanecen iguales.

Compilación con 0 errores y 0 advertencias; **34/34 pruebas** de modelos, filtros, reglas y calendario de bloqueos aprobadas, incluidas disponibilidad fallida y conflicto de noches. Chromium compara KPI antes/después (0, 1, 13, 0); verifica fondo uniforme sin degradados, iconos, letra de 14 px y cuatro/dos/una columnas. Modal probado con seis motivos, notas, exportación activada/desactivada, alcance múltiple, ninguna unidad, recuperación, fechas ocupadas, rango incompleto/completo y edición. Doce combinaciones claro/oscuro a 320/390/768/1024/1280/1568 px para tarjetas y doce para modal: sin desbordamientos, acciones dentro de pantalla y sin errores de página. Capturas de escritorio claro y móvil oscuro inspeccionadas. No se guardaron, liberaron ni modificaron bloqueos; no se ejecutó la suite SQL ni la suite completa.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/blocks-before.json`, `blocks-results.json`, `blocks-cards-*.png`, `block-modal-*.png`, `block-edit.png`. Comando `node %TEMP%/aurastay-staff-cash-qa.cjs blocks-final`. Vista en `http://localhost:5183/hospitality/manual-blocks`; artefactos `%TEMP%/aurastay-rate-rule-design`. Sin commit, PR ni despliegue.

final result: passed

# Nueva reserva: orden final y altura · 15 de diciembre de 2026

Ajustes posteriores: altura de escritorio reducida 64 px respecto a la entrega inicial (el último paso reduce otros 24 px), margen de 44 px arriba/abajo y mínimo de Bootstrap anulado con `min-height: 0`. A 900 px de viewport el diálogo va de y=44 a y=856. Conserva el orden y las cinco secciones abiertas; móvil mantiene 8 px de margen. Este ajuste sustituye la altura de la descripción inicial de abajo.

Por solicitud del usuario, Acompañantes (03) vuelve debajo de Datos del huésped en la columna izquierda. La derecha queda Extras → Pago → Resumen de la reserva, con el resumen al final. En tablet/móvil se respeta Estancia → Huésped → Acompañantes → Extras → Pago → Resumen. Las cinco secciones desplegables siguen abiertas por defecto. El encabezado «Horarios de la estancia» muestra Entrada/Salida con etiquetas y formato de 12 horas: 3:00 p. m. y 12:00 p. m.; refleja también horarios pactados. El modal conserva ancho y aumenta su altura útil, con margen de 12 px arriba/abajo en escritorio y 8 px en móvil; cuerpo desplazable y pie visible.

Compilación con 0 errores y 0 advertencias. Chromium comprueba cinco secciones abiertas, orden de ambas columnas y secuencia móvil, formato inicial y cambio a 4:30 p. m., recálculo con extras, anticipo y acompañante. Doce combinaciones claro/oscuro a 320/390/768/1024/1280/1568 px sin desbordamientos ni errores de página; modal/pie dentro de pantalla. Capturas superior e inferior de escritorio inspeccionadas. Sin reservas guardadas ni repetición de pruebas de negocio para este ajuste visual. Evidencia: `%TEMP%/aurastay-staff-cash-qa/booking-order-results.json` y `booking-order-{top,bottom}-*.png`; comando `node %TEMP%/aurastay-staff-cash-qa.cjs booking-order`. Vista local en 5183; sin commit ni despliegue.

final result: passed

# Nueva reserva: secciones abiertas · 15 de diciembre de 2026

A petición del usuario, Horarios, Cupón, Notas, Extras y Acompañantes abren desplegados al iniciar Nueva reserva. Conservan la posibilidad de cerrarlos manualmente sin perder el borrador. Acompañantes sigue debajo de Pago en escritorio, respetando la distribución aprobada. Cupón y notas comparten fila en escritorio aun abiertos; se apilan en móvil. Se conserva la tipografía, los controles y el cálculo. Esta preferencia sustituye los opcionales inicialmente cerrados del apartado 113; las mediciones anteriores de cero scroll no representan el formulario con todo abierto.

Compilación con 0 errores y 0 advertencias. Chromium verifica los cinco desplegables abiertos, campos visibles, recálculo de extras, conservación de notas tras cerrar/abrir y activar anticipo, reapertura del modal con secciones abiertas y Acompañantes debajo de Pago. Doce tamaños/temas a 320/390/768/1024/1280/1568 px sin desbordamiento ni errores de página; sin reservas guardadas. No se repitieron pruebas de negocio para este ajuste de presentación. Capturas `%TEMP%/aurastay-staff-cash-qa/booking-open-*.png`; comando `node %TEMP%/aurastay-staff-cash-qa.cjs booking-open`. Vista en 5183; sin commit ni despliegue.

final result: passed

# Nueva reserva: espacio debajo de Pago · 15 de diciembre de 2026

La captura con Pago pendiente confirmó el hueco señalado por el usuario: 178.25 px de diferencia entre los finales de las columnas al abrir y 118.25 px con unidad seleccionada. Se movió Acompañantes de la columna izquierda a la derecha, directamente debajo de Pago, conservando su contenido y estado desplegable. Las diferencias quedan en 15.31 y 44.69 px, respectivamente, sin scroll en ambos casos a 1568×900. El cambio ocupa el espacio señalado y acorta la columna izquierda; no se agregaron campos ni se alteraron cálculos. En móvil se conserva el orden visual anterior.

Compilación con 0 errores y 0 advertencias. Chromium verifica la posición de Acompañantes debajo de Pago, captura sin unidad y con unidad, alta de un acompañante y conservación al activar anticipo. Doce combinaciones de claro/oscuro y 320/390/768/1024/1280/1568 px sin desbordamiento ni errores de página. Capturas inicial y de anticipo inspeccionadas; sin reservas guardadas. Al abrir secciones adicionales y el anticipo puede ser necesario desplazarse. No se repitieron pruebas de negocio para este cambio de ubicación.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/booking-gap-before.json`, `booking-gap-results.json`, `booking-gap-{before,after}-initial.png` y `booking-gap-final-*.png`. Comando: `node %TEMP%/aurastay-staff-cash-qa.cjs booking-gap`. Vista en `http://localhost:5183/hospitality/bookings`; sin commit ni despliegue.

final result: passed

# Nueva reserva: reducir scroll · 15 de diciembre de 2026

El usuario aclaró que el problema era el exceso de scroll al crear una reserva. Se conservó el ancho máximo de 1280 px y se equilibraron las columnas: estancia/huésped/acompañantes a la izquierda; resumen/extras/pago a la derecha. Nombre/correo y teléfono/origen comparten filas. Horarios pactados, cupón, notas, acompañantes y extras usan desplegables nativos inicialmente cerrados. Los horarios de la casa siguen visibles en el encabezado; cupón y notas muestran su estado, los extras conservan el número seleccionado. Un cupón inválido muestra «Revisa el código» incluso cerrado. Texto de lectura de 14 px y tamaños de acciones conservados. No se agregó un asistente por pasos ni se alteró la lógica de cotización.

Compilación con 0 errores y 0 advertencias. Chromium compara la misma reserva con unidad seleccionada y anticipo abierto: a 1568×1004, scroll de 764 a **0 px**; a 1568×900, de 868 a **0 px**; a 1568×768, de 1000 a **128 px** (87.2 % menos). Contenido del formulario de 1571 a 699 px. Medición con opcionales cerrados; desplegarlos o mostrar errores puede requerir desplazamiento. En móvil permanece el scroll necesario de una sola columna. Se comprueban extras y recálculo, acompañantes, horario pactado, cupón inválido y recuperación, aviso con cupón cerrado, notas mediante teclado y conservación del estado. Doce combinaciones claro/oscuro a 320/390/768/1024/1280/1568 px sin desbordamiento ni errores de página. Capturas de escritorio y móvil oscuro inspeccionadas; sin reservas guardadas. Cambio de presentación: no se repitió la suite de negocio; las 45/45 pruebas del apartado 112 son una verificación anterior.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/booking-scroll-before.json`, `booking-compact-results.json`, `booking-compact-*.png`; comando `node %TEMP%/aurastay-staff-cash-qa.cjs booking-compact`. Vista local en `http://localhost:5183/hospitality/bookings`. Sin commit, PR ni despliegue.

final result: passed

# Nueva reserva · 15 de diciembre de 2026

Ajuste de Pago: dos columnas para las opciones y dos para anticipo/método desde 380 px de espacio interior; una columna debajo. Chromium comprueba ambas alineaciones a 320/390/768/1568 px y repite el flujo de cotización y doce tamaños/temas sin errores ni desbordamientos. Capturas `new-booking-payment-{width}.png` de escritorio y móvil inspeccionadas. Compilación con 0 errores y 0 advertencias; sin reservas guardadas. No se repitieron pruebas de negocio para este ajuste visual.

Se corrigió el selector de unidad: al abrir sin preset, el navegador mostraba la primera opción aunque el borrador tenía `null`, dejando la cotización vacía. Ahora se inicializa con cadena vacía para mostrar «Selecciona una unidad» y la primera elección dispara el cálculo. Se conservan los presets de Disponibilidad y el motor de precios existente. El resumen indica qué falta y anuncia las actualizaciones; el botón también protege errores de lectura de tarifas.

Modal hasta 1280 px, con secciones independientes de estancia, huésped, acompañantes, extras y pago. Unidad/ocupación separadas de los horarios; etiquetas visibles y lectura de 14 px, total de 20 px. En escritorio el resumen y pago quedan a la derecha; debajo de 1100 px el resumen aparece inmediatamente después de la estancia. Cuerpo desplazable y acciones visibles, superficies uniformes y sin degradados.

Compilación con 0 errores y 0 advertencias; **45/45 pruebas** de cotización, cupones, pagos y horarios. Chromium verifica selección inicial vacía, primera unidad, rango incompleto/completo, tres noches con regla aplicable, cambio de unidad, extras, cupón inválido y recuperación, anticipo y apertura con preset. Doce combinaciones de claro/oscuro a 320/390/768/1024/1280/1568 px sin desbordamientos ni errores de página. Capturas de escritorio, móvil y final del formulario inspeccionadas. No se guardaron reservas.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/new-booking-*.png`. Vista local en 5183. Sin commit ni despliegue.

final result: passed

# Tarjetas de Reservas · 15 de diciembre de 2026

Las cuatro tarjetas adoptan fondo pastel sólido compartido, borde suave e iconos con color contenido. Títulos/descripciones de 14 px, cifras destacadas, separación del pie y rejilla de cuatro/dos/una columna. El icono de saldo usa azul de cobranza; el importe pendiente no se presenta como error. Valores, moneda y captions del periodo se conservan.

Compilación con 0 errores y 0 advertencias. Chromium compara los cuatro valores con la captura anterior y comprueba doce casos de claro/oscuro a 320/390/768/1024/1280/1568 px: fondos iguales, sin degradados, cuatro tintas de icono, texto de 14 px, sin desbordamiento ni errores de página. Se comprueban los captions al seleccionar «Este mes». Capturas de escritorio claro y móvil oscuro inspeccionadas. Cambio de presentación; no se repite la suite de negocio ni se guardan reservas.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/booking-cards-before.json`, `booking-cards-results.json` y `booking-cards-{light,dark}-{width}.png`. Vista en `http://localhost:5183/hospitality/bookings`. Sin commit ni despliegue.

final result: passed

# Modal de servicio premium · 15 de diciembre de 2026

Diálogo ampliado a 1040 px, con información del servicio, precio/cobro y disponibilidad en bloques separados. Vista previa con nombre, descripción, estado, precio exacto y el ejemplo existente de tres noches y dos huéspedes. Base pastel uniforme, lectura de 14 px, nombre de 18 px y precio de 28 px. Cuerpo desplazable y pie visible; resumen debajo del formulario en móvil.

Precio con `CurrencyInput`; 0 es cortesía válida. Crear/guardar se bloquea por nombre incompleto, errores de parseo, importe fuera de 0–1,000,000 o tipo inválido. No se recortan precios ni se redondean entradas inválidas. Se mantienen el aviso de nombre parecido, el duplicado sin ventas y los multiplicadores existentes.

97/97 pruebas aprobadas, incluidas ocho nuevas del modal. Chromium recorre nombre/descripcion, precio con centavos, tres tipos de cobro y totales 2,500.50/7,501.50/5,001.00; activación, entradas inválidas y recuperación, cortesía, aviso de nombre parecido, edición y duplicado. Seis anchos 320/390/768/1024/1280/1568 px sin desbordamiento y nota final accesible por encima del pie. Inspeccionados escritorio, precio/resumen móvil y oscuro. Sin errores de página ni servicios guardados.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/addon-modal-results.json`, `addon-modal-*.png`, `addon-price-*.png`, `addon-preview-*.png` y `addon-edit.png`. Vista actual en `http://localhost:5183/hospitality/addons`. Sin commit ni despliegue.

final result: passed

# Tarjetas de Servicios premium · 15 de diciembre de 2026

Los cuatro indicadores de Servicios premium adoptan los tokens pastel uniformes de Tarifas, Motor y Cupones; borde suave, iconos con tinta de color contenida, cifras destacadas y títulos/descripciones de 14 px. El nombre del servicio más vendido usa 18 px y varias líneas, sin truncado. Se conservan los cálculos y el estado sin ventas.

57/57 pruebas de servicios premium y simulador aprobadas. Chromium comprueba doce casos de claro/oscuro y 320/390/768/1024/1280/1568 px: cuatro tarjetas, mismo fondo que Cupones, ausencia de degradados, color en iconos, escala de texto y resultados conservados; sin desbordamiento ni errores de página. Inspeccionadas capturas de escritorio claro y móvil oscuro. Sin cambios de precios ni servicios guardados.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/addons-cards-results.json` y `addons-{light,dark}-{width}.png`. Vista en `http://localhost:5183/hospitality/addons`. Sin commit ni despliegue.

final result: passed

# Iconos, Cupones y parámetros del motor · 15 de diciembre de 2026

Las doce tarjetas de Reglas, Motor y Cupones comparten fondos, bordes y superficies de icono pastel. Solo la tinta del icono recibe acentos contenidos. Cupones adopta título/descripcion de 14 px, cifras destacadas y descripción separada; conserva los datos y el estado de riesgo real.

Modal de Parámetros de hasta 760 px: cabecera con descripción, aviso de simulación temporal, impuesto/anticipo separados, porcentaje visible, saldo restante dinámico y moneda con explicación de que no convierte importes. Cuerpo desplazable y acciones visibles en móvil; nombres y ayudas vinculados a los campos.

148/148 pruebas relacionadas aprobadas. Chromium verifica fondos uniformes y varios colores de icono en los tres módulos; Cupones y modal a 320/390/768/1024/1280/1568 px sin desbordamiento. Impuesto 10 %, anticipo 25 % y USD recalculan los KPI; impuesto 75 y anticipo 120 conservan el ajuste existente a 50 y 100. Restablecer recupera todos los parámetros iniciales y Listo cierra. Modal y Cupones inspeccionados en oscuro. Sin errores de página ni datos persistidos.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/coupons-settings-results.json`, `coupons-final-light.png`, `coupons-final-dark.png`, `coupons-final-dark-320.png`, `settings-{width}.png`, `settings-currency-{width}.png` y `settings-dark.png`. Las capturas finales de Cupones en escritorio usan el viewport normal; la captura de página completa alteraba temporalmente el encuadre del tema. Vistas actuales en puerto 5183. Sin commit ni despliegue.

final result: passed

# Paleta única de las tarjetas de tarifas · 15 de diciembre de 2026

Las ocho tarjetas de Reglas de tarifa y Motor de precios usan una única base pastel de marca, sin colores distintos por indicador. Fondo al 6 %, borde e icono compartidos mediante tokens de `aurastay.css`; título, icono y contenido distinguen los datos. Los colores de estado quedan reservados para avisos con significado. Este criterio sustituye las paletas por indicador descritas en informes anteriores.

Compilación con 0 errores y 0 advertencias. Chromium comprueba igualdad exacta de fondo, borde e icono entre tarjetas y entre módulos dentro de cada tema, sin degradados. Ocho capturas de claro/oscuro y 320/1568 px, sin desbordamiento ni errores de página. Inspeccionadas las capturas finales de escritorio de ambos módulos. No cambian cálculos ni validaciones y no se repiten pruebas de negocio por este ajuste de CSS.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/tariff-uniform-results.json` y `uniform-*.png`. Vistas actuales en puerto 5183. Sin datos guardados, commit ni despliegue.

final result: passed

# Validación preventiva y tarjetas del Motor · 15 de diciembre de 2026

Crear/guardar regla queda deshabilitado cuando el formulario no cumple las reglas existentes. El importe provisional bloquea de inmediato al escribir `0`, vacío, texto, tres decimales o un valor superior a 500,000; conserva la edición sin máscara y formatea al salir. También se comprobaron nombre, selección de unidades, días y mínimo. El pie explica que se deben completar o corregir los campos; al corregir, se recupera la acción sin guardar datos.

Los cuatro KPI del Motor de precios adoptan fondos pastel sólidos derivados del teal, bordes e iconos suaves, valores destacados y descripciones de 14 px separadas por una línea. Rejilla de cuatro/dos/una columna. Los controles de huéspedes usan botones de icono cuadrados para mantener el tamaño compartido dentro de su grupo.

159/159 pruebas aprobadas, incluidas 11 nuevas sobre disponibilidad del botón. Chromium verifica los cinco importes inválidos durante la escritura y su recuperación, otros campos requeridos, cuatro tarjetas sin degradados y su texto de 14 px. Motor recorrido a 320/390/768/1024/1280/1568 px y oscuro sin desbordamiento ni errores de página. Cambio de unidad y número de adultos conserva los parámetros de los KPI; cálculos del simulador cubiertos por las pruebas existentes. Sin reglas ni movimientos guardados.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/rate-validation-pricing-results.json`, `rate-rules/zero-disabled.png`, `pricing-{width}.png` y `pricing-dark.png`. Vistas locales en puerto 5183. Sin commit ni despliegue.

final result: passed

# Formato monetario de tarifa por noche · 15 de diciembre de 2026

Se sustituye la entrada numérica por `CurrencyInput`: al salir del campo, `2500` se presenta como `$2,500.00`, con separador de miles y dos decimales. Se conserva el importe decimal del borrador y se elimina el prefijo externo de moneda.

148/148 pruebas existentes de moneda, reglas y simulador aprobadas. Chromium verifica alta, edición y duplicado: importe entero, centavos, edición repetida del mismo valor y texto ya formateado; límites 0 y 500001 rechazados, tres decimales conservados como entrada inválida y recuperación al corregir. Campo y resumen coinciden. Capturas a 320/1568 px sin desbordamiento ni símbolo duplicado; sin errores de página ni reglas guardadas.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/rate-rules/currency-results.json` y `currency-{new,edit,duplicate}-{width}.png`. Vista en `http://localhost:5183/hospitality/rate-rules`. Sin commit ni despliegue.

final result: passed

# Distintivos de resultados · 15 de diciembre de 2026

**Complemento:** «Estancia mínima» ya usa el mismo distintivo pastel con teal suave, borde atenuado y texto de 14 px. Verificados los cinco resultados en 12 casos responsivos y uno oscuro, con contraste superior a 4.5:1, sin desbordamiento ni errores de página. Compilación correcta; evidencia actualizada en `summary-type-results.json` y `summary-note-*.png`.

**Ajuste vigente tras revisión del usuario:** los acentos saturados descritos abajo se sustituyen por matices derivados del teal de marca. Fondos sólidos al 6 %, bordes atenuados y texto uniforme del tema; sin violeta ni ámbar vivos. Se conservan la escala 14/18/28 px, etiquetas e iconos. Compilación correcta y 12 recorridos responsivos más una comprobación oscura, sin desbordamiento ni errores de página. 52 mediciones de contraste de los resultados con sus fondos: mínimo 10.76:1 en los temas locales revisados. Capturas y `summary-type-results.json` actualizados; no se guardan datos.

Vigencia, noches cubiertas, unidades y prioridad presentan sus valores sobre fondos pastel sólidos con borde azul, violeta, teal de marca y ámbar. Etiquetas neutras, iconos y tamaño de 14 px conservados. El resumen se desplaza junto al formulario para permitir leer su nota final completa; pie de acciones visible.

Compilación sin errores ni advertencias. Repetidos 12 casos de navegador en alta/edición/duplicado y 320/390/1024/1568 px: cuatro colores distintos, sin degradados, escala tipográfica conservada y sin desbordamiento ni errores de página. Inspeccionadas capturas claras, oscuras y móviles. Evidencia actualizada en `%TEMP%/aurastay-staff-cash-qa/rate-rules/summary-type-results.json`, `summary-*.png` y `summary-note-*.png`. Sin guardar reglas de prueba ni repetir pruebas de negocio.

final result: passed

# Tipografía del resumen de tarifa · 15 de diciembre de 2026

«Tu regla, de un vistazo» elimina los tamaños de 10–12 px y adopta tres niveles: 14 px para todos los textos de lectura, 18 px para el nombre y 28 px para el precio. Incluye estado, etiquetas, datos, fechas secundarias, unidades, ayuda vacía y nota explicativa. El encabezado pierde las mayúsculas espaciadas; se mantienen el pastel sólido y el espacio entre grupos.

Compilación sin errores ni advertencias. Chromium comprueba la escala calculada en 12 casos: alta, edición y duplicado a 320/390/1024/1568 px. Ningún desbordamiento de tarjeta o documento; la nota completa se puede desplazar por encima del pie de acciones. Edición real de «Temporada Alta Invierno» inspeccionada en escritorio, móvil y oscuro. Sin errores de página ni datos guardados. Cambio exclusivo de CSS; no se repite la suite de negocio.

Evidencia: `%TEMP%/aurastay-staff-cash-qa/rate-rules/summary-type-results.json`, `summary-{edit,new,duplicate}-{width}.png` y `summary-edit-dark.png`. Vista en `http://localhost:5183/hospitality/rate-rules`.

final result: passed

# Ajuste de pastel, espacio y botones · 15 de diciembre de 2026

**Resultado vigente:** fondos pastel sólidos en Reglas de tarifa, sin degradados. Modal de hasta 1200 px y resumen de 340 px, con mayor separación entre nombre, precio y condiciones. Se inspeccionó la edición real de «Temporada Alta Invierno». Los botones del panel comparten texto de 13 px, padding 8 × 22 px y altura mínima de 37.5 px; iconos y flechas divididas son cuadrados de la misma altura. Se conserva la marca y los controles específicos.

**Verificación:** 128/128 pruebas existentes y compilación final sin errores ni advertencias. Chromium comprueba tamaño calculado en 11 vistas: tarifas, pagos, iCal, reportes, reservas, unidades, perfiles, restaurante, servicios y dos vistas CMS. Las 22 comprobaciones de esas pantallas a 320/390 px terminan sin desbordamiento del documento ni acciones fuera de pantalla. Se corrigieron las cabeceras que necesitaban envolver sus acciones y el ancho mínimo de una cifra KPI de Pagos. El modal y la página de tarifas se recorrieron a seis anchos de 320 a 1568 px, también en oscuro; pie visible y sin errores de página. No se guardan datos de prueba.

**Evidencia actual:** `%TEMP%/aurastay-staff-cash-qa/buttons-results.json`, `buttons-mobile-results.json`, `buttons-*.png` y `rate-rules/rates-edit-spacious.png`; el recorrido de tarifa conserva `rate-rules/rates-after-results.json` y sus capturas actualizadas. Vista en `http://localhost:5183/hospitality/rate-rules`. Apartado 102 de la bitácora. Sin commit ni despliegue.

final result: passed

# Reglas de tarifa · modal y tarjetas · 15 de diciembre de 2026

**Fuente y alcance:** pantalla real de `/hospitality/rate-rules`, capturada antes de editar. Petición del usuario: mejorar Nueva regla y las tarjetas, manteniendo el estilo. Se conserva la tabla, el calendario, la paleta, la tipografía y los botones nativos. No hay imágenes nuevas ni datos inventados en la aplicación.

**Resultado:** cuatro indicadores con superficies pastel y jerarquía propia; próxima temporada con unidad/fecha y cobertura con medidor real. Modal con tres secciones, unidades seleccionables y resumen del borrador. Cuerpo desplazable y acciones visibles; en móvil, resumen debajo y botones de cabecera adaptados. Precio del resumen con centavos, fechas inclusivas y prioridades 1–10.

**Revisión y correcciones:** se inspeccionaron capturas antes/después de la página y el modal con los mismos datos locales y viewport 1568 × 1004. El primer resumen usaba el formato sin decimales y redondeaba $1,700.50; se sustituyó por `Money.FormatExact`. El tema anulaba el contorno de los botones: el foco local ahora conserva 3 px. Se corrigió el encaje de las acciones de la cabecera a 320 px y se recapturó. Las capturas oscuras finales se toman después de terminar la transición de color, para no evaluar colores intermedios.

**Recorrido Chromium:** nombre, selección individual/todas/ninguna, días por botón y atajos, tarifa con centavos y paso correcto, mínimo de noches, diez prioridades, activación, calendario del 18 al 20 de diciembre y aviso real de traslape. Edición conserva unidad bloqueada; duplicado exige seleccionar otra vez. Un envío sin unidades comprueba el mensaje de validación y no guarda. Los botones de guardar válidos no se pulsaron.

**Tamaños y temas:** 1568/1280/1024/768/390/320 px, sin desbordamiento del modal ni del documento. A 320 px el modal queda entre x=8 y x=312, con pie dentro de los 844 px de alto. Se inspeccionaron escritorio, precio y resumen en móvil y oscuro. La tabla existente conserva su desplazamiento horizontal dentro del contenedor.

**Validación y límites:** 116/116 pruebas existentes de reglas de tarifa y simulación de precios aprobadas; compilación final sin errores ni advertencias. Comprobado que el `@code` del modal es idéntico al original. Sin cambios de servicios/modelos ni nuevas reglas guardadas en SQL. Recorrido final sin errores de página; no se repitió la suite SQL completa. `git diff --check` limpio.

**Evidencia:** `%TEMP%/aurastay-staff-cash-qa/rate-rules/`: `rates-before-page.png`, `rates-before-modal.png`, `rates-after-page.png`, `rates-after-modal.png`, `rates-page-*`, `rates-modal-*`, `rates-price-*`, `rates-preview-*`, `rates-calendar.png`, `rates-overlap.png`, `rates-edit.png`, `rates-duplicate.png`, `rates-validation.png` y `rates-after-results.json`. Vista actual en `http://localhost:5183/hospitality/rate-rules`, artefactos `%TEMP%/aurastay-rate-rule-design`. Sin commit, PR ni despliegue.

final result: passed

# Rutas de Operación · verificación del 15 de diciembre de 2026

Menú, dashboard y nuevos avisos ahora enlazan Pagos, sincronización iCal y KPI y Reportes a `/operation/payments`, `/operation/ical-sync` y `/operation/reporting`. Se conservan los alias anteriores y las políticas de acceso. No se modifica la distribución visual.

Compilación correcta y 103/103 pruebas relacionadas aprobadas. Chromium autenticado recorrió los tres accesos del menú, comprobó sus URL y encabezados y abrió los tres alias anteriores, sin errores de página ni escrituras de prueba. Evidencia en `%TEMP%/aurastay-staff-cash-qa/operation-routes-results.json` y `operation-*.png`. Compilación y revisión actualizadas en `%TEMP%/aurastay-operation-routes`, puerto 5183. No se repitió la suite SQL completa.

final result: passed

# Perfiles y controles de caja · revisión del 15 de diciembre de 2026

**Fuente:** pantallas existentes y encargo de Claude en `frontendhandoff.md`. Se conserva la distribución de escritorio y el criterio «no somos RH». No se afirma una reproducción exacta de la maqueta externa de claude.ai, que no se abrió.

**Implementación:** ficha de acceso, Mi actividad, excepción, Mi caja y cortes, Cajas de hoy y menú de cuenta. CSS aislado, superficies pastel del tema, iconos Tabler existentes y botones nativos. Autorización compartida para reembolso, salida sobre el límite y cobro de otro día; estado/desbloqueo del PIN y explicación posterior del corte.

**Comparación visual:** se abrieron juntas `before-staff.png` y `final-staff.png`, con la misma ficha real de Recepción y viewport 1568 × 1004. Se revisaron cabecera, indicadores, niveles de permiso, actividad vacía y caja. El acabado conserva nombres, importes y orden de los bloques. También se inspeccionaron oscuro y móvil. En la primera captura faltaba el glifo de caja porque `ti-safe` no existe en el catálogo instalado; se sustituyó por `ti-lock-dollar` y se recapturó.

**Corrección móvil:** el grupo de fecha y tope de Cajas de hoy generaba 41 px de desbordamiento a 320 px. Ahora salta de línea; las filas se presentan como fichas y mantienen persona, horas reales, fondo, esperado, contado, diferencia y estado. Las mediciones finales de ficha a 1568/768/390/320 y cajas a 768/390/320 dan cero desbordamiento del documento.

**Interacción:** Chromium autenticado revisa navegación, Mi actividad sin edición, menú con nombre/correo y dos enlaces reales, excepción con radios nativos y cambio por teclado, aviso de nivel idéntico al perfil y diálogo a 320 px. En la salida real se escribe $500 y $500.01: la autorización solo aparece al superarlo. La base local no tiene otra persona con PIN disponible para autorizar; se muestra el aviso y se desactiva el envío. No se registra la operación.

**Validación:** compilación correcta; suite completa **1989/1989**, incluyendo 19 pruebas nuevas del frontend. Después del último ajuste de limpieza al cancelar, los 19 casos específicos vuelven a pasar. Los callbacks en memoria comprueban los dos PIN, su limpieza tras fallo, la fecha del cobro, el reembolso, el resultado del corte y los permisos de la ficha. La suite SQL usa sus propias bases temporales. `git diff --check` limpio y sin comentarios prohibidos ni `title` nativo nuevos.

**Límites:** no se guardaron excepciones, fondos, reglas ni movimientos de prueba en la base del hotel. No se desbloqueó un PIN real ni se probó un reembolso con dos personas en dev. No se declara una revisión visual de estados con datos que no existen en la base actual. Para mostrar la bandera/revisión de un corte y el origen histórico del fondo faltan campos del contrato, anotados para Claude. Cuentas, categorías/puertas y propuestas de correo quedan fuera de esta entrega.

**Evidencia:** `%TEMP%/aurastay-staff-cash-qa/`: `before-*`, `final-staff*`, `final-activity.png`, `final-exception*`, `final-cash.png`, `final-boxes*`, `final-menu.png`, `final-outflow.png` y `final-results.json`. Vista de revisión en `http://localhost:5183`, con artefactos en `%TEMP%/aurastay-staff-cash-frontend`; 7201 se conserva para Visual Studio. Sin commit, PR ni despliegue.

final result: passed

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

## Cabañas del demo · Reservas · Codex · 27 de diciembre de 2026

Referencia aprobada `docs/design/cabins/approved-proposal.png`. Implementación real de `DashboardDoors` y `DashboardRoomDetail` en el host temporal de memoria `http://localhost:5195`. Informe completo, superficies de fidelidad, correcciones, diferencias y límites en [la revisión de cabañas](docs/design/cabins/validation.md).

Compilación aislada, 59/59 pruebas relacionadas y 12 combinaciones Chromium de tamaño/tema con 13 recorridos de interacción, sin errores de página detectados ni desbordamientos. Comparación conjunta y enfocada `%TEMP%/aurastay-cabins-qa/comparison.png` y `comparison-cards.png`; oscuro/móvil inspeccionados. Sin SQL ni datos guardados. El catálogo real conserva ocho alojamientos; la vista de cinco usa solo memoria. Visual Studio no se reinició ni sustituyó; 7201 rechazaba la conexión al cierre.

final result: passed