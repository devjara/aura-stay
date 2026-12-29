# Restaurantes, cartas y carta pública

Administrar restaurantes, horarios, platos y PDF; publicar una carta accesible sin sesión desde su QR.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/restaurant/menus` | [src/AuraStay.Web/Features/Restaurant/Menus/Menus.razor](../../src/AuraStay.Web/Features/Restaurant/Menus/Menus.razor) |
| `/menu/{VenueId:guid}` | [src/AuraStay.Web/Features/Restaurant/Menus/PublicMenuPage.razor](../../src/AuraStay.Web/Features/Restaurant/Menus/PublicMenuPage.razor) |

`ViewRestaurant`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

El PDF público se consulta en `/menu/{venueId:guid}/pdf`, registrado en [Program.cs](../../src/AuraStay.Web/Program.cs). No es una ruta de edición.

restaurant.Restaurants, restaurant.RestaurantSchedules, restaurant.Dishes, restaurant.DishDietTags, restaurant.DishCustomTags y restaurant.RestaurantMenuDocuments; PublicMenuReader sirve la carta pública.

La carta pública no constituye un checkout de restaurante. El QR se descarga como SVG. La ruta histórica /r/... no es el destino de las cartas.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Editar restaurante, horario y platos | Se validan y guardan los datos y su estado de publicación. |
| 2 | Subir o retirar PDF | Se valida el archivo y se actualiza la carta disponible. |
| 2b | Elegir el PDF en la ficha, también al crear | Se publica al guardar. Si solo falla el PDF, el restaurante queda guardado y se avisa. |
| 2c | Subir la foto de un platillo o agregar «Otra» etiqueta | Se ven en la lista y en la carta pública. |
| 3 | Abrir /menu/{id} | Se muestra la carta pública correspondiente con búsqueda, categorías y marca de la propiedad. |
| 4 | Descargar QR SVG | El destino es /menu/{id}; logo y marco respetan el generador compartido. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Comparar carta del panel y página pública usando un restaurante de ejemplo publicado. |
| UAT | Preparar restaurante, horario y platos propios; comprobar carta sin sesión y PDF en móvil. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Restaurant/MenuRulesTests.cs](../../tests/AuraStay.Tests/Restaurant/MenuRulesTests.cs)
- [tests/AuraStay.Tests/Restaurant/RestaurantSqlTests.cs](../../tests/AuraStay.Tests/Restaurant/RestaurantSqlTests.cs)
- [tests/AuraStay.Tests/Restaurant/RestaurantReadOnlyRenderingTests.cs](../../tests/AuraStay.Tests/Restaurant/RestaurantReadOnlyRenderingTests.cs)
- [tests/AuraStay.Tests/Configuration/BrandQrTests.cs](../../tests/AuraStay.Tests/Configuration/BrandQrTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Restaurant/Menus](../../src/AuraStay.Web/Features/Restaurant/Menus)
- [src/AuraStay.Web/Features/Restaurant/Menus/Services/MenuRules.cs](../../src/AuraStay.Web/Features/Restaurant/Menus/Services/MenuRules.cs)
- [src/AuraStay.Web/Features/Restaurant/Menus/Services/MenuService.cs](../../src/AuraStay.Web/Features/Restaurant/Menus/Services/MenuService.cs)
- [src/AuraStay.Web/Features/Restaurant/Menus/Services/PublicMenu.cs](../../src/AuraStay.Web/Features/Restaurant/Menus/Services/PublicMenu.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/restaurant-menus.md)

[Volver al índice](README.md)
