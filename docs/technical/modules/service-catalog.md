# Catálogo de servicios del huésped · notas técnicas

Notas técnicas del código del módulo. Lo que hace la pantalla y sus reglas de negocio están en [la referencia funcional](../../modules/service-catalog.md).

En el código fuente solo queda el `<summary>` de cada tipo y miembro. Los porqués, las advertencias y los detalles de implementación están aquí, ordenados por archivo y por el miembro al que acompañan.

## Código

### [`Features/Services/Catalog/ServiceCatalog.razor`](../../../src/AuraStay.Web/Features/Services/Catalog/ServiceCatalog.razor)

En `<PageTitle>Catálogo de servicios · AuraStay</PageTitle>`:

Catálogo de servicios (Features/Services/Catalog).

Lo que el huésped puede pedir aparte de la comida: spa, asistencia y
mantenimiento. Atención al huésped y el portal lo leen junto con la carta
del restaurante. Hasta el 4 de diciembre de 2026 era una proyección de los
extras de reserva y de una lista fija en el código.

El formulario usa un modal animado; el catálogo conserva los contratos y
permisos del servicio SQL.

### [`Features/Services/Catalog/Services/ServiceCatalogService.cs`](../../../src/AuraStay.Web/Features/Services/Catalog/Services/ServiceCatalogService.cs)

#### `ServiceCatalogService`


Spa, asistencia y mantenimiento: lo que el huésped pide desde el portal o recepción levanta por teléfono. Los alimentos siguen saliendo de la carta.

**Permisos en el servidor.** Verlo pide `Reservaciones · ver`, el mismo de Atención al huésped. Cambiarlo pide `Tarifas · editar`, porque son precios y los fija quien fija los de los extras.

Cambiar un precio no toca pedidos ya hechos: cada línea guarda copia del nombre y del precio del momento.

#### `ServiceCatalogService.ActiveForAsync()`


Lo usa el portal del huésped, que no tiene sesión del personal: la propiedad es explícita y la consulta ignora el filtro global. **Solo lectura**, y solo lo activo.

#### `ServiceCatalogService.SaveChangesAsync()`

## Pruebas

### [`tests/Services/ServiceCatalogSqlTests.cs`](../../../tests/AuraStay.Tests/Services/ServiceCatalogSqlTests.cs)

#### `ServiceCatalogSqlTests`


Cada prueba usa nombres únicos: la base es compartida y la semilla del catálogo la leen otras pruebas.

#### `ServiceCatalogSqlTests.NewItem()`

#### `ServiceCatalogSqlTests.Catalog()`


Síncrono a propósito: HttpContextAccessor guarda el contexto en un
AsyncLocal, y fijado dentro de un método async no le llega a quien llama.
