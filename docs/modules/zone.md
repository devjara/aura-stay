# Tu zona

Pone juntas las noches propias, los precios de los competidores y las publicaciones que conviene tener a la mano.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/hospitality/opportunities/zone` | [Zone.razor](../../src/AuraStay.Web/Features/Hospitality/Zone/Zone.razor) |
| `/hospitality/opportunities/upcoming` | [Upcoming.razor](../../src/AuraStay.Web/Features/Hospitality/Zone/Upcoming.razor) |

Son vistas de Oportunidades y no salen aparte en el menú. `ViewPricing` para verla y permiso de editar Tarifas para guardar.

## Qué muestra

- **Periodo:** 7, 30 o 90 días hasta hoy, o fechas elegidas de hasta un año, también futuras. Se compara con el periodo anterior o con las mismas fechas del año pasado.
- **Ocupación:** cuenta las reservas igual que Reportes. Si no hay reservas tan atrás, no se compara.
- **Cosas que hacer esta semana:** hasta tres, sacadas de tus reservas, precios y fechas. Cada una lleva a la pantalla donde se resuelve.
- **Competidores:** son los mismos de Oportunidades, con su precio, las publicaciones guardadas del periodo, cuántas son video y de qué tratan.
- **Fechas fuertes:** la ocupación de esas noches frente al promedio del periodo.
- **Publicaciones:** se pega el enlace de Instagram, Facebook o TikTok. El video se ve dentro de la aplicación con el reproductor de su red.
- **Qué seguimos:** cuentas y hashtags para abrirlos con un clic. Todavía no se leen solos.

## Casos de uso

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Guardar un enlace de TikTok | Aparece en la cuadrícula y se reproduce al abrirlo |
| 2 | Guardar dos veces el mismo video | Se avisa y no se repite |
| 3 | Pegar un enlace corto del celular | Se guarda; para verlo hay que abrir su red |
| 4 | Cambiar el precio o el nombre de un competidor | Conserva sus publicaciones |
| 5 | Quitar un competidor | Sus publicaciones quedan como «Otra cuenta» |
| 6 | Abrir «Anotar una fecha» o «Guardar publicación» sin escribir nada | El botón de guardar está apagado y dice qué falta |
| 7 | Comparar con un año sin reservas | Dice que no hay datos, no una mejora |

## Dónde se buscan los competidores

En «Precios» o «Tu zona», con el botón **Buscar competidores**: se escribe la ubicación, se busca y se elige de la lista. Los elegidos así se actualizan solos cada 3 días. Si la ventana dice que la búsqueda está apagada, falta la clave `MarketPrices:ApiKey` en ese equipo.

## Lo que viene

- **Fechas fuertes:** los festivos y las ferias anotadas que empiezan en los próximos 120 días.
- **Línea de tiempo:** cuándo publicar, cuándo empieza a reservar la gente y la fecha.
- **Plan:** hasta cinco publicaciones con su día, formato y texto listo para copiar. Se marcan como publicadas y se pueden llevar al calendario.
- **Anticipación:** sale de las reservas propias de esa misma fecha en otros años; si faltan, de las otras fechas fuertes; si no hay historia, 21 días. La pantalla dice cuál usó.
- **Sin unidades libres:** deja de proponer anuncios.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Anotar una fecha con su enlace | Sale con su plan |
| 2 | Cambiar los días de la feria | El plan se mueve y conserva lo publicado |
| 3 | Abrir el plan con poco tiempo | Lo atrasado se junta en una publicación para hoy |
| 4 | Marcar una publicación y deshacerla | Vuelve a quedar pendiente |
