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
| 1 | La forma de la puerta (Estándar, Premium o Suite) se deduce del orden de precio de la categoría | La pregunta 1 sigue abierta; no se agregó `DoorStyle` a `UnitCategories` |
| 2 | Cada reserva de mesa se dibuja como una mesa | La base no guarda mesas físicas ni el plano del salón |
| 2 | Las metas del restaurante viven en `FloorRules` | El área Restaurante entra a metas en la fase 5 |
| 3 | Una pulsera por persona, menores incluidos | La pregunta 4 sigue abierta |
| 3 | Si la propiedad no tiene pulseras en el inventario, la puerta muestra «N pers.» en vez de «puestas/personas» | Así no se ensucia la pantalla de quien no usa pulseras |
