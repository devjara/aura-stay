# Revisión del diseño de cabañas · 27 de diciembre de 2026

Referencia: `approved-proposal.png`, elegida por el usuario. Implementación: componentes reales `DashboardDoors` y `DashboardRoomDetail`, alojados en `http://localhost:5195` con datos en memoria. Sin SQL, cuentas nuevas, correos ni reservas guardadas.

## Resultado y evidencia

Compilación aislada correcta. 59/59 pruebas de `ReceptionViewTests` y `DashboardRenderingTests`, después del último cambio de Razor. Comprobaciones de navegador en 320, 390, 768, 1024, 1280 y 1584 px, claro y oscuro: 12 combinaciones sin desbordamiento del documento, panel o tarjetas; cinco imágenes cargadas y sin deformación. Sin errores de página detectados.

Trece recorridos: búsqueda sin acentos, resultado vacío, limpiar, estados, días, estabilidad de ilustración, ficha móvil, plegado, permisos, páginas, tamaño de página, catálogo vacío y foco mediante teclado. Los ejemplos de cinco y diecinueve cabañas pertenecen exclusivamente al host temporal.

Evidencia en `%TEMP%/aurastay-cabins-qa`: `results.json`, `desktop.png`, `1584-light.png`, `1584-dark.png`, `390-light.png`, `390-dark.png`, `comparison.png` y `comparison-cards.png`. Script `%TEMP%/aurastay-cabins-qa.cjs`; comparación `%TEMP%/aurastay-cabins-compare.cjs`. Las capturas iniciales `before.png` corresponden a la aplicación real de 7201 antes de editar.

## Comparación visual

Se abrieron la referencia y las capturas, y se inspeccionaron juntas en `comparison.png`; las tarjetas se compararon a tamaño completo en `comparison-cards.png`. Captura de escritorio a 1584 × 1200 CSS px, escala 1, con el componente de 1536 px de ancho; referencia de 1536 × 1024 px. El alto del componente responde a sus datos.

- **Tipografía:** misma familia y botones nativos del producto; título y nombres reforzados para acercarse a la referencia. Las etiquetas operativas conservan la escala del panel.
- **Distribución:** tres tarjetas arriba y dos debajo para cinco unidades; ficha alineada con la primera fila. En móvil, dos columnas y detalle bajo la pareja seleccionada. Se corrigió la altura excesiva de la primera captura, la fila de herramientas y la alineación inicial de la ficha.
- **Color:** superficie arena compartida con Unidades; estados contenidos en etiquetas, selección teal y variables del tema. Claro/oscuro inspeccionados.
- **Imágenes:** cinco assets individuales generados desde la referencia, no recortes de una maqueta. PNG original, WebP de consumo con alfa, escala consistente, silueta completa, sin texto ni fondos rectangulares. Se inspeccionaron las cinco juntas y sobre oscuro.
- **Contenido:** nombres y datos reales en la aplicación; la maqueta y el host tienen ejemplos. Categorías, portal, personas, saldo y ocupación se conservan. Mantenimiento/bloqueo no habilitan una reserva; fechas futuras no enlazan al detalle de hoy.

## Diferencias aceptadas por el alcance

La app conserva categorías reales, portal y resumen nocturno, por lo que algunos textos y el alto difieren de la maqueta. Botones con medidas del sistema; no se replica su tamaño dibujado en la imagen. Las cinco ilustraciones reproducen la familia aprobada y tienen pequeñas diferencias de vegetación y geometría propias de una generación independiente. No quedan diferencias P0/P1/P2 pendientes en el bloque revisado; la escala exacta de las imágenes frente a la maqueta queda como refinamiento P3.

La base revisada tenía ocho alojamientos: ninguno fue eliminado ni renombrado. No se comprobó la integración de la nueva compilación en el proceso de Visual Studio. Al terminar, `https://localhost:7201` rechazó la conexión; esta sesión no detuvo ni sustituyó ese proceso. La vista 5195 conserva la nueva compilación para revisión.

Avisos preexistentes CS8604 de `SlotAgenda` y del proyecto de pruebas. La restauración inicial no pudo consultar la auditoría de NuGet (NU1900); las comprobaciones posteriores usaron dependencias locales y auditoría desactivada para esa ejecución. No se cambiaron paquetes ni se ejecutó suite SQL/completa.

final result: passed
