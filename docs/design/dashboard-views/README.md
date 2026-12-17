# Maqueta base · Panel de inicio por perfil

**Es la base del diseño del panel de inicio desde el 10 de diciembre de 2026.** Cada fase se construye contra ella; lo que se aparte de la maqueta se anota en la sección «Desvíos» de abajo, con el porqué.

- **Original:** [Panel de inicio · vistas Restaurante y Reservas](https://claude.ai/artifact/5kDHT6XxPgkiSvTWCoR4By), en claude.ai. El enlace solo lo abre su dueño.
- **Copia en el repo:** esta carpeta, con las ocho páginas (`*.dc.html`) y `canvas.json`, que guarda la posición de cada tablero. Se copió el 10 de diciembre de 2026, versión `1796958216-ea85`, y se puso al día el 11 con los tres tableros de la fase 4, versión `1797003323-b92e`. Las páginas usan el motor de diseño de claude.ai: abiertas sueltas en el navegador se ven sin estilos ni datos, así que sirven para leer la estructura y los textos. Para verlas bien, hay que abrir el original.
- **Cómo se construye:** [`docs/technical/modules/dashboard-views-proposal.md`](../../technical/modules/dashboard-views-proposal.md).
- Todos los datos de la maqueta son de ejemplo. En la aplicación no hay datos de ejemplo.

## Los tableros

| Tablero | Fichero | Qué tiene | Fase |
|---|---|---|---|
| Vista Restaurante | `Main.dc.html` | Cubiertos de hoy, el salón por turno, Requiere atención, Próximos 7 días, los KPI con anillo y la lista del servicio | 2 ✔ |
| Vista Reservas | `Reservas.dc.html` | Reservado a 30 días, las cabañas como puertas, Accesos de hoy, los KPI, Por confirmar, Canales del mes, Hoy en el hotel y Cartera por cobrar | 1 ✔ y 3 (pulseras) |
| Detalle de mesa | `Mesa.dc.html` | La mesa con sus sillas, los comensales con su platillo y su estado, la **Cuenta**, Alergias y avisos, y Tiempos del servicio | 2 (sin comanda) y **4** |
| Detalle de cabaña | `Habitacion.dc.html` | La cabaña por dentro, Quién está, Pedidos a la habitación, Acceso (QR y pulseras) y Estancia | 1 ✔ y 3 (pulseras) |
| Propuesta | `Propuesta.dc.html` | Qué pasa al tocar una mesa o una puerta, cómo se elige la vista, las tres piezas nuevas, las banderas de alergia, el orden de entrega y las preguntas | — |
| Servicio · tableta del mesero | `Servicio.dc.html` | Las mesas del turno, «Sentar sin reserva», las sillas con lo que pidió cada una (por mandar, en cocina, servido), la carta con solo lo disponible hoy y el aviso si un platillo choca con la alergia de esa silla | 4 · aprobado el 11 dic 2026 |
| Cuentas de la mesa | `Cuentas.dc.html` | Las cuatro formas de pagar (uno paga todo, cada quien lo suyo, por grupos, pago parcial), cómo paga cada cuenta (al folio, terminal o efectivo) y su propina, separada en terminal o efectivo | 4 · aprobado el 11 dic 2026 |
| Propinas | `Propinas.dc.html` | Lo que dejó cada cuenta, en terminal y en efectivo, y el reparto del encargado (partes iguales, por cuentas atendidas o a mano), que sale de la caja como una salida | 4 · aprobado el 11 dic 2026 |

El detalle de mesa (`Mesa.dc.html`) ganó el 11 de diciembre un enlace, «Dividir la cuenta o pagar por partes», que lleva al tablero de Cuentas. Es el único cambio a un tablero ya aprobado.

### Desvíos al construir la fase 4

Las pantallas están en `/restaurant/service`, `/restaurant/checks/{mesa}` y `/restaurant/tips`. Se apartan de la maqueta en lo siguiente:

- **Las sillas:** se llaman «Silla 1», «Silla 2»… La maqueta usa nombres, pero AuraStay solo conoce el de quien reservó.
- **Las alergias:** cada silla y la mesa entera tienen un botón «Alergias» para marcarlas. La maqueta las da por capturadas.
- **Servir lo que choca con una alergia:** pide un segundo toque, «Ya confirmé, servir».
- **Por grupos y pago parcial:** las sillas se eligen y luego se pulsa «Armar las cuentas». «Uno paga todo» y «Cada quien lo suyo» arman las cuentas al tocarlas.
- **Propinas:** tiene un selector de día. Cada persona del reparto se marca con una casilla, y a mano el monto se teclea en vez de los botones de más y menos 50.
- **Lo que no existe:** el mesero en la cabecera de Servicio y el nombre del encargado en Propinas. El reparto lo registra quien tenga el permiso crítico de Restaurante.

## Lo que la fase 4 toma de la maqueta (detalle de mesa)

- **Por silla:** iniciales, nombre y lugar, platillo, etiquetas de dieta, precio y estado.
- **Estados de la silla:** «Aún no llega», «En cocina», «Servido» y «Choca con su alergia».
- **Acciones de la mesa:** Confirmar, Sentar, No llegó y Servir lo de cocina. Si un platillo choca, aparece el aviso «Revisar antes de servir».
- **Cuenta:** las líneas con cantidad y total, a dónde se carga (la habitación o el pago en la mesa), el total y el botón para cerrarla. Mientras no hay platillos dice «La cuenta empieza con el primer platillo.».
- **Alergias por bandera.** Las banderas se cruzan con las etiquetas de cada platillo:

  | Bandera | Choca si el platillo… |
  |---|---|
  | Frutos secos | lleva «contiene nuez» |
  | Mariscos | lleva «mariscos» |
  | Celiaco | no lleva «sin gluten» |
  | Lactosa | no lleva «sin lactosa» |
  | Vegetariano | no lleva «vegetariano» ni «vegano» |
  | Vegano | no lleva «vegano» |

  El texto libre de la reserva se sigue mostrando como «Nota de la reserva».
- **Tiempos del servicio:** cuándo se reservó, se sentó, se pidió y se sirvió.

**Respuestas para la fase 4** (11 de diciembre de 2026, ver la §7 de [`dashboard-views-proposal.md`](../../technical/modules/dashboard-views-proposal.md)):

- **Cuenta:** una mesa puede tener varias cuentas. Uno paga todo, cada quien lo suyo, por grupos de sillas, o pago parcial (uno paga y las demás sillas siguen pendientes). La maqueta enseña una sola cuenta, así que el detalle de mesa tendrá que mostrar varias: es un desvío que hay que anotar.
- **Propina:** se registra por cuenta, separada en terminal y efectivo. Falta decidir a quién se reparte.

## Desvíos respecto a la maqueta

| Fase | Desvío | Por qué |
|---|---|---|
| Detalle de unidad · 14 dic 2026 | El plano SVG se sustituye por puerta ilustrada, datos de estancia a la izquierda, huéspedes/accesos/pulseras a la derecha y pedidos debajo. Otras unidades en desplegable | El usuario eligió la propuesta 1 de Codex (`exec-9f01b4e2-dc64-43a5-9b94-967ad8c89297.png`). Se reutilizan puertas y botones nativos; se conserva el folio real, los estados, pedidos y operaciones de pulseras. En móvil se apilan las columnas |
| Servicio · referencia explícita del 12 dic 2026 | Se sustituye la propuesta 2 por `exec-cb47b85e-b7cc-4e07-886d-c9f65d1ccaab.png`: directorio, todas las sillas y carta en tres columnas | El usuario indicó esta imagen concreta. Se conservan botones y tipografía del producto, notas existentes por platillo y operaciones reales; no se añaden botones de notas sin función. En móvil se usa selector de reserva y Comanda/Carta |
| Propinas · operación diaria | Calendario limitado a hoy, con mes/año restringidos y resto de días atenuados | El usuario precisó que es una pantalla operativa, no un reporte histórico. La validación también se aplica al callback y no afecta otros calendarios |
| Propinas · estados vacíos | Guía para comenzar, acceso a Servicio, consulta de otra fecha y explicación del historial, con iconos y movimiento breve | Ajuste solicitado sobre la propuesta 3. Se conserva su distribución; la animación es decorativa, finita y respeta movimiento reducido. El botón de fecha mueve el foco al calendario |
| Propinas · propuesta 3 | Saldo y origen a la izquierda, reparto al equipo a la derecha; cuentas e historial debajo | El usuario eligió la tercera imagen. Se conservan métodos, cálculos y permisos; importes de ejemplo solo en el host temporal. Botones nativos y fichas de cuenta en móvil |
| Propinas · reparto manual | Monto decimal editable y propuesta parcial, sin botones de saltos de 50 | Conservar precisión y el comportamiento existente. Se impide registrar total cero o mayor al saldo; se informa cuánto queda sin repartir |
| Detalle de mesa · ficha y ticket | Reserva con cabecera teal y datos con iconos; dieta como nota diferenciada; comanda vacía como ticket | Última maqueta elegida y ajuste de dieta aprobado por el usuario. Se mantienen la tipografía y las medidas de botones del producto, las notas originales y la comanda real por silla. El icono del ticket usa Tabler; el borde perforado es CSS de la superficie |
| 1 | La forma de la puerta (Estándar, Premium o Suite) se deduce del orden de precio de la categoría | La pregunta 1 sigue abierta; no se agregó `DoorStyle` a `UnitCategories` |
| 2 | Cada reserva de mesa se dibuja como una mesa | La base no guarda mesas físicas ni el plano del salón |
| 2 | Las metas del restaurante viven en `FloorRules` | El área Restaurante entra a metas en la fase 5 |
| Detalle de mesa · 11 dic 2026 | Plano SVG sustituido por ilustración WebP y ficha de reserva a la izquierda, con personas, dieta y comanda a la derecha | El usuario eligió la segunda propuesta visual. Se reutilizan las mesas aprobadas, los datos reales y los botones nativos del sistema |
| Detalle de mesa · 11 dic 2026 | Navegación de otras mesas con nombres completos en desplegable y acceso a Servicio arriba en móvil; comanda por silla con estados y precios | Mejorar la lectura sin introducir operaciones en esta pantalla de consulta. Cantidades escritas, canceladas excluidas y comanda vinculada a la reserva actual. Sin pedidos ficticios en la aplicación |
| Servicio · 11 dic 2026 | La distribución de tres columnas se cambia por selector de mesa, pedido por silla y carta contigua, según la propuesta visual 2 | El usuario eligió esta propuesta después del rediseño del dashboard. Otras sillas plegables, búsqueda de platillos, acciones nativas `.btn` y las mismas operaciones y permisos |
| Servicio · 11 dic 2026 | En móvil se alterna Comanda/Carta y se mantiene el resumen al pie; las alergias de otras sillas se avisan fuera del plegable | Evitar que la carta quede muy abajo y que una alerta quede oculta. Se conserva el segundo toque para servir un platillo en conflicto. Los pedidos de la comparación visual viven solo en memoria |
| Restaurante · 11 dic 2026 | El salón SVG se sustituye por un directorio y ficha de mesa con ilustraciones WebP, búsqueda, filtros y paginación 8/16/24 | El usuario eligió la propuesta visual 3. Se conserva la navegación de AuraStay y la información real; las imágenes representan el tamaño del grupo, sin asignar una mesa física |
| Restaurante · 11 dic 2026 | La ficha se abre dentro de la lista en móvil y los indicadores quedan en un resumen desplegable | Priorizar encontrar la reserva y atenderla. Las notas de dieta se muestran textualmente; la comparación de seis reservas y el paginador de 19 se prueban en memoria, sin sembrar datos en SQL |
| 3 | Una pulsera por persona, menores incluidos | La pregunta 4 sigue abierta |
| 3 | Si la propiedad no tiene pulseras en el inventario, la puerta muestra «N pers.» en vez de «puestas/personas» | Así no se ensucia la pantalla de quien no usa pulseras |
| Reservas · 11 dic 2026 | La pared SVG por categorías se sustituye por una cuadrícula de cuartos con ilustraciones de puertas, nombres completos, búsqueda, filtros y ficha de estancia | El usuario eligió la primera propuesta visual de Codex y pidió paginación para propiedades con más cuartos. Se reutilizan `TablePager` y `PageSlice`, con 8/16/24 por página. En móvil la ficha se intercala después de la pareja seleccionada |
| Reservas · 11 dic 2026 | Los movimientos del día aparecen antes que indicadores y accesos | Priorizar encontrar el cuarto y atender su reserva. Se conserva el encabezado y navegación propios de AuraStay, y todos los datos reales |
| Cuentas · 16 dic 2026 | Botones nativos del panel, superficies del tema, textos de 14 px y grupos A/B/C con color contenido | Se conserva la estructura aprobada: resumen, cuatro formas de repartir, sillas y cuentas. La maqueta HTML se usa como referencia estructural; su motor externo no está incluido en la copia local. Sin monto libre de propina ni cambios de cálculo. Recibo con icono y estados legibles en oscuro |
