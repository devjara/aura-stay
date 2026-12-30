# Catálogo de servicios del huésped

Administrar los servicios solicitables desde Atención al huésped y el portal: alimentos, spa, asistencia y mantenimiento.

## Rutas y acceso

| Ruta | Página |
|---|---|
| `/services/catalog` | [src/AuraStay.Web/Features/Services/Catalog/ServiceCatalog.razor](../../src/AuraStay.Web/Features/Services/Catalog/ServiceCatalog.razor) |

`ViewBookings`. Las operaciones concretas pueden exigir permisos adicionales; el servicio es la referencia.

## Datos y reglas funcionales

ops.ServiceCatalogItems; ServiceCatalogService ofrece el catálogo persistido al flujo de pedidos.

Este catálogo no es core.Addons. Su edición utiliza permisos de Reservas; los pedidos guardan snapshot de sus líneas.

## Casos de uso

Los siguientes casos describen el comportamiento y sirven como lista de aceptación en ambos ambientes; no afirman que cada recorrido se haya ejecutado en esta sesión.

| Caso | Acción | Resultado esperado |
|---|---|---|
| 1 | Crear o editar un servicio | Se validan nombre, categoría, precio y condiciones. |
| 2 | Filtrar por categoría | Las tarjetas muestran el grupo elegido sin perder la navegación. |
| 3 | Activar o desactivar | El catálogo operativo refleja los servicios disponibles. |
| 4 | Solicitar desde el portal | Se crea una línea de pedido con los datos y precio vigentes. |

## Preparación y validación por ambiente

| Ambiente | Datos y recorrido |
|---|---|
| Dev — Development | Comparar servicios gratuitos y con precio; revisar filtrado y disponibilidad. |
| UAT | Dar de alta servicios propios y completar un pedido de aceptación desde una estancia activa. |

La misma implementación corre en ambos ambientes. Usar identificadores y cuentas de su propia base; no copiar cookies, PIN o secretos entre ambientes. Tras una escritura admitida, recargar y abrir otra sesión para comprobar persistencia. Comprobar consulta sin edición cuando aplique. Para configuración, arranque y entrega, consultar [la guía de ambientes](../environments.md).

## Pruebas automatizadas relacionadas

- [tests/AuraStay.Tests/Services/ServiceCatalogSqlTests.cs](../../tests/AuraStay.Tests/Services/ServiceCatalogSqlTests.cs)
- [tests/AuraStay.Tests/Services/ServiceOrderRulesTests.cs](../../tests/AuraStay.Tests/Services/ServiceOrderRulesTests.cs)
- [tests/AuraStay.Tests/Services/GuestOrderStoreSqlTests.cs](../../tests/AuraStay.Tests/Services/GuestOrderStoreSqlTests.cs)

La suite completa se ejecuta con `dotnet test tests/AuraStay.Tests/AuraStay.Tests.csproj --no-restore` después de restaurar dependencias. Las pruebas SQL usan una base temporal y requieren SQL Server; no usan la base de UAT. El último resultado registrado es **1543 aprobadas, 0 fallos y 0 omitidas** (6 de diciembre de 2026, código de v0.1.0).

## Referencias de implementación

- Slice: [src/AuraStay.Web/Features/Services/Catalog](../../src/AuraStay.Web/Features/Services/Catalog)
- [src/AuraStay.Web/Features/Services/Catalog/Services/ServiceCatalogService.cs](../../src/AuraStay.Web/Features/Services/Catalog/Services/ServiceCatalogService.cs)
- [Modelo relacional](../../staydatabase.md)
- [Historial de integración](../../frontendhandoff.md)
- [Notas técnicas del código](../technical/modules/service-catalog.md)

[Volver al índice](README.md)

## Área que atiende y validación · 29 de diciembre de 2026

- El área se elige de una lista, que se administra en Categorías › «Áreas de atención». Ya no se escribe a mano.
- Al renombrar un área cambia en todos sus servicios. Los pedidos ya hechos conservan el nombre de entonces.
- Nombre, precio y área se validan en color y «Guardar» se apaga si falta algo. El servidor revisa lo mismo, así que no depende del navegador.
