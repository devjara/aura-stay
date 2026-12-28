# Tu zona

Pone juntas las noches propias, los precios de los competidores y las publicaciones que conviene tener a la mano.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/hospitality/opportunities/zone` | [Zone.razor](../../src/AuraStay.Web/Features/Hospitality/Zone/Zone.razor) |

Es la segunda vista de Oportunidades y no sale aparte en el menú. `ViewPricing` para verla y permiso de editar Tarifas para guardar.

## Qué muestra

- **Periodo:** 7, 30 o 90 días hasta hoy, o fechas elegidas de hasta un año, también futuras. Se compara con el periodo anterior o con las mismas fechas del año pasado.
- **Ocupación:** cuenta las reservas igual que Reportes. Si no hay reservas tan atrás, no se compara.
- **Competidores:** son los mismos de Oportunidades, con su precio y las publicaciones guardadas de cada uno.
- **Ferias y festivos:** la ocupación de esas noches frente al promedio del periodo.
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
| 6 | Comparar con un año sin reservas | Dice que no hay datos, no una mejora |
